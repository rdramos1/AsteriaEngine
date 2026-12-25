using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;

// The editor redraws on every movement of the mouse. With thousands of objects in view, the picture is kept
// in blocks and only the blocks whose content changed are drawn again.
internal sealed partial class SceneRenderer {
 const int BlockSize=512,BusyView=500;
 sealed class ViewBlock{internal Bitmap Image;internal long Content;internal int Used;}
 readonly Dictionary<long,ViewBlock> blocks=new Dictionary<long,ViewBlock>();
 float blockZoom;Scene blockScene;int blockTurn;
 internal int BlocksDrawn;internal bool BlocksEnabled=true;
 FarView far;internal bool Doubt=true,Busy;
 internal void ClearFar(){if(far!=null)far.Dispose();far=null;}
 internal void ClearBlocks(){foreach(var b in blocks.Values)b.Image.Dispose();blocks.Clear();blockScene=null;}
 static long Mix(long h,long v){unchecked{h=(h^v)*1099511628211L;return h^(h>>29);}}
 static long Mix(long h,object o){return Mix(h,o==null?0:o.GetHashCode());}
 bool DrawBlocks(Graphics g,Projection v,List<TilePlane> maps){
  if(!BlocksEnabled||run!=null||cameraMiniature)return false;
  if(v.K<=1){
   double seenTiles=0;foreach(var m in maps)seenTiles+=Math.Min((double)m.Cells.Count,(v.Clip.Width/m.Size)*(double)(v.Clip.Height/m.Size));
   if(current.Items.Count+seenTiles<BusyView){if(far!=null){far.Dispose();far=null;}return false;}
   if(blocks.Count>0)ClearBlocks();
   if(far==null)far=new FarView();if(Doubt){far.Doubt=true;Doubt=false;}far.Busy=Busy;
   var state0=g.Save();
   try{g.ResetTransform();g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.None;far.Draw(g,v,current,p,mediaById,(int)Math.Ceiling(v.HalfX*2),(int)Math.Ceiling(v.HalfY*2));}
   finally{g.Restore(state0);}
   BlocksDrawn+=far.Drawn;drawnCount=current.Items.Count;culledCount=0;cellsDrawn=far.Tilecount;return true;
  }
  // Cheap estimate first: small views do not need this.
  long tiles=0;foreach(var m in maps){double wide=v.Clip.Width/m.Size,high=v.Clip.Height/m.Size;tiles+=(long)Math.Min(m.Cells.Count,wide*high);}
  if(current.Items.Count+tiles<BusyView){if(blocks.Count>0)ClearBlocks();return false;}
  var seen=Visible(v).ToList();if(seen.Count+tiles<BusyView){culledCount=0;return false;}
  if(blockScene!=current||blockZoom!=v.K){ClearBlocks();blockScene=current;blockZoom=v.K;}
  blockTurn++;
  double left=Math.Round(v.HalfX-(double)v.Cx*v.K),top=Math.Round(v.HalfY-(double)v.Cy*v.K);
  double sx=(v.Clip.Left-v.Cx)*v.K+v.HalfX,sy=(v.Clip.Top-v.Cy)*v.K+v.HalfY,ex=(v.Clip.Right-v.Cx)*v.K+v.HalfX,ey=(v.Clip.Bottom-v.Cy)*v.K+v.HalfY;
  int x0=(int)Math.Floor((sx-left)/BlockSize),y0=(int)Math.Floor((sy-top)/BlockSize),x1=(int)Math.Floor((ex-left)/BlockSize),y1=(int)Math.Floor((ey-top)/BlockSize);
  int wideCount=x1-x0+1,highCount=y1-y0+1;if(wideCount<1||highCount<1||wideCount*highCount>400)return false;
  var inside=new List<Item>[wideCount*highCount];for(int i=0;i<inside.Length;i++)inside[i]=new List<Item>();
  double step=BlockSize/(double)v.K;int shown=0;
  foreach(var o in seen){
   double r=(o.Rotation==0?o.Width*.5:(o.Width+o.Height)*.5)+2/v.K,q=(o.Rotation==0?o.Height*.5:(o.Width+o.Height)*.5)+2/v.K;
   int a=Math.Max(x0,(int)Math.Floor((o.X-r)/step)),b=Math.Min(x1,(int)Math.Floor((o.X+r)/step)),c=Math.Max(y0,(int)Math.Floor((o.Y-q)/step)),d=Math.Min(y1,(int)Math.Floor((o.Y+q)/step));
   for(int y=c;y<=d;y++)for(int x=a;x<=b;x++)inside[(y-y0)*wideCount+x-x0].Add(o);
   if(a<=b&&c<=d)shown++;
  }
  long common=Mix(1469598103934665603L,current.InfiniteWorld?1:W*8193L+H);common=Mix(common,current.Camera.PixelArt?1:0);
  foreach(var l in current.Layers){common=Mix(common,l.Number);common=Mix(common,l.Visible?l.Opacity+1:0);}
  var state=g.Save();
  try{
   g.ResetTransform();g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.None;
   int counted=0;
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
    var list=inside[(y-y0)*wideCount+x-x0];var area=new RectangleF((float)(x*step),(float)(y*step),(float)step,(float)step);
    long content=common;
    foreach(var o in list){
     content=Mix(content,((long)o.X<<32)^(uint)o.Y);content=Mix(content,((long)o.Width<<40)^((long)o.Height<<20)^((long)o.Rotation<<4)^(o.FlipX?1:0)^(o.FlipY?2:0));content=Mix(content,((long)o.Layer<<8)^o.Opacity);
     var frame=o.CurrentFrame;Asset art;if(frame==null||!mediaById.TryGetValue(frame.AssetId,out art))art=p.Assets[o.Art];content=Mix(content,art.Image);
     if(frame!=null)content=Mix(content,((long)frame.Column<<48)^((long)frame.Row<<32)^((long)frame.Columns<<16)^frame.Rows);
    }
    foreach(var map in maps){
     content=Mix(content,((long)map.Number<<16)^map.Size);
     foreach(var t in map.Area(area.Left-1,area.Top-1,area.Right+1,area.Bottom+1)){content=Mix(content,((long)t.X<<32)^(uint)t.Y);content=Mix(content,mediaById[t.Image].Image);content=Mix(content,((long)t.Column<<40)^((long)t.Row<<24)^((long)t.Columns<<14)^((long)t.Rows<<4)^t.Turns);counted++;}
    }
    ViewBlock block;long key=((long)x<<32)|(uint)y;
    if(!blocks.TryGetValue(key,out block))blocks.Add(key,block=new ViewBlock{Image=new Bitmap(BlockSize,BlockSize,PixelFormat.Format32bppPArgb),Content=~content});
    if(block.Content!=content){
     var part=v;part.Cx=area.Left;part.Cy=area.Top;
     // A tiny shift keeps the rounding equal on both sides of a border.
     part.HalfX=part.HalfY=.013f;part.Clip=new RectangleF(area.Left-1/v.K,area.Top-1/v.K,area.Width+2/v.K,area.Height+2/v.K);
     if(!current.InfiniteWorld)part.Clip=RectangleF.Intersect(part.Clip,new RectangleF(0,0,W,H));
     using(var canvas=Graphics.FromImage(block.Image)){
      canvas.Clear(Color.DarkSlateGray);
      if(part.Clip.Width>0&&part.Clip.Height>0){
       canvas.TranslateTransform(part.HalfX,part.HalfY);canvas.ScaleTransform(part.K,part.K);canvas.TranslateTransform(-part.Cx,-part.Cy);canvas.SmoothingMode=SmoothingMode.AntiAlias;
       DrawLayers(canvas,part,list,maps);
      }
     }
     block.Content=content;BlocksDrawn++;
    }
    block.Used=blockTurn;g.DrawImageUnscaled(block.Image,(int)(left+x*BlockSize),(int)(top+y*BlockSize));
   }
   drawnCount=shown;cellsDrawn=counted;culledCount=current.Items.Count-shown;
  }finally{g.Restore(state);}
  if(blocks.Count>wideCount*highCount+24)foreach(var old in blocks.Where(b=>b.Value.Used!=blockTurn).OrderBy(b=>b.Value.Used).Take(blocks.Count-wideCount*highCount-24).ToArray()){old.Value.Image.Dispose();blocks.Remove(old.Key);}
  return true;
 }
}
