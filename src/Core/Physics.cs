using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Asteria {
 public enum BodyMode { Manual, Kinematic, Dynamic }
 public enum ColliderKind { Box, Circle }
 public sealed class Contact2D {
  public Item Other{get;internal set;}
  public string Map{get;internal set;}
  public int CellX{get;internal set;}
  public int CellY{get;internal set;}
  public float NormalX{get;internal set;}
  public float NormalY{get;internal set;}
  public bool IsTile{get{return Map!=null;}}
  public bool IsBoundary{get{return Map==null&&Other==null;}}
 }
 public sealed class RigidBody2D {
  public BodyMode Mode;
  public ColliderKind Shape;
  public int GravityScale=100,Mass=100,Bounce,Drag;
  public int Group,Mask=65535;
  public int InitialX,InitialY;
  public bool ClampCollider,IgnoreTiles;
  [XmlIgnore] public float VelocityX,VelocityY;
  [XmlIgnore] public bool Grounded{get;internal set;}
  [XmlIgnore] public bool HitWall{get;internal set;}
  [XmlIgnore] internal double ForceX,ForceY;
  public void AddForce(float x,float y){ForceX+=x;ForceY+=y;}
  public void Impulse(float x,float y){
   VelocityX+=x*100f/Math.Max(1,Mass);
   VelocityY+=y*100f/Math.Max(1,Mass);
  }
  internal RigidBody2D Copy(){return (RigidBody2D)MemberwiseClone();}
  internal void Reset(){
   VelocityX=InitialX;VelocityY=InitialY;Grounded=HitWall=false;ForceX=ForceY=0;
  }
  internal bool Allows(RigidBody2D other){
   return (Mask&(1<<other.Group))!=0&&(other.Mask&(1<<Group))!=0;
  }
 }
}
public partial class Item {
 public Asteria.RigidBody2D Body=new Asteria.RigidBody2D();
}
public partial class Scene {
 public int GravityX,GravityY=980;
}
public partial class Project {
 partial void CheckItemExtensions(Item item){
  var b=item.Body;
  if(b==null||b.Mass<1||b.Mass>100000||Math.Abs((long)b.GravityScale)>2000||b.Drag<0||b.Drag>10000||b.Bounce<0||b.Bounce>100||b.Group<0||b.Group>15||b.Mask<0||b.Mask>65535)
   throw new InvalidDataException("Invalid physics settings in "+item.Name);
 }
 partial void ValidatePhysics(){
  if(Scenes.Any(s=>Math.Abs((long)s.GravityX)>50000||Math.Abs((long)s.GravityY)>50000))throw new InvalidDataException("Gravity is out of range.");
 }
}

