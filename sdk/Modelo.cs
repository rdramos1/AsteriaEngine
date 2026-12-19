using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Asteria;

public class Movimento : Behaviour {
 public override void Update(float dt){
  Move(4*Input.Axis("Esquerda","Direita"),4*Input.Axis("Cima","Baixo"));
 }
}
static class Program {
 [STAThread] public static int Main(string[] args){
  var project=new Project();
  project.Scenes.Add(new Scene{Name="Início",Width=960,Height=540});
  using(var bmp=new Bitmap(32,32))using(var g=Graphics.FromImage(bmp))using(var bytes=new MemoryStream()){
   g.FillEllipse(Brushes.Turquoise,1,1,30,30);
   bmp.Save(bytes,ImageFormat.Png);project.Add("Jogador.png",bytes.ToArray(),false);
  }
  var hero=project.Place(0,480,270,32,32,1,null);
  hero.CameraTarget=hero.Collidable=true;hero.Body.ClampCollider=true;
  using(var game=new Game2D(project)){
   game.Attach("Jogador",()=>new Movimento());
   game.Start();
   if(Array.IndexOf(args,"--teste")>=0){
    game.SetKey(Keys.Right,true);game.Step(1f/60);
    return game.Find("Jogador").X==484?0:1;
   }
   game.Run("Meu jogo");
  }
  return 0;
 }
}
