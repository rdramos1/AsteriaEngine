using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;

namespace Asteria {
 public enum AudioChannel { Effects, Music, Ambience, Interface }
}
public sealed class AudioLevels {
 public int Master=80,Effects=90,Music=65,Ambience=70,Interface=80;
 public bool Muted;
 public AudioLevels Copy(){return (AudioLevels)MemberwiseClone();}
 public float Gain(Asteria.AudioChannel channel){
  int bus=channel==Asteria.AudioChannel.Music?Music:channel==Asteria.AudioChannel.Ambience?Ambience:channel==Asteria.AudioChannel.Interface?Interface:Effects;
  return Muted?0:Math.Max(0,Math.Min(100,Master))*.01f*Math.Max(0,Math.Min(100,bus))*.01f;
 }
}
public partial class Project {
 public AudioLevels Mixer=new AudioLevels();
}
public partial class Item {
 public Asteria.AudioChannel SoundChannel=Asteria.AudioChannel.Effects;
 public int SoundVolume=100;
 public bool SoundLoop;
}
internal sealed class SampleClip {
 internal readonly byte[] Bytes;
 internal readonly int Start,Frames,Rate,Channels,Depth,Stride;
 internal SampleClip(byte[] bytes){
  Bytes=bytes;
  using(var r=new BinaryReader(new MemoryStream(bytes,false))){
   if(r.ReadInt32()!=0x46464952)throw new InvalidDataException("O arquivo não é RIFF.");
   r.ReadInt32();
   if(r.ReadInt32()!=0x45564157)throw new InvalidDataException("O áudio deve ser WAVE.");
   while(r.BaseStream.Position+8<=bytes.Length){
    int tag=r.ReadInt32(),size=r.ReadInt32();long next=r.BaseStream.Position+(long)size;
    if(size<0||next>bytes.Length)throw new InvalidDataException("Trecho WAV truncado.");
    if(tag==0x20746d66){
     if(size<16||r.ReadUInt16()!=1)throw new InvalidDataException("Use WAV PCM sem compressão.");
     Channels=r.ReadUInt16();Rate=r.ReadInt32();r.ReadInt32();Stride=r.ReadUInt16();Depth=r.ReadUInt16();
     if(Channels<1||Channels>2||Rate<1000||Rate>384000||(Depth!=8&&Depth!=16)||Stride!=Channels*Depth/8)
      throw new InvalidDataException("Formato esperado: WAV PCM mono ou estéreo de 8 ou 16 bits.");
    }else if(tag==0x61746164&&Stride>0){
     if(size%Stride!=0)throw new InvalidDataException("Amostra PCM incompleta.");
     Start=(int)r.BaseStream.Position;Frames=size/Stride;
     if(Frames>0)return;
    }
    r.BaseStream.Position=next+size%2;
   }
  }
  throw new InvalidDataException("WAV sem amostras.");
 }
 internal int Sample(int frame,int channel){
  int pos=Start+frame*Stride+(Channels==1?0:channel*Depth/8);
  return Depth==8?(Bytes[pos]-128)*256:(short)(Bytes[pos]|Bytes[pos+1]<<8);
 }
}

