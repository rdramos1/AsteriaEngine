using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing.Imaging;

public partial class Project {
 static void SkyArt(Graphics g){
  using(var sky=new LinearGradientBrush(new Point(0,0),new Point(0,575),Color.FromArgb(36,49,104),Color.FromArgb(252,200,131))){
   sky.InterpolationColors=new ColorBlend{Positions=new[]{0f,.36f,.68f,1f},Colors=new[]{Color.FromArgb(26,39,88),Color.FromArgb(107,92,168),Color.FromArgb(246,145,131),Color.FromArgb(255,218,145)}};
   g.FillRectangle(sky,0,0,2048,576);
  }
  var rng=new Random(528);
  for(int i=0;i<300;i++){
   int x=rng.Next(2048),y=rng.Next(305);
   int s=rng.Next(1,4);
   using(var b=new SolidBrush(Color.FromArgb(rng.Next(95,227),252,233,185))){
    g.FillRectangle(b,x,y,s,s);
    if(i%17==0){g.FillRectangle(b,x-4,y,10,1);g.FillRectangle(b,x,y-4,1,10);}
   }
  }
  for(int i=7;i>0;i--){
   int r=52+i*14;
   using(var light=new SolidBrush(Color.FromArgb(9,255,201,152)))g.FillEllipse(light,1000-r,209-r,r*2,r*2);
  }
  using(var sun=new LinearGradientBrush(new Point(0,155),new Point(0,267),Color.FromArgb(255,254,205),Color.FromArgb(255,204,136)))
   g.FillEllipse(sun,945,154,110,110);
  using(var needle=new Pen(Color.FromArgb(186,255,220,183),1.4f)){
   g.DrawArc(needle,928,137,144,144,244,197);
   g.DrawArc(needle,928,137,144,144,108,98);
   g.DrawEllipse(needle,902,190,196,38);
  }
  for(int i=0;i<30;i++){
   int x=rng.Next(2048),y=rng.Next(225,413),width=rng.Next(60,210);
   using(var cloud=new SolidBrush(Color.FromArgb(rng.Next(24,74),255,233,190))){
    g.FillRectangle(cloud,x,y,width,4);
    g.FillRectangle(cloud,x+width/4,y-6,width/2,6);
    g.FillRectangle(cloud,x+width/3,y-11,width/5,5);
   }
  }
  for(int layer=0;layer<3;layer++){
   using(var b=new SolidBrush(new[]{Color.FromArgb(126,111,167),Color.FromArgb(89,91,150),Color.FromArgb(51,68,111)}[layer])){
    for(int i=-60;i<2148;i+=rng.Next(35,130)){
     int y=rng.Next(265+layer*66,404+layer*50),w=rng.Next(90,270);
     g.FillPolygon(b,new[]{new Point(i-w,576),new Point(i-32,y+60),new Point(i,y),new Point(i+52,y+73),new Point(i+w,576)});
    }
   }
  }
 }
 static void PineArt(Graphics g){
  var rng=new Random(165);
  for(int i=0;i<142;i++){
   int x=rng.Next(2048),h=rng.Next(62,263);
   using(var b=new SolidBrush(Color.FromArgb(18+rng.Next(10),43+rng.Next(15),76+rng.Next(18)))){
    g.FillRectangle(b,x-3,576-h,6,h);
    for(int j=0;j<5;j++){
     int y=576-h+(j*h)/9,w=(h*(j+3))/34;
     g.FillPolygon(b,new[]{new Point(x,y-18),new Point(x+w,y+h/3),new Point(x-w,y+h/3)});
    }
   }
  }
 }
 static void Turf(Graphics g){
  g.SmoothingMode=SmoothingMode.None;
  var rng=new Random(8);
  for(int i=0;i<4;i++){
   int x=i*32;
   using(var b=new SolidBrush(Color.FromArgb(26,32,59)))g.FillRectangle(b,x,0,32,32);
   using(var b=new SolidBrush(Color.FromArgb(44,51,85))){
    g.FillRectangle(b,x+1,1,22,12);g.FillRectangle(b,x+1,17,12,8);g.FillRectangle(b,x+18,17,12,12);
   }
   using(var b=new SolidBrush(Color.FromArgb(64,72,110)))g.FillRectangle(b,x+2,16,10,2);
   if(i==3)continue;
   using(var b=new SolidBrush(Color.FromArgb(21,104,110)))g.FillRectangle(b,x,0,32,12);
   using(var b=new SolidBrush(Color.FromArgb(41,180,145))){
    g.FillRectangle(b,x,0,32,7);
    for(int j=0;j<5;j++)g.FillRectangle(b,x+rng.Next(28),6,4,rng.Next(1,10));
   }
   using(var b=new SolidBrush(Color.FromArgb(162,248,168)))g.FillRectangle(b,x,0,32,3);
   if(i==1)g.FillRectangle(Brushes.Gold,x+4,5,4,4);
  }
 }
 static void Courier(Graphics g){
  g.SmoothingMode=SmoothingMode.None;
  for(int i=0;i<6;i++){
   var s=g.Save();g.TranslateTransform(32,0);
   int rise=new[]{0,-2,-4,-2,0,1}[i];
   int step=new[]{0,3,5,0,-4,-6}[i];
   g.TranslateTransform(0,rise);
   using(var dark=new SolidBrush(Color.FromArgb(19,31,62)))
   using(var coral=new SolidBrush(Color.FromArgb(255,99,87)))
   using(var glow=new SolidBrush(Color.FromArgb(73,251,226))){
    g.FillRectangle(dark,-12,31,24,22);
    g.FillRectangle(dark,-10-step,49,8,11-rise);g.FillRectangle(dark,3+step,49,8,11-rise);
    g.FillRectangle(Brushes.SandyBrown,-10-step,56-rise,10,4);g.FillRectangle(Brushes.SandyBrown,3+step,56-rise,10,4);
    g.FillPolygon(coral,new[]{new Point(-8,32),new Point(-30,28-step),new Point(-22,35-step),new Point(-29,39-step),new Point(-6,42)});
    g.FillRectangle(Brushes.AntiqueWhite,-10,37,20,12);g.FillRectangle(Brushes.Teal,-5,40,12,6);
    g.FillRectangle(glow,-3,41,4,3);g.FillRectangle(coral,-15,30,28,9);
    g.FillRectangle(dark,-13,5,5,12);g.FillRectangle(Brushes.Gold,-14,4,7,6);
    g.FillRectangle(dark,-17,15,35,19);g.FillRectangle(dark,-13,11,27,24);
    g.FillRectangle(Brushes.Ivory,-15,17,31,14);g.FillRectangle(Brushes.Ivory,-11,13,23,20);
    g.FillRectangle(dark,-7,17,22,13);g.FillRectangle(dark,-9,19,25,9);
    g.FillRectangle(glow,-3,20,4,7);g.FillRectangle(glow,8,20,4,7);
    g.FillRectangle(Brushes.Orange,-19,20,6,8);g.FillRectangle(Brushes.White,-13,15,7,3);
    g.FillRectangle(Brushes.Ivory,10+step,40,5,8);g.FillRectangle(Brushes.DarkSlateBlue,-16-step,40,5,8);
   }
   g.Restore(s);g.TranslateTransform(64,0);
  }
 }
 static void Bloom(Graphics g){
  for(int i=0;i<6;i++){
   var saved=g.Save();g.TranslateTransform(24,24);g.RotateTransform(i*12);
   using(var glow=new SolidBrush(Color.FromArgb(42,255,193,97)))g.FillEllipse(glow,-23,-23,46,46);
   for(int j=0;j<5;j++){
    g.FillEllipse(Brushes.Orange,-6,-18,12,18);g.FillEllipse(Brushes.Gold,-5,-16,10,15);g.RotateTransform(72);
   }
   g.FillEllipse(Brushes.LemonChiffon,-7,-7,14,14);g.FillEllipse(Brushes.White,-4,-4,8,8);
   g.Restore(saved);g.TranslateTransform(48,0);
  }
 }
}
public partial class Project {
 internal const string RunnerScript=@"using System;
using Asteria;

public class Correio : Behaviour
{
    public float Velocidade = 260f;
    public float Salto = 640f;
    private float apoio;
    private float pedido;