// A rounded rectangle combines a rectangular core with a radius.
// Use one continuous sweep for both boxes and circles.
internal struct Shape2 {
 internal double X,Y,HalfX,HalfY,Radius;
 internal double ExtentX{get{return HalfX+Radius;}}
 internal double ExtentY{get{return HalfY+Radius;}}
 internal static Shape2 Of(Item item,double x,double y){
  bool circle=item.Body.Shape==Asteria.ColliderKind.Circle;
  return new Shape2{X=x+item.OffsetX,Y=y+item.OffsetY,
   HalfX=circle?0:item.BoxWidth*.5,HalfY=circle?0:item.BoxHeight*.5,
   Radius=circle?Math.Min(item.BoxWidth,item.BoxHeight)*.5:0};
 }
 internal static Shape2 Tile(TilePlane plane,TileCell cell){
  return new Shape2{X=(cell.X+.5)*plane.Size,Y=(cell.Y+.5)*plane.Size,HalfX=plane.Size*.5,HalfY=plane.Size*.5};
 }
 // Piece 0 is the whole cell. 1 to 4 are thin borders: top, right, bottom and left.
 internal static Shape2 Tile(TilePlane plane,TileCell cell,int piece){
  var s=Tile(plane,cell);if(piece==0)return s;
  double half=Math.Max(1,plane.Size/16.0),shift=plane.Size*.5-half;
  if(piece==1||piece==3){s.HalfY=half;s.Y+=piece==1?-shift:shift;}else{s.HalfX=half;s.X+=piece==4?-shift:shift;}
  return s;
 }
 internal Shape2 Relative(Shape2 b){
  return new Shape2{X=X-b.X,Y=Y-b.Y,HalfX=HalfX+b.HalfX,HalfY=HalfY+b.HalfY,Radius=Radius+b.Radius};
 }
 // Signed distance is negative during penetration.
 internal double Distance(out double nx,out double ny){
  double ax=Math.Abs(X)-HalfX,ay=Math.Abs(Y)-HalfY;
  if(ax>0&&ay>0){
   double len=Math.Sqrt(ax*ax+ay*ay);
   nx=Math.Sign(X)*ax/len;ny=Math.Sign(Y)*ay/len;
   return len-Radius;
  }
  if(ax>=ay){nx=X<0?-1:1;ny=0;return ax-Radius;}
  ny=Y<0?-1:1;nx=0;return ay-Radius;
 }
 internal bool Overlaps(Shape2 other,double tolerance=0){
  double x,y;return Relative(other).Distance(out x,out y)<=tolerance;
 }
 internal SweepHit Sweep(Shape2 other,double dx,double dy){
  var r=Relative(other);
  if(r.Radius==0&&((dy==0&&Math.Abs(r.Y)>=r.HalfY)||(dx==0&&Math.Abs(r.X)>=r.HalfX)))return SweepHit.Miss;
  return r.Ray(dx,dy);
 }
 SweepHit Ray(double dx,double dy){
  var hit=SweepHit.Miss;
  double nx,ny;
  double d=Distance(out nx,out ny);
  if(d<=1e-7){
   if(d< -1e-7||dx*nx+dy*ny< -1e-8)
    return new SweepHit{Time=0,X=nx,Y=ny,Depth=Math.Max(0,-d)};
   return hit;
  }
  if(dx!=0){
   double normal=dx>0?-1:1;
   double t=(normal*(HalfX+Radius)-X)/dx;
   if(t>=0&&t<=1&&Math.Abs(Y+dy*t)<=HalfY+1e-8)hit=new SweepHit{Time=t,X=normal};
  }
  if(dy!=0){
   double normal=dy>0?-1:1;
   double t=(normal*(HalfY+Radius)-Y)/dy;
   if(t>=0&&t<=1&&t<hit.Time&&Math.Abs(X+dx*t)<=HalfX+1e-8)hit=new SweepHit{Time=t,Y=normal};
  }
  double length=dx*dx+dy*dy;
  if(Radius<=0||length<1e-16)return hit;
  for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2){
   double a=X-sx*HalfX,b=Y-sy*HalfY;
   double dot=a*dx+b*dy;
   if(dot>=0)continue;
   double disc=dot*dot-length*(a*a+b*b-Radius*Radius);
   if(disc<0)continue;
   double t=(-dot-Math.Sqrt(disc))/length;
   if(t<0||t>1||t>=hit.Time)continue;
   double x=a+dx*t,y=b+dy*t;
   if(x*sx< -1e-7||y*sy< -1e-7)continue;
   hit=new SweepHit{Time=t,X=x/Radius,Y=y/Radius};
  }
  return hit;
 }
}
internal struct SweepHit {
 internal double Time,X,Y,Depth;
 internal static SweepHit Miss{get{return new SweepHit{Time=2};}}
 internal bool Valid{get{return Time<=1;}}
}

internal sealed class SimBody {
 internal Item Item;
 internal int Index;
 internal double X,Y,LastX,LastY,TravelX,TravelY;
 internal int FromX,FromY,QueryId;
 internal Shape2 Shape{get{return Shape2.Of(Item,X,Y);}}
 internal Shape2 Before{get{return Shape2.Of(Item,LastX,LastY);}}
 internal void Sync(){
  FromX=Item.X;FromY=Item.Y;
  if(X!=FromX&&FromX!=(int)Math.Round(X))X=FromX;
  if(Y!=FromY&&FromY!=(int)Math.Round(Y))Y=FromY;
  LastX=X;LastY=Y;TravelX=TravelY=0;
 }
}

