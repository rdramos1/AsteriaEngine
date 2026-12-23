using System;
using System.Linq;
using System.Drawing;
using System.ComponentModel;
using System.Xml.Serialization;
namespace Asteria {
 public enum CanvasScale { Fit, MatchWidthOrHeight, ConstantPixels, Fill }
 public sealed partial class Widget {
  [Browsable(false)] public string Id=Guid.NewGuid().ToString("N");
  [Browsable(false)] public string ParentId="";
  public int Left{get;set;} public int Right{get;set;}
  public int Top{get;set;} public int Bottom{get;set;}
  float px=-1,py=-1;
  public float PivotX{get{return px;}set{px=Pivot(value);}}
  public float PivotY{get{return py;}set{py=Pivot(value);}}
  static float Pivot(float value){return value<0||float.IsNaN(value)?-1:Math.Min(1,value);}
  internal bool StretchX{get{return (int)Anchor>=9&&(int)Anchor<=11||Anchor==Anchor2D.StretchAll;}}
  internal bool StretchY{get{return (int)Anchor>=12;}}
  internal float AX{get{return StretchX?.5f:((int)Anchor%3)*.5f;}}
  internal float AY{get{return StretchY?.5f:(StretchX?(int)Anchor-9:(int)Anchor/3)*.5f;}}
  internal float PX{get{return px<0?AX:px;}}internal float PY{get{return py<0?AY:py;}}
  internal RectangleF Rect(RectangleF parent,float k){
   float w=StretchX?parent.Width-k*Left-k*Right:Width*k;
   float h=StretchY?parent.Height-k*Top-k*Bottom:Height*k;
   w=Math.Max(k,w);h=Math.Max(k,h);
   return new RectangleF(parent.X+(StretchX?Left*k:parent.Width*AX+X*k-w*PX),
    parent.Y+(StretchY?Top*k:parent.Height*AY+Y*k-h*PY),w,h);
  }
 }
 public sealed partial class Canvas2D {
  int rw=960,rh=540;float match=.5f;
  public int ReferenceWidth{get{return rw;}set{rw=Math.Max(1,Math.Min(16384,value));}}
  public int ReferenceHeight{get{return rh;}set{rh=Math.Max(1,Math.Min(16384,value));}}
  public float Match{get{return match;}set{match=float.IsNaN(value)?.5f:Math.Max(0,Math.Min(1,value));}}
  public CanvasScale ScaleMode{get;set;}
  public float Scale(Size size){
   float x=Math.Max(1,size.Width)/(float)rw,y=Math.Max(1,size.Height)/(float)rh;
   if(ScaleMode==CanvasScale.ConstantPixels)return 1;
   if(ScaleMode==CanvasScale.Fill)return Math.Max(x,y);
   if(ScaleMode==CanvasScale.MatchWidthOrHeight)return (float)(Math.Pow(x,1-match)*Math.Pow(y,match));
   return Math.Min(x,y);
  }
  public Widget ParentOf(Widget w){return w==null||string.IsNullOrEmpty(w.ParentId)?null:Widgets.Find(a=>a.Id==w.ParentId);}
  public int Depth(Widget w){
   int depth=0;while((w=ParentOf(w))!=null)if(++depth>64)throw new InvalidOperationException("Canvas cycle or depth above 64.");
   return depth;
  }
  public void SetParent(Widget child,Widget parent){
   if(!Widgets.Contains(child)||parent!=null&&!Widgets.Contains(parent))throw new ArgumentException("Unknown widget.");
   string prior=child.ParentId;child.ParentId=parent==null?"":parent.Id;
   try{foreach(var w in Widgets)Depth(w);}catch{child.ParentId=prior;throw;}
   var order=Ordered().ToArray();Widgets.Clear();Widgets.AddRange(order);
  }
  public System.Collections.Generic.IEnumerable<Widget> Ordered(string parentId=""){
   foreach(var w in Widgets.Where(a=>(a.ParentId??"")==parentId)){
    yield return w;
    if(!string.IsNullOrEmpty(w.Id))foreach(var child in Ordered(w.Id))yield return child;
   }
  }
  public bool IsVisible(Widget w){
   int n=0;
   while(w!=null){
    if(++n>65||!w.Visible||!string.IsNullOrEmpty(w.Menu)&&w.Menu!=Menu)return false;
    w=ParentOf(w);
   }
   return true;
  }
  public RectangleF Bounds(Widget w,Size size){
   return Resolve(w,size,Scale(size),0);
  }
  RectangleF Resolve(Widget w,Size size,float k,int depth){
   if(depth>64)throw new InvalidOperationException("Canvas hierarchy too deep.");
   if(w==null)return new RectangleF(Point.Empty,size);
   return w.Rect(Resolve(ParentOf(w),size,k,depth+1),k);
  }
 }
}
