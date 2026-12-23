using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
class WorkspaceChecks{
 [STAThread]static int Main(){try{Studio.WorkspaceTest();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}
partial class Studio{
 static void RequireWork(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("PASS "+what);}
 static byte[] AseSample(){
  var s=new MemoryStream();var w=new BinaryWriter(s);Action<int> word=n=>w.Write((ushort)n);
  Action<long> finish=start=>{long pos=s.Position;s.Position=start;w.Write((int)(pos-start));s.Position=pos;};
  w.Write(0);word(0xa5e0);word(3);word(16);word(16);word(32);w.Write(1);word(80);s.Position=128;
  for(int i=0;i<3;i++){
   long frame=s.Position;w.Write(0);word(0xf1fa);word(i==0?4:1);word(90+i*30);word(0);w.Write(0);
   if(i==0){
    long layer=s.Position;w.Write(0);word(0x2004);word(1);word(0);word(0);w.Write(0);word(0);w.Write((byte)255);w.Write(new byte[3]);word(1);w.Write((byte)65);finish(layer);
    long slice=s.Position;w.Write(0);word(0x2022);w.Write(1);w.Write(2);w.Write(0);word(1);w.Write((byte)65);w.Write(0);w.Write(0);w.Write(0);w.Write(16);w.Write(16);w.Write(8);w.Write(12);finish(slice);
    long tag=s.Position;w.Write(0);word(0x2018);word(1);w.Write(new byte[8]);word(0);word(2);w.Write((byte)2);w.Write(new byte[12]);word(4);w.Write(new byte[]{73,100,108,101});finish(tag);
   }
   long cel=s.Position;w.Write(0);word(0x2005);word(0);w.Write(0);w.Write((byte)255);word(i==1?2:i==2?1:0);word(0);w.Write(new byte[5]);
   if(i==2)word(0);else{
    word(16);word(16);var raw=new byte[1024];
    for(int j=0;j<256;j++){raw[j*4+i]=255;raw[j*4+3]=255;}
    if(i==0)w.Write(raw);else{
     w.Write(new byte[]{120,156});using(var z=new DeflateStream(s,CompressionMode.Compress,true))z.Write(raw,0,raw.Length);
     uint a=1,b=0;foreach(byte c in raw){a=(a+c)%65521;b=(b+a)%65521;}
     w.Write(new byte[]{(byte)(b>>8),(byte)b,(byte)(a>>8),(byte)a});
    }
   }
   finish(cel);finish(frame);
  }
  finish(0);return s.ToArray();
 }
 static void DropTest(Control control,IDataObject data,Point point){
  Point pt=control.PointToScreen(point);
  foreach(string name in new[]{"OnDragEnter","OnDragOver","OnDragDrop"}){
   var e=new DragEventArgs(data,1,pt.X,pt.Y,DragDropEffects.Copy|DragDropEffects.Move,DragDropEffects.None);
   typeof(Control).GetMethod(name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(control,new object[]{e});
  }
 }
 public static void WorkspaceTest(){
  testing=true;Application.EnableVisualStyles();evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AstWork"+Guid.NewGuid().ToString("N"))).FullName;Ui.Load(Path.Combine(evidenceDir,"lang"));
  using(var f=new Studio())f.ExerciseWorkspace();
 }
 Exception dialogProblem;
 partial void PrepareTestDialog(Form d){
  d.ShowInTaskbar=false;d.Opacity=0;
  d.Shown+=delegate{d.BeginInvoke(new Action(()=>{try{
   var choice=d.Controls.OfType<ComboBox>().First(c=>c.SelectedItem is Prefab);
   RequireWork(choice.SelectedItem==p.Prefabs.Last(),"Prefab preselected");
   d.Controls.OfType<Button>().First(c=>c.Text==Ui.T("Apply")).PerformClick();
  }catch(Exception ex){dialogProblem=ex;}finally{if(d.Visible)d.Close();}}));};
 }
 void WorkspaceShot(string label){
  Application.DoEvents();Refresh();using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(Point.Empty,Size));image.Save(Path.GetFullPath("Distribution/"+label+"-pt-BR.png"));}
 }
 void ExerciseWorkspace(){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Size=new Size(1380,850);Arrange();
  var fixture=Project.ClassicFixture();fixture.Scenes[0].Items.Clear();fixture.Sources.Clear();fixture.Scenes[0].InfiniteWorld=true;
  fixture.Palette.Add(new TilePreset{Name="Stone",Brush=new TileCell{Image=fixture.Assets[1].ResourceId}});
  SetProject(fixture,null);ChangeLanguage(true);ResetDock();ShowBrushes(false);
  string art=Path.Combine(evidenceDir,"Art");var sub=Directory.CreateDirectory(Path.Combine(art,"People")).FullName;
  File.WriteAllBytes(Path.Combine(sub,"Scout.aseprite"),AseSample());
  File.WriteAllBytes(Path.Combine(sub,"Other.png"),p.Assets[1].Data);
  File.WriteAllText(Path.Combine(sub,"Bob.cs"),"using Asteria;public class Bob:Behaviour{public override void Update(float dt){Move(1,0);}}");
  var dropped=new DataObject();dropped.SetData(DataFormats.FileDrop,new[]{art});DropTest(cards,dropped,Point.Empty);
  var m=p.Prefabs.Last();var item=m.Blueprint;var src=p.Sources.Last();var a=p.Assets[item.Art];
  RequireWork(m.Folder=="Art/People"&&src.Folder==m.Folder&&a.Folder==m.Folder,"Recursive OS folder drop");
  RequireWork(a.Image.GetPixel(0,0).R==255&&a.Image.GetPixel(16,0).G==255&&a.Image.GetPixel(0,16).R==255&&item.DefaultClip=="Idle"&&item.Clips[0].PingPong&&item.Clips[0].Frames[2].Duration==150,"Aseprite raw, compressed, linked, tag, durations");
  RequireWork(a.Slices.Single().PivotX==8&&item.HasBrushPivot&&item.BrushPivotY==.75f&&item.PlayAnimation("Idle"),"Slice and named C# animation");
  Browse(false,m.Folder,true);ToggleLibraryTree();RequireWork(tree.Visible,"Optional tree");ToggleLibraryTree();var second=p.Assets.Find(x=>x.Name=="Other.png");
  item.Components.Add(new Link{Id=src.Id});item.Collidable=true;item.ColliderWidth=7;Changed();FlushEdit();
  moving=new object[]{m,second};DropTest(view,new DataObject(Nodes(root).First(n=>n.Tag==m)),new Point(160,140));moving=null;
  RequireWork(scene.Items.Count==2&&groupItems.Count==2,"Multi drop into scene");
  var targetItem=scene.Items[0];SelectItem(targetItem);
  moving=new object[]{second};DropTest(preview,new DataObject(Nodes(root).First(n=>n.Tag==second)),Point.Empty);moving=null;
  RequireWork(targetItem.Art==p.Assets.IndexOf(second),"Inspector replacement");
  moving=new object[]{m};int row=objects.Items.IndexOf(targetItem);DropTest(objects,new DataObject(Nodes(root).First(n=>n.Tag==m)),new Point(35,objects.GetItemRectangle(row).Y+5));moving=null;
  RequireWork(scene.Items.Last().ParentId==targetItem.Id,"Hierarchy parent drop");
  BrushDialog(false,m);if(dialogProblem!=null)throw dialogProblem;
  RequireWork(activeBrush.Area&&activeVariant.PrefabId==m.Id,"Animated area brush");
  var one=activeVariant.Create(p,activeBrush,45,70);var two=activeVariant.Create(p,activeBrush,110,70);
  RequireWork(one.Id!=two.Id&&one.PrefabId==m.Id&&one.Clips[0]!=two.Clips[0]&&one.Components[0]!=two.Components[0]&&one.Collidable&&one.ColliderWidth==7,"Independent animated copies, C# and collider");
  ExitPaint();brushInspector.Hide();allFilter.PerformClick();Browse(false,m.Folder,true);WorkspaceShot("LibraryAssets");
  var map=new TilePlane{Number=1,Size=32};var lower=new TilePlane{Number=0,Size=32};scene.Maps.Add(map);scene.Maps.Add(lower);
  var stamp=new TileCell{Image=second.ResourceId};lower.Set(0,0,stamp);Changed();FlushEdit();StartPaint(map,stamp);
  tileTool.SelectedIndex=2;strokeOrigin=Point.Empty;lastCell=new Point(2,0);mapTouched=false;stroking=rectangleStroke=circleStroke=true;EndStroke();FlushEdit();
  RequireWork(map.Cells.Count==13&&lower.Cells.Count==1,"Circle signed coordinates, layer isolation");
  pan=new PointF(-scene.Width/2f,-scene.Height/2f);WorkspaceShot("TileTools");erase=true;mapTouched=false;stroking=true;FillConnected(Point.Empty);EndStroke();FlushEdit();
  RequireWork(map.Cells.Count==0&&lower.Cells.Count==1,"Bucket connected only");
  erase=false;FillConnected(Point.Empty);RequireWork(map.Cells.Count==0,"Infinite empty safety");ExitPaint();
  Jump(-1);RequireWork(scene.Maps.Single(mp=>mp.Number==1).Cells.Count==13,"Undo bucket");Jump(1);RequireWork(scene.Maps.Single(mp=>mp.Number==1).Cells.Count==0,"Redo bucket");
  pan=new PointF(8388608-scene.Width/2f,0);LimitPan();WorkspaceShot("PrecisionEdge");RequireWork(Viewport().Cx==8388608,"Precision edge reachable");ResetView();
  var filename=Path.Combine(evidenceDir,"New","Workspace.ely");var storage=FolderProject.Create(filename,p);var rootPath=Path.GetDirectoryName(filename);
  var disk=Path.Combine(rootPath,"Assets","Art","People");
  RequireWork(File.Exists(Path.Combine(disk,"Scout.aseprite"))&&File.Exists(Path.Combine(disk,"Scout.prefab"))&&File.Exists(Path.Combine(disk,"Bob.cs")),"Readable paths");
  RequireWork(File.ReadAllBytes(Path.Combine(disk,"Scout.aseprite")).SequenceEqual(AseSample())&&Directory.GetFiles(Path.Combine(rootPath,"Library","Art"),"*.png").Length!=0&&Directory.GetFiles(Path.Combine(rootPath,"Scenes"),"*.scene").Length!=0,"Original, derived cache and scene");
  RequireWork(File.Exists(Path.Combine(rootPath,"Assets","Materials","Stone.mat")),"Tile material saved");
  var image=p.Assets.Single(v=>v.ResourceId==a.ResourceId);
  p.RenameEntry(image,"Renamed.aseprite");image.Folder="Art";storage.Save(p);
  RequireWork(!File.Exists(Path.Combine(disk,"Scout.aseprite"))&&File.Exists(Path.Combine(rootPath,"Assets","Art","Renamed.aseprite")),"Tracked rename and move");
  Project reopened;var fresh=FolderProject.Open(filename,out reopened);
  RequireWork(reopened.Assets[reopened.Prefabs.Last().Blueprint.Art].ResourceId==a.ResourceId&&reopened.SceneBrushes.Last().Variants[0].PrefabId==m.Id,"Reference identity on reopen");
  byte[] update=AseSample();update[136]=117;File.WriteAllBytes(Path.Combine(rootPath,"Assets","Art","Renamed.aseprite"),update);
  RequireWork(fresh.Changed(true),"Detect external Aseprite change");
  fresh=FolderProject.Open(filename,out reopened);
  RequireWork(reopened.Prefabs.Last().Blueprint.Clips[0].Frames[0].Duration==117&&reopened.SceneBrushes.Last().Variants[0].PrefabId==m.Id,"Reimport durations and preserve links");
  File.AppendAllText(Path.Combine(disk,"Bob.cs")," ");bool refused=false;try{fresh.Save(reopened);}catch(IOException){refused=true;}RequireWork(refused,"External conflict refused");
  var legacy=Path.Combine(evidenceDir,"Old","Old.ely");Directory.CreateDirectory(Path.GetDirectoryName(legacy));
  var prior=(FolderProject)Activator.CreateInstance(typeof(FolderProject),BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{legacy},null);
  prior.Save(p);Project loaded;var old=FolderProject.Open(legacy,out loaded);RequireWork(!old.UsesLibraryPaths,"Legacy folder intact");
  var converted=FolderProject.Create(Path.Combine(evidenceDir,"Converted","Copy.ely"),loaded);RequireWork(converted.UsesLibraryPaths&&!old.Changed(true),"Opt-in new copy");
  string exe=Path.Combine(evidenceDir,"Export.exe");Package(exe);CheckPlayer(exe);Console.WriteLine("PASS package");
 }
}