    public override void Start()
    {
        Hud.Caption = SceneName;
        Hud.GoalLabel = ""Flores"";
        Hud.WinText = ""Jardim iluminado!"";
        Hud.Notify(""A e D para andar   ·   Espaço ou Z para saltar"", 5);
    }

    public override void Update(float dt)
    {
        var corpo = Self.Body;
        int lado = Input.Axis(""Esquerda"", ""Direita"");
        corpo.VelocityX = lado * Velocidade;
        if (lado != 0) Self.FlipX = lado < 0;
        Self.PauseAnimation(lado == 0 || !corpo.Grounded);
        apoio = corpo.Grounded ? 0.09f : Math.Max(0, apoio - dt);
        pedido = Input.Pressed(""Pular"") ? 0.12f : Math.Max(0, pedido - dt);
        if (pedido > 0 && apoio > 0)
        {
            corpo.VelocityY = -Salto;
            apoio = pedido = 0;
        }
    }
    public override void OnEvent(SceneEvent sinal)
    {
        if (sinal.Name == ""flor"") Hud.Notify(""+1   ·   Pólen de estrela"", 1f);
    }
}";
 const string FlowerScript=@"using Asteria;
public class Flor : Behaviour
{
    bool colhida;
    public override void Start(){ RegisterGoal(); }
    public override void OnTriggerEnter(Item visitante)
    {
        if (visitante != Player || colhida) return;
        colhida = true;
        AddScore(1);
        PlayAudio(""Sons/Sino.wav"", AudioChannel.Effects, 0.65f);
        CompleteGoal();
        Emit(""flor"", 1);
        DestroySelf();
    }
}";
 static void PlaySheet(Item item,Asset image,string name,int interval){
  var animation=new SpriteClip{Name=name};
  for(int i=0;i<6;i++)animation.Frames.Add(new SpriteFrame{AssetId=image.ResourceId,Columns=6,Column=i,Duration=interval});
  item.Clips.Add(animation);item.DefaultClip=name;
 }
 public static Project Gardens(){
  var p=new Project();
  p.Folders.AddRange(new[]{"Sprites","Sprites/Jardim","Scripts","Sons","Modelos"});
  var level=new Scene{Width=2048,Height=576,Name="Jardins do Céu",GravityY=1600};
  p.Scenes.Add(level);
  Artwork(p,"Poente",2048,576,SkyArt);
  Artwork(p,"Pinheiros",2048,576,PineArt);
  var turf=Artwork(p,"Musgo",128,32,Turf);
  var courier=Artwork(p,"Nilo",384,64,Courier);
  var flower=Artwork(p,"Flor",288,48,Bloom);
  foreach(var image in p.Assets)image.Folder="Sprites/Jardim";
  var original=ClassicFixture();p.Add("Sino.wav",original.Assets[5].Data,true).Folder="Sons";original.Release();
  p.Place(0,1024,288,2048,576,-4,null);
  p.Place(1,1024,288,2048,576,-2,null);
  level.Layers.Add(new Layer2D{Number=-4,Name="Poente",Locked=true,ParallaxX=21});
  level.Layers.Add(new Layer2D{Number=-2,Name="Bosque",Locked=true,ParallaxX=52});
  level.Layers.Add(new Layer2D{Number=0,Name="Solo"});
  level.Layers.Add(new Layer2D{Number=1,Name="Flores"});
  level.Layers.Add(new Layer2D{Number=2,Name="Correio"});
  var map=new TilePlane{Name="Jardineiras",Number=0,Size=32};level.Maps.Add(map);
  for(int x=0;x<64;x++){
   int first=x<11?14:x<20?11:x<29?9:x<39?12:x<50?9:12;
   for(int y=first;y<18;y++)map.Set(x,y,new TileCell{Image=turf.ResourceId,Columns=4,Column=y==first?x%3:3,Solid=true});
  }
  var robot=new Source{Name="Correio.cs",Folder="Scripts",Text=RunnerScript};
  var pickup=new Source{Name="Flor.cs",Folder="Scripts",Text=FlowerScript};
  p.Sources.Add(robot);p.Sources.Add(pickup);
  var hero=p.Place(3,92,414,64,64,2,null);
  hero.CameraTarget=true;hero.Collidable=true;hero.ColliderWidth=29;hero.ColliderHeight=48;hero.OffsetY=4;
  hero.Body.Mode=Asteria.BodyMode.Dynamic;hero.Body.ClampCollider=true;
  hero.Components.Add(new Link{Id=robot.Id});
  PlaySheet(hero,courier,"Corrida",86);
  level.Camera=new CameraSettings{TargetId=hero.Id,Width=896,Height=504,DeadX=52,DeadY=75,OffsetX=105,OffsetY=-44,LagMs=143,PixelArt=true};
  var seed=p.Place(4,222,410,48,48,1,null);
  seed.IsTrigger=seed.Collidable=true;seed.Body.Shape=Asteria.ColliderKind.Circle;
  seed.ColliderWidth=seed.ColliderHeight=36;
  seed.Components.Add(new Link{Id=pickup.Id});PlaySheet(seed,flower,"Girar",110);
  var model=p.Define(seed,"Luz de estufa","Modelos");
  foreach(var pt in new[]{new Point(534,314),new Point(832,250),new Point(1146,346),new Point(1488,250),new Point(1888,346)})level.Items.Add(model.Spawn(pt.X,pt.Y));
  return p;
 }
}
partial class Studio {
 void OpenGardens(){
  if(!Confirm())return;
  SetProject(Project.Gardens(),null);SelectItem(scene.Items.First(o=>o.IsPlayer));
  Message("Jardins do Céu  •  F5  •  Esquerda e direita para andar  •  Espaço ou Z para saltar");
 }
 void VerifyGardens(string dir){
  SetProject(Project.Gardens(),null);
  p.Save(Path.Combine(dir,"Jardins-do-Ceu.ely"));
  string exe=Path.Combine(dir,"Jardins-do-Ceu.exe");
  Package(exe);CheckPlayer(exe);bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);
  foreach(int hz in new[]{30,60,90,120}){
   EnterScene(scene);int before=mixer.Requests;
   int[] jumps={266,554,1162};int jump=0;
   for(int i=0;i<hz*12;i++){
    keys.Clear();
    if(i>hz/3)PushKey(Keys.D);
    if(jump<jumps.Length&&player.X>=jumps[jump]&&player.Body.Grounded){PushKey(Keys.Space);jump++;}
    Motion(1f/hz);
    if(i==hz&&hz==60)CaptureView(dir,"jardins-inicio");
    if(player.X>575&&player.X<585&&hz==60)CaptureView(dir,"jardins-salto");
    if(completed==6)break;
   }
   Evidence("Jardins • "+hz+" Hz • posição "+player.X+","+player.Y+" • coletou "+score+" • saltos "+jump+" • solo "+player.Body.Grounded);
   Expect(score==6&&completed==6&&mixer.Requests-before==6&&jump==3,"Jardins concluídos a "+hz+" Hz com três saltos e seis flores");
   StepOnce(true);Expect(result==hud.WinText&&result=="Jardim iluminado!","Vitória definida pelo próprio C# da fase");
   ClearControls();StopAudio();StopScripts();run=null;running=null;
  }
  bundle=null;built.Clear();SetProject(Project.ClassicFixture(),null);
 }
}


