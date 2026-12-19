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

partial class Studio {
 readonly AudioMixer mixer=new AudioMixer();
 bool PlayNamed(string resource,Asteria.AudioChannel channel,float volume,bool loop,float pan){
  string key=(resource??"").Replace('\\','/').Trim('/');
  var matches=p.Assets.Where(a=>a.Audio&&
   (String.Equals(a.Name,key,StringComparison.OrdinalIgnoreCase)||
   String.Equals((a.Folder+"/"+a.Name).Trim('/'),key,StringComparison.OrdinalIgnoreCase))).ToList();
  if(matches.Count!=1){Message("Áudio ausente ou ambíguo • "+key);return false;}
  mixer.Play(matches[0],channel,volume,loop,pan,testing);return true;
 }
 void PlayItem(Item o){
  if(o!=null&&o.Sound>=0&&o.Sound<p.Assets.Count&&p.Assets[o.Sound].Audio)
   mixer.Play(p.Assets[o.Sound],o.SoundChannel,o.SoundVolume*.01f,o.SoundLoop,0,testing);
 }
 void MixDialog(){
  using(var d=Config("Mixer de áudio",363)){
   var m=p.Mixer.Copy();
   var master=NumberBox(d,"Geral (%)",16,m.Master,0,100);
   var effects=NumberBox(d,"Efeitos",58,m.Effects,0,100);
   var music=NumberBox(d,"Música",100,m.Music,0,100);
   var ambience=NumberBox(d,"Ambiente",142,m.Ambience,0,100);
   var ui=NumberBox(d,"Interface",184,m.Interface,0,100);
   var mute=Put(d,new CheckBox{Text="Silenciar o projeto",Checked=m.Muted},16,231,310,32);
   Btn(d,"Parar tudo",16,297,120,StopAudio);
   d.AcceptButton=Btn(d,"Aplicar",211,297,139,()=>{
    m.Master=(int)master.Value;m.Effects=(int)effects.Value;m.Music=(int)music.Value;
    m.Ambience=(int)ambience.Value;m.Interface=(int)ui.Value;m.Muted=mute.Checked;
    p.Mixer=m;mixer.Levels=m.Copy();Changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
 void SoundDialog(){
  if(pick==null)return;
  using(var d=Config("Fonte de áudio opcional",312)){
   var list=Put(d,new GraphiteCombo(),16,18,332,28);InitList(list);
   list.Items.Add("Sem fonte fixa");foreach(var a in p.Assets.Where(a=>a.Audio))list.Items.Add(a);
   list.SelectedIndex=pick.Sound<0?0:list.Items.IndexOf(p.Assets[pick.Sound]);
   var bus=Put(d,new GraphiteCombo(),16,66,332,28);InitList(bus);
   bus.Items.AddRange(new[]{"Efeitos","Música","Ambiente","Interface"});bus.SelectedIndex=(int)pick.SoundChannel;
   var volume=NumberBox(d,"Volume (%)",110,pick.SoundVolume,0,100);
   var repeat=Put(d,new CheckBox{Text="Repetir",Checked=pick.SoundLoop},16,152,150,30);
   var auto=Put(d,new CheckBox{Text="Tocar ao iniciar",Checked=pick.PlayAtStart},165,152,180,30);
   Put(d,new Label{Text="Scripts podem usar PlayAudio diretamente sem configurar uma fonte fixa."},16,191,325,48).ForeColor=dim;
   Btn(d,"Ouvir",16,252,96,()=>{var a=list.SelectedItem as Asset;if(a!=null)mixer.Play(a,(Asteria.AudioChannel)bus.SelectedIndex,(int)volume.Value*.01f,false,0,testing);});
   Btn(d,"Parar",119,252,96,StopAudio);
   Btn(d,"Aplicar",224,252,124,()=>{
    pick.Sound=p.Assets.IndexOf(list.SelectedItem as Asset);pick.SoundChannel=(Asteria.AudioChannel)bus.SelectedIndex;
    pick.SoundVolume=(int)volume.Value;pick.SoundLoop=repeat.Checked;pick.PlayAtStart=auto.Checked;
    SelectItem(pick);Changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
}
partial class Studio{
 void VerifyAudio(){
  using(var bus=new AudioMixer()){
   var wave=p.Assets.First(a=>a.Audio);var buffer=new short[AudioMixer.Chunk*2];
   using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream)){
    writer.Write(wave.Data,0,12);
    writer.Write(0x4b4e554a);writer.Write(3);writer.Write(new byte[]{1,2,3,0});
    writer.Write(wave.Data,12,wave.Data.Length-12);
    stream.Position=4;writer.Write((int)stream.Length-8);
    var extra=new Asset{Name="metadados.wav",Data=stream.ToArray(),Audio=true};
    extra.Decode();
    var oldClip=new SampleClip(wave.Data);var clip=new SampleClip(extra.Data);
    Expect(oldClip.Frames==clip.Frames&&oldClip.Sample(4,0)==clip.Sample(4,0),"Importação PCM ignora bloco de metadados ímpar com preenchimento");
    bool truncated=false;
    try{extra.Data=extra.Data.Take(extra.Data.Length-3).ToArray();extra.Decode();}catch(InvalidDataException){truncated=true;}
    Expect(truncated,"Importação rejeita áudio truncado antes da execução");
   }
   bus.Play(wave,Asteria.AudioChannel.Music,.5f,true,-1,true);
   bus.Mix(buffer);
   Expect(buffer.Where((v,i)=>i%2==0).Any(v=>v!=0)&&buffer.Where((v,i)=>i%2==1).All(v=>v==0),"Mixer PCM com panorama à esquerda preserva canal direito silencioso");
   bus.Play(wave,Asteria.AudioChannel.Music,1,true,0,true);
   bus.Play(wave,Asteria.AudioChannel.Effects,1,false,0,true);
   Expect(bus.Count==2,"Música substitui faixa anterior sem interromper efeito");
   bus.Levels.Muted=true;bus.Mix(buffer);
   Expect(buffer.All(v=>v==0),"Silêncio local do mixer");
   bus.Levels.Muted=false;bus.Stop(Asteria.AudioChannel.Music);
   Expect(bus.Count==1,"Parar música preserva efeito");
   for(int i=0;i<16;i++)bus.Mix(buffer);
   Expect(bus.Count==0,"Vozes concluídas liberadas");
   for(int i=0;i<40;i++)bus.Play(wave,Asteria.AudioChannel.Effects,1,false,0,true);
   bus.Mix(buffer);
   Expect(bus.Count==32&&buffer.Any(v=>v==32767),"Limite de vozes e saturação sem transbordamento");
  }
 }
}



