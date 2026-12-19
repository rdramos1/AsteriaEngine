using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using Asteria;
class Teste {
 class Pilot:Behaviour{
  public static int Events,Stops,Fixed;
  public override void Update(float dt){Move(Input.Axis("Esquerda","Direita")*4,0);}
  public override void OnEvent(SceneEvent e){if(e.Name=="Moeda")Events++;}
  public override void FixedUpdate(float dt){Fixed++;}
  public override void Stop(){Stops++;}
 }
 class Coin:Behaviour{
  public override void Start(){RegisterGoal();}
  public override void OnTriggerEnter(Item other){
   if(other!=Player)return;
   AddScore(1);Emit("Moeda");CompleteGoal();DestroySelf();
  }
 }
 static void Check(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("OK "+label);}
 [STAThread] static int Main(string[] args){
  Check(typeof(Behaviour).Assembly.GetType("Studio")==null,"DLL sem editor");
  var p=new Project();p.Scenes.Add(new Scene{Name="A",Width=320,Height=180});p.Scenes.Add(new Scene{Name="B"});
  using(var img=new Bitmap(16,16))using(var g=Graphics.FromImage(img))using(var data=new MemoryStream()){
   g.Clear(Color.Cyan);img.Save(data,ImageFormat.Png);p.Add("azul.png",data.ToArray(),false);
  }
  var hero=p.Place(0,20,90,16,16,1,null);hero.Nome="Hero";hero.CameraTarget=hero.Collidable=true;
  var coin=p.Place(0,70,90,16,16,1,null);coin.Nome="Coin";coin.IsTrigger=coin.Collidable=true;
  var wall=p.Place(0,140,90,16,48,1,null);wall.Nome="Wall";wall.Collidable=true;
  using(var game=new Game2D(p)){
   game.Muted=true;game.Attach("Hero",()=>new Pilot());game.Attach("Coin",()=>new Coin());
   game.Start();game.Hud.AutomaticVictory=false;
   using(var bmp=new Bitmap(320,180))using(var g=Graphics.FromImage(bmp)){
    game.Draw(g,bmp.Size);Check(bmp.GetPixel(20,90).ToArgb()==Color.Cyan.ToArgb(),"pixel do sprite");
   }
   game.SetKey(Keys.Right,true);
   for(int i=0;i<50;i++)game.Step(1f/60);
   Check(game.Score==1&&game.Find("Coin")==null&&Pilot.Events==1,"gatilho, evento, remoção e ponto único");
   Check(game.Find("Hero").X==124&&Pilot.Fixed>0,"ação, colisão e passo fixo");
   Check(!game.LoadScene("ausente")&&game.LoadScene("B"),"pedido de transição");
   game.Step(.01f);
   Check(game.SceneName=="B"&&game.Score==0&&Pilot.Stops==1&&hero.X==20,"Stop, troca de cena e isolamento");
  }
  foreach(var file in args){
   var project=Project.Load(file);
   using(var game=new Game2D(project))using(var bmp=new Bitmap(640,360))using(var g=Graphics.FromImage(bmp)){
    game.Start();game.Step(.016f);game.Draw(g,bmp.Size);
    Check(game.SceneName!=null,"dados .ely "+Path.GetFileName(file));
   }
  }
  return 0;
 }
}
