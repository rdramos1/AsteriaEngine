using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using Asteria;

partial class Studio {
 static Asset GroveArt(Project data,string name,int w,int h,Action<Graphics> draw){
  using(var surface=new Bitmap(w,h))
  using(var g=Graphics.FromImage(surface))
  using(var stream=new MemoryStream()){
   g.SmoothingMode=SmoothingMode.AntiAlias;draw(g);surface.Save(stream,ImageFormat.Png);
   var asset=data.Add(name+".png",stream.ToArray(),false);asset.Folder="Sprites";return asset;
  }
 }
 static void Oval(Graphics g,string hex,int x,int y,int w,int h){
  using(var ink=new SolidBrush(ColorTranslator.FromHtml("#"+hex)))g.FillEllipse(ink,x,y,w,h);
 }
 int GroveSample(string dir,bool lab=false,bool layout=false,bool orchard=false){
  var data=new Project();var scene=new Scene{Name="Lantern Grove"};data.Scenes.Add(scene);
  data.Folders.AddRange(new[]{"Sprites","Scripts","Prefabs"});
  var rng=new Random(92);
  GroveArt(data,"Meadow",960,540,g=>{
   using(var wash=new LinearGradientBrush(new Rectangle(0,0,960,540),Color.FromArgb(48,107,84),Color.FromArgb(16,54,58),55f))g.FillRectangle(wash,0,0,960,540);
   using(var pen=new Pen(Color.FromArgb(155,132,96,68),92){StartCap=LineCap.Round,EndCap=LineCap.Round})
    g.DrawBezier(pen,-60,385,380,32,590,511,1040,190);
   for(int j=0;j<3800;j++)Oval(g,j%2==0?"346b52":"3e7958",rng.Next(960),rng.Next(540),rng.Next(2,6),2);
  });
  data.Place(0,480,270,960,540,-2,null);
  GroveArt(data,"Lantern",40,52,g=>{
   Oval(g,"132939",4,18,32,33);Oval(g,"e78450",6,15,28,30);Oval(g,"ffdb85",9,17,22,21);
   Oval(g,"fff4bb",14,20,12,12);using(var arc=new Pen(Color.Gold,3))g.DrawArc(arc,13,3,14,17,160,220);
  });
  var hero=data.Place(1,466,290,35,46,2,null);hero.CameraTarget=hero.Collidable=true;hero.Name="Lantern";hero.Tag="traveler";hero.ColliderWidth=22;hero.ColliderHeight=20;hero.OffsetY=11;
  var walk=new Source{Name="Walk.cs",Folder="Scripts",Text=@"using Asteria;
public class Walk : Behaviour
{
    public int Speed = 170;
    public override void Start() { Hud.ShowGoals = false; Hud.ShowScore = false; Canvas.Click += Toggle; }
    public override void OnReload() { Canvas.Click += Toggle; }
    public override void Stop() { Canvas.Click -= Toggle; }
    void Toggle(Widget button) {
        if (button.Name == ""Speed"") Speed = Speed == 170 ? 300 : 170;
    }
    public override void Update(float dt) {
        Self.Body.Mode = BodyMode.Kinematic;
        Self.Body.VelocityX = Speed * Input.Axis(""Left"", ""Right"");
        Self.Body.VelocityY = Speed * Input.Axis(""Up"", ""Down"");
        Canvas.Find(""Speed"").Text = ""Speed   "" + Speed;
    }
}"};
  data.Sources.Add(walk);hero.Components.Add(new Link{Id=walk.Id});
  var fade=new Source{Name="OcclusionFade.cs",Folder="Scripts"};
  using(var reader=new StreamReader(typeof(Studio).Assembly.GetManifestResourceStream("Asteria.Fade.cs")))fade.Text=reader.ReadToEnd();
  data.Sources.Add(fade);
  var canopy=new SceneBrush{Name="Canopy",Layer=3,Spacing=116,Scatter=13};
  var grass=new SceneBrush{Name="Ground cover",Layer=0,Spacing=31,Scatter=9};
  data.SceneBrushes.Add(canopy);data.SceneBrushes.Add(grass);
  for(int i=0;i<3;i++){
   var leaf=new[]{"79bc58","e5a456","51b5a0"}[i];
   var shade=new[]{"377a43","b65e40","267669"}[i];
   var tree=GroveArt(data,new[]{"Pear","Amber","Juniper"}[i],120,154,g=>{
    Oval(g,"183c38",21,127,78,24);
    using(var trunk=new SolidBrush(Color.FromArgb(97,54,42)))g.FillRectangle(trunk,50,74,20,68);
    Oval(g,"183c38",4,14,112,110);Oval(g,shade,6,6,108,105);
    for(int j=0;j<7;j++){var angle=j*Math.PI*2/7;Oval(g,leaf,32+(int)(Math.Cos(angle)*28),26+(int)(Math.Sin(angle)*25),55,52);}
    Oval(g,leaf,26,22,64,62);
    for(int j=0;j<24;j++)Oval(g,j%2==0?shade:"cfe483",rng.Next(27,86),rng.Next(17,86),7,4);
   });
   var v=new BrushVariant{Name=tree.Name,ImageId=tree.ResourceId,Width=120,Height=154,Solid=true,BoxWidth=20+i*3,BoxHeight=19,OffsetY=55,ScriptId=fade.Id};
   canopy.Variants.Add(v);
   var blades=GroveArt(data,"Tuft"+i,36,32,g=>{
    for(int j=0;j<7;j++)using(var pen=new Pen(j%2==0?ColorTranslator.FromHtml("#"+leaf):Color.MediumSeaGreen,3))
     g.DrawLine(pen,18,30,rng.Next(3,33),rng.Next(3,26));
   });
   grass.Variants.Add(new BrushVariant{Name=blades.Name,ImageId=blades.ResourceId,Width=34,Height=28});
  }
  for(int i=0;i<95;i++)scene.Items.Add(grass.Variants[rng.Next(3)].Create(data,grass,rng.Next(960),rng.Next(540)));
  foreach(int y in new[]{85,190,380,482})for(int x=52;x<960;x+=130){
   if((y==190||y==380)&&(x>345&&x<587||rng.Next(5)<2))continue;
   scene.Items.Add(canopy.Variants[rng.Next(3)].Create(data,canopy,x+rng.Next(-15,16),y+rng.Next(-22,23)));
  }
  var sample=canopy.Variants[0].Create(data,canopy,590,278);scene.Items.Add(sample);data.Define(sample,"Pear tree","Prefabs");
  scene.Canvas.Created=true;scene.Canvas.Name="Trail";
  scene.Canvas.Widgets.Add(new Widget{Name="Speed",Text="Speed   170",Anchor=Anchor2D.TopRight,X=-18,Y=16,Width=134,Height=36,Tint="#235450"});
  scene.Canvas.Widgets.Add(new Widget{Name="Controls",Kind=WidgetKind.Panel,Text="LANTERN GROVE    /    WASD",X=16,Y=16,Width=302,Height=36,Tint="#183c38"});
  scene.Graphics.OpenGL=true;scene.Graphics.Follow="Lantern";scene.Graphics.Radius=300;scene.Graphics.Ambient=.7f;scene.Graphics.Shadows=true;scene.Graphics.Particles=30;
  if(layout)return LayoutLab(dir,data);
  string label=lab?"Brush Lab":"Grove";
  if(lab){
   label=orchard?"Orchard Lab":"Brush Lab Sheets";scene.Name=label;
   var meadow=new SceneBrush{Name="Wild grass",Symbol="✿",Layer=0,Area=true,Spacing=68,Radius=83};
   foreach(var tuft in grass.Variants)meadow.Variants.Add(new BrushVariant{Name=tuft.Name,ImageId=tuft.ImageId,Width=tuft.Width,Height=tuft.Height});
   data.SceneBrushes.Insert(0,meadow);
   scene.Canvas.Find("Controls").Text="BRUSH LAB    /    WASD";
   scene.Items.RemoveAll(o=>o.PaintedBy!=""&&o!=sample&&o.Y>125&&o.Y<450&&o.X<800);
   var sheet=GroveArt(data,"Five trees",600,154,g=>{
    for(int i=0;i<5;i++){
     var tree=data.Assets.First(a=>a.ResourceId==canopy.Variants[i%3].ImageId);
     g.DrawImageUnscaled(tree.Image,i*120,0);
     if(i>2)for(int j=0;j<8;j++)Oval(g,i==3?"ff644e":"f8efaf",i*120+25+j*9,35+(j*17)%47,9,10);
    }
   });
   var trees=new SceneBrush{Name="Five trees",Layer=3,Radius=145,Spacing=200,Area=true};
   trees.AddSheet(sheet,5,1);
   for(int i=0;i<5;i++){
    var v=trees.Variants[i];v.ScriptId=fade.Id;v.Solid=true;v.BoxWidth=20+i;v.BoxHeight=19;v.OffsetY=55;
   }
   data.SceneBrushes.Insert(0,trees);
   if(orchard){
    scene.SetYSorting(3,true);hero.Layer=3;
    trees.PreventOverlap=true;trees.MinimumDistance=42;trees.Density=100;
    int[] weights={4,3,2,1,0};
    for(int n=0;n<5;n++){
     var v=trees.Variants[n];v.Pivot=BrushPivot.BottomCenter;v.IgnoreTransparentMargins=true;
     v.OccupancyRadius=24;v.Weight=weights[n];
    }
    scene.Canvas.Find("Controls").Text="ORCHARD    /    WASD";
   }
   var treeItem=trees.Variants[4].Create(data,trees,749,320);
   if(orchard)treeItem.SetWorld(749,320);
   scene.Items.Add(treeItem);
   var vertical=new SceneBrush();vertical.AddSheet(sheet,1,5);
   Expect(vertical.Variants.Count==5&&vertical.Variants[4].Create(data,vertical,0,0).CurrentFrame.Region(sheet.Image).Bottom==154,"Vertical sheet covers remainder pixels");
   var pathBrush=new SceneBrush{Grid=true,CellSize=32,Layer=-1,Name="Stone path"};
   var plane=new TilePlane{Name=pathBrush.Name,Number=-1,Size=32};
   scene.Maps.Add(plane);data.SceneBrushes.Add(pathBrush);
   for(int i=0;i<3;i++){
    var shade=new[]{"9faf96","9aa49b","c1af90"}[i];
    var stone=GroveArt(data,"Stone"+i,32,32,g=>{
     Oval(g,"243e39",1,5,30,26);Oval(g,shade,1,2,29,26);Oval(g,"d9cfb1",7,6,12,4);
    });
    var tile=new BrushVariant{Name=stone.Name,Width=32,Height=32,ImageId=stone.ResourceId};
    pathBrush.Variants.Add(tile);
    data.Palette.Add(new TilePreset{Name=tile.Name,Brush=tile.Cell()});
   }
   for(int x=2;x<10;x++)plane.Set(x,10-(x-2)/3,pathBrush.Variants[x%3].Cell());
   Expect(scene.Items.Count<95&&plane.Cells.Count==8,"Open practice area and eight walkable stones");
  }
  var file=Path.Combine(dir,label,label+".ely");FolderProject.Create(file,data);
  var loaded=Project.LoadForPlay(file,2);
  using(var game=new Game2D(loaded))using(var image=new Bitmap(960,540))using(var g=Graphics.FromImage(image)){
   game.Start();game.Draw(g,image.Size);image.Save(Path.Combine(dir,"Grove.png"));Evidence(game.Backend);
  }
  loaded.Release();
  if(lab){
   data.Release();OpenArgument(file);
   Expect(path==file&&p.SceneBrushes.Count==5&&p.Palette.Count==3&&p.Scenes[0].Maps.Single().Cells.Count==8&&run==null,"Quoted project path opens without script execution");
   scene=p.Scenes[0];
   var brush=p.SceneBrushes[0];var painted=scene.Items.Single(o=>o.PaintedBy==brush.Id);
   using(var buffer=new Bitmap(100,100))using(var g=Graphics.FromImage(buffer))using(var preview=new SceneRenderer()){
    var projection=new Projection(buffer.Size,new RectangleF(649,220,200,200),1,PointF.Empty,0,false);
    preview.current=new Scene{Items={painted}};preview.p=p;
    preview.mediaById=p.Assets.Where(a=>!a.Audio).ToDictionary(a=>a.ResourceId);
    preview.RenderLayers(g,projection);
    var pixel=buffer.GetPixel(50,36);
    g.Clear(Color.Transparent);preview.RenderLayers(g,projection);
    Expect(pixel.A==255&&pixel.ToArgb()==buffer.GetPixel(50,36).ToArgb()&&pixel.R>pixel.G,"Cached editor view shows the amber fifth cell");
   }
   Expect(brush.Variants.Count==5&&painted.CurrentFrame.Column==4&&painted.BoxWidth==24&&brush.Variants[0].BoxWidth==20,"Sheet crop and independent trunk boxes persist");
  }else SetProject(data,null);
  Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);WindowState=FormWindowState.Normal;Show();Size=new Size(1366,768);Arrange();
  ShowBrushes(true);if(lab){SelectBrush(0);PlanArea(new Point(320,218));}else{brushInspector.Visible=true;brushInspector.BringToFront();}
  using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(Point.Empty,Size));image.Save(Path.Combine(dir,"BrushEditor.png"));}
  if(lab){
   Ui.Load(Path.Combine(dir,"language-test.txt"));ChangeLanguage(true);Size=new Size(1080,710);Arrange();SelectBrush(0);PlanArea(new Point(320,218));
   Expect(amountControl.Visible&&radiusText.Text=="Raio"&&amountControl.Right<editBrush.Left&&gallery.Controls.Count==5,"Compact Portuguese gallery fits 1080 width");
   using(var image=new Bitmap(Width,Height)){DrawToBitmap(image,new Rectangle(Point.Empty,Size));image.Save(Path.Combine(dir,"BrushEditor-pt-BR.png"));}
   if(orchard){
    OpenBrushEditor(true);Shot(this,Path.Combine(dir,"Orchard-editor.png"));
    placementCapture=Path.Combine(dir,"Placement.png");PlacementDialog();placementCapture=null;
   }
   ChangeLanguage(false);
   SelectBrush(0);var pt=new Point(320,218);PlanArea(pt);
   int count=scene.Items.Count;var expected=marks.Select(m=>m.Variant.Column).ToArray();
   StampArea(pt);
   Expect(expected.Length==3&&scene.Items.Skip(count).Select(o=>o.CurrentFrame.Column).SequenceEqual(expected),"Sheet area stamp matches preview");
   scene.Items.RemoveRange(count,scene.Items.Count-count);
  }
  ShowBrushes(false);EnterScene(scene);
  var subject=run.First(o=>o.Name=="Lantern");
  var treeInstance=run.Single(o=>o.Id==sample.Id);
  subject.SetWorld(590,249);
  for(int i=0;i<16;i++)Motion(.016f);
  Expect(treeInstance.Opacity==35&&treeInstance.Collidable&&treeInstance.BoxWidth==20,"Grove canopy fades with solid trunk unchanged");
  subject.SetWorld(470,290);for(int i=0;i<16;i++)Motion(.016f);
  Expect(treeInstance.Opacity==100,"Grove canopy restores on exit");
  gameCanvas.Pointer(new Point(900,30),new Size(960,540),true);
  gameCanvas.Pointer(new Point(900,30),new Size(960,540),false);Motion(.016f);
  Expect(gameCanvas.Find("Speed").Text.Contains("300"),"Canvas click updates script and data binding");
  StopScripts();run=null;running=pending=null;
  var exe=Path.Combine(dir,label+".exe");Package(exe);CheckPlayer(exe);
  if(orchard)VerifyOrchard(dir);
  return 0;
 }
}
