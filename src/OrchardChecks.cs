using System;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using Asteria;
partial class Studio{
 void VerifyOrchard(string dir){
  ShowBrushes(true);SelectBrush(0);
  var b=activeBrush;var v=activeVariant;var img=p.Assets.First(a=>a.ResourceId==v.ImageId).Image;
  var region=v.PivotRegion(img);var foot=v.NormalizedPivot(img);
  Expect(b.PreventOverlap&&b.MinimumDistance==42&&scene.Layer(3).YSorting&&v.OccupancyRadius==24&&v.IgnoreTransparentMargins,"Layer, pivot and spacing survive folder reopen");
  Expect(region.Width<1&&region.Height<1&&foot.Y==region.Bottom&&foot.Y>.9f&&foot.Y<1,"Trim ignores transparent rows inside sheet cell");
  var clone=v.Copy();var rect=new RectangleF(0,0,120,154);SetPivotAt(new Point(52,107),rect,clone,img);
  var marker=MarkerAt(rect,clone,img);
  Expect(clone.Pivot==BrushPivot.Custom&&Math.Abs(marker.X-52)<.01&&Math.Abs(marker.Y-107)<.01&&clone.BoxWidth==v.BoxWidth,"Custom pivot drag keeps collider independent");
  var random=new Random(312);int[] counts=new int[5];
  for(int i=0;i<20000;i++)counts[b.Variants.IndexOf(PickVariant(random))]++;
  Evidence("Weights 4/3/2/1/0 samples "+String.Join(",",counts));
  Expect(counts[4]==0&&counts.Select((n,i)=>Math.Abs(n/20000.0-b.Probability(b.Variants[i]))).Max()<.015,"Normalized weighted distribution and zero exclusion");
  var pt=new Point(240,280);var screen=Point.Round(Viewport().Screen(pt));float z=editorZoom;int radius=b.Radius;
  BrushWheel(screen,120,Keys.None);
  Expect(b.Radius==radius+4&&editorZoom==z,"Area wheel changes only radius");
  BrushWheel(screen,-120,Keys.None);BrushWheel(screen,120,Keys.Control);
  Expect(editorZoom>z&&b.Radius==radius,"Ctrl wheel preserves zoom control");ResetView();
  b.Area=false;b.Scatter=0;b.Randomize=false;ClearMarks();
  int before=scene.Items.Count;PlaceFree(pt);
  var first=scene.Items.Last();
  Expect(scene.Items.Count==before+1&&Math.Abs(first.SortY-pt.Y)<=.51&&first.Y<pt.Y&&first.ColliderWidth==v.BoxWidth,"Free placement anchors base and retains trunk");
  PlaceFree(new Point(287,280));Expect(!marks[0].Valid&&scene.Items.Count==before+1,"Free stamp rejected within occupancy radius");
  PlaceFree(new Point(290,280));Expect(scene.Items.Count==before+2,"Crossing canopies allowed at safe trunk distance");
  b.MinimumDistance=80;ClearMarks();PlaceFree(new Point(355,280));
  Expect(scene.Items.Count==before+2,"Minimum distance also applies in free mode");
  b.Area=true;b.Radius=45;b.Amount=6;b.Density=50;b.Randomize=true;ClearMarks();PlanArea(pt);
  Expect(marks.Count==3&&marks.All(m=>!m.Valid),"Half density yields three red marks in crowded patch");
  Size=new Size(1440,850);Arrange();PlanArea(pt);
  CaptureView(dir,"Rejected");
  StampArea(pt);Expect(scene.Items.Count==before+2,"No forced stamp when area is full");
  foreach(var entry in b.Variants)entry.Weight=0;
  ClearMarks();StampArea(new Point(120,350));Expect(PickVariant()==null&&scene.Items.Count==before+2,"All zero weights suppress random placement");
  FinishFree();
  for(int i=0;i<5;i++)RemoveVariant();
  Expect(b.Variants.Count==0&&activeVariant==null&&activeBrush==b&&!freeMode&&scene.Items.Contains(first),"Last variant leaves empty reusable brush and keeps placed sprites");
  var saved=Path.Combine(dir,"Empty.ely");p.Save(saved);var check=Project.Load(saved);
  Expect(check.SceneBrushes[0].Variants.Count==0&&check.Scenes[0].Items.Any(o=>o.Id==first.Id&&o.HasBrushPivot&&o.OccupancyRadius==24),"Placed pivot survives variant removal and save");check.Release();
  Jump(-1);Expect(p.SceneBrushes[0].Variants.Count==1,"Undo last removal");Jump(1);
  Expect(p.SceneBrushes[0].Variants.Count==0,"Redo last removal");
  VerifyDepth(dir);
 }
 void VerifyDepth(string dir){
  var data=new Project();var level=new Scene{Name="Depth"};data.Scenes.Add(level);
  GroveArt(data,"Red",48,48,g=>g.Clear(Color.Red));GroveArt(data,"Blue",48,48,g=>g.Clear(Color.Blue));
  var front=data.Place(0,480,279,48,48,4,null);front.Name="Red";
  var back=data.Place(1,480,262,48,48,4,null);back.Name="Blue";
  level.SetYSorting(4,true);
  SetProject(data,null);ResetView();
  using(var bmp=new Bitmap(view.Width,view.Height))using(var g=Graphics.FromImage(bmp)){
   DrawWorld(g);Expect(bmp.GetPixel(view.Width/2,view.Height/2).R>240,"Editor draws lower base last");
  }
  foreach(bool gpu in new[]{false,true}){
   level.Graphics.OpenGL=gpu;
   using(var game=new Game2D(data))using(var frame=new Bitmap(960,540))using(var g=Graphics.FromImage(frame)){
    game.Start();game.Draw(g,frame.Size);
    Expect(frame.GetPixel(480,270).R>240&&(!gpu||game.Backend.StartsWith("OpenGL")),game.Backend+" draws lower base last");
    var actor=game.Find("Red");actor.HasBrushPivot=true;actor.BrushPivotY=0;game.Draw(g,frame.Size);
    Expect(frame.GetPixel(480,270).B>240,"Changing pivot flips visible order");
    actor.Layer=5;game.Draw(g,frame.Size);Expect(frame.GetPixel(480,270).R>240,"Higher layer wins over pivot");
   }
  }
  level.SetYSorting(4,false);Expect(level.SortByLayer(level.Items).Last()==back,"Legacy order preserved when Y sorting off");
  level.SetYSorting(4,true);front.Y=back.Y;Expect(level.SortByLayer(level.Items).Last()==back,"Ties preserve insertion order");
  var brush=new SceneBrush{Name="Dense",Layer=4,Area=true,Radius=60,PreventOverlap=true};
  brush.AddSheet(data.Assets[0],1,1);data.SceneBrushes.Add(brush);
  level.Width=level.Height=16000;
  for(int i=0;i<10000;i++)level.Items.Add(brush.Variants[0].Create(data,brush,100+(i%100)*150,100+(i/100)*150));
  ShowBrushes(true);SelectBrush(0);PlanArea(new Point(8500,8500));
  var timer=Stopwatch.StartNew();
  for(int i=0;i<1000;i++)PlanArea(new Point(8500+i,8500));
  timer.Stop();Evidence("10000 trees, 1000 warm area previews, ms total "+timer.Elapsed.TotalMilliseconds.ToString("F2"));
  Expect(occupied!=null&&occupied.Count==10002,"Dense spatial placement index");
 }
}