// Rebuild the grid without allocating lists per pair. Large shapes
// use a separate list to avoid duplicating them across many cells.
// Int64.GetHashCode folds both coordinates by XOR, clustering square maps.
internal sealed class CellHash:IEqualityComparer<long>{
 internal static readonly CellHash Instance=new CellHash();
 public bool Equals(long a,long b){return a==b;}
 public int GetHashCode(long key){unchecked{return (int)(key>>32)*73856093^(int)key*19349663;}}
}
internal sealed class SpatialGrid {
 const double Cell=96;
 readonly Dictionary<long,List<SimBody>> buckets=new Dictionary<long,List<SimBody>>(CellHash.Instance);
 readonly Stack<List<SimBody>> spare=new Stack<List<SimBody>>();
 readonly List<SimBody> large=new List<SimBody>();
 readonly List<SimBody> all=new List<SimBody>();
 readonly List<SimBody> found=new List<SimBody>();
 int query;
 static long Key(int x,int y){return (long)x<<32|(uint)y;}
 internal void Clear(){
  foreach(var bucket in buckets.Values){bucket.Clear();spare.Push(bucket);}
  buckets.Clear();large.Clear();all.Clear();
 }
 static int Bucket(double coordinate){return (int)Math.Floor(coordinate/Cell);}
 internal void Add(SimBody body,Shape2 shape,double dx,double dy){
  int x0=Bucket(shape.X+Math.Min(0,dx)-shape.ExtentX),y0=Bucket(shape.Y+Math.Min(0,dy)-shape.ExtentY);
  int x1=Bucket(shape.X+Math.Max(0,dx)+shape.ExtentX),y1=Bucket(shape.Y+Math.Max(0,dy)+shape.ExtentY);
  all.Add(body);
  if((long)(x1-x0+1)*(y1-y0+1)>64){large.Add(body);return;}
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   long key=Key(x,y);List<SimBody> bucket;
   if(!buckets.TryGetValue(key,out bucket)){
    bucket=spare.Count==0?new List<SimBody>():spare.Pop();buckets.Add(key,bucket);
   }
   bucket.Add(body);
  }
 }
 void Include(List<SimBody> values){
  foreach(var b in values)if(b.QueryId!=query){b.QueryId=query;found.Add(b);}
 }
 internal List<SimBody> Query(Shape2 shape,double dx,double dy){
  query++;found.Clear();
  int x0=Bucket(shape.X+Math.Min(0,dx)-shape.ExtentX-.01),y0=Bucket(shape.Y+Math.Min(0,dy)-shape.ExtentY-.01);
  int x1=Bucket(shape.X+Math.Max(0,dx)+shape.ExtentX+.01),y1=Bucket(shape.Y+Math.Max(0,dy)+shape.ExtentY+.01);
  if((long)(x1-x0+1)*(y1-y0+1)>1024){Include(all);return found;}
  Include(large);
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   List<SimBody> bucket;
   if(buckets.TryGetValue(Key(x,y),out bucket))Include(bucket);
  }
  return found;
 }
}

struct ContactKey:IEquatable<ContactKey> {
 internal Item A,B;
 internal TilePlane Plane;
 internal int X,Y;
 internal bool Trigger;
 public bool Equals(ContactKey k){return k.A==A&&k.B==B&&k.Plane==Plane&&k.X==X&&k.Y==Y&&k.Trigger==Trigger;}
 public override bool Equals(object o){return o is ContactKey&&Equals((ContactKey)o);}
 public override int GetHashCode(){
  unchecked{return (((A.GetHashCode()*397^(B==null?0:B.GetHashCode()))*397+(Plane==null?0:Plane.GetHashCode()))*397+X*17+Y)*2+(Trigger?1:0);}
 }
}
struct ContactNormal {internal float X,Y;}
