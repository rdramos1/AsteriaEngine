using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

internal sealed partial class SceneRenderer:IDisposable {
 internal Project p;
 internal Scene current;
 internal List<Item> run;
 internal bool cameraMiniature;
 internal Dictionary<string,Asset> mediaById;
 internal int drawnCount,culledCount,cellsDrawn;
 int W{get{return current.Width;}}
 int H{get{return current.Height;}}
 readonly Dictionary<int,ImageAttributes> alphaCache=new Dictionary<int,ImageAttributes>();
 internal Asteria.RenderOptions Options;
 internal string Backend="GDI+";
 internal int Batches;
 Gpu2D gpu;
 string failed;
 bool RenderGpu(Graphics g,Projection projection){
  if(run==null||Options==null||!Options.OpenGL){Backend="GDI+";return false;}
  string shader=Options.Shader??"return color;";
  if(failed==shader)return false;
  try{
   if(gpu!=null&&gpu.Shader!=shader){gpu.Dispose();gpu=null;}
   if(gpu==null)gpu=new Gpu2D(shader);
   var image=gpu.Draw(this,projection,Options);
   var state=g.Save();try{g.ResetTransform();g.DrawImageUnscaled(image,0,0);}finally{g.Restore(state);}
   Backend="OpenGL "+gpu.Device;Batches=gpu.Calls;return true;
  }catch(Exception e){
   if(gpu!=null)gpu.Dispose();gpu=null;failed=shader;Backend="GDI+ • "+e.Message;Batches=0;return false;
  }
 }
 // Share cached, aligned sprite scales. Fractional runtime placement uses the original transform.
 bool AlignedScale(Item o,Projection v,float x,float y){
  return !current.Camera.PixelArt&&o.Clips.Count==0&&v.K>=2&&v.K==(int)v.K&&
   v.K*(x-o.Width*.5f-v.Cx)%1==0&&v.K*(y-o.Height*.5f-v.Cy)%1==0&&v.HalfX%1==0&&v.HalfY%1==0;
 }
 readonly Dictionary<Tuple<Bitmap,Rectangle,int,int>,Bitmap> previews=new Dictionary<Tuple<Bitmap,Rectangle,int,int>,Bitmap>();
 int previewPixels;
 internal void ClearPreviews(){
  foreach(var b in previews.Values)b.Dispose();
  previews.Clear();previewPixels=0;
 }
 bool PreviewSprite(Graphics g,Item item,Projection v,float x,float y){
  int w=(int)Math.Round(item.Width*v.K),h=(int)Math.Round(item.Height*v.K);
  if(w<2||h<2||(long)w*h>1048576)return false;
  var frame=item.CurrentFrame;
  Asset art;
  if(frame==null||!mediaById.TryGetValue(frame.AssetId,out art))art=p.Assets[item.Art];
  var image=art.Image;
  var region=frame==null?new Rectangle(Point.Empty,image.Size):frame.Region(image);
  if(region.Width<1||region.Height<1)return false;
  var key=Tuple.Create(image,region,w,h);
  Bitmap scaled;
  if(!previews.TryGetValue(key,out scaled)){
   if(previewPixels+w*h>4194304||previews.Count>=256)ClearPreviews();
   scaled=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
   using(var canvas=Graphics.FromImage(scaled)){
    if(frame!=null){canvas.InterpolationMode=InterpolationMode.NearestNeighbor;canvas.PixelOffsetMode=PixelOffsetMode.Half;}
    canvas.DrawImage(image,new Rectangle(0,0,w,h),region,GraphicsUnit.Pixel);
   }
   previews.Add(key,scaled);previewPixels+=w*h;
  }
  var pt=v.Screen(new PointF(x,y));var state=g.Save();
  try{g.ResetTransform();g.DrawImageUnscaled(scaled,(int)Math.Round(pt.X-w*.5),(int)Math.Round(pt.Y-h*.5));}
  finally{g.Restore(state);}
  return true;
 }
 public void Dispose(){ClearPreviews();ClearBlocks();ClearFar();if(gpu!=null)gpu.Dispose();foreach(var item in alphaCache.Values)item.Dispose();alphaCache.Clear();}
 void DrawFrame(Graphics g,Item item,int opacity,RectangleF visible,float cx,float cy){
  var frame=item.CurrentFrame;
  Asset art;
  if(frame==null||!mediaById.TryGetValue(frame.AssetId,out art))art=p.Assets[item.Art];
  var image=art.Image;
  var region=frame==null?new Rectangle(0,0,image.Width,image.Height):frame.Region(image);
  if(region.Width<1||region.Height<1)return;
  if(item.FlipX||item.FlipY)g.ScaleTransform(item.FlipX?-1:1,item.FlipY?-1:1);
  g.TranslateTransform(-item.Width/2f,-item.Height/2f);
  var box=new Rectangle(0,0,item.Width,item.Height);
  if(frame!=null&&frame.Columns*frame.Rows>1){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
  }
  // Clip large backgrounds before GDI+ rasterization at high zoom.
  if(item.Rotation==0&&!item.FlipX&&!item.FlipY&&box.Width==region.Width&&box.Height==region.Height&&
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
  float radius=(obj.Width+obj.Height)*.5f;
  float rx=obj.Rotation==0?obj.Width*.5f+1/projection.K:radius,ry=obj.Rotation==0?obj.Height*.5f+1/projection.K:radius;
  if(x+rx<projection.Clip.Left||x-rx>projection.Clip.Right||y+ry<projection.Clip.Top||y-ry>projection.Clip.Bottom){
   culledCount++;return;
  }
  if((run==null||AlignedScale(obj,projection,x,y))&&!cameraMiniature&&projection.K!=1&&obj.Rotation==0&&!obj.FlipX&&!obj.FlipY&&obj.Opacity==100
     &&(layer==null||layer.Opacity==100)&&PreviewSprite(g,obj,projection,x,y)){drawnCount++;return;}
  if(obj.Rotation==0&&!obj.FlipX&&!obj.FlipY&&obj.Opacity==100&&(layer==null||layer.Opacity==100)
     &&projection.K==1&&obj.Clips.Count==0&&obj.Width%2==0&&obj.Height%2==0&&x==(int)x&&y==(int)y){
   // A chosen content can use another image than the main one.
   var frame=obj.CurrentFrame;Asset art=p.Assets[obj.Art];bool whole=frame==null||frame.Columns*frame.Rows==1&&mediaById.TryGetValue(frame.AssetId,out art);
   var bitmap=whole?art.Image:null;
   if(bitmap!=null&&bitmap.Width==obj.Width&&bitmap.Height==obj.Height){
    g.DrawImageUnscaled(bitmap,(int)x-obj.Width/2,(int)y-obj.Height/2);
    drawnCount++;return;
   }
  }
  var state=g.Save();
  g.TranslateTransform(x,y);g.RotateTransform(obj.Rotation);
  DrawFrame(g,obj,(layer==null?100:layer.Opacity)*Math.Max(0,Math.Min(100,obj.Opacity))/100,projection.Clip,x,y);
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
   // Round each shared edge once to avoid seams at fractional zoom.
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
 // Stable ordering within layers. Scripts can change layers at any time.
 Item[] renderInput=new Item[0],renderOrder=new Item[0];
 int[] renderKeys=new int[0];
 // A scene has few layers, so the objects are dealt to them in one pass and keep their order.
 static Item[] ByLayer(Item[] objects,int[] layers){
  var starts=new SortedDictionary<int,int>();int last=0,count=0;
  for(int i=0;i<layers.Length;i++){
   if(i!=0&&layers[i]==last){count++;continue;}
   if(count!=0){int sum;starts.TryGetValue(last,out sum);starts[last]=sum+count;}
   last=layers[i];count=1;
  }
  if(count!=0){int sum;starts.TryGetValue(last,out sum);starts[last]=sum+count;}
  if(starts.Count<2)return objects;
  var next=new Dictionary<int,int>();int at=0;foreach(var layer in starts){next[layer.Key]=at;at+=layer.Value;}
  var result=new Item[objects.Length];
  for(int i=0;i<layers.Length;i++){int place=next[layers[i]];result[place]=objects[i];next[layers[i]]=place+1;}
  return result;
 }
 internal Item[] OrderForDisplay(List<Item> objects){
  bool invalid=objects.Count!=renderInput.Length;
  if(!invalid)for(int i=0;i<objects.Count;i++){
   if(objects[i]!=renderInput[i]||objects[i].Layer!=renderKeys[i]){invalid=true;break;}
  }
  if(invalid){
   renderInput=objects.ToArray();renderKeys=objects.Select(o=>o.Layer).ToArray();
   renderOrder=ByLayer(renderInput,renderKeys);
  }
  return renderOrder;
 }
 internal void RenderLayers(Graphics g,Projection projection){
  cellsDrawn=0;if(RenderGpu(g,projection))return;
  var maps=current.Maps.Count<2?current.Maps:current.Maps.OrderBy(m=>m.Number).ToList();
  if(!DrawBlocks(g,projection,maps))DrawLayers(g,projection,Visible(projection),maps);
 }
 void DrawLayers(Graphics g,Projection projection,IEnumerable<Item> objects,List<TilePlane> maps){
  int index=0;Layer2D layer=null;int number=0;bool first=true;
  foreach(var o in objects){
   if(run!=null&&!o.ActiveInHierarchy)continue;
   if(first||number!=o.Layer){
    first=false;number=o.Layer;
    while(index<maps.Count&&maps[index].Number<=number)RenderMap(g,maps[index++],projection);
    layer=current.Layer(number);
   }
   DrawSprite(g,o,layer,projection);
  }
  while(index<maps.Count)RenderMap(g,maps[index++],projection);
 }
}
