using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using Asteria;

partial class Studio {
 int CheckGpu(string dir){
  var sample=Project.ClassicFixture();var level=sample.Scenes[0];
  level.Graphics.OpenGL=true;
  using(var game=new Game2D(sample))
  using(var image=new Bitmap(960,540))
  using(var g=Graphics.FromImage(image)){
   game.Start();game.Draw(g,image.Size);
   Evidence("Backend "+game.Backend+" • batches "+game.DrawCalls);
   if(!game.Backend.StartsWith("OpenGL"))return 74;
   var pixel=image.GetPixel(40,35);
   Evidence(pixel.ToString());Expect(pixel.B>pixel.R&&game.DrawCalls<level.Items.Count,"GPU texture pixel and adjacent sprite batching");
   var mover=game.Find(level.Items[0].Name);
   if(mover==null)throw new InvalidOperationException("No GPU fixture");
   int savedX=mover.X,savedY=mover.Y;
   mover.SetWorld(515,313);mover.Rotation=27;mover.Opacity=55;game.Draw(g,image.Size);
   using(var partialImage=new Bitmap(image)){
    game.GraphicsOptions.Shader="return color; ";game.Draw(g,image.Size);
    bool matches=true;
    for(int y=0;y<540;y++)for(int x=0;x<960;x++)
     if(partialImage.GetPixel(x,y)!=image.GetPixel(x,y)){matches=false;break;}
    Expect(matches,"Partial transfer matches full readback after rotation, movement and opacity");
   }
   mover.SetWorld(savedX,savedY);mover.Rotation=0;mover.Opacity=100;
   game.GraphicsOptions.Shader="return vec4(color.a,0.0,0.0,color.a);";game.Draw(g,image.Size);
   Expect(image.GetPixel(40,35).R>240&&image.GetPixel(40,35).B<10,"Custom GLSL changes GPU output");
   game.GraphicsOptions.Exposure=.5f;game.Draw(g,image.Size);
   Expect(Math.Abs(image.GetPixel(40,35).R-128)<3,"Post-processing exposure pass");
   var options=game.GraphicsOptions;options.Shader="return color;";options.Vignette=.5f;options.Exposure=1;options.Particles=120;options.Shadows=true;options.Ambient=.38f;options.Radius=320;options.Follow="Sailboat";
   game.Draw(g,image.Size);image.Save(Path.Combine(dir,"OpenGL.png"));
   Expect(game.Backend.StartsWith("OpenGL")&&image.GetPixel(40,35).B<pixel.B,"Dynamic light, shadow and particle scene renders");
   level.Graphics=options.Copy();sample.Save(Path.Combine(dir,"Lighting.ely"));
   options.Shader="invalid shader";game.Draw(g,image.Size);
   Expect(game.Backend.StartsWith("GDI")&&image.GetPixel(40,35).B>0,"Shader errors fall back to GDI+");
  }
  sample.Release();return 0;
 }
}
