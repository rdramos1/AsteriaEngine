using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Studio {
 readonly PhysicsWorld simulation=new PhysicsWorld();
 int physicsChecks{get{return simulation.physicsChecks;}}
 int physicsContacts{get{return simulation.physicsContacts;}}
 Dictionary<ContactKey,ContactNormal> priorHits{get{return simulation.priorHits;}}
 Dictionary<Item,SimBody> physics{get{return simulation.physics;}}
 Dictionary<Item,List<Asteria.Behaviour>> callbacks{get{return simulation.callbacks;}}
 void SyncSimulation(){
  simulation.current=current;simulation.live=live;simulation.run=run;simulation.removed=removed;
 }
 void PhysicsReset(){SyncSimulation();simulation.PhysicsReset();}
 void PhysicsBind(){SyncSimulation();simulation.PhysicsBind();}
 void BeforeMotion(){SyncSimulation();simulation.BeforeMotion();}
 void ResolveMotion(float dt){simulation.ResolveMotion(dt);RetireObjects();}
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
