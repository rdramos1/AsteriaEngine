using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;

partial class Studio {
 Item origin;
 int sx,sy;
 Point startMouse;
 PointF Corner(Item o,int u,int v){
  double a=o.Rotation*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
  return new PointF(o.X+(float)((u*o.Width*c-v*o.Height*s)/2),o.Y+(float)((u*o.Width*s+v*o.Height*c)/2));
 }
 Point ScreenPoint(PointF q){return Point.Round(Viewport().Screen(q));}
 bool HandleAt(Point pt){
  if(!CanMoveSelection()||run!=null)return false;
  double best=100;
  foreach(int u in new[]{-1,1})foreach(int v in new[]{-1,1}){
   var q=ScreenPoint(Corner(pick,u,v));double dx=pt.X-q.X,dy=pt.Y-q.Y,d=dx*dx+dy*dy;
   if(d<best){sx=u;sy=v;best=d;}
  }
  return best<100;
 }
 void ResizeObject(Point pt){
  double a=origin.Rotation*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
  double dx=(pt.X-startMouse.X)/Zoom,dy=(pt.Y-startMouse.Y)/Zoom;
  int unit=snap?20:1;
  int w=Math.Max(1,Math.Min(8192,(int)Math.Round((origin.Width+sx*(dx*c+dy*s))/unit)*unit));
  int h=Math.Max(1,Math.Min(8192,(int)Math.Round((origin.Height+sy*(dy*c-dx*s))/unit)*unit));
  double dw=sx*(w-origin.Width)*.5,dh=sy*(h-origin.Height)*.5;
  pick.X=Math.Max(scene.InfiniteWorld?-8388608:0,Math.Min(scene.InfiniteWorld?8388608:W,(int)Math.Round(origin.X+dw*c-dh*s)));
  pick.Y=Math.Max(scene.InfiniteWorld?-8388608:0,Math.Min(scene.InfiniteWorld?8388608:H,(int)Math.Round(origin.Y+dw*s+dh*c)));
  pick.Width=w;pick.Height=h;Sync();Changed();
  Message(pick.Name+"   •   "+w+" × "+h+" px    •    X "+pick.X+"   Y "+pick.Y);
 }
 void EndDrag(){bool moved=drag||rotating||origin!=null;FinishSelect();FinishGroup();EndRect();FinishFree();EndStroke();panning=false;rotating=false;drag=false;origin=null;view.Capture=false;Sync();settled=moved;FlushEdit();settled=false;}
}







