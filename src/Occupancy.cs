using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
partial class Studio{
 sealed class Spots{
  public Scene Level;
  public int Layer,Count,MaxRadius;
  readonly Dictionary<Point,List<Item>> bins=new Dictionary<Point,List<Item>>();
  static int Bin(float n){return (int)Math.Floor(n/128f);}
  public void Record(Item item){
   if(item.Layer!=Layer||string.IsNullOrEmpty(item.PaintedBy)&&item.OccupancyRadius<=0)return;
   var p=item.PlacementPoint;var cell=new Point(Bin(p.X),Bin(p.Y));List<Item> list;
   if(!bins.TryGetValue(cell,out list))bins.Add(cell,list=new List<Item>());
   list.Add(item);MaxRadius=Math.Max(MaxRadius,Math.Min(2048,item.OccupancyRadius));
  }
  public bool Fits(Point pt,SceneBrush brush,int radius){
   int d=Math.Max(brush.MinimumDistance,brush.PreventOverlap?Math.Max(1,radius+MaxRadius):0);
   if(d==0)return true;
   int x0=Bin((float)pt.X-d),x1=Bin((float)pt.X+d),y0=Bin((float)pt.Y-d),y1=Bin((float)pt.Y+d);
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
    List<Item> list;if(!bins.TryGetValue(new Point(x,y),out list))continue;
    foreach(var obj in list){
     var point=obj.PlacementPoint;
     float dx=point.X-pt.X,dy=point.Y-pt.Y;
     int required=Gap(brush,radius,Math.Max(0,Math.Min(2048,obj.OccupancyRadius)));
     if(dx*dx+dy*dy<required*required)return false;
    }
   }
   return true;
  }
 }
 static int Gap(SceneBrush brush,int a,int b){
  return Math.Max(brush.MinimumDistance,brush.PreventOverlap?Math.Max(1,a+b):0);
 }
 Spots occupied;
 void PrepareSpots(){
  if(occupied!=null&&occupied.Level==scene&&occupied.Layer==activeBrush.Layer&&occupied.Count==scene.Items.Count)return;
  occupied=new Spots{Level=scene,Layer=activeBrush.Layer,Count=scene.Items.Count};
  foreach(var item in scene.Items)occupied.Record(item);
 }
 void CommitMark(AreaMark mark){
  if(!mark.Valid)return;
  var item=mark.Variant.Create(p,activeBrush,mark.Position.X,mark.Position.Y);
  scene.Items.Add(item);
  NatureCommit(item);if(occupied!=null){occupied.Record(item);occupied.Count=scene.Items.Count;}
  strokeModified=true;
 }
 void BrushWheel(Point at,int delta,Keys mods){
  if(sceneTool==SceneTool.Brush&&run==null&&!Painting&&!freeMode&&(mods&Keys.Control)==0){
   lassoRadius=Math.Max(6,Math.Min(240,lassoRadius+Math.Sign(delta)*4));view.Invalidate();return;
  }
  if(Painting&&tileTool.SelectedIndex==(int)TileTool.AreaBrush&&(mods&Keys.Control)==0){
   if(!stroking&&delta!=0){
    mouseCell=Cell(at);pointerCell=Within(at);
    tileRadius.Value=Math.Max(tileRadius.Minimum,Math.Min(tileRadius.Maximum,tileRadius.Value+Math.Sign(delta)*Math.Max(1,Math.Abs(delta/120))));
    view.Invalidate();
   }
   return;
  }
  if(!AreaMode||run!=null||(mods&Keys.Control)!=0){ZoomAt(at,delta/120f);return;}
  if(delta==0)return;
  int value=Math.Max(8,Math.Min(RadiusLimit,activeBrush.Radius+Math.Sign(delta)*Math.Max(1,Math.Abs(delta/120))*Math.Max(4,(int)(3/Zoom))));
  radiusControl.Value=value;
  PlanArea(Point.Round(Viewport().World(at)));view.Invalidate();
 }
}
