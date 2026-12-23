using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using Asteria;

partial class Studio{
 static void Shot(Form f,string file){
  f.PerformLayout();f.Refresh();
  using(var bitmap=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bitmap,new Rectangle(Point.Empty,f.Size));bitmap.Save(file);}
 }
 int LayoutLab(string dir,Project data){
  string label="Canvas Lab";
  var level=data.Scenes[0];var c=level.Canvas;
  level.Name=label;c.Name="Trail HUD";c.ScaleMode=CanvasScale.MatchWidthOrHeight;
  c.Widgets.Clear();
  var header=new Widget{Name="Skyline",Text="",Kind=WidgetKind.Panel,Anchor=Anchor2D.StretchTop,Left=20,Right=20,Y=18,Height=68,Tint="#122832"};
  var badge=new Widget{Name="Glow",Kind=WidgetKind.Image,ParentId=header.Id,ImageId=data.Assets[1].ResourceId,Anchor=Anchor2D.Left,X=18,Width=30,Height=39};
  var text=new Widget{Name="Trail",Text="LANTERN   /   GROVE",Kind=WidgetKind.Text,ParentId=header.Id,Anchor=Anchor2D.Left,X=54,Width=212,Height=42,Tint="#F4E6BD"};
  var speed=new Widget{Name="Speed",ParentId=header.Id,Text="Speed   170",Anchor=Anchor2D.Right,X=-15,Width=144,Height=41,Tint="#34766F"};
  var meter=new Widget{Name="Charge",Text="",Kind=WidgetKind.Bar,Anchor=Anchor2D.StretchBottom,ParentId=header.Id,Left=0,Right=0,Height=4,Tint="#F6CE74"};
  var help=new Widget{Name="Guide",Text="WASD     /     Explore the grove",Kind=WidgetKind.Panel,Anchor=Anchor2D.Bottom,Y=-18,Width=335,Height=42,Tint="#142E35"};
  c.Widgets.AddRange(new[]{header,badge,text,speed,meter,help});
  var walk=data.Sources.First(s=>s.Name=="Walk.cs");
  walk.Text=walk.Text.Replace("Self.Body.Mode =", "Canvas.Find(\"Charge\").Value = Speed / 300f;\n        Self.Body.Mode =");
  var file=Path.Combine(dir,label,label+".ely");FolderProject.Create(file,data);data.Release();
  OpenDocument(file);c=scene.Canvas;header=c.Find("Skyline");speed=c.Find("Speed");
  Expect(c.ParentOf(speed)==header&&c.ScaleMode==CanvasScale.MatchWidthOrHeight,"Canvas parent and scaler persisted");
  bool rejected=false;try{c.SetParent(header,speed);}catch(InvalidOperationException){rejected=true;}
  Expect(rejected&&c.Depth(speed)==1,"Circular parenting rejected");
  foreach(var size in new[]{new Size(960,540),new Size(1440,900),new Size(1920,1080)}){
   var h=c.Bounds(header,size);var button=c.Bounds(speed,size);
   Expect(Math.Abs(h.Width-size.Width+40*c.Scale(size))<.01&&h.Contains(button),"Stretch margins and child fit "+size);
  }
  Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);WindowState=FormWindowState.Normal;
  Show();Size=new Size(1440,900);Arrange();SelectRect(speed);
  var box=c.Bounds(speed,LayoutSize);
  var start=Point.Round(new PointF(box.Right,box.Bottom));RectDown(start);RectMove(new Point(start.X+10,start.Y+8));EndRect();
  Expect(speed.Width>144&&speed.Height>41,"Corner drag updates size");Jump(-1);
  c=scene.Canvas;speed=c.Find("Speed");Expect(speed.Width==144,"Single undo restores rect");
  SelectRect(speed);box=c.Bounds(speed,LayoutSize);var middle=Point.Round(new PointF(box.Left+25,box.Top+10));
  RectDown(middle);RectMove(new Point(middle.X-30,middle.Y));EndRect();
  Expect(speed.X< -15,"Direct UI move");Jump(-1);
  c=scene.Canvas;speed=c.Find("Speed");SelectRect(speed);
  Shot(this,Path.Combine(dir,"Canvas-EN.png"));
  Ui.Load(Path.Combine(dir,"language.txt"));ChangeLanguage(true);Size=new Size(1200,780);Arrange();SelectRect(c.Find("Skyline"));
  Shot(this,Path.Combine(dir,"Canvas-PT.png"));
  using(var hub=HubWindow()){
   hub.ShowInTaskbar=false;hub.Opacity=0;hub.StartPosition=FormStartPosition.Manual;hub.Location=new Point(-30000,-30000);hub.Show();
   Shot(hub,Path.Combine(dir,"Hub.png"));
  }
  ChangeLanguage(false);ExitLayout();
  EnterScene(scene);var sizeGame=new Size(960,540);
  var hit=gameCanvas.Bounds(gameCanvas.Find("Speed"),sizeGame);var click=new Point((int)hit.X+10,(int)hit.Y+10);
  gameCanvas.Pointer(click,sizeGame,true);gameCanvas.Pointer(click,sizeGame,false);Motion(.016f);
  Expect(gameCanvas.Find("Speed").Text.Contains("300")&&gameCanvas.Find("Charge").Value==1,"C# click updates nested button and bar");
  StopScripts();run=null;running=pending=null;
  var exe=Path.Combine(dir,label+".exe");Package(exe);CheckPlayer(exe);
  var keys=(Keys[])defaults.Clone();keys[0]=Keys.Control|Keys.Shift|Keys.B;SavePreferences(keys,32);ReadPreferences();
  Expect(bindings[0]==keys[0]&&rescueTimer.Interval==32000&&WorkspaceRead("recent.txt").Contains(file),"Recent project, recovery interval and remapped shortcut persist");
  SetProject(Project.ClassicFixture(),null);
  var parent=scene.Items[0];var child=scene.Items[1];child.SetParent(parent);
  var third=scene.Items[2];var last=scene.Items[3];SetGroup(new[]{parent,third,last});CopyGroup();
  var other=new Scene{Name="Target"};p.Scenes.Add(other);p.Active=p.Scenes.Count-1;RefreshScenes();
  PasteGroup();Expect(other.Items.Count>=4&&other.Items.Any(a=>a.Parent!=null&&other.Items.Contains(a.Parent))&&!other.Items.Any(a=>a.Id==parent.Id),"Cross-scene deep paste remaps IDs and parents");
  ArrangeGroup(0);ArrangeGroup(7);
  var ordered=Roots().OrderBy(a=>a.Y).ToArray();
  Expect(ordered.Length==3&&Math.Abs(ordered[0].Y+ordered[2].Y-2*ordered[1].Y)<=1,"Three roots evenly distributed");
  var copy=Path.Combine(dir,"group.ely");p.Save(copy);var check=Project.Load(copy);
  Expect(check.Scenes.Last().Items.Any(a=>a.Parent!=null),"Pasted hierarchy survives save");check.Release();
  Evidence("Layout lab complete");return 0;
 }
}
