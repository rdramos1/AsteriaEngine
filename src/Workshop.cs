using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

partial class Studio {
 // Simulate isolated editing sessions without running reopened project code.
 int WorkshopTest(string dir,int rounds){
  var process=Process.GetCurrentProcess();
  string target=Path.Combine(dir,"document.ely");
  using(var log=new StreamWriter(Path.Combine(dir,"workshop.csv"))){
   log.AutoFlush=true;
   log.WriteLine("utc,seed,steps,jumps,saves,redone,tiles,bytes,ms,gdi,handles");
   WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;
   StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
   var sizes=new[]{new Size(1080,710),new Size(1366,768),new Size(1600,900),new Size(1920,1080)};
   for(int seed=0;seed<rounds;seed++){
    var watch=Stopwatch.StartNew();
    Size=sizes[seed%sizes.Length];Arrange();
    var random=new Random(27182+seed);
    SetProject(Project.Route(),null);
    SelectCrystal();ManualSave(target);
    int jumps=0,saves=1,redone=0;
    for(int step=0;step<120;step++){
     int op=random.Next(14);
     if(op==0&&history.CanUndo){Jump(-random.Next(1,Math.Min(7,history.Position)+1));jumps++;}
     else if(op==1&&history.CanRedo){Jump(1);redone++;}
     else{
      var item=scene.Items[random.Next(scene.Items.Count)];
      SelectItem(item);
      switch(op){
       case 2:item.Rotation=random.Next(360);break;
       case 3:item.Body.Mask=random.Next(65536);break;
       case 4:item.Body.Mode=(Asteria.BodyMode)random.Next(3);break;
       case 5:scene.Camera.TargetId=item.Id;scene.Camera.ZoomPercent=random.Next(100,1201);break;
       case 6:item.Layer=random.Next(-3,6);break;
       case 7:scene.Camera.ShowGuide=!scene.Camera.ShowGuide;break;
       case 8:if(item.Components.Count>0)item.Components[0].Disabled=!item.Components[0].Disabled;break;
       case 9:scene.Items.Add(p.Prefabs[0].Spawn(random.Next(900),random.Next(510)));break;
       case 10:scene.Maps[0].Set(random.Next(24),random.Next(13),scene.Maps[0].Cells[0]);break;
       case 11:item.Width=random.Next(1,400);item.Height=random.Next(1,400);break;
       case 12:p.Mixer.Effects=random.Next(101);break;
       default:item.X=random.Next(scene.Width);item.Y=random.Next(scene.Height);break;
      }
      Changed();
     }
     if(step%9==1)SaveRecovery();
     if(step%30==29){
      FlushEdit();
      if(dirty){
       SaveRecovery();recovery.Join();
       if(recovery.LastError!=null)throw new Exception(recovery.LastError);
       VerifyDocument(recovery.Recent,seed,step);
      }
      ManualSave(target);saves++;
      VerifyDocument(target,seed,step);
      var reopened=Project.Load(target);SetProject(reopened,target);
      using(var screen=new Bitmap(view.Width,view.Height))using(var g=Graphics.FromImage(screen))Draw(g);
     }
    }
    process.Refresh();
    log.WriteLine(string.Join(",",DateTime.UtcNow.ToString("o"),seed,120,jumps,saves,redone,scene.Maps[0].Cells.Count,new FileInfo(target).Length,watch.ElapsedMilliseconds,GetGuiResources(process.Handle,0),process.HandleCount));
   }
  }
  return 0;
 }
 void VerifyDocument(string file,int seed,int step){
  var doc=Project.Load(file);
  try{
   var original=new EditState(p,-1,"");
   var copy=new EditState(doc,-1,"");
   if(!original.SameContent(copy)||original.Media.Length!=copy.Media.Length||
    original.Media.Where((m,i)=>!m.SequenceEqual(copy.Media[i])).Any())
    throw new InvalidDataException("Restore mismatch "+seed+" / "+step+" • "+file);
  }finally{doc.Release();}
 }
}

