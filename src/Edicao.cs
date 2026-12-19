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
  double a=o.Grau*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
  return new PointF(o.X+(float)((u*o.Largura*c-v*o.Altura*s)/2),o.Y+(float)((u*o.Largura*s+v*o.Altura*c)/2));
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
  double a=origin.Grau*Math.PI/180,c=Math.Cos(a),s=Math.Sin(a);
  double dx=(pt.X-startMouse.X)/Zoom,dy=(pt.Y-startMouse.Y)/Zoom;
  int unit=snap?20:1;
  int w=Math.Max(1,Math.Min(8192,(int)Math.Round((origin.Largura+sx*(dx*c+dy*s))/unit)*unit));
  int h=Math.Max(1,Math.Min(8192,(int)Math.Round((origin.Altura+sy*(dy*c-dx*s))/unit)*unit));
  double dw=sx*(w-origin.Largura)*.5,dh=sy*(h-origin.Altura)*.5;
  pick.X=Math.Max(0,Math.Min(W,(int)Math.Round(origin.X+dw*c-dh*s)));
  pick.Y=Math.Max(0,Math.Min(H,(int)Math.Round(origin.Y+dw*s+dh*c)));
  pick.Largura=w;pick.Altura=h;Sync();Changed();
  Message(pick.Nome+"   •   "+w+" × "+h+" px    •    X "+pick.X+"   Y "+pick.Y);
 }
 void EndDrag(){EndStroke();panning=false;rotating=false;drag=false;origin=null;view.Capture=false;Sync();FlushEdit();}
}







