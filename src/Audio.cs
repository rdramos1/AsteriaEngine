using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;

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
