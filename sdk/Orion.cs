using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Asteria;

public class Piloto : Behaviour {
 public override void Start(){Hud.WinText="Rota concluída";Hud.Caption="Farol de Órion";}
 public override void Update(float dt){
  int dx=Input.Axis("Esquerda","Direita"),dy=Input.Axis("Cima","Baixo");
  if(dx==0&&dy==0)return;
  Self.Grau=(int)Math.Round(Math.Atan2(dy,dx)*180/Math.PI);
  int speed=dx*dy==0?4:3;
  Move(dx*speed,dy*speed);
 }
}
public class Pulso : Behaviour {
 bool coletado;
 public override void Start(){RegisterGoal();}
 public override void Update(float dt){Self.Grau=(Self.Grau+2)%360;}
 public override void OnTriggerEnter(Item other){
  if(coletado||other!=Player)return;
  coletado=true;AddScore(1);CompleteGoal();DestroySelf();
 }
}
static class Program {
 static void Art(Project p,string name,int w,int h,Action<Graphics> paint){
  using(var bmp=new Bitmap(w,h))using(var g=Graphics.FromImage(bmp))using(var bytes=new MemoryStream()){
   g.SmoothingMode=SmoothingMode.AntiAlias;paint(g);
   bmp.Save(bytes,ImageFormat.Png);p.Add(name+".png",bytes.ToArray(),false);
  }
 }
 static Project Create(){
  var p=new Project();p.Scenes.Add(new Scene{Name="Órion",Width=960,Height=540});
  Art(p,"Céu",960,540,g=>{
   using(var sky=new LinearGradientBrush(new Point(0,0),new Point(960,540),Color.FromArgb(11,17,43),Color.FromArgb(27,53,86)))g.FillRectangle(sky,0,0,960,540);
   var rng=new Random(21);
   using(var stars=new SolidBrush(Color.FromArgb(150,178,219,248)))
    for(int i=0;i<350;i++){int r=rng.Next(1,4);g.FillEllipse(stars,rng.Next(960),rng.Next(540),r,r);}
   using(var pen=new Pen(Color.FromArgb(68,114,193,226),2)){
    pen.DashStyle=DashStyle.Dot;
    for(int i=0;i<4;i++)g.DrawEllipse(pen,105-i*90,120-i*40,750+i*180,300+i*80);
   }
   using(var ring=new Pen(Color.FromArgb(145,121,194,222),5)){
    g.FillEllipse(Brushes.DarkSlateBlue,665,342,136,136);g.DrawEllipse(ring,634,394,198,31);
   }
  });
  Art(p,"Nave",48,40,g=>{
   g.FillPolygon(Brushes.Turquoise,new[]{new Point(1,12),new Point(22,20),new Point(1,28)});
   g.FillPolygon(Brushes.WhiteSmoke,new[]{new Point(8,1),new Point(47,20),new Point(8,39),new Point(17,20)});
   g.FillEllipse(Brushes.CadetBlue,22,15,10,10);
  });
  Art(p,"Sinal",46,46,g=>{
   using(var halo=new SolidBrush(Color.FromArgb(65,255,205,88)))g.FillEllipse(halo,0,0,46,46);
   g.FillPolygon(Brushes.Gold,new[]{new Point(23,5),new Point(35,23),new Point(23,41),new Point(11,23)});
   g.FillEllipse(Brushes.LemonChiffon,18,18,10,10);
  });
  p.Place(0,480,270,960,540,0,null);
  var pilot=p.Place(1,100,270,48,40,2,null);
  pilot.CameraTarget=pilot.Collidable=pilot.Body.ClampCollider=true;
  foreach(var point in new[]{new Point(300,270),new Point(620,155),new Point(835,340)}){
   var signal=p.Place(2,point.X,point.Y,46,46,1,null);
   signal.IsTrigger=signal.Collidable=true;
  }
  return p;
 }
 [STAThread] public static int Main(string[] args){
  using(var game=new Game2D(Create()))
  using(var font=new Font("Segoe UI",15,FontStyle.Bold))
  using(var small=new Font("Segoe UI",10)){
   game.Attach("Nave",()=>new Piloto());game.Attach("Sinal",()=>new Pulso());
   game.Start();
   game.Overlay=(g,s)=>{
    g.DrawString("FAROL DE ÓRION",font,Brushes.WhiteSmoke,20,17);
    g.DrawString("SINAIS    "+game.Score+" / 3",font,Brushes.Gold,s.Width-176,17);
    g.DrawString("WASD ou setas para pilotar     •     Esc para sair",small,Brushes.LightSteelBlue,22,s.Height-40);
    if(game.Result!=null)g.DrawString(game.Result,font,Brushes.Turquoise,s.Width/2-88,s.Height/2);
   };
   if(Array.IndexOf(args,"--teste")>=0){
    using(var bmp=new Bitmap(960,540))using(var g=Graphics.FromImage(bmp)){
     game.Draw(g,bmp.Size);if(bmp.GetPixel(300,270).R<200)return 3;
     if(Array.IndexOf(args,"--captura")>=0)bmp.Save("Orion.png",ImageFormat.Png);
    }
    foreach(var target in new[]{new Point(300,270),new Point(620,155),new Point(835,340)}){
     for(int i=0;i<180&&game.Result==null;i++){
      var hero=game.Find("Nave");int x=target.X-hero.X,y=target.Y-hero.Y;
      if(Math.Abs(x)<5&&Math.Abs(y)<5)break;
      game.SetKey(Keys.Right,x>4);game.SetKey(Keys.Left,x< -4);
      game.SetKey(Keys.Up,y< -4);game.SetKey(Keys.Down,y>4);game.Step(1f/60);
     }
    }
    return game.Score==3&&game.Find("Sinal")==null&&game.Result=="Rota concluída"?0:2;
   }
   game.Run("Farol de Órion");
  }
  return 0;
 }
}
