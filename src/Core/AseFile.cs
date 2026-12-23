using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Bounded read-only importer. Layout: https://github.com/aseprite/aseprite/blob/main/docs/ase-file-specs.md
internal sealed class AseFile {
 sealed class Layer {internal int opacity;internal bool visible;}
 sealed class Cel {internal int x,y,w,h,opacity;internal byte[] pixels;}
 sealed class Tag {internal int first,last,direction;internal string name;}
 readonly List<Layer> layers=new List<Layer>();
 readonly List<Tag> tags=new List<Tag>();
 readonly Dictionary<long,Cel> links=new Dictionary<long,Cel>();
 internal readonly List<SpriteClip> clips=new List<SpriteClip>();
 internal int width,height;
 internal PointF? pivot;
 internal readonly List<AseSlice> slices=new List<AseSlice>();
 internal static bool IsArt(string name){
  string ext=Path.GetExtension(name);return String.Equals(ext,".aseprite",StringComparison.OrdinalIgnoreCase)||String.Equals(ext,".ase",StringComparison.OrdinalIgnoreCase);
 }
 internal static string Hash(byte[] data){using(var h=System.Security.Cryptography.SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");}
 internal void Bind(Item obj,Asset asset){
  string selected=obj.DefaultClip;
  obj.StopAnimation();obj.Clips=clips.Select(c=>c.Copy()).ToList();
  obj.DefaultClip=clips.Any(c=>c.Name==selected)?selected:clips[0].Name;
  obj.AseResource=asset.ResourceId;obj.AseVersion=Hash(asset.Data);
  if(pivot.HasValue){obj.HasBrushPivot=true;obj.BrushPivotX=pivot.Value.X;obj.BrushPivotY=pivot.Value.Y;}
 }
 internal byte[] png;
 long budget=134217728;
 static void Need(bool valid){if(!valid)throw new InvalidDataException("Invalid or oversized Aseprite file.");}
 static string Label(BinaryReader r){int n=r.ReadUInt16();var bytes=r.ReadBytes(n);Need(bytes.Length==n);return new UTF8Encoding(false,true).GetString(bytes);}
 static byte[] Inflate(byte[] z,int size){
  Need(z.Length>=6&&(z[0]&15)==8&&((z[0]*256+z[1])%31)==0&&(z[1]&32)==0);
  var raw=new byte[size];
  using(var d=new DeflateStream(new MemoryStream(z,2,z.Length-6),CompressionMode.Decompress)){
   int p=0;while(p<size){int n=d.Read(raw,p,size-p);Need(n>0);p+=n;}Need(d.ReadByte()<0);
  }
  uint a=1,b=0;foreach(byte v in raw){a=(a+v)%65521;b=(b+a)%65521;}
  int end=z.Length;Need((b<<16|a)==((uint)z[end-4]<<24|(uint)z[end-3]<<16|(uint)z[end-2]<<8|z[end-1]));
  return raw;
 }
 internal AseFile(byte[] file,string id){
  using(var r=new BinaryReader(new MemoryStream(file))){
   var stream=r.BaseStream;
   Need(r.ReadUInt32()==file.Length&&r.ReadUInt16()==0xA5E0);
   int frames=r.ReadUInt16();width=r.ReadUInt16();height=r.ReadUInt16();int depth=r.ReadUInt16()/8;
   if(depth!=4&&depth!=2)throw new NotSupportedException("Use RGB or grayscale in Aseprite.");
   uint flags=r.ReadUInt32();int speed=r.ReadUInt16();
   Need(frames>0&&frames<=1024&&width>0&&height>0&&width<=8192&&height<=8192);
   int cols=Math.Min(frames,Math.Min(16384/width,(int)Math.Ceiling(Math.Sqrt(frames))));
   int rows=(frames+cols-1)/cols;
   Need(rows*height<=16384&&(long)cols*width*rows*height<=16777216);
   int pitch=width*cols;var atlas=new int[pitch*rows*height];var durations=new int[frames];
   stream.Position=128;
   for(int frame=0;frame<frames;frame++){
    long limit=stream.Position+r.ReadUInt32();Need(limit<=file.Length&&r.ReadUInt16()==0xF1FA);
    int count=r.ReadUInt16();int delay=r.ReadUInt16();durations[frame]=Math.Min(60000,Math.Max(8,delay==0?speed:delay));
    stream.Position+=2;uint total=r.ReadUInt32();if(total!=0){Need(total<100000);count=(int)total;}
    var ordered=new SortedDictionary<int,Cel>();
    for(int j=0;j<count;j++){
     long end=stream.Position+r.ReadUInt32();int type=r.ReadUInt16();Need(end>=stream.Position&&end<=limit);
     if(type==0x2004){
      int bits=r.ReadUInt16(),kind=r.ReadUInt16(),level=r.ReadUInt16();stream.Position+=4;
      if(kind!=0||level!=0||r.ReadUInt16()!=0)throw new NotSupportedException("Flatten groups, tilemaps and blend modes in Aseprite first.");
      layers.Add(new Layer{visible=(bits&1)!=0,opacity=(flags&1)!=0?r.ReadByte():255});
     }else if(type==0x2005){
      int layer=r.ReadUInt16();Need(layer<layers.Count&&!ordered.ContainsKey(layer));
      var c=new Cel{x=r.ReadInt16(),y=r.ReadInt16(),opacity=r.ReadByte()};int mode=r.ReadUInt16();
      if(r.ReadInt16()!=0||mode>2)throw new NotSupportedException("Aseprite cel type or Z offset is unsupported.");
      stream.Position+=5;
      if(mode==1){
       int src=r.ReadUInt16();Cel prior;Need(src<frame);if(!links.TryGetValue((long)src<<32| (uint)layer,out prior))throw new InvalidDataException("Unknown cel link.");
       c.w=prior.w;c.h=prior.h;c.pixels=prior.pixels;
      }else{
       c.w=r.ReadUInt16();c.h=r.ReadUInt16();long bytes=(long)c.w*c.h*depth;Need(bytes>0&&bytes<=budget);budget-=bytes;
       Need(end>=stream.Position);var raw=r.ReadBytes((int)(end-stream.Position));
       c.pixels=mode==0?raw:Inflate(raw,(int)bytes);Need(c.pixels.Length==bytes);
      }
      ordered.Add(layer,c);links.Add((long)frame<<32|(uint)layer,c);
     }else if(type==0x2022){
      uint keys=r.ReadUInt32(),bits=r.ReadUInt32();Need(keys<=65536);stream.Position+=4;string sliceName=Label(r);
      for(int k=0;k<keys;k++){
       uint frameNo=r.ReadUInt32();int sx=r.ReadInt32(),sy=r.ReadInt32();uint sw=r.ReadUInt32(),sh=r.ReadUInt32();
       Need(sw<=int.MaxValue&&sh<=int.MaxValue&&frameNo<frames&&slices.Count<65536);
       var slice=new AseSlice{Name=sliceName,Frame=(int)frameNo,X=sx,Y=sy,Width=(int)sw,Height=(int)sh};slices.Add(slice);
       if((bits&1)!=0)stream.Position+=16;
       if((bits&2)!=0){
        long px=(long)sx+r.ReadInt32(),py=(long)sy+r.ReadInt32();
        slice.HasPivot=true;slice.PivotX=checked((int)px);slice.PivotY=checked((int)py);
        if(frameNo==0&&sw>0&&sh>0&&!pivot.HasValue&&px>=0&&px<=width&&py>=0&&py<=height)pivot=new PointF((float)px/width,(float)py/height);
       }
      }
     }else if(type==0x2018){
      int n=r.ReadUInt16();Need(tags.Count+n<=256);stream.Position+=8;
      for(int k=0;k<n;k++){
       var t=new Tag{first=r.ReadUInt16(),last=r.ReadUInt16(),direction=r.ReadByte()};Need(t.first<=t.last&&t.last<frames&&t.direction<=3);
       stream.Position+=12;t.name=Label(r);tags.Add(t);
      }
     }
     Need(stream.Position<=end);stream.Position=end;
    }
    Need(stream.Position<=limit);stream.Position=limit;
    int start=(frame/cols*height)*pitch+frame%cols*width;
    foreach(var pair in ordered){
     var layer=layers[pair.Key];if(!layer.visible)continue;var c=pair.Value;
     budget-=(long)c.w*c.h;Need(budget>=0);
     for(int y=Math.Max(0,-c.y);y<Math.Min(c.h,height-c.y);y++)for(int x=Math.Max(0,-c.x);x<Math.Min(c.w,width-c.x);x++){
      int k=(y*c.w+x)*depth,at=start+(c.y+y)*pitch+c.x+x;
      int a=(c.pixels[k+depth-1]*c.opacity*layer.opacity+32512)/65025;if(a==0)continue;
      int old=atlas[at],b=((old>>24&255)*(255-a)+127)/255,alpha=a+b;
      int red=(c.pixels[k]*a+(old>>16&255)*b)/alpha;
      int green=(c.pixels[k+(depth==4?1:0)]*a+(old>>8&255)*b)/alpha;
      int blue=(c.pixels[k+(depth==4?2:0)]*a+(old&255)*b)/alpha;
      atlas[at]=alpha<<24|red<<16|green<<8|blue;
     }
    }
   }
   if(tags.Count==0)tags.Add(new Tag{name="Default",last=frames-1});
   foreach(var t in tags){
    string name=String.IsNullOrWhiteSpace(t.name)?"Clip":t.name;
    while(clips.Any(v=>String.Equals(v.Name,name,StringComparison.OrdinalIgnoreCase)))name+=" 2";
    var clip=new SpriteClip{Name=name,PingPong=t.direction>=2};
    for(int k=0;k<=t.last-t.first;k++){
     int f=t.direction==1||t.direction==3?t.last-k:t.first+k;
     clip.Frames.Add(new SpriteFrame{AssetId=id,Column=f%cols,Row=f/cols,Columns=cols,Rows=rows,Duration=durations[f]});
    }
    clips.Add(clip);
   }
   using(var image=new Bitmap(pitch,rows*height,PixelFormat.Format32bppArgb))using(var output=new MemoryStream()){
    var bits=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.WriteOnly,image.PixelFormat);
    try{Marshal.Copy(atlas,0,bits.Scan0,atlas.Length);}finally{image.UnlockBits(bits);}
    image.Save(output,ImageFormat.Png);png=output.ToArray();
   }
  }
 }
}