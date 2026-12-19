using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Studio {
 readonly Dictionary<Item,SimBody> physics=new Dictionary<Item,SimBody>();
 readonly List<SimBody> actors=new List<SimBody>();
 readonly SpatialGrid spatial=new SpatialGrid();
 Dictionary<ContactKey,ContactNormal> priorHits=new Dictionary<ContactKey,ContactNormal>();
 Dictionary<ContactKey,ContactNormal> activeHits=new Dictionary<ContactKey,ContactNormal>();
 readonly Dictionary<Item,List<Asteria.Behaviour>> callbacks=new Dictionary<Item,List<Asteria.Behaviour>>();
 int physicsChecks,physicsContacts;
 double fixedTime;
 const double fixedDelta=1.0/120;
 void PhysicsReset(){
  priorHits.Clear();activeHits.Clear();fixedTime=0;
  spatial.Clear();actors.Clear();physics.Clear();callbacks.Clear();
  foreach(var o in run)o.Body.Reset();
 }
 void PhysicsBind(){
  callbacks.Clear();
  foreach(var script in live){
   List<Asteria.Behaviour> group;
   if(!callbacks.TryGetValue(script.Self,out group)){group=new List<Asteria.Behaviour>();callbacks.Add(script.Self,group);}
   group.Add(script);
  }
 }
 void BeforeMotion(){
  actors.Clear();int index=0;
  foreach(var item in run){
   SimBody b;
   if(!physics.TryGetValue(item,out b)){
    b=new SimBody{Item=item,X=item.X,Y=item.Y};physics.Add(item,b);
   }
   b.Sync();b.Index=index++;actors.Add(b);
  }
 }
 static double SafeNumber(double v){
  if(double.IsNaN(v)||double.IsInfinity(v))throw new ArithmeticException("Velocidade ou deslocamento inválido.");
  return Math.Min(100000,Math.Max(-100000,v));
 }
 void AdvanceVelocity(float dt){
  fixedTime+=Math.Min(.1,Math.Max(0,dt));
  while(fixedTime+1e-10>=fixedDelta){
   foreach(var b in live)if(physics.ContainsKey(b.Self)&&!removed.Contains(b.Self))b.FixedUpdate((float)fixedDelta);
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
     if(cell==null||!cell.Solid||!key.A.Collidable||key.A.IsTrigger||key.A.Body.IgnoreTiles)continue;
     var tile=Shape2.Tile(key.Plane,cell);
     if(Math.Abs(shape.Relative(tile).Distance(out normalX,out normalY))>.00001)continue;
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
  var item=a.Item;var body=item.Body;var s=a.Shape;
  double x0=0,y0=0,x1=W,y1=H;
  if(body.ClampCollider){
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
     if(!cell.Solid)continue;
     physicsChecks++;
     var candidate=shape.Sweep(Shape2.Tile(plane,cell),dx,dy);
     if(candidate.Time<best.Time){best=candidate;other=null;map=plane;tx=cell.X;ty=cell.Y;}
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
 void ResolveMotion(float dt){
  physicsChecks=0;AdvanceVelocity(dt);
  spatial.Clear();
  foreach(var a in actors){
   var o=a.Item;
   o.Body.HitWall=o.Body.Grounded=false;
   a.TravelX=SafeNumber((double)o.X-a.FromX+a.TravelX);
   a.TravelY=SafeNumber((double)o.Y-a.FromY+a.TravelY);
   if(o.Collidable&&!o.IsTrigger)spatial.Add(a,a.Before,a.TravelX,a.TravelY);
  }
  foreach(var a in actors){
   SweepMotion(a);
   a.Item.X=(int)Math.Round(a.X);a.Item.Y=(int)Math.Round(a.Y);
  }
  DetectTriggers();FinishContacts();
  RetireObjects();
 }
}
partial class Studio {
 void EditGravity(){
  using(var f=Config("Gravidade da cena",196)){
   var gx=NumberBox(f,"Horizontal • px/s²",15,current.GravityX,-50000,50000);
   var gy=NumberBox(f,"Vertical • px/s²",55,current.GravityY,-50000,50000);
   Title(f,"Afeta apenas corpos dinâmicos.",96,95,265);
   f.AcceptButton=Btn(f,"Aplicar",225,146,125,()=>{current.GravityX=(int)gx.Value;current.GravityY=(int)gy.Value;Changed();f.Close();},true);
   f.ShowDialog(this);
  }
 }
 void EditBody(){
  if(pick==null)return;
  var b=pick.Body;
  using(var f=Config("Corpo físico  /  "+pick.Nome,555)){
   Title(f,"Movimento",16,10,130);Title(f,"Geometria",200,10,140);
   var mode=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},16,42,166,30);
   mode.Items.AddRange(new string[]{"Manual","Cinemático","Dinâmico"});mode.SelectedIndex=(int)b.Mode;
   var shape=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},200,42,150,30);
   shape.Items.AddRange(new string[]{"Caixa","Círculo"});shape.SelectedIndex=(int)b.Shape;
   var x=NumberBox(f,"Velocidade X • px/s",84,b.InitialX,-100000,100000);
   var y=NumberBox(f,"Velocidade Y • px/s",122,b.InitialY,-100000,100000);
   var g=NumberBox(f,"Gravidade (%)",160,b.GravityScale,-2000,2000);
   var m=NumberBox(f,"Massa (100 = 1)",198,b.Mass,1,100000);
   var drag=NumberBox(f,"Arrasto (100 = 1/s)",236,b.Drag,0,10000);
   var bounce=NumberBox(f,"Restituição (%)",274,b.Bounce,0,100);
   var group=NumberBox(f,"Grupo de colisão",312,b.Group,0,15);
   var mask=NumberBox(f,"Máscara de grupos",350,b.Mask,0,65535);
   var bounds=Put(f,new CheckBox{Text="Conter todo o colisor na cena",Checked=b.ClampCollider},16,392,335,30);
   var ignore=Put(f,new CheckBox{Text="Ignorar blocos sólidos",Checked=b.IgnoreTiles},16,426,335,30);
   Put(f,new Label{Text="Ative Colisível para detectar outros corpos."},16,464,340,35).ForeColor=dim;
   Action refresh=()=>{g.Enabled=m.Enabled=drag.Enabled=mode.SelectedIndex==2;x.Enabled=y.Enabled=bounce.Enabled=mode.SelectedIndex!=0;};
   mode.SelectedIndexChanged+=(s,e)=>refresh();refresh();
   f.AcceptButton=Btn(f,"Aplicar",225,505,125,()=>{
    b.Mode=(Asteria.BodyMode)mode.SelectedIndex;b.Shape=(Asteria.ColliderKind)shape.SelectedIndex;
    b.InitialX=(int)x.Value;b.InitialY=(int)y.Value;b.GravityScale=(int)g.Value;b.Mass=(int)m.Value;
    b.Drag=(int)drag.Value;b.Bounce=(int)bounce.Value;b.Group=(int)group.Value;b.Mask=(int)mask.Value;
    b.ClampCollider=bounds.Checked;b.IgnoreTiles=ignore.Checked;Changed();f.Close();
   },true);f.ShowDialog(this);
  }
 }
}

