using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Xml.Serialization;
using System.ComponentModel;

public enum BrushPivot { Legacy,Center,BottomCenter,TopCenter,Custom }
public partial class Scene {
 public void SetYSorting(int number,bool enabled){
  var l=Layer(number);
  if(l==null){l=new Layer2D{Number=number};Layers.Add(l);}
  l.YSorting=enabled;
 }
 internal IEnumerable<Item> SortByLayer(IEnumerable<Item> source){
  var sorted=new HashSet<int>(Layers.Where(l=>l.YSorting).Select(l=>l.Number));
  return source.OrderBy(o=>o.Layer).ThenBy(o=>sorted.Contains(o.Layer)?o.SortY:0f);
 }
}
public partial class Item{
 public bool HasBrushPivot;
 public float BrushPivotX=.5f,BrushPivotY=.5f;
 public int OccupancyRadius;
 internal PointF PivotOffset(){
  float x=(BrushPivotX-.5f)*Width*(FlipX?-1:1),y=(BrushPivotY-.5f)*Height*(FlipY?-1:1);
  if(Rotation==0)return new PointF(x,y);
  double a=Rotation*Math.PI/180;
  return new PointF((float)(x*Math.Cos(a)-y*Math.Sin(a)),(float)(x*Math.Sin(a)+y*Math.Cos(a)));
 }
 [XmlIgnore]public PointF PlacementPoint{get{
  var v=HasBrushPivot?PivotOffset():PointF.Empty;return new PointF(X+v.X,Y+v.Y);
 }}
 [XmlIgnore]public float SortY{get{return HasBrushPivot?PlacementPoint.Y:Y+Height*.5f;}}
}
public sealed partial class SceneBrush{
 int distance,density=100;
 public bool PreventOverlap{get;set;}
 public int MinimumDistance{get{return distance;}set{distance=Math.Max(0,Math.Min(4096,value));}}
 public int Density{get{return density;}set{density=Math.Max(0,Math.Min(100,value));}}
 public double Probability(BrushVariant v){
  if(!Variants.Contains(v))return 0;
  double total=Variants.Sum(a=>(double)Math.Max(0,a.Weight));
  return total==0?0:Math.Max(v.Weight,0)/total;
 }
}
public sealed partial class BrushVariant{
 int radius=12;
 public int OccupancyRadius{get{return radius;}set{radius=Math.Min(2048,Math.Max(0,value));}}
 public BrushPivot Pivot{get;set;}
 public bool IgnoreTransparentMargins{get;set;}
 float px=.5f,py=1;
 public float PivotX{get{return px;}set{px=Unit(value);}}
 public float PivotY{get{return py;}set{py=Unit(value);}}
 static float Unit(float n){return float.IsNaN(n)?.5f:Math.Max(0,Math.Min(1,n));}
 static readonly ConditionalWeakTable<Bitmap,Dictionary<Rectangle,Rectangle>> boundsCache=new ConditionalWeakTable<Bitmap,Dictionary<Rectangle,Rectangle>>();
 static Rectangle AlphaBounds(Bitmap bmp,Rectangle cell){
  var cache=boundsCache.GetOrCreateValue(bmp);
  lock(cache){
   Rectangle result;if(cache.TryGetValue(cell,out result))return result;
   int left=cell.Width,right=-1,top=cell.Height,bottom=-1;
   var data=bmp.LockBits(cell,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
   try{
    var row=new byte[cell.Width*4];
    for(int y=0;y<cell.Height;y++){
     Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
     for(int x=0;x<cell.Width;x++)if(row[4*x+3]!=0){
      left=Math.Min(x,left);right=Math.Max(x,right);top=Math.Min(y,top);bottom=y;
     }
    }
   }finally{bmp.UnlockBits(data);}
   result=right<0?cell:Rectangle.FromLTRB(left+cell.X,top+cell.Y,right+cell.X+1,bottom+cell.Y+1);
   if(cache.Count>=1024)cache.Clear();
   cache[cell]=result;return result;
  }
 }
 public RectangleF PivotRegion(Bitmap image){
  if(!IgnoreTransparentMargins||image==null)return new RectangleF(0,0,1,1);
  var cell=Cell().Region(image);if(cell.Width<=0||cell.Height<=0)return new RectangleF(0,0,1,1);
  var bounds=AlphaBounds(image,cell);
  return new RectangleF((bounds.X-cell.X)/(float)cell.Width,(bounds.Y-cell.Y)/(float)cell.Height,bounds.Width/(float)cell.Width,bounds.Height/(float)cell.Height);
 }
 public PointF NormalizedPivot(Bitmap image){
  if(Pivot==BrushPivot.Legacy&&!IgnoreTransparentMargins)return new PointF(.5f,.5f);
  var rect=PivotRegion(image);
  float x=Pivot==BrushPivot.Custom?PivotX:.5f;
  float y=Pivot==BrushPivot.Custom?PivotY:Pivot==BrushPivot.TopCenter?0:Pivot==BrushPivot.BottomCenter?1:.5f;
  return new PointF(rect.X+rect.Width*x,rect.Y+rect.Height*y);
 }
 void ApplyPlacement(Project project,Item item,int x,int y){
  item.OccupancyRadius=OccupancyRadius;
  if(Pivot==BrushPivot.Legacy&&!IgnoreTransparentMargins)return;
  var point=NormalizedPivot(IgnoreTransparentMargins?project.Assets[item.Art].Image:null);
  item.HasBrushPivot=true;item.BrushPivotX=point.X;item.BrushPivotY=point.Y;
  var delta=item.PivotOffset();
  item.SetWorld(x-(int)Math.Round(delta.X),y-(int)Math.Round(delta.Y));
 }
}
