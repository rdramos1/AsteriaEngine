using System;
using System.Windows.Forms;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
class WorldChecks{
 [STAThread] static int Main(){
  try{Studio.WorldRun();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
partial class Studio{
 internal static void WorldRun(){
  Application.EnableVisualStyles();testing=true;
  evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AsteriaWorld-"+Guid.NewGuid().ToString("N"))).FullName;
  using(var editor=new Studio())editor.CheckWorld();
 }
 void WorldAssert(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 string modeLabel;
 partial void PrepareTestDialog(Form dialog){
  dialog.Opacity=0;dialog.ShowInTaskbar=false;
  dialog.Shown+=delegate{
   var mode=dialog.Controls.OfType<ComboBox>().Single();mode.SelectedIndex=1;modeLabel=mode.Text;
   ((Button)dialog.AcceptButton).PerformClick();
  };
 }
 void CheckWorld(){
  Ui.Load(Path.Combine(evidenceDir,"language.txt"));
  foreach(bool pt in new[]{false,true}){
   Ui.Switch(pt);var sample=new Scene{Name="Test"};
   WorldAssert(Configure(sample,true)&&sample.InfiniteWorld&&modeLabel==(pt?"Mundo infinito":"Infinite World"),"Mode toggle "+modeLabel);
  }
  Ui.Switch(false);
  var data=Project.ClassicFixture();var s=data.Scenes[0];s.Items.Clear();s.Maps.Clear();s.InfiniteWorld=true;
  s.TileSize=32;s.ChunkTiles=32;s.ActiveRadius=2;s.PreloadRadius=3;
  var m=new TilePlane();s.Maps.Add(m);
  var cell=new TileCell{Image=data.Assets[1].ResourceId,Solid=true};
  foreach(int x in new[]{-16384,-1025,-1024,-1,0,1024,3072,16384}){
   var item=data.Place(1,x,80,32,32,1,null);item.Name="P"+x;item.ComponentsOnly=true;
   m.Set((int)Math.Floor(x/32.0),-1,cell);
  }
  WorldAssert(s.ChunkAt(-1,-1025)==new Point(-1,-2)&&s.ChunkAt(1024,0).X==1,"Signed chunk boundaries");
  var folder=FolderProject.Create(Path.Combine(evidenceDir,"Data","world.ely"),data);
  var files=Directory.GetFiles(evidenceDir,"*.xml",SearchOption.AllDirectories).Where(f=>f.Contains("Chunks")).ToArray();
  WorldAssert(files.Length>=10,"Physical page files "+files.Length);
  var times=files.ToDictionary(f=>f,File.GetLastWriteTimeUtc);
  s.Items[0].Name="Changed";folder.Save(data);
  WorldAssert(files.Count(f=>File.GetLastWriteTimeUtc(f)!=times[f])==1,"Only one region rewritten");
  Project reopened;FolderProject.Open(Path.Combine(evidenceDir,"Data","world.ely"),out reopened);
  var saved=reopened.Scenes[0];
  WorldAssert(saved.Items[0].Name=="Changed"&&saved.Maps[0].SolidAt(-16384,-16)&&saved.Maps[0].SolidAt(16384,-16),"Signed solid tiles and item reload");
  m.Set(-512,-1,null);folder.Save(data);
  Project empty;var writer=FolderProject.Open(Path.Combine(evidenceDir,"Data","world.ely"),out empty);
  empty.Scenes[0].Maps[0].Set(-512,-1,cell);writer.Save(empty);
  WorldAssert(empty.Scenes[0].Maps[0].SolidAt(-16384,-16),"Erase last cell, reopen and repaint");
  var list=new List<Item>();var stream=new WorldChunks(saved,list,i=>false);
  var world=new PhysicsWorld{current=stream.window,run=list,live=new List<Asteria.Behaviour>(),removed=new HashSet<Item>()};
  var cam=new Asteria.Camera2D(saved,null);cam.Center(0,0);stream.Update(cam,world);
  WorldAssert(stream.Active<stream.Resident&&list.All(i=>i.X<3072),"Preload outside active set");
  cam.Center(-16384,0);stream.Update(cam,world);
  WorldAssert(list.Count==1&&list[0].X==-16384&&stream.window.Maps[0].SolidAt(-16384,-16),"Far negative active page");
  list[0].Opacity=42;
  cam.Center(16384,0);stream.Update(cam,world);
  WorldAssert(list.Count==1&&list[0].X==16384&&!stream.window.Maps[0].SolidAt(-16384,-16),"Evicted negative region");
  cam.Center(-16384,0);stream.Update(cam,world);
  WorldAssert(list[0].Opacity==42&&stream.Reused>0,"Return state and buffer reuse");
  var actor=list[0];actor.Collidable=true;actor.X=-16368;actor.Y=-90;
  world.PhysicsReset();world.BeforeMotion();actor.Y=30;world.ResolveMotion(.016f);
  WorldAssert(actor.X==-16368&&actor.Y<=-47&&actor.Y>=-50,"Negative tile collision "+actor.Y);
  using(var game=new Asteria.Game2D(reopened)){
   game.Muted=true;game.Start();game.Camera.Center(16384,0);game.Step(.016f);
   WorldAssert(game.ActiveChunks==2&&game.Camera.X==16384,"SDK camera and streaming");
  }
  SetProject(data,null);view.Size=new Size(840,460);pan=new PointF(-16384-W/2,-H/2);
  using(var bmp=new Bitmap(840,460))using(var g=Graphics.FromImage(bmp))DrawWorld(g);
  var brush=new SceneBrush{Name="Test"};brush.AddSheet(data.Assets[1],1,1);data.SceneBrushes.Add(brush);
  ShowBrushes(true);SelectBrush(0);PlaceFree(new Point(-33000,12000));FinishFree();
  WorldAssert(scene.Items.Any(i=>i.PaintedBy==brush.Id&&i.X< -32000),"Editor brush beyond fixed bounds");
  ExitPaint();
  var prefab=new Prefab{Name="Fixture",Blueprint=scene.Items[0].Copy()};p.Prefabs.Add(prefab);
  InsertAt(prefab,new Point(32000,-29000));
  WorldAssert(pick.X==32000&&pick.Y==-29000,"Prefab insertion");
  InsertAt(p.Assets[1],new Point(23000,-21000));
  WorldAssert(pick.X==23000&&pick.Y==-21000,"Sprite insertion");
  paintMap=scene.Maps[0];this.brush=cell;Stamp(-2049,1221);
  WorldAssert(paintMap.Get(-2049,1221)!=null,"Tile brush beyond 8192");paintMap=null;
  scene.Camera.StartX=-16384;scene.Camera.StartY=-256;
  EnterScene(scene);
  WorldAssert(gameCamera.X==-16384&&gameCamera.Y==-256,"Signed camera start");gameCamera.Center(-16384,0);Motion(.016f);
  WorldAssert(run.Any(i=>i.X==-16384)&&run.All(i=>i.X!=16384),"Editor simulation streaming");
  StopScripts();run=null;running=null;chunks=null;
  string exe=Path.Combine(evidenceDir,"Fixture.exe");Package(exe);CheckPlayer(exe);
  WorldAssert(File.Exists(exe),"Standalone package validation");
  var dense=new Scene{InfiniteWorld=true};var seed=s.Items[0];
  for(int k=0;k<10000;k++){
   var obj=seed.NewInstance();obj.X=(k%100-50)*1024;obj.Y=(k/100-50)*1024;dense.Items.Add(obj);
  }
  var visible=new List<Item>();var sw=Stopwatch.StartNew();
  var grid=new WorldChunks(dense,visible,i=>false);var dc=new Asteria.Camera2D(dense,null);
  dc.Center(0,0);grid.Update(dc,world);
  WorldAssert(grid.Active==9&&grid.Resident==25&&visible.Count==9,"10000 static sprites / 9 active / 25 resident, setup ms="+sw.Elapsed.TotalMilliseconds);
  sw.Restart();
  for(int k=0;k<500;k++){cam.Center(k*64-16384,0);stream.Update(cam,world);}
  Console.WriteLine("500 camera steps ms="+sw.Elapsed.TotalMilliseconds+" buffers reused="+stream.Reused);
 }
}
