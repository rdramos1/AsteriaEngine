using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

internal sealed class SceneRenderer:IDisposable {
 internal Project p;
 internal Scene current;
 internal List<Item> run;
 internal bool cameraMiniature;
 internal Dictionary<string,Asset> mediaById;
 internal int drawnCount,culledCount,cellsDrawn;
 int W{get{return current.Width;}}
 int H{get{return current.Height;}}
 readonly Dictionary<int,ImageAttributes> alphaCache=new Dictionary<int,ImageAttributes>();
 public void Dispose(){foreach(var item in alphaCache.Values)item.Dispose();alphaCache.Clear();}
 void DrawFrame(Graphics g,Item item,int opacity,RectangleF visible,float cx,float cy){
  var frame=item.CurrentFrame;
  Asset art;
  if(frame==null||!mediaById.TryGetValue(frame.AssetId,out art))art=p.Assets[item.Art];
  var image=art.Image;
  var region=frame==null?new Rectangle(0,0,image.Width,image.Height):frame.Region(image);
  if(region.Width<1||region.Height<1)return;
  if(item.FlipX||item.FlipY)g.ScaleTransform(item.FlipX?-1:1,item.FlipY?-1:1);
  g.TranslateTransform(-item.Largura/2f,-item.Altura/2f);
  var box=new Rectangle(0,0,item.Largura,item.Altura);
  if(frame!=null&&frame.Columns*frame.Rows>1){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
  }
  // Ao ampliar, não faça o GDI+ rasterizar um cenário inteiro de milhares de pixels fora do recorte.
  if(item.Grau==0&&!item.FlipX&&!item.FlipY&&box.Width==region.Width&&box.Height==region.Height&&
     (box.Width>visible.Width*1.2||box.Height>visible.Height*1.2)){
   int x0=Math.Max(0,(int)Math.Floor(visible.Left-cx+box.Width*.5)-2);
   int y0=Math.Max(0,(int)Math.Floor(visible.Top-cy+box.Height*.5)-2);
   int x1=Math.Min(box.Width,(int)Math.Ceiling(visible.Right-cx+box.Width*.5)+2);
   int y1=Math.Min(box.Height,(int)Math.Ceiling(visible.Bottom-cy+box.Height*.5)+2);
   if(x0>=x1||y0>=y1)return;
   box=Rectangle.FromLTRB(x0,y0,x1,y1);
   region=new Rectangle(region.X+x0,region.Y+y0,box.Width,box.Height);
  }
  g.DrawImage(image,box,region.X,region.Y,region.Width,region.Height,GraphicsUnit.Pixel,opacity<100?Alpha(opacity):null);
 }
 ImageAttributes Alpha(int pct){
  ImageAttributes attr;
  if(!alphaCache.TryGetValue(pct,out attr)){
   attr=new ImageAttributes();
   var matrix=new ColorMatrix();matrix.Matrix33=pct*.01f;
   attr.SetColorMatrix(matrix);alphaCache[pct]=attr;
  }
  return attr;
 }
 internal PointF LayerShift(Layer2D layer,Projection projection){
  if(layer==null||run==null&&!cameraMiniature)return PointF.Empty;
  return new PointF((projection.Cx-W*.5f)*(1-layer.ParallaxX*.01f),(projection.Cy-H*.5f)*(1-layer.ParallaxY*.01f));
 }
 void DrawSprite(Graphics g,Item obj,Layer2D layer,Projection projection){
  if(layer!=null&&(!layer.Visible||layer.Opacity==0)){culledCount++;return;}
  var shift=LayerShift(layer,projection);
  float x=obj.X+shift.X,y=obj.Y+shift.Y;
  float radius=(obj.Largura+obj.Altura)*.5f;
  if(x+radius<projection.Clip.Left||x-radius>projection.Clip.Right||y+radius<projection.Clip.Top||y-radius>projection.Clip.Bottom){
   culledCount++;return;
  }
  var state=g.Save();
  g.TranslateTransform(x,y);g.RotateTransform(obj.Grau);
  DrawFrame(g,obj,layer==null?100:layer.Opacity,projection.Clip,x,y);
  g.Restore(state);drawnCount++;
 }
 internal void RenderMap(Graphics g,TilePlane map,Projection projection){
  var layer=current.Layer(map.Number);
  if(layer!=null&&(!layer.Visible||layer.Opacity==0))return;
  var state=g.Save();var shift=LayerShift(layer,projection);
  g.ResetTransform();
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  var rect=projection.Clip;
  int n=map.Size;
  var alpha=layer==null||layer.Opacity==100?null:Alpha(layer.Opacity);
  foreach(var t in map.Area(rect.Left-shift.X,rect.Top-shift.Y,rect.Right-shift.X,rect.Bottom-shift.Y)){
   var image=mediaById[t.Image].Image;
   var src=t.Region(image);
   if(src.Width<1||src.Height<1)continue;
   // Um único arredondamento por borda compartilhada impede frestas com zoom fracionário.
   var a=projection.Screen(new PointF(t.X*n+shift.X,t.Y*n+shift.Y));
   var b=projection.Screen(new PointF((t.X+1)*n+shift.X,(t.Y+1)*n+shift.Y));
   var target=Rectangle.FromLTRB((int)Math.Round(a.X),(int)Math.Round(a.Y),(int)Math.Round(b.X),(int)Math.Round(b.Y));
   if(target.Width<=0||target.Height<=0)continue;
   GraphicsState rotation=null;
   if(t.Turns!=0){
    rotation=g.Save();
    g.TranslateTransform(t.Turns==3?target.Left:target.Right,t.Turns==1?target.Top:target.Bottom);
    g.RotateTransform(t.Turns*90);
    if(t.Turns%2==1)target=new Rectangle(0,0,target.Height,target.Width);
    else target.Location=Point.Empty;
   }
   g.DrawImage(image,target,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,alpha);
   if(rotation!=null)g.Restore(rotation);cellsDrawn++;
  }
  g.Restore(state);
 }
 // Ordem estável para objetos de uma mesma camada. Scripts podem mudar a camada a qualquer momento.
 Item[] renderInput=new Item[0],renderOrder=new Item[0];
 int[] renderKeys=new int[0];
 internal Item[] OrderForDisplay(List<Item> objects){
  bool invalid=objects.Count!=renderInput.Length;
  if(!invalid)for(int i=0;i<objects.Count;i++){
   if(objects[i]!=renderInput[i]||objects[i].Camada!=renderKeys[i]){invalid=true;break;}
  }
  if(invalid){
   renderInput=objects.ToArray();renderKeys=objects.Select(o=>o.Camada).ToArray();
   renderOrder=objects.OrderBy(o=>o.Camada).ToArray();
  }
  return renderOrder;
 }
 internal void RenderLayers(Graphics g,Projection projection){
  cellsDrawn=0;
  var maps=current.Maps.Count<2?current.Maps:current.Maps.OrderBy(m=>m.Number).ToList();
  int index=0;Layer2D layer=null;int number=0;bool first=true;
  foreach(var o in OrderForDisplay(run??current.Items)){
   if(first||number!=o.Camada){
    first=false;number=o.Camada;
    while(index<maps.Count&&maps[index].Number<=number)RenderMap(g,maps[index++],projection);
    layer=current.Layer(number);
   }
   DrawSprite(g,o,layer,projection);
  }
  while(index<maps.Count)RenderMap(g,maps[index++],projection);
 }
}
