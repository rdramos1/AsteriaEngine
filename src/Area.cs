using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 sealed class AreaMark {
  public Point Position;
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
 static double Clearance(Point pt,Point other,int width,int height,int w,int h){
  return Math.Max(2.0*Math.Abs(pt.X-other.X)/Math.Max(1.0,(double)width+w),2.0*Math.Abs(pt.Y-other.Y)/Math.Max(1.0,(double)height+h));
 }
 bool BrushAllowed(){
  var layer=scene.Layer(activeBrush.Layer);
  return layer==null||(!layer.Locked&&layer.Visible&&layer.Opacity!=0);
 }
 void PlanArea(Point center){
  if(previewValid&&center==areaCenter)return;
  marks.Clear();previewValid=false;areaCenter=center;
  if(!AreaMode||center.X<0||center.Y<0||center.X>=W||center.Y>=H||!BrushAllowed())return;
  int radius=activeBrush.Radius;
  var nearby=new List<Item>();
  foreach(var item in scene.Items)
   if(item.Layer==activeBrush.Layer&&Math.Abs((double)item.X-center.X)<radius+item.Width+512&&Math.Abs((double)item.Y-center.Y)<radius+item.Height+512)nearby.Add(item);
  // A stamp keeps its own random stream until committed. Camera repaints never advance it.
  var rng=new Random(unchecked(sequence*7919+activeBrush.Id.GetHashCode()));
  int amount=activeBrush.Amount;
  for(int i=0;i<amount;i++){
   var variant=PickVariant(rng);
   double best=double.NegativeInfinity;Point chosen=center;
   for(int trial=0;trial<32;trial++){
    double angle=rng.NextDouble()*Math.PI*2,r=Math.Sqrt(rng.NextDouble())*radius;
    Point q=new Point(center.X+(int)Math.Round(Math.Cos(angle)*r),center.Y+(int)Math.Round(Math.Sin(angle)*r));
    if(q.X<0||q.Y<0||q.X>=W||q.Y>=H||Separation(q,center)>radius*radius)continue;
    double score=2;
    foreach(var prior in marks){
     score=Math.Min(score,Clearance(q,prior.Position,variant.Width,variant.Height,prior.Variant.Width,prior.Variant.Height));
     if(q==prior.Position)score=-1;
    }
    foreach(var obj in nearby){
     score=Math.Min(score,Clearance(q,new Point(obj.X,obj.Y),variant.Width,variant.Height,obj.Width,obj.Height));
     if(score<=best)break;
    }
    if(score>best){chosen=q;best=score;}
    if(best>=1.05)break;
   }
   marks.Add(new AreaMark{Position=chosen,Variant=variant});
  }
  previewValid=true;
 }
 void StampArea(Point pt){
  PlanArea(pt);if(!previewValid)return;
  if(freeErase){
   double limit=activeBrush.Radius*activeBrush.Radius;
   var victims=new HashSet<Item>(scene.Items.Where(i=>i.Layer==activeBrush.Layer&&i.PaintedBy==activeBrush.Id&&Separation(pt,new Point(i.X,i.Y))<=limit));
   if(victims.Count>0){
    foreach(var child in scene.Items)if(child.Parent!=null&&victims.Contains(child.Parent))child.SetParent(null);
    scene.Items.RemoveAll(victims.Contains);strokeModified=true;
   }
  }else{
   var batch=marks.Select(m=>m.Variant.Create(p,activeBrush,m.Position.X,m.Position.Y)).ToArray();
   scene.Items.AddRange(batch);strokeModified=true;
  }
  sequence++;previewValid=false;PlanArea(pt);view.Invalidate();
 }
 void AreaOverlay(Graphics g){
  if(!previewValid||!AreaMode)return;
  var state=g.Save();g.ResetTransform();g.ResetClip();g.SmoothingMode=SmoothingMode.AntiAlias;
  var viewport=Viewport();PointF center=viewport.Screen(areaCenter);float r=activeBrush.Radius*viewport.K;
  var color=freeStroke&&freeErase?Color.Salmon:Color.FromArgb(129,246,214);
  using(var fill=new SolidBrush(Color.FromArgb(35,color)))
  using(var shadow=new Pen(Color.FromArgb(185,8,21,30),4))
  using(var edge=new Pen(color,1.8f)){
   g.FillEllipse(fill,center.X-r,center.Y-r,2*r,2*r);
   g.DrawEllipse(shadow,center.X-r,center.Y-r,2*r,2*r);
   g.DrawEllipse(edge,center.X-r,center.Y-r,2*r,2*r);
   foreach(var m in marks){
    var pt=viewport.Screen(m.Position);
    foreach(var pen in new[]{shadow,edge}){
     g.DrawLine(pen,pt.X-5,pt.Y-5,pt.X+5,pt.Y+5);
     g.DrawLine(pen,pt.X+5,pt.Y-5,pt.X-5,pt.Y+5);
    }
   }
  }
  g.Restore(state);
 }
}
