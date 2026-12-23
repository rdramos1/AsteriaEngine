using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Reads the alpha channel once per picture to find animation strips and empty margins.
partial class Studio {
 sealed class AlphaMap {
  internal bool[] Used;internal int Width,Height,Frames=1;
  internal Dictionary<Rectangle,Rectangle> Tight=new Dictionary<Rectangle,Rectangle>();
 }
 static readonly ConditionalWeakTable<Bitmap,AlphaMap> alphaMaps=new ConditionalWeakTable<Bitmap,AlphaMap>();
 static AlphaMap AlphaOf(Bitmap image){
  AlphaMap map;if(alphaMaps.TryGetValue(image,out map))return map;
  map=new AlphaMap{Width=image.Width,Height=image.Height};
  if((long)image.Width*image.Height<=16777216){
   map.Used=new bool[image.Width*image.Height];
   var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
   try{
    var row=new byte[image.Width*4];
    for(int y=0;y<image.Height;y++){Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);for(int x=0;x<image.Width;x++)map.Used[y*image.Width+x]=row[4*x+3]>8;}
   }finally{image.UnlockBits(data);}
   map.Frames=CountFrames(map);
  }
  alphaMaps.Add(image,map);return map;
 }
 static int CountFrames(AlphaMap map){
  if(map.Width<map.Height*3/2)return 1;
  var filled=new int[map.Width+1];
  for(int x=0;x<map.Width;x++){bool any=false;for(int y=0;y<map.Height&&!any;y++)any=map.Used[y*map.Width+x];filled[x+1]=filled[x]+(any?1:0);}
  for(int n=Math.Min(32,map.Width/8);n>=2;n--){
   if(map.Width%n!=0)continue;int w=map.Width/n;
   // Frames of one strip are rarely much narrower than tall.
   if(w*3<map.Height)continue;
   bool ok=true;int min=int.MaxValue,max=0;
   for(int i=0;i<n&&ok;i++){
    int count=filled[(i+1)*w]-filled[i*w];min=Math.Min(min,count);max=Math.Max(max,count);
    ok=count>0&&filled[i*w+1]==filled[i*w]&&filled[(i+1)*w]==filled[(i+1)*w-1];
   }
   if(ok&&max<=min*3)return n;
  }
  return 1;
 }
 static int StripFrames(Bitmap image){return image==null?1:AlphaOf(image).Frames;}
 static Rectangle TightRegion(Bitmap image,Rectangle cell){
  var map=AlphaOf(image);if(map.Used==null)return cell;
  cell.Intersect(new Rectangle(0,0,map.Width,map.Height));if(cell.Width<1||cell.Height<1)return cell;
  Rectangle found;if(map.Tight.TryGetValue(cell,out found))return found;
  int l=cell.Right,r=-1,t=cell.Bottom,b=-1;
  for(int y=cell.Top;y<cell.Bottom;y++)for(int x=cell.Left;x<cell.Right;x++)if(map.Used[y*map.Width+x]){l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(t,y);b=y;}
  found=r<0?cell:Rectangle.FromLTRB(l,t,r+1,b+1);map.Tight[cell]=found;return found;
 }
 static Rectangle ThumbRegion(Bitmap image){return TightRegion(image,new Rectangle(0,0,image.Width/StripFrames(image),image.Height));}
 SpriteClip StripClip(Asset image,string name){
  int n=StripFrames(image.Image);var clip=new SpriteClip{Name=name};
  for(int i=0;i<n;i++)clip.Frames.Add(new SpriteFrame{AssetId=image.ResourceId,Columns=n,Column=i,Duration=100});return clip;
 }
}
