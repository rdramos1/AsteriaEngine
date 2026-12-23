using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
class EditorBench{
 [STAThread]static void Main(string[] args){Studio.MeasureTrees(args[0],args[1]);}
}
partial class Studio {
 internal static void MeasureTrees(string fixture,string fade){
  testing=true;evidenceDir=AppDomain.CurrentDomain.BaseDirectory;
  using(var form=new Studio()){
   form.WindowState=FormWindowState.Normal;form.Size=new Size(1470,768);form.Arrange();
   foreach(int count in new[]{5,250})foreach(bool script in new[]{false,true}){
    var data=Project.Load(fixture);var level=data.Scenes[0];
    level.Items.RemoveAll(o=>o.Name!="Lantern"&&o.Layer!=-2);
    foreach(var o in level.Items)o.Components.Clear();
    data.Prefabs.Clear();data.Sources.Clear();
    var source=new Source{Name="OcclusionFade.cs",Text=File.ReadAllText(fade)};data.Sources.Add(source);
    var brush=data.SceneBrushes.Find(b=>b.Name=="Canopy");
    for(int i=0;i<count;i++){
     var v=brush.Variants[i%3];v.ScriptId=script?source.Id:"";
     level.Items.Add(v.Create(data,brush,70+i*131%820,85+i*71%370));
    }
    level.Graphics.OpenGL=true;
    form.SetProject(data,null);form.view.Size=new Size(960,540);
    using(var buffer=new Bitmap(960,540))using(var g=Graphics.FromImage(buffer)){
     var watch=Stopwatch.StartNew();
     for(int i=-8;i<32;i++){if(i==0)watch.Restart();g.ResetTransform();g.ResetClip();form.PaintMeasured(g);}
     double edit=watch.Elapsed.TotalMilliseconds/32;
     form.EnterScene(level);form.view.Size=buffer.Size;
     int frame=-8;double sim=0,draw=0;
     EventHandler tick=delegate{
      g.ResetTransform();g.ResetClip();form.PaintMeasured(g);
      if(frame==0)watch.Restart();
      if(frame>0){sim+=form.lastLogic;draw+=form.lastPaint;}
      if(++frame>48)form.timer.Stop();
     };
     form.timer.Tick+=tick;form.timer.Start();
     while(form.timer.Enabled){Application.DoEvents();System.Threading.Thread.Sleep(1);}
     double elapsed=watch.Elapsed.TotalMilliseconds;
     Console.WriteLine("{0} scripts={1} edit={2:F2} play={3:F2} logic={4:F3} draw={5:F2} {6}",count,form.live.Count,edit,elapsed/48,sim/48,draw/48,form.drawing.Backend);
     form.timer.Tick-=tick;form.StopScripts();form.run=null;form.running=null;
    }
   }
  }
 }
}
