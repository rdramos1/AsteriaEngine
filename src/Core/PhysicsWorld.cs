using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed class PhysicsWorld {
 internal Scene current;
 internal List<Item> run;
 internal List<Asteria.Behaviour> live;
 internal HashSet<Item> removed;
 int W{get{return current.Width;}}
 int H{get{return current.Height;}}
 internal readonly Dictionary<Item,SimBody> physics=new Dictionary<Item,SimBody>();
 readonly List<SimBody> actors=new List<SimBody>();
 readonly SpatialGrid spatial=new SpatialGrid();
 internal Dictionary<ContactKey,ContactNormal> priorHits=new Dictionary<ContactKey,ContactNormal>();
 internal Dictionary<ContactKey,ContactNormal> activeHits=new Dictionary<ContactKey,ContactNormal>();
 internal readonly Dictionary<Item,List<Asteria.Behaviour>> callbacks=new Dictionary<Item,List<Asteria.Behaviour>>();
 internal int physicsChecks,physicsContacts;
 double fixedTime;
 const double fixedDelta=1.0/120;
 internal void PhysicsReset(){
  priorHits.Clear();activeHits.Clear();fixedTime=0;
  spatial.Clear();actors.Clear();physics.Clear();callbacks.Clear();
  foreach(var o in run)o.Body.Reset();
 }
 internal void PhysicsBind(){
  callbacks.Clear();
  foreach(var script in live){
   List<Asteria.Behaviour> group;
   if(!callbacks.TryGetValue(script.Self,out group)){group=new List<Asteria.Behaviour>();callbacks.Add(script.Self,group);}
   group.Add(script);
  }
 }
 internal void BeforeMotion(){
  int index=0;
  foreach(var item in run){
   if(!item.ActiveInHierarchy)continue;
   SimBody b;
   if(index<actors.Count&&actors[index].Item==item)b=actors[index];
   else if(!physics.TryGetValue(item,out b)){
    b=new SimBody{Item=item,X=item.X,Y=item.Y};physics.Add(item,b);
   }
   b.Sync();b.Index=index;
   if(index==actors.Count)actors.Add(b);else actors[index]=b;
   index++;
  }
  if(index<actors.Count)actors.RemoveRange(index,actors.Count-index);
 }
 static double SafeNumber(double v){
  if(double.IsNaN(v)||double.IsInfinity(v))throw new ArithmeticException("Invalid speed or offset.");
  return Math.Min(100000,Math.Max(-100000,v));
 }
 void AdvanceVelocity(float dt){
  fixedTime+=Math.Min(.1,Math.Max(0,dt));
  while(fixedTime+1e-10>=fixedDelta){
   foreach(var b in live)if(b.Self.ActiveInHierarchy&&physics.ContainsKey(b.Self)&&!removed.Contains(b.Self))b.FixedUpdate((float)fixedDelta);
   foreach(var a in actors){
    var body=a.Item.Body;
    if(body.Mode==Asteria.BodyMode.Manual)continue;
    double vx=body.VelocityX,vy=body.VelocityY;
    if(body.Mode==Asteria.BodyMode.Dynamic){
     vx+=(current.GravityX*body.GravityScale*.01+body.ForceX*100/Math.Max(1,body.Mass))*fixedDelta;
     vy+=(current.GravityY*body.GravityScale*.01+body.ForceY*100/Math.Max(1,body.Mass))*fixedDelta;
     double resistance=Math.Exp(-body.Drag*.01*fixedDelta);vx*=resistance;vy*=resistance;
    }
    body.ForceX=body.ForceY=0;
    body.VelocityX=(float)SafeNumber(vx);body.VelocityY=(float)SafeNumber(vy);
    a.TravelX+=body.VelocityX*fixedDelta;a.TravelY+=body.VelocityY*fixedDelta;
   }
   fixedTime-=fixedDelta;
  }
 }
 void RegisterHit(SimBody a,SimBody b,TilePlane tile,int tx,int ty,double nx,double ny,bool trigger){
  if(b!=null&&a.Index>b.Index){
   var t=b;b=a;a=t;nx=-nx;ny=-ny;
  }
  var key=new ContactKey{A=a.Item,B=b==null?null:b.Item,Plane=tile,X=tx,Y=ty,Trigger=trigger};
  activeHits[key]=new ContactNormal{X=(float)nx,Y=(float)ny};
 }
 void DispatchContact(Item self,Item other,ContactKey key,float nx,float ny,int phase){
  List<Asteria.Behaviour> listeners;
  if(!callbacks.TryGetValue(self,out listeners)||removed.Contains(self))return;
  if(key.Trigger){
   foreach(var component in listeners){
    if(phase==0)component.OnTriggerEnter(other);
    else if(phase==1)component.OnTriggerStay(other);
    else component.OnTriggerExit(other);
   }
  }else{
   var hit=new Asteria.Contact2D{Other=other,Map=key.Plane==null?null:key.Plane.Name,CellX=key.X,CellY=key.Y,NormalX=nx,NormalY=ny};
   foreach(var component in listeners){
    if(phase==0)component.OnCollisionEnter(hit);
    else if(phase==1)component.OnCollisionStay(hit);
    else component.OnCollisionExit(hit);
   }
  }
 }
 void Notify(ContactKey k,ContactNormal normal,int phase){
  DispatchContact(k.A,k.B,k,normal.X,normal.Y,phase);
  if(k.B!=null)DispatchContact(k.B,k.A,k,-normal.X,-normal.Y,phase);
 }
 void FinishContacts(){
  foreach(var pair in priorHits){
   var key=pair.Key;
   if(key.Trigger||activeHits.ContainsKey(key))continue;
   if(key.B==null){
    SimBody entity;
    if(!physics.TryGetValue(key.A,out entity))continue;
    var shape=entity.Shape;double normalX=pair.Value.X,normalY=pair.Value.Y;
    if(key.Plane!=null){
     var cell=key.Plane.Get(key.X,key.Y);
     if(cell==null||!cell.Solid&&cell.Edges==0||!key.A.Collidable||key.A.IsTrigger||key.A.Body.IgnoreTiles)continue;
     bool near=false;
     for(int piece=0;piece<5&&!near;piece++)if(cell.Blocks(piece)){double px,py;if(Math.Abs(shape.Relative(Shape2.Tile(key.Plane,cell,piece)).Distance(out px,out py))<=.00001){near=true;normalX=px;normalY=py;}}
     if(!near)continue;
    }else{
     if(!key.A.Body.ClampCollider)continue;
     double distance=key.X==1?shape.X-shape.ExtentX:key.X==-1?W-shape.X-shape.ExtentX:key.Y==1?shape.Y-shape.ExtentY:H-shape.Y-shape.ExtentY;
     if(Math.Abs(distance)>.00001)continue;
    }
    if(normalY<-.55)key.A.Body.Grounded=true;
    if(Math.Abs(normalX)>.55)key.A.Body.HitWall=true;
    activeHits[key]=new ContactNormal{X=(float)normalX,Y=(float)normalY};
    continue;
   }
   SimBody a,b;
   if(!physics.TryGetValue(key.A,out a)||!physics.TryGetValue(key.B,out b))continue;
   if(!key.A.Collidable||!key.B.Collidable||key.A.IsTrigger||key.B.IsTrigger||!key.A.Body.Allows(key.B.Body))continue;
   double nx,ny;
   if(Math.Abs(a.Shape.Relative(b.Shape).Distance(out nx,out ny))>.00001)continue;
   if(ny<-.55)key.A.Body.Grounded=true;
   if(ny>.55)key.B.Body.Grounded=true;
   if(Math.Abs(nx)>.55)key.A.Body.HitWall=key.B.Body.HitWall=true;
   activeHits[key]=new ContactNormal{X=(float)nx,Y=(float)ny};
  }
  physicsContacts=activeHits.Count;
  foreach(var pair in activeHits)Notify(pair.Key,pair.Value,priorHits.ContainsKey(pair.Key)?1:0);
  foreach(var pair in priorHits)if(!activeHits.ContainsKey(pair.Key))Notify(pair.Key,pair.Value,2);
  var previous=priorHits;priorHits=activeHits;activeHits=previous;activeHits.Clear();
 }
 void Impact(SimBody a,SimBody b,double nx,double ny){
  var body=a.Item.Body;
  if(ny<-.55)body.Grounded=true;
  if(Math.Abs(nx)>.55)body.HitWall=true;
  if(body.Mode==Asteria.BodyMode.Manual)return;
  var opposite=b==null?null:b.Item.Body;
  bool mobile=opposite!=null&&opposite.Mode==Asteria.BodyMode.Dynamic;
  double approach=body.VelocityX*nx+body.VelocityY*ny;
  if(mobile)approach-=opposite.VelocityX*nx+opposite.VelocityY*ny;
  if(approach>=0)return;
  double impulse=-approach*(1+(Math.Abs(approach)<15?0:body.Bounce*.01));
  if(mobile){
   double otherMass=Math.Max(1,opposite.Mass),selfMass=Math.Max(1,body.Mass);
   double transfer=impulse*selfMass/(selfMass+otherMass);
   opposite.VelocityX-=(float)(transfer*nx);opposite.VelocityY-=(float)(transfer*ny);
   impulse*=otherMass/(selfMass+otherMass);
  }
  body.VelocityX+=(float)(impulse*nx);body.VelocityY+=(float)(impulse*ny);
 }
 void Boundary(SimBody a){
  if(current.InfiniteWorld)return;
  var item=a.Item;var body=item.Body;
  double x0=0,y0=0,x1=W,y1=H;
  if(body.ClampCollider){
   var s=a.Shape;
   x0=s.ExtentX-item.OffsetX;y0=s.ExtentY-item.OffsetY;
   x1=W-s.ExtentX-item.OffsetX;y1=H-s.ExtentY-item.OffsetY;
   if(x1<x0)x0=x1=W*.5-item.OffsetX;
   if(y1<y0)y0=y1=H*.5-item.OffsetY;
  }
  if(a.X<x0||a.X>x1){
   int nx=a.X<x0?1:-1;
   a.X=Math.Max(x0,Math.Min(x1,a.X));Impact(a,null,nx,0);
   if(body.ClampCollider)RegisterHit(a,null,null,nx,0,nx,0,false);
  }
  if(a.Y<y0||a.Y>y1){
   int ny=a.Y<y0?1:-1;
   a.Y=Math.Max(y0,Math.Min(y1,a.Y));Impact(a,null,0,ny);
   if(body.ClampCollider)RegisterHit(a,null,null,0,ny,0,ny,false);
  }
 }
 void SweepMotion(SimBody a){
  var item=a.Item;var body=item.Body;
  double dx=a.TravelX,dy=a.TravelY;
  if(!item.Collidable||item.IsTrigger){a.X+=dx;a.Y+=dy;Boundary(a);return;}
  for(int pass=0;pass<6;pass++){
   if(Math.Abs(dx)+Math.Abs(dy)<1e-8&&body.Mode!=Asteria.BodyMode.Dynamic)break;
   Shape2 shape=a.Shape;
   SweepHit best=SweepHit.Miss;
   SimBody other=null;TilePlane map=null;int tx=0,ty=0;
   foreach(var b in spatial.Query(shape,dx,dy)){
    if(b==a||b.Item.IsTrigger||!body.Allows(b.Item.Body))continue;
    physicsChecks++;
    var candidate=shape.Sweep(b.Shape,dx,dy);
    if(candidate.Time<best.Time){best=candidate;other=b;}
   }
   if(!body.IgnoreTiles)foreach(var plane in current.Maps){
    var blocks=plane.Area((float)(shape.X-shape.ExtentX+Math.Min(0,dx)),(float)(shape.Y-shape.ExtentY+Math.Min(0,dy)),
     (float)(shape.X+shape.ExtentX+Math.Max(0,dx)),(float)(shape.Y+shape.ExtentY+Math.Max(0,dy)));
    foreach(var cell in blocks){
     if(!cell.Solid&&cell.Edges==0)continue;
     for(int piece=0;piece<5;piece++){
      if(!cell.Blocks(piece))continue;physicsChecks++;
      var candidate=shape.Sweep(Shape2.Tile(plane,cell,piece),dx,dy);
      if(candidate.Time<best.Time){best=candidate;other=null;map=plane;tx=cell.X;ty=cell.Y;}
     }
    }
   }
   if(!best.Valid){a.X+=dx;a.Y+=dy;break;}
   a.X+=dx*best.Time+best.X*best.Depth;
   a.Y+=dy*best.Time+best.Y*best.Depth;
   RegisterHit(a,other,map,tx,ty,best.X,best.Y,false);
   Impact(a,other,best.X,best.Y);
   dx*=1-best.Time;dy*=1-best.Time;
   double vn=dx*best.X+dy*best.Y;
   if(vn<0){
    double reflect=body.Mode==Asteria.BodyMode.Manual?1:1+body.Bounce*.01;
    dx-=reflect*vn*best.X;dy-=reflect*vn*best.Y;
   }
   if(Math.Abs(dx)+Math.Abs(dy)<1e-8&&best.Depth<1e-7)break;
  }
  Boundary(a);
 }
 void DetectTriggers(){
  spatial.Clear();
  foreach(var a in actors)if(a.Item.Collidable)spatial.Add(a,a.Before,a.X-a.LastX,a.Y-a.LastY);
  foreach(var a in actors){
   if(!a.Item.Collidable||!a.Item.IsTrigger)continue;
   var before=a.Before;double dx=a.X-a.LastX,dy=a.Y-a.LastY;
   foreach(var b in spatial.Query(before,dx,dy)){
    if(a==b||(b.Item.IsTrigger&&b.Index<a.Index)||!a.Item.Body.Allows(b.Item.Body))continue;
    physicsChecks++;
    bool touching=a.Shape.Overlaps(b.Shape,0);
    if(!touching&&!before.Overlaps(b.Before,0)){
     var swept=before.Sweep(b.Before,dx-(b.X-b.LastX),dy-(b.Y-b.LastY));
     touching=swept.Valid;
    }
    if(touching)RegisterHit(a,b,null,0,0,0,0,true);
   }
  }
 }
 internal void ResolveMotion(float dt){
  physicsChecks=0;AdvanceVelocity(dt);
  bool needsSolids=false,needsTriggers=false;
  foreach(var a in actors){
   var o=a.Item;
   o.Body.HitWall=o.Body.Grounded=false;
   a.TravelX=SafeNumber((double)o.X-a.FromX+a.TravelX);
   a.TravelY=SafeNumber((double)o.Y-a.FromY+a.TravelY);
   if(o.Collidable){
    if(o.IsTrigger)needsTriggers=true;
    else if(a.TravelX!=0||a.TravelY!=0||o.Body.Mode==Asteria.BodyMode.Dynamic)needsSolids=true;
   }
  }
  // A stationary manual collider can still be hit by any moving body.
  if(needsSolids){
   spatial.Clear();
   foreach(var a in actors)if(a.Item.Collidable&&!a.Item.IsTrigger)spatial.Add(a,a.Before,a.TravelX,a.TravelY);
  }
  foreach(var a in actors){
   if(a.TravelX==0&&a.TravelY==0&&a.Item.Parent==null&&a.Item.Body.Mode!=Asteria.BodyMode.Dynamic&&
      (current.InfiniteWorld||(!a.Item.Body.ClampCollider&&a.X>=0&&a.Y>=0&&a.X<=W&&a.Y<=H)))continue;
   SweepMotion(a);
   a.Item.X=(int)Math.Round(a.X);a.Item.Y=(int)Math.Round(a.Y);
  }
  if(needsTriggers)DetectTriggers();
  FinishContacts();

 }
}
