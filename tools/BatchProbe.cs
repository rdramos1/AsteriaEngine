using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
class BatchProbe {
 [STAThread] static int Main(){
  try{return Studio.BatchProbeMain();}catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
partial class Studio {
 internal static int BatchProbeMain(){
  testing=true;Application.EnableVisualStyles();
  evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Navigation-"+Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"language.txt"));
  using(var f=new Studio())f.NavigationFlow();
  return 0;
 }
 void NavigationFlow(){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Size=new Size(1366,768);Arrange();
  var data=Project.ClassicFixture();var s=data.Scenes[0];s.Items.Clear();s.Maps.Clear();s.InfiniteWorld=true;s.Width=s.Height=8000;
  s.Camera=new CameraSettings();
  var seed=data.Place(1,0,0,32,32,1,null);seed.Name="Sample";
  for(int j=1;j<5000;j++){var item=seed.NewInstance();item.X=j*60;s.Items.Add(item);}
  var b=new SceneBrush{Name="Stamp"};b.AddSheet(data.Assets[1],1,1);data.SceneBrushes.Add(b);
  SetProject(data,null);
  var w=System.Diagnostics.Stopwatch.StartNew();
  Action<string> log=label=>{Console.WriteLine(label+" "+w.Elapsed.TotalMilliseconds.ToString("F1"));w.Restart();};
  SetGroup(scene.Items.Take(2000));CopyGroup();log("selectCopy");
  PasteGroup();log("paste");if(scene.Items.Count!=7000||groupItems.Count!=2000)throw new Exception("paste");
  ShowBrushes(true);SelectBrush(0);log("arm");
  for(int i=0;i<2000;i++)PlaceFree(new Point(i*48,-150));log("paint");
  FinishFree();log("finish");if(scene.Items.Count!=9000)throw new Exception("paint "+scene.Items.Count);
  RefreshScene(pick);log("hierarchy");
  var state=new EditState(p,0,"check");log("history "+state.Xml.Length);
  Jump(-1);if(scene.Items.Count!=7000)throw new Exception("undo");Jump(1);if(scene.Items.Count!=9000)throw new Exception("redo");
  var file=Path.Combine(evidenceDir,"batch.ely");p.Save(file);if(Project.Load(file).Scenes[0].Items.Count!=9000)throw new Exception("reload");Console.WriteLine("OK undo redo reload");
 }
}

