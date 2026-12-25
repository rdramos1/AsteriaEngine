using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

// Zoomed out, the editor shows hundreds of thousands of tiles and objects at the same time. GDI+ draws them one by
// one, on one core. This view mixes the pixels itself, on every core, and only where something changed.
internal sealed class FarView:IDisposable {
 const int Size=512,Group=32;
 internal sealed class Raster{internal int W,H;internal int[] Pixels;internal bool Solid;}
 // One way of cutting a picture. Knows its reduced versions at the current zoom.
 sealed class Look {
  internal Bitmap Image;internal Rectangle Area;internal int Turns;internal bool FlipX,FlipY;
  internal readonly ConcurrentDictionary<long,Raster> Rasters=new ConcurrentDictionary<long,Raster>();
 }
 struct LookKey:IEquatable<LookKey>{
  internal string Image;internal int Column,Row,Columns,Rows,More;
  public bool Equals(LookKey k){return k.Column==Column&&k.Row==Row&&k.Columns==Columns&&k.Rows==Rows&&k.More==More&&k.Image==Image;}
  public override int GetHashCode(){unchecked{return ((((Image==null?0:Image.GetHashCode())*31+Column)*31+Row)*31+Columns*7+Rows)*31+More;}}
  public override bool Equals(object o){return o is LookKey&&Equals((LookKey)o);}
 }
 struct Entry {
  internal Item Who;internal int X,Y,W,H,Turn,Layer,Opacity,Art,Flips;internal string Clip,Sprite;internal Look Look;internal float Sort;
  internal bool Same(ref Entry e){return X==e.X&&Y==e.Y&&W==e.W&&H==e.H&&Turn==e.Turn&&Layer==e.Layer&&Opacity==e.Opacity&&Art==e.Art&&Flips==e.Flips&&(object)Clip==e.Clip&&(object)Sprite==e.Sprite;}
 }
 sealed class Tiles{internal long Hash,Next;internal int Count,NextCount;internal int[] X=new int[0],Y=new int[0];internal Look[] Looks=new Look[0];}
 sealed class Ground{internal TilePlane Map;internal List<TileCell> Cells;internal int Version=-1,Count=-1,Size;internal readonly Dictionary<long,Tiles> Groups=new Dictionary<long,Tiles>(CellHash.Instance);}
 sealed class Block{
  internal Bitmap Image;internal int[] Pixels;internal int Used,X0,Y0,X1=Size,Y1=Size;internal List<int> Inside;
  internal bool Dirty{get{return X1>X0;}}
  internal void All(){X0=Y0=0;X1=Y1=Size;}
  internal void Add(int x0,int y0,int x1,int y1){
   x0=Math.Max(0,x0);y0=Math.Max(0,y0);x1=Math.Min(Size,x1);y1=Math.Min(Size,y1);if(x0>=x1||y0>=y1)return;
   if(!Dirty){X0=x0;Y0=y0;X1=x1;Y1=y1;}else{X0=Math.Min(X0,x0);Y0=Math.Min(Y0,y0);X1=Math.Max(X1,x1);Y1=Math.Max(Y1,y1);}
  }
 }

 readonly Dictionary<LookKey,Look> looks=new Dictionary<LookKey,Look>();
 readonly Dictionary<Bitmap,int[]> sources=new Dictionary<Bitmap,int[]>();
 readonly Dictionary<long,Block> blocks=new Dictionary<long,Block>(CellHash.Instance);
 readonly List<Ground> grounds=new List<Ground>();
 Entry[] entries=new Entry[0];int count;int[] order=new int[0];
 Scene scene;Project project;float zoom;long settings,pictures;int turn;DateTime verified;
 internal bool Doubt=true,Busy;internal int Drawn,Tilecount;
 public void Dispose(){Clear();}
 internal void Clear(){
  foreach(var b in blocks.Values)b.Image.Dispose();blocks.Clear();looks.Clear();sources.Clear();imageHeights.Clear();grounds.Clear();entries=new Entry[0];count=0;order=new int[0];scene=null;project=null;
 }
 static long Mix(long h,long v){unchecked{h=(h^v)*1099511628211L;return h^(h>>29);}}
 static long Key(int x,int y){return ((long)x<<32)|(uint)y;}
 static int Floor(double v){return (int)Math.Floor(v);}