internal sealed class AudioMixer:IDisposable {
 sealed class Voice {
  internal SampleClip Sample;
  internal Asteria.AudioChannel Channel;
  internal double Cursor;
  internal float Volume,Pan;
  internal bool Loop;
 }
 readonly object gate=new object();
 readonly List<Voice> voices=new List<Voice>();
 internal const int Rate=44100;
 internal const int Chunk=1024;
 internal int Count{get{lock(gate)return voices.Count;}}
 internal int Requests{get;private set;}
 internal string LastResource{get;private set;}
 internal Asteria.AudioChannel LastBus{get;private set;}
 internal bool Paused;
 internal AudioLevels Levels=new AudioLevels();
 internal string Error;
 readonly AutoResetEvent wake=new AutoResetEvent(false);
 volatile bool shutdown;
 Thread output;
 bool closed;
 internal void Play(Asset asset,Asteria.AudioChannel channel,float volume,bool loop,float pan,bool silent){
  var sample=new SampleClip(asset.Data);
  if(float.IsNaN(volume)||float.IsNaN(pan))throw new ArgumentException("Ganho de áudio inválido.");
  lock(gate){
   if(closed)return;
   if(channel==Asteria.AudioChannel.Music)voices.RemoveAll(v=>v.Channel==channel);
   if(voices.Count>=32){
    int disposable=voices.FindIndex(v=>v.Channel==Asteria.AudioChannel.Effects&&!v.Loop);
    voices.RemoveAt(Math.Max(0,disposable));
   }
   voices.Add(new Voice{Sample=sample,Volume=Math.Max(0,Math.Min(1,volume)),Channel=channel,Loop=loop,Pan=Math.Max(-1,Math.Min(1,pan))});
   Requests++;LastResource=asset.ResourceId;LastBus=channel;
   if(!silent&&(output==null||!output.IsAlive)){
    output=new Thread(Pump){IsBackground=true,Name="Astéria • saída PCM"};
    output.Start();
   }
   if(!silent)wake.Set();
  }
 }
 internal void Stop(Asteria.AudioChannel? channel=null){
  lock(gate){
   if(channel.HasValue)voices.RemoveAll(v=>v.Channel==channel.Value);
   else voices.Clear();
  }
 }
 readonly float[] work=new float[Chunk*2];
 internal void Mix(short[] target){
  if(target.Length!=Chunk*2)throw new ArgumentException("Tamanho de saída incorreto.");
  Array.Clear(work,0,work.Length);
  lock(gate){
   if(!Paused)for(int i=voices.Count-1;i>=0;i--){
    var v=voices[i];var sample=v.Sample;
    double step=sample.Rate/(double)Rate;
    float gain=v.Volume*Levels.Gain(v.Channel);
    float left=gain*Math.Min(1,1-v.Pan),right=gain*Math.Min(1,1+v.Pan);
    for(int f=0;f<Chunk;f++){
     if(v.Cursor>=sample.Frames){
      if(v.Loop)v.Cursor%=sample.Frames;
      else{voices.RemoveAt(i);break;}
     }
     int pos=(int)v.Cursor,next=pos+1;
     if(next>=sample.Frames)next=v.Loop?0:pos;
     float fraction=(float)(v.Cursor-pos);
     int l=sample.Sample(pos,0),r=sample.Sample(pos,1);
     work[f*2]+=(l+(sample.Sample(next,0)-l)*fraction)*left;
     work[f*2+1]+=(r+(sample.Sample(next,1)-r)*fraction)*right;
     v.Cursor+=step;
    }
   }
  }
  for(int i=0;i<target.Length;i++)target[i]=(short)Math.Max(-32768,Math.Min(32767,work[i]));
 }
 // O dispositivo recebe três blocos de PCM estéreo. CALLBACK_EVENT acorda o
 // gravador quando um bloco termina. Sem canais ativos, a thread permanece suspensa.
 [StructLayout(LayoutKind.Sequential,Pack=2)]
 struct Format {public ushort Tag,Channels;public uint Samples,Bytes;public ushort Alignment,Bits,Extra;}
 [StructLayout(LayoutKind.Sequential)]
 struct Header {public IntPtr Data;public uint Length,Recorded;public IntPtr User;public uint Flags,Loops;public IntPtr Next,Reserved;}
 [DllImport("winmm.dll")]static extern uint waveOutOpen(out IntPtr device,uint id,ref Format fmt,IntPtr callback,IntPtr instance,uint flags);
 [DllImport("winmm.dll")]static extern uint waveOutPrepareHeader(IntPtr device,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern uint waveOutWrite(IntPtr device,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern uint waveOutReset(IntPtr device);
 [DllImport("winmm.dll")]static extern uint waveOutUnprepareHeader(IntPtr device,IntPtr header,int size);
 [DllImport("winmm.dll")]static extern uint waveOutClose(IntPtr device);
 static void Verify(uint result){if(result!=0)throw new IOException("Dispositivo de áudio indisponível • "+result);}
 void Pump(){
  IntPtr device=IntPtr.Zero;
  var areas=new IntPtr[3];var headers=new IntPtr[3];var queued=new bool[3];
  int size=Marshal.SizeOf(typeof(Header)),ready=0;
  try{
   var format=new Format{Tag=1,Channels=2,Samples=Rate,Bytes=Rate*4,Alignment=4,Bits=16};
   Verify(waveOutOpen(out device,UInt32.MaxValue,ref format,wake.SafeWaitHandle.DangerousGetHandle(),IntPtr.Zero,0x50000));
   short[] result=new short[Chunk*2];
   for(int i=0;i<3;i++){
    areas[i]=Marshal.AllocHGlobal(Chunk*4);headers[i]=Marshal.AllocHGlobal(size);
    var h=new Header{Data=areas[i],Length=Chunk*4};
    Marshal.StructureToPtr(h,headers[i],false);
    Verify(waveOutPrepareHeader(device,headers[i],size));ready++;
   }
   while(!shutdown){
    for(int i=0;i<3;i++){
     if(queued[i]&&(((Header)Marshal.PtrToStructure(headers[i],typeof(Header))).Flags&1)==0)continue;
     queued[i]=false;
     if(Count==0||shutdown)continue;
     Mix(result);Marshal.Copy(result,0,areas[i],result.Length);
     Verify(waveOutWrite(device,headers[i],size));queued[i]=true;
    }
    if(!shutdown)wake.WaitOne();
   }
  }catch(Exception ex){Error=ex.Message;Stop();}
  finally{
   if(device!=IntPtr.Zero){
    waveOutReset(device);
    for(int i=0;i<ready;i++)waveOutUnprepareHeader(device,headers[i],size);
    waveOutClose(device);
   }
   for(int i=0;i<3;i++){
    if(headers[i]!=IntPtr.Zero)Marshal.FreeHGlobal(headers[i]);
    if(areas[i]!=IntPtr.Zero)Marshal.FreeHGlobal(areas[i]);
   }
  }
 }
 public void Dispose(){
  lock(gate){if(closed)return;closed=true;shutdown=true;wake.Set();}
  if(output!=null)output.Join();
  wake.Dispose();
 }
}
