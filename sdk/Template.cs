using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Asteria;

public class Movement : Behaviour {
 public override void Update(float dt){
  Move(4*Input.Axis("Left","Right"),4*Input.Axis("Up","Down"));
 }
}
static class Program {
 [STAThread] public static int Main(string[] args){
  var project=new Project();
  project.Scenes.Add(new Scene{Name="Start",Width=960,Height=540});
  using(var bmp=new Bitmap(32,32))using(var g=Graphics.FromImage(bmp))using(var bytes=new MemoryStream()){
   g.FillEllipse(Brushes.Turquoise,1,1,30,30);
   bmp.Save(bytes,ImageFormat.Png);project.Add("Player.png",bytes.ToArray(),false);
  }
  var hero=project.Place(0,480,270,32,32,1,null);
  hero.CameraTarget=hero.Collidable=true;hero.Body.ClampCollider=true;
  using(var game=new Game2D(project)){
   game.Attach("Player",()=>new Movement());
   game.Start();
   if(Array.IndexOf(args,"--test")>=0){
    game.SetKey(Keys.Right,true);game.Step(1f/60);
    return game.Find("Player").X==484?0:1;
   }
   game.Run("My game");
  }
  return 0;
 }
}