 internal void Draw(Graphics g,Projection v,Scene current,Project p,Dictionary<string,Asset> media,int width,int height){
  long art=17;foreach(var a in p.Assets)art=Mix(art,a.decodedImage==null?0:System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(a.decodedImage));
  if(scene!=null&&(scene!=current||project!=p)&&pictures==art&&scene.SceneId==current.SceneId){
   // Undo brings another copy of the same scene. Only what is different is drawn again.
   scene=current;project=p;Doubt=true;foreach(var ground in grounds){var same=current.Maps.Find(m=>m.Id==ground.Map.Id);if(same!=null)ground.Map=same;}
  }
  if(scene!=current||project!=p||pictures!=art){Clear();scene=current;project=p;pictures=art;Doubt=true;}
  if(zoom!=v.K){foreach(var b in blocks.Values)b.Image.Dispose();blocks.Clear();foreach(var l in looks.Values)l.Rasters.Clear();zoom=v.K;}
  long now=1;foreach(var l in current.Layers){now=Mix(now,l.Number);now=Mix(now,l.Visible?l.Opacity+1:0);now=Mix(now,l.YSorting?1:0);}
  foreach(var m in current.Maps){now=Mix(now,m.Number);now=Mix(now,m.Size);}
  if(settings!=now){settings=now;Doubt=true;foreach(var b in blocks.Values)b.All();}
  // Edits announce themselves. Once in a while everything is compared anyway.
  bool all=Doubt||!Busy&&DateTime.UtcNow-verified>TimeSpan.FromSeconds(4);Doubt=false;if(all)verified=DateTime.UtcNow;
  ReadItems(current,media,all);ReadTiles(current,media,all);

  turn++;int left=(int)Math.Round(v.HalfX-(double)v.Cx*v.K),top=(int)Math.Round(v.HalfY-(double)v.Cy*v.K);
  int x0=Floor(-left/(double)Size),y0=Floor(-top/(double)Size),x1=Floor((width-1-left)/(double)Size),y1=Floor((height-1-top)/(double)Size);
  var dirty=new List<KeyValuePair<Point,Block>>();
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   Block b;long key=Key(x,y);if(!blocks.TryGetValue(key,out b))blocks.Add(key,b=new Block{Image=new Bitmap(Size,Size,PixelFormat.Format32bppPArgb),Pixels=new int[Size*Size]});
   b.Used=turn;if(b.Dirty)dirty.Add(new KeyValuePair<Point,Block>(new Point(x,y),b));
  }
  Drawn=dirty.Count;
  if(dirty.Count>0){
   var planes=grounds.OrderBy(m=>m.Map.Number).ToArray();var layers=current.Layers.ToDictionary(l=>l.Number);
   // Pictures are read here: only one thread may touch a Bitmap.
   foreach(var l in looks.Values)Source(l.Image);
   Share(dirty);
   Parallel.For(0,dirty.Count,i=>Paint(dirty[i].Value,dirty[i].Key.X,dirty[i].Key.Y,planes,layers));
   foreach(var pair in dirty){
    var b=pair.Value;var data=b.Image.LockBits(new Rectangle(0,0,Size,Size),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
    try{Marshal.Copy(b.Pixels,0,data.Scan0,Size*Size);}finally{b.Image.UnlockBits(data);}
    b.X0=b.X1=0;b.Inside=null;
   }
  }
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)g.DrawImageUnscaled(blocks[Key(x,y)].Image,left+x*Size,top+y*Size);
  int keep=(x1-x0+1)*(y1-y0+1)+16;
  if(blocks.Count>keep)foreach(var old in blocks.Where(b=>b.Value.Used!=turn).OrderBy(b=>b.Value.Used).Take(blocks.Count-keep).ToArray()){old.Value.Image.Dispose();blocks.Remove(old.Key);}
 }
 void Touch(double x0,double y0,double x1,double y1){
  if(blocks.Count==0)return;double f=zoom/Size;int a=Floor(x0*f-.01),b=Floor(x1*f+.01),c=Floor(y0*f-.01),d=Floor(y1*f+.01);
  double px0=x0*zoom-3,py0=y0*zoom-3,px1=x1*zoom+4,py1=y1*zoom+4;
  if((long)(b-a+1)*(d-c+1)>blocks.Count){foreach(var pair in blocks){int x=(int)(pair.Key>>32),y=(int)pair.Key;if(x>=a&&x<=b&&y>=c&&y<=d)Mark(pair.Value,x,y,px0,py0,px1,py1);}return;}
  for(int y=c;y<=d;y++)for(int x=a;x<=b;x++){Block found;if(blocks.TryGetValue(Key(x,y),out found))Mark(found,x,y,px0,py0,px1,py1);}
 }
 static int Near(double v){return (int)Math.Max(-1,Math.Min(Size+1,v));}
 static void Mark(Block b,int x,int y,double x0,double y0,double x1,double y1){double left=(double)x*Size,top=(double)y*Size;b.Add(Near(Math.Floor(x0-left)),Near(Math.Floor(y0-top)),Near(Math.Ceiling(x1-left)),Near(Math.Ceiling(y1-top)));}
 // Which objects each dirty block has to draw, in drawing order.
 void Share(List<KeyValuePair<Point,Block>> dirty){
  int ax=dirty.Min(d=>d.Key.X),ay=dirty.Min(d=>d.Key.Y),wide=dirty.Max(d=>d.Key.X)-ax+1,high=dirty.Max(d=>d.Key.Y)-ay+1;var table=new Block[wide*high];
  foreach(var d in dirty){d.Value.Inside=new List<int>();table[(d.Key.Y-ay)*wide+d.Key.X-ax]=d.Value;}
  double k=zoom,edge=2;double sx=(double)ax*Size,sy=(double)ay*Size;
  foreach(int i in order){
   double x=entries[i].X*k-sx,y=entries[i].Y*k-sy;int W=entries[i].W,H=entries[i].H;double rw=(entries[i].Turn==0?W*.5:(W+H)*.5)*k+edge,rh=(entries[i].Turn==0?H*.5:(W+H)*.5)*k+edge;
   if(x+rw<0||y+rh<0||x-rw>=wide*Size||y-rh>=high*Size)continue;
   int x0=Math.Max(0,(int)((x-rw)/Size)),x1=Math.Min(wide-1,(int)((x+rw)/Size)),y0=Math.Max(0,(int)((y-rh)/Size)),y1=Math.Min(high-1,(int)((y+rh)/Size));
   for(int by=y0;by<=y1;by++)for(int bx=x0;bx<=x1;bx++){
    var b=table[by*wide+bx];if(b==null)continue;double left=bx*Size,top=by*Size;
    if(x+rw>=left+b.X0&&x-rw<=left+b.X1&&y+rh>=top+b.Y0&&y-rh<=top+b.Y1)b.Inside.Add(i);
   }
  }
 }
 void Touch(ref Entry e){
  double r=2/zoom,w=(e.Turn==0?e.W*.5:(e.W+e.H)*.5)+r,h=(e.Turn==0?e.H*.5:(e.W+e.H)*.5)+r;Touch(e.X-w,e.Y-h,e.X+w,e.Y+h);
 }
 Look LookFor(LookKey key,Dictionary<string,Asset> media,Bitmap whole){
  Look look;if(looks.TryGetValue(key,out look))return look;
  Asset asset;var image=key.Image!=null&&media.TryGetValue(key.Image,out asset)&&!asset.Audio?asset.Image:whole;if(image==null)return null;
  var area=key.Columns==0?new Rectangle(0,0,image.Width,image.Height):Rectangle.FromLTRB(key.Column*image.Width/key.Columns,key.Row*image.Height/key.Rows,(key.Column+1)*image.Width/key.Columns,(key.Row+1)*image.Height/key.Rows);
  look=new Look{Image=image,Area=area,Turns=key.More&3,FlipX=(key.More&4)!=0,FlipY=(key.More&8)!=0};looks.Add(key,look);return look;
 }
 // Objects ------------------------------------------------------------
 void ReadItems(Scene current,Dictionary<string,Asset> media,bool all){
  var items=current.Items;int n=items.Count,before=count;Dictionary<Item,int> places=null;var old=entries;
  // Same place, or only new ones at the end. Otherwise find where each one was.
  int check=Math.Min(n,before);bool shuffled=n<before;for(int i=0;!shuffled&&i<check;i++)if(old[i].Who!=items[i])shuffled=true;
  if(shuffled){places=new Dictionary<Item,int>(before);for(int i=0;i<before;i++)places[old[i].Who]=i;entries=new Entry[Math.Max(n+64,16)];}
  else if(entries.Length<n){entries=new Entry[n+n/2+64];Array.Copy(old,entries,before);}
  var place=shuffled?new int[before]:null;if(shuffled)for(int i=0;i<before;i++)place[i]=-1;var moved=new List<int>();
  for(int i=0;i<n;i++){
   var o=items[i];int was=shuffled?(places.TryGetValue(o,out was)?was:-1):i<before?i:-1;
   var e=new Entry{Who=o,X=o.X,Y=o.Y,W=o.Width,H=o.Height,Turn=o.Rotation%360,Layer=o.Layer,Opacity=o.Opacity,Art=o.Art,Flips=(o.FlipX?4:0)|(o.FlipY?8:0),Clip=o.DefaultClip,Sprite=o.ObjectSpriteId};
   if(was>=0){
    if(place!=null)place[was]=i;
    if(!all&&old[was].Same(ref e)){e.Look=old[was].Look;e.Sort=old[was].Sort;entries[i]=e;continue;}
   }
   var f=o.CurrentFrame;var asset=e.Art>=0&&e.Art<project.Assets.Count?project.Assets[e.Art]:null;string own=asset==null?null:asset.ResourceId;
   e.Look=f==null||f.AssetId==null||!media.ContainsKey(f.AssetId)?LookFor(new LookKey{Image=own,More=e.Flips},media,null):LookFor(new LookKey{Image=f.AssetId,Column=f.Column,Row=f.Row,Columns=f.Columns,Rows=f.Rows,More=e.Flips},media,null);
   e.Sort=o.SortY;
   if(was>=0&&old[was].Same(ref e)&&old[was].Look==e.Look&&old[was].Sort==e.Sort){entries[i]=e;continue;}
   if(was>=0){Touch(ref old[was]);if(old[was].Layer!=e.Layer||old[was].Sort!=e.Sort)moved.Add(i);}else moved.Add(i);
   Touch(ref e);entries[i]=e;
  }
  if(shuffled)for(int i=0;i<before;i++)if(place[i]<0)Touch(ref old[i]);
  for(int i=n;i<before&&!shuffled;i++)Touch(ref old[i]);
  count=n;long shelves=1;foreach(var l in current.Layers){shelves=Mix(shelves,l.Number);shelves=Mix(shelves,l.YSorting?1:0);}
  if(order.Length==0||shelves!=sorted||moved.Count>n/3||!Reorder(current,place,moved,n))Sort(current);sorted=shelves;
 }
 long sorted;
 // Takes out what changed and puts it back in the right place, without sorting the rest again.
 bool Reorder(Scene current,int[] place,List<int> moved,int n){
  if(moved.Count==0&&place==null)return order.Length==n;
  if(place!=null){int last=-1;foreach(int at in place){if(at<0)continue;if(at<last)return false;last=at;}}
  var tall=new HashSet<int>(current.Layers.Where(l=>l.YSorting).Select(l=>l.Number));var out1=new bool[n];foreach(int i in moved)out1[i]=true;
  Comparison<int> rank=(a,b)=>{
   if(entries[a].Layer!=entries[b].Layer)return entries[a].Layer<entries[b].Layer?-1:1;
   if(entries[a].Sort!=entries[b].Sort&&tall.Contains(entries[a].Layer))return entries[a].Sort<entries[b].Sort?-1:1;return a.CompareTo(b);
  };
  moved.Sort(rank);var next=new int[n];int m=0,to=0;
  foreach(int was in order){
   int i=place==null?was:was<place.Length?place[was]:-1;if(i<0||out1[i])continue;
   while(m<moved.Count&&rank(moved[m],i)<0){if(to>=n)return false;next[to++]=moved[m++];}
   if(to>=n)return false;next[to++]=i;
  }
  while(m<moved.Count){if(to>=n)return false;next[to++]=moved[m++];}
  if(to!=n)return false;order=next;return true;
 }
 void Sort(Scene current){
  // Layer, then height on the screen in layers that ask for it, then the order of creation.
  var ranks=new Dictionary<int,int>();for(int i=0;i<count;i++)if(!ranks.ContainsKey(entries[i].Layer))ranks.Add(entries[i].Layer,0);
  int r=0;foreach(var l in ranks.Keys.OrderBy(k=>k).ToArray())ranks[l]=r++;
  var tall=new HashSet<int>(current.Layers.Where(l=>l.YSorting).Select(l=>l.Number));var keys=new Spot[count];
  int last=0,rank=0;bool high=false,first=true;
  for(int i=0;i<count;i++){if(first||entries[i].Layer!=last){first=false;last=entries[i].Layer;rank=ranks[last];high=tall.Contains(last);}keys[i]=new Spot{Rank=rank,Sort=high?entries[i].Sort:0,Index=i};}
  Array.Sort(keys);order=new int[count];for(int i=0;i<count;i++)order[i]=keys[i].Index;
 }
 struct Spot:IComparable<Spot>{internal int Rank,Index;internal float Sort;public int CompareTo(Spot o){return Rank!=o.Rank?(Rank<o.Rank?-1:1):Sort!=o.Sort?(Sort<o.Sort?-1:1):Index.CompareTo(o.Index);}}
 // Tiles --------------------------------------------------------------
 void ReadTiles(Scene current,Dictionary<string,Asset> media,bool all){
  Tilecount=0;
  for(int i=grounds.Count-1;i>=0;i--)if(!current.Maps.Contains(grounds[i].Map)){foreach(var b in blocks.Values)b.All();grounds.RemoveAt(i);}
  foreach(var map in current.Maps){
   Tilecount+=map.Cells.Count;var ground=grounds.Find(m=>m.Map==map);
   if(ground==null||ground.Size!=map.Size){if(ground!=null)grounds.Remove(ground);grounds.Add(ground=new Ground{Map=map,Size=map.Size});foreach(var b in blocks.Values)b.All();}
   if(!all&&ground.Cells==map.Cells&&ground.Version==map.Version&&ground.Count==map.Cells.Count)continue;
   ground.Cells=map.Cells;ground.Version=map.Version;ground.Count=map.Cells.Count;
   foreach(var part in ground.Groups.Values){part.Next=0;part.NextCount=0;}
   Tiles now=null;int gx=0,gy=0;
   foreach(var c in map.Cells){
    int x=c.X>>5,y=c.Y>>5;if(now==null||x!=gx||y!=gy){gx=x;gy=y;if(!ground.Groups.TryGetValue(Key(x,y),out now))ground.Groups.Add(Key(x,y),now=new Tiles());}
    unchecked{now.Next+=Mix(Mix(Mix(c.Image==null?1:c.Image.GetHashCode(),Key(c.X,c.Y)),((long)c.Column<<32)^c.Row),((long)c.Columns<<32)^((long)c.Rows<<3)^c.Turns);}now.NextCount++;
   }
   var changed=new HashSet<Tiles>();double step=Group*map.Size;
   foreach(var pair in ground.Groups.ToArray()){
    var part=pair.Value;if(part.Next==part.Hash&&part.NextCount==part.Count)continue;
    int x=(int)(pair.Key>>32),y=(int)pair.Key;Touch(x*step,y*step,(x+1)*step,(y+1)*step);
    if(part.NextCount==0){ground.Groups.Remove(pair.Key);continue;}
    changed.Add(part);part.Hash=part.Next;part.Count=0;if(part.X.Length!=part.NextCount){part.X=new int[part.NextCount];part.Y=new int[part.NextCount];part.Looks=new Look[part.NextCount];}
   }
   if(changed.Count==0)continue;
   now=null;bool wanted=false;var lastKey=new LookKey();Look lastLook=null;
   foreach(var c in map.Cells){
    int x=c.X>>5,y=c.Y>>5;if(now==null||x!=gx||y!=gy){gx=x;gy=y;now=ground.Groups[Key(x,y)];wanted=changed.Contains(now);}
    if(!wanted)continue;
    var key=new LookKey{Image=c.Image,Column=c.Column,Row=c.Row,Columns=c.Columns,Rows=c.Rows,More=c.Turns&3};
    if(lastLook==null||!key.Equals(lastKey)){lastLook=LookFor(key,media,null);lastKey=key;}
    now.X[now.Count]=c.X;now.Y[now.Count]=c.Y;now.Looks[now.Count++]=lastLook;
   }
  }
 }
 // Pixels -------------------------------------------------------------
 int[] Source(Bitmap image){
  int[] pixels;if(sources.TryGetValue(image,out pixels))return pixels;
  pixels=new int[image.Width*image.Height];var data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
  try{for(int y=0;y<image.Height;y++)Marshal.Copy(new IntPtr(data.Scan0.ToInt64()+(long)y*data.Stride),pixels,y*image.Width,image.Width);}finally{image.UnlockBits(data);}
  sources.Add(image,pixels);imageHeights[image]=image.Height;return pixels;
 }
 Raster Reduced(Look look,int w,int h,int angle){
  long key=((long)angle<<40)|((long)w<<20)|(uint)h;Raster r;if(look.Rasters.TryGetValue(key,out r))return r;
  if(angle!=0)r=Rotated(Reduced(look,w,h,0),angle);
  else{
   bool side=look.Turns%2==1;int sw=side?h:w,sh=side?w:h;var a=look.Area;var from=sources[look.Image];int stride=from.Length/imageHeights[look.Image];
   var small=new int[sw*sh];
   for(int y=0;y<sh;y++){
    int v0=a.Y+(int)((long)y*a.Height/sh),v1=Math.Max(v0+1,a.Y+(int)(((long)(y+1)*a.Height+sh-1)/sh));
    for(int x=0;x<sw;x++){
     int u0=a.X+(int)((long)x*a.Width/sw),u1=Math.Max(u0+1,a.X+(int)(((long)(x+1)*a.Width+sw-1)/sw));int A=0,R=0,G=0,B=0,n=(u1-u0)*(v1-v0);
     for(int v=v0;v<v1;v++){int at=v*stride+u0;for(int u=u0;u<u1;u++){int c=from[at++];A+=(c>>24)&255;R+=(c>>16)&255;G+=(c>>8)&255;B+=c&255;}}
     small[y*sw+x]=((A+n/2)/n<<24)|((R+n/2)/n<<16)|((G+n/2)/n<<8)|(B+n/2)/n;
    }
   }
   var pixels=small;
   if(look.Turns!=0||look.FlipX||look.FlipY){
    pixels=new int[w*h];
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
     int px=look.FlipX?w-1-x:x,py=look.FlipY?h-1-y:y;
     pixels[y*w+x]=look.Turns==0?small[py*sw+px]:look.Turns==1?small[(w-1-px)*sw+py]:look.Turns==2?small[(h-1-py)*sw+w-1-px]:small[px*sw+h-1-py];
    }
   }
   bool solid=true;foreach(int c in pixels)if((c>>24&255)!=255){solid=false;break;}
   r=new Raster{W=w,H=h,Pixels=pixels,Solid=solid};
  }
  look.Rasters[key]=r;return r;
 }
 static Raster Rotated(Raster s,int angle){
  double a=angle*Math.PI/180,cos=Math.Cos(a),sin=Math.Sin(a);int w=Math.Max(1,(int)Math.Ceiling(Math.Abs(s.W*cos)+Math.Abs(s.H*sin))),h=Math.Max(1,(int)Math.Ceiling(Math.Abs(s.W*sin)+Math.Abs(s.H*cos)));var pixels=new int[w*h];
  for(int y=0;y<h;y++)for(int x=0;x<w;x++){double dx=x+.5-w*.5,dy=y+.5-h*.5;int u=Floor(dx*cos+dy*sin+s.W*.5),v=Floor(-dx*sin+dy*cos+s.H*.5);if(u>=0&&v>=0&&u<s.W&&v<s.H)pixels[y*w+x]=s.Pixels[v*s.W+u];}
  return new Raster{W=w,H=h,Pixels=pixels};
 }
 readonly Dictionary<Bitmap,int> imageHeights=new Dictionary<Bitmap,int>();
 static void Blend(Block area,Raster r,int left,int top,int opacity){
  var to=area.Pixels;int x0=Math.Max(0,area.X0-left),y0=Math.Max(0,area.Y0-top),x1=Math.Min(r.W,area.X1-left),y1=Math.Min(r.H,area.Y1-top);if(x0>=x1||y0>=y1)return;
  for(int y=y0;y<y1;y++){
   int s=y*r.W+x0,d=(top+y)*Size+left+x0;
   if(r.Solid&&opacity==256){Array.Copy(r.Pixels,s,to,d,x1-x0);continue;}
   for(int x=x0;x<x1;x++,s++,d++){
    int c=r.Pixels[s];int a=(c>>24)&255;if(a==0)continue;
    if(opacity!=256){int rb0=((c&0xFF00FF)*opacity>>8)&0xFF00FF,g0=((c>>8&0xFF)*opacity>>8)&0xFF;a=a*opacity>>8;c=(a<<24)|rb0|(g0<<8);}
    else if(a==255){to[d]=c;continue;}
    int b=to[d],k=256-a-(a>>7);
    to[d]=unchecked((int)0xFF000000)|(((b&0xFF00FF)*k>>8&0xFF00FF)+(c&0xFF00FF)&0xFFFFFF)|(((b>>8&0xFF)*k>>8)+(c>>8&0xFF)<<8);
   }
  }
 }
 void Paint(Block to,int bx,int by,Ground[] planes,Dictionary<int,Layer2D> layers){
  int back=Color.DarkSlateGray.ToArgb();for(int y=to.Y0;y<to.Y1;y++)for(int x=to.X0,i=y*Size+x;x<to.X1;x++)to.Pixels[i++]=back;
  double k=zoom;long left=(long)bx*Size,top=(long)by*Size;double wx0=(left+to.X0-1)/k,wy0=(top+to.Y0-1)/k,wx1=(left+to.X1+1)/k,wy1=(top+to.Y1+1)/k;
  int next=0,number=0,opacity=256;bool first=true,shown=true;
  foreach(int i in to.Inside){
   int layer=entries[i].Layer;
   if(first||layer!=number){
    first=false;number=layer;while(next<planes.Length&&planes[next].Map.Number<=number)Tile(to,planes[next++],layers,left,top,wx0,wy0,wx1,wy1);
    Layer2D l;shown=!layers.TryGetValue(number,out l)||l.Visible&&l.Opacity>0;opacity=l==null?100:l.Opacity;
   }
   if(!shown||entries[i].Look==null)continue;
   int W=entries[i].W,H=entries[i].H,turned=entries[i].Turn;double x=entries[i].X,y=entries[i].Y,rw=turned==0?W*.5:(W+H)*.5,rh=turned==0?H*.5:rw;double edge=2/k;
   if(x+rw+edge<wx0||x-rw-edge>wx1||y+rh+edge<wy0||y-rh-edge>wy1)continue;
   int o=opacity*Math.Max(0,Math.Min(100,entries[i].Opacity))*256/10000;if(o<=0)continue;
   var r=Reduced(entries[i].Look,Math.Max(1,(int)Math.Round(W*k)),Math.Max(1,(int)Math.Round(H*k)),turned<0?turned+360:turned);
   Blend(to,r,(int)(Floor(x*k-r.W*.5+.5)-left),(int)(Floor(y*k-r.H*.5+.5)-top),o);
  }
  while(next<planes.Length)Tile(to,planes[next++],layers,left,top,wx0,wy0,wx1,wy1);
 }
 void Tile(Block to,Ground ground,Dictionary<int,Layer2D> layers,long left,long top,double wx0,double wy0,double wx1,double wy1){
  Layer2D l;int opacity=256;if(layers.TryGetValue(ground.Map.Number,out l)){if(!l.Visible||l.Opacity<=0)return;opacity=l.Opacity*256/100;}
  double step=Group*(double)ground.Size,cell=ground.Size*(double)zoom;int gx0=Floor(wx0/step),gx1=Floor(wx1/step),gy0=Floor(wy0/step),gy1=Floor(wy1/step);
  for(int gy=gy0;gy<=gy1;gy++)for(int gx=gx0;gx<=gx1;gx++){
   Tiles part;if(!ground.Groups.TryGetValue(Key(gx,gy),out part))continue;Look look=null;Raster raster=null;
   for(int i=0;i<part.Count;i++){
    var mine=part.Looks[i];if(mine==null)continue;
    int x0=(int)(Floor(part.X[i]*cell+.5)-left),x1=(int)(Floor((part.X[i]+1)*cell+.5)-left);if(x1<=x0||x1<=to.X0||x0>=to.X1)continue;
    int y0=(int)(Floor(part.Y[i]*cell+.5)-top),y1=(int)(Floor((part.Y[i]+1)*cell+.5)-top);if(y1<=y0||y1<=to.Y0||y0>=to.Y1)continue;
    if(mine!=look||raster.W!=x1-x0||raster.H!=y1-y0){look=mine;raster=Reduced(look,x1-x0,y1-y0,0);}
    if(raster.W==1&&raster.H==1&&raster.Solid&&opacity==256)to.Pixels[y0*Size+x0]=raster.Pixels[0];else Blend(to,raster,x0,y0,opacity);
   }
  }
 }
}
