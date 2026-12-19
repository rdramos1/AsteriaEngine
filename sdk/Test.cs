using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using Asteria;
class Test {
 class Pilot:Behaviour{
  public static int Events,Stops,Fixed;
  public override void Update(float dt){Move(Input.Axis("Left","Right")*4,0);}
  public override void OnEvent(SceneEvent e){if(e.Name=="Coin")Events++;}
  public override void FixedUpdate(float dt){Fixed++;}
  public override void Stop(){Stops++;}
 }
 class Coin:Behaviour{
  public override void Start(){RegisterGoal();}
  public override void OnTriggerEnter(Item other){
   if(other!=Player)return;
   AddScore(1);Emit("Coin");CompleteGoal();DestroySelf();
  }
 }
 static void Check(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("OK "+label);}
 [STAThread] static int Main(string[] args){
  Check(typeof(Behaviour).Assembly.GetType("Studio")==null,"Editor-free DLL");
  var p=new Project();p.Scenes.Add(new Scene{Name="A",Width=320,Height=180});p.Scenes.Add(new Scene{Name="B"});
  using(var img=new Bitmap(16,16))using(var g=Graphics.FromImage(img))using(var data=new MemoryStream()){
   g.Clear(Color.Cyan);img.Save(data,ImageFormat.Png);p.Add("blue.png",data.ToArray(),false);
  }
  var hero=p.Place(0,20,90,16,16,1,null);hero.Name="Hero";hero.CameraTarget=hero.Collidable=true;
  var coin=p.Place(0,70,90,16,16,1,null);coin.Name="Coin";coin.IsTrigger=coin.Collidable=true;
  var wall=p.Place(0,140,90,16,48,1,null);wall.Name="Wall";wall.Collidable=true;
  using(var game=new Game2D(p)){
   game.Muted=true;game.Attach("Hero",()=>new Pilot());game.Attach("Coin",()=>new Coin());
   game.Start();game.Hud.AutomaticVictory=false;
   using(var bmp=new Bitmap(320,180))using(var g=Graphics.FromImage(bmp)){
    game.Draw(g,bmp.Size);Check(bmp.GetPixel(20,90).ToArgb()==Color.Cyan.ToArgb(),"Sprite pixel");
   }
   game.SetKey(Keys.Right,true);
   for(int i=0;i<50;i++)game.Step(1f/60);
   Check(game.Score==1&&game.Find("Coin")==null&&Pilot.Events==1,"Trigger, event, removal and single point");
   Check(game.Find("Hero").X==124&&Pilot.Fixed>0,"Action, collision and fixed step");
   Check(!game.LoadScene("missing")&&game.LoadScene("B"),"Transition request");
   game.Step(.01f);
   Check(game.SceneName=="B"&&game.Score==0&&Pilot.Stops==1&&hero.X==20,"Stop, scene change and isolation");
  }
  var canopy=p.Place(0,20,90,40,48,3,null);canopy.Name="Canopy";canopy.Opacity=87;canopy.ColliderWidth=6;canopy.ColliderHeight=5;canopy.OffsetY=21;
  hero.Tag="unit";
  using(var game=new Game2D(p)){
   game.Attach("Canopy",()=>new OcclusionFade{TargetTag="unit",FadeSeconds=0});
   game.Start();game.Step(.016f);
   var instance=game.Find("Canopy");Check(instance.Opacity==35&&instance.ColliderWidth==6,"Optional fade by tag keeps trunk hitbox");
   game.Find("Hero").X=220;game.Step(.016f);Check(instance.Opacity==87,"Fade restores original opacity after exit");
  }
  foreach(var file in args){
   var project=Project.Load(file);
   using(var game=new Game2D(project))using(var bmp=new Bitmap(640,360))using(var g=Graphics.FromImage(bmp)){
    game.Start();game.Step(.016f);game.Draw(g,bmp.Size);
    Check(game.SceneName!=null,".ely data "+Path.GetFileName(file));
   }
  }
  return 0;
 }
}
