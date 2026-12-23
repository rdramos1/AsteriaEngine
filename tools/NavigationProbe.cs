using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
class NavigationProbe {
 [STAThread] static int Main(){
  try{return Studio.NavigationProbeMain();}catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
partial class Studio {
 internal static int NavigationProbeMain(){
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
  var hero=data.Place(1,-12,0,32,32,1,null);hero.Name="Probe";hero.ComponentsOnly=true;hero.CameraTarget=true;hero.KeyboardControl=true;
  SetProject(data,null);ResetView();Console.WriteLine("Initial scale "+Zoom);
  ZoomAt(Point.Empty,100);Console.WriteLine("Max scale "+Zoom);
  using(var game=new Asteria.Game2D(data)){
   game.Muted=true;game.Start();game.SetKey(Keys.D,true);
   for(int i=0;i<10;i++)game.Step(.016f);
   Console.WriteLine("SDK width "+game.Camera.Width+" x after 10 D frames "+game.Find("Probe").X+" camera "+game.Camera.X);
   if(game.Camera.Width!=960||game.Find("Probe").X!=28)throw new Exception("SDK");
   for(int i=0;i<2100;i++)game.Step(.016f);
   if(game.Camera.X!=8428)throw new Exception("SDK travel "+game.Camera.X);
  }
  EnterScene(s);PushKey(Keys.D);for(int i=0;i<10;i++){SampleControls(.016f);Motion(.016f);}
  Console.WriteLine("Editor play x "+player.X+" camera "+gameCamera.X);
  if(player.X!=28)throw new Exception("input");
  ClearControls();PushKey(Keys.Left);
  for(int i=0;i<2100;i++){SampleControls(.016f);Motion(.016f);}
  if(gameCamera.X!=-8372)throw new Exception("travel "+gameCamera.X);
  StopScripts();run=null;running=null;chunks=null;ClearControls();
  s.Camera.Width=1280;s.Camera.Height=720;
  if(new Asteria.Camera2D(s,hero).Width!=1280)throw new Exception("explicit");
  s.Camera.Width=s.Camera.Height=0;
  var child=data.Place(1,34,0,24,24,1,null);child.Name="Sensor";child.SetParent(hero);
  var far=data.Place(1,20000,0,24,24,1,null);far.Name="Distante";
  hero.Name="Personagem";RefreshScene(hero);FrameSelection();
  var anchor=new Point(140,100);var before=Viewport().World(anchor);ZoomAt(anchor,3);
  if(Math.Abs(Viewport().World(anchor).X-before.X)>.01)throw new Exception("cursor");
  inView.Checked=true;if(objects.Items.Contains(far))throw new Exception("visible");
  inView.Checked=false;objects.Disclose(hero,10);if(objects.Items.Contains(child))throw new Exception("collapse");
  sceneSearch.Text="Sensor";if(!objects.Items.Contains(child)||pick!=hero)throw new Exception("search");
  sceneSearch.Clear();objects.Disclose(hero,10);
  ChangeLanguage(true);ResetView();ZoomAt(new Point(view.Width/2,view.Height/2),7);
  p.BrushFolders.AddRange(new[]{"Floresta","Terreno","Rochas"});
  var b=new SceneBrush{Name="Teste"};b.AddSheet(data.Assets[1],1,1);p.SceneBrushes.Add(b);
  ShowBrushes(false);tree.SelectedNode=Nodes(root).First(n=>n.Tag is string&&(string)n.Tag=="Sprites");tree.SelectedNode.Expand();
  using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(Point.Empty,Size));image.Save(Path.GetFullPath("Distribution/Library-pt-BR.png"));}
  ShowBrushes(true);Browse(true,"Floresta",true);if(brushPath!="Floresta")throw new Exception("folder");BrowseBrushes("");
  using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));bmp.Save(Path.GetFullPath("Distribution/Navigation-pt-BR.png"));}
  var names=new[]{"Animações","Árvores","Caminhos","Casas","Decoração","Efeitos","Flores","Iluminação","Materiais","Natureza","Objetos","Pedras","Portas","Vegetação"};
  p.Folders.AddRange(names);p.BrushFolders.AddRange(names);
  p.Folders.Add("Casas/Janelas");p.BrushFolders.Add("Casas/Janelas");
  RefreshTree("");RefreshScene(hero);Changed();FlushEdit();
  foreach(bool brushes in new[]{false,true}){
   ShowBrushes(brushes);Browse(brushes,"Casas",true);
   if(!(brushes?gallery:cards).Controls.Cast<Control>().Any(c=>Equals(c.Tag,"Casas/Janelas")))throw new Exception("folder");
   Browse(brushes,"",true);
  }
  Console.WriteLine("OK travel SDK +8428, editor -8372, explicit camera, cursor, hierarchy, folders");
 }
}