partial class Studio {
 void VerifyPhysics(string dir){
  var test=Project.ClassicFixture();var level=test.Scenes[0];level.Items.Clear();
  var ball=test.Place(0,60,100,20,20,0,null);ball.Collidable=true;
  var wall=test.Place(0,210,100,2,150,0,null);wall.Collidable=true;
  wall.ColliderWidth=2;ball.Body.Shape=Asteria.ColliderKind.Circle;ball.Body.Group=3;
  level.GravityY=1200;
  var path=Path.Combine(dir,"fisica.ely");test.Save(path);test.Release();
  var loaded=Project.Load(path);
  Expect(loaded.Scenes[0].GravityY==1200&&loaded.Scenes[0].Items[0].Body.Group==3&&loaded.Scenes[0].Items[0].Body.Shape==Asteria.ColliderKind.Circle,"Corpo, geometria e gravidade persistem");
  SetProject(loaded,null);EnterScene(scene);
  ball=run[0];wall=run[1];
  Action step=()=>{BeforeMotion();ResolveMotion(1f/60);};
  BeforeMotion();ball.X=650;ResolveMotion(.016f);
  Expect(ball.X==199&&ball.Body.HitWall&&physicsContacts==1,"Colisor circular bloqueado por parede de 2 px após salto de 590 px");
  step();Expect(physicsContacts==1&&ball.Body.HitWall,"Contato mantido em repouso");
  wall.Body.Mask=1;BeforeMotion();ball.X=320;ResolveMotion(.016f);
  Expect(ball.X==320&&physicsContacts==0,"Máscara bilateral deixa atravessar");
  wall.Body.Mask=65535;wall.IsTrigger=true;BeforeMotion();ball.X=60;ResolveMotion(.016f);
  Expect(ball.X==60&&physicsContacts==1,"Gatilho fino registra passagem entre quadros");
  step();Expect(physicsContacts==0,"Saída de gatilho após travessia");
  wall.IsTrigger=false;wall.X=100;wall.Y=320;wall.ColliderWidth=200;wall.ColliderHeight=20;
  ball.Body.Mode=Asteria.BodyMode.Dynamic;
  for(int i=0;i<100;i++)step();
  Expect(ball.Y==300&&ball.Body.Grounded&&Math.Abs(ball.Body.VelocityY)<.01,"Queda sob gravidade e apoio estável");
  ball.Body.Impulse(0,-200);step();Expect(ball.Y<300&&!ball.Body.Grounded,"Impulso tira corpo do chão");
  ball.Body.Bounce=100;ball.Body.VelocityY=600;step();
  Expect(ball.Body.VelocityY<0,"Restituição inverte velocidade vertical");
  var box=new Shape2{HalfX=10,HalfY=10};
  var circle=new Shape2{X=-30,Y=14,Radius=5};
  var hit=circle.Sweep(box,60,0);
  Expect(hit.Valid&&Math.Abs(hit.Time-17.0/60)<1e-6,"Tempo analítico de impacto no canto arredondado");
  run.Remove(wall);ball.Body.Mode=Asteria.BodyMode.Manual;ball.Body.ClampCollider=true;
  BeforeMotion();ball.Y=H+100;ResolveMotion(.016f);step();
  Expect(ball.Body.Grounded&&physicsContacts==1,"Contato parado no limite da cena");
  BeforeMotion();ball.Y=H-45;ResolveMotion(.016f);Expect(!ball.Body.Grounded&&physicsContacts==0,"Saída do limite remove contato");
  var ground=new TilePlane{Size=40};ground.Set(2,8,new TileCell{Solid=true});scene.Maps.Add(ground);
  ball.X=100;ball.Y=200;BeforeMotion();ball.Y=500;ResolveMotion(.016f);step();
  Expect(ball.Y==310&&ball.Body.Grounded&&physicsContacts==1,"Contato em repouso sobre bloco sólido");
  ball.Body.IgnoreTiles=true;step();Expect(physicsContacts==0,"Ignorar blocos encerra contato existente");
  VerifySweeps(10000);
  Expect(!new Shape2{X=-30,Y=20,HalfX=10,HalfY=10}.Sweep(box,50,0).Valid,"Deslizamento tangencial sem prender nas juntas");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}

partial class Studio {
 // Oráculo independente pela distância ao retângulo. Busca o mínimo convexo ao longo do segmento.
 static double Separation(Shape2 r,double vx,double vy,double t){
  double dx=Math.Abs(r.X+t*vx)-r.HalfX,dy=Math.Abs(r.Y+t*vy)-r.HalfY;
  if(dx<=0||dy<=0)return Math.Max(dx,dy)-r.Radius;
  return Math.Sqrt(dx*dx+dy*dy)-r.Radius;
 }
 void VerifySweeps(int count){
  var random=new Random(369125);
  int hits=0;
  for(int i=0;i<count;i++){
   var start=new Shape2{X=200*random.NextDouble()-100,Y=200*random.NextDouble()-100};
   var other=new Shape2();
   if((i&1)!=0)start.Radius=1+random.NextDouble()*24;
   else{start.HalfX=random.NextDouble()*40;start.HalfY=random.NextDouble()*40;}
   if((i&2)!=0)other.Radius=1+random.NextDouble()*24;
   else{other.HalfX=random.NextDouble()*40;other.HalfY=random.NextDouble()*40;}
   var r=start.Relative(other);
   if(Separation(r,0,0,0)<=1e-6)continue;
   double vx=random.NextDouble()*350-175,vy=random.NextDouble()*350-175;
   double lo=0,hi=1;
   for(int k=0;k<55;k++){
    double a=(2*lo+hi)/3,b=(lo+2*hi)/3;
    if(Separation(r,vx,vy,a)<Separation(r,vx,vy,b))hi=b;else lo=a;
   }
   var result=start.Sweep(other,vx,vy);
   bool expected=Separation(r,vx,vy,(lo+hi)/2)<0;
   if(expected!=result.Valid)throw new Exception("Varredura divergente na amostra "+i);
   if(!expected)continue;
   hits++;
   double impact=Separation(r,vx,vy,result.Time);
   if(Math.Abs(impact)>.000001||Math.Abs(result.X*result.X+result.Y*result.Y-1)>.000001||result.X*vx+result.Y*vy>0)
    throw new Exception("Normal ou tempo de contato inválido em "+i);
  }
  Expect(hits>count/10,"Varredura de formas em "+count+" amostras, com "+hits+" impactos confirmados");
 }
}
