using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 sealed class AreaMark {
  public Point Position;
  public bool Valid;
  public BrushVariant Variant;
 }
 readonly List<AreaMark> marks=new List<AreaMark>();
 Point areaCenter;
 bool previewValid;
 int sequence;
 bool AreaMode{get{return freeMode&&activeBrush!=null&&activeBrush.Area&&!activeBrush.Grid;}}
 void ClearMarks(){previewValid=false;marks.Clear();view.Invalidate();}
 static double Separation(Point a,Point b){
  double x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;
 }
 bool BrushAllowed(){
  var layer=scene.Layer(activeBrush.Layer);
  return layer==null||(!layer.Locked&&layer.Visible&&layer.Opacity!=0);
 }
 void PlanArea(Point center){
  bool snapped=freeMode&&!AreaMode&&activeBrush!=null&&activeBrush.Snap;if(snapped)center=SnapPoint(center);
  if(previewValid&&areaCenter==center)return;
  marks.Clear();previewValid=false;areaCenter=center;
  if(!freeMode||!InWorld(center)||!BrushAllowed())return;
  if(RegionTool)return;
  bool area=AreaMode;int radius=activeBrush.Radius;
  if(area&&NaturalMode){marks.AddRange(NatureSpots(new Rectangle(center.X-radius,center.Y-radius,2*radius,2*radius),true));previewValid=true;return;}
  if(area&&activeBrush.Snap){
   var box=new Rectangle(center.X-radius,center.Y-radius,2*radius,2*radius);var dice=new Random(unchecked(sequence*7919+activeBrush.Id.GetHashCode()));
   foreach(var spot in RegionSpots(box,true).Take(1024))if(InWorld(spot)&&!SpotTaken(spot)){var variant=PickVariant(dice);if(variant!=null)marks.Add(new AreaMark{Variant=variant,Position=spot,Valid=true});}
   previewValid=true;return;
  }
  bool limit=activeBrush.PreventOverlap||activeBrush.MinimumDistance>0;
  if(limit)PrepareSpots();
  var rng=new Random(unchecked(sequence*7919+activeBrush.Id.GetHashCode()));
  int amount=area?(int)Math.Round(activeBrush.Amount*activeBrush.Density*.01,MidpointRounding.AwayFromZero):1;
  if(snapped){limit=false;amount=1;}else if(activeBrush.Density==0)amount=0;
  for(int i=0;i<amount;i++){
   var variant=PickVariant(rng);
   if(variant==null){marks.Add(new AreaMark{Position=center});break;}
   int size=variant.OccupancyRadius;
   var mark=new AreaMark{Variant=variant,Position=center};
   for(int trial=0;trial<(area?32:1);trial++){
    Point q=center;
    if(area){
     double angle=rng.NextDouble()*Math.PI*2,r=Math.Sqrt(rng.NextDouble())*radius;
     q.Offset((int)Math.Round(Math.Cos(angle)*r),(int)Math.Round(Math.Sin(angle)*r));
     if(Separation(q,center)>radius*radius)continue;
    }else{
     int jitter=snapped?0:Math.Max(0,Math.Min(1024,activeBrush.Scatter));
     q.Offset(rng.Next(-jitter,jitter+1),rng.Next(-jitter,jitter+1));
    }
    if(!InWorld(q))continue;
    mark.Position=q;
    bool blocked=false;
    foreach(var prior in marks){
     if(!prior.Valid)continue;
     int gap=Gap(activeBrush,size,prior.Variant.OccupancyRadius);
     if(q==prior.Position||Separation(q,prior.Position)<gap*gap){blocked=true;break;}
    }
    if(blocked||snapped&&SnapTaken(q)||limit&&!occupied.Fits(q,activeBrush,size))continue;
    mark.Valid=true;break;
   }
   marks.Add(mark);
  }
  previewValid=true;
 }
 void StampArea(Point pt){
  PlanArea(pt);if(!previewValid)return;
  if(freeErase){
   double limit=activeBrush.Radius*activeBrush.Radius;
   var victims=new HashSet<Item>(scene.Items.Where(i=>i.Layer==activeBrush.Layer&&i.PaintedBy==activeBrush.Id&&Separation(pt,Point.Round(i.PlacementPoint))<=limit&&Erasable(i)));
   if(victims.Count>0){
    foreach(var child in scene.Items)if(child.Parent!=null&&victims.Contains(child.Parent))child.SetParent(null);
    scene.Items.RemoveAll(victims.Contains);occupied=null;strokeModified=true;
   }
  }else{
   foreach(var mark in marks)CommitMark(mark);
  }
  sequence++;previewValid=false;PlanArea(pt);view.Invalidate();
 }
 void AreaOverlay(Graphics g){
  if(!previewValid||!freeMode)return;
  var state=g.Save();g.ResetTransform();g.ResetClip();g.SmoothingMode=SmoothingMode.AntiAlias;
  var viewport=Viewport();PointF center=viewport.Screen(areaCenter);float r=activeBrush.Radius*viewport.K;
  var color=freeStroke&&freeErase?Color.Salmon:Color.FromArgb(129,246,214);
  using(var fill=new SolidBrush(Color.FromArgb(35,color)))
  using(var shadow=new Pen(Color.FromArgb(185,8,21,30),4))
  using(var edge=new Pen(color,1.8f)){
   if(AreaMode){g.FillEllipse(fill,center.X-r,center.Y-r,2*r,2*r);
   g.DrawEllipse(shadow,center.X-r,center.Y-r,2*r,2*r);
   g.DrawEllipse(edge,center.X-r,center.Y-r,2*r,2*r);}
   int faint=0;
   if(NaturalMode&&AreaMode){
    var dots=new List<Rectangle>();foreach(var m in marks){if(freeStroke&&freeErase)break;if(faint++<160)DrawGhost(g,m.Variant,m.Position);else{var q=viewport.Screen(m.Position);dots.Add(new Rectangle((int)q.X-1,(int)q.Y-1,3,3));}}
    if(dots.Count>0){g.SmoothingMode=SmoothingMode.None;using(var dot=new SolidBrush(Color.FromArgb(200,color)))g.FillRectangles(dot,dots.ToArray());g.SmoothingMode=SmoothingMode.AntiAlias;}
   }else foreach(var m in marks){
    var pt=viewport.Screen(m.Position);
    if(m.Valid&&!(freeStroke&&freeErase))DrawGhost(g,m.Variant,m.Position);
    edge.Color=m.Valid?color:Color.FromArgb(255,66,83);
    if(m.Variant!=null&&activeBrush.PreventOverlap&&m.Variant.OccupancyRadius>0){
     float rr=m.Variant.OccupancyRadius*viewport.K;
     using(var ring=new Pen(m.Valid?Color.DeepSkyBlue:edge.Color,1.6f))g.DrawEllipse(ring,pt.X-rr,pt.Y-rr,rr*2,rr*2);
    }
    foreach(var pen in new[]{shadow,edge}){
     g.DrawLine(pen,pt.X-5,pt.Y-5,pt.X+5,pt.Y+5);
     g.DrawLine(pen,pt.X+5,pt.Y-5,pt.X-5,pt.Y+5);
    }
   }
  }
  g.Restore(state);
 }
}
