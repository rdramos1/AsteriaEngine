using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Asteria;
partial class Studio {
 void CheckDense(string dir){
  var dense=Project.ClassicFixture();var world=dense.Scenes[0];world.Items.Clear();
  world.Width=world.Height=8192;world.Camera.Width=640;world.Camera.Height=360;
  for(int i=0;i<10000;i++){
   var obj=dense.Place(3,30+i%100*80,30+i/100*80,32,32,1,null);
   obj.Name="Prop"+i;
  }
  var agent=dense.Place(2,7200,7200,30,30,2,null);agent.Name="Probe";agent.Collidable=true;
  var obstacle=dense.Place(1,7250,7200,30,30,2,null);obstacle.Collidable=true;
  dense.StreamImages(1);
  Expect(dense.ResidentImageBytes==0,"Lazy image start without decoded sprites");
  using(var game=new Game2D(dense))
  using(var image=new Bitmap(640,360))
  using(var g=Graphics.FromImage(image)){
   game.Start();game.Camera.Center(320,180);game.Draw(g,image.Size);
   var probe=game.Find("Probe");var previous=probe.X;
   probe.Body.Mode=BodyMode.Kinematic;probe.Body.VelocityX=600;game.Step(.1f);
   Expect(probe.X>previous&&probe.X<=7221&&game.RenderCandidates<300,"Off-camera physics remains active outside the visible set");
   int visible=game.RenderCandidates;
   long[] times=new long[2];var output=new string[2];
   for(int pass=0;pass<2;pass++){
    game.SpatialCulling=pass==1;game.Draw(g,image.Size);
    var sw=Stopwatch.StartNew();
    for(int i=0;i<60;i++)game.Draw(g,image.Size);
    sw.Stop();times[pass]=sw.ElapsedTicks;
    using(var ms=new MemoryStream()){image.Save(ms,System.Drawing.Imaging.ImageFormat.Png);output[pass]=Convert.ToBase64String(ms.ToArray());}
   }
   Expect(output[0]==output[1],"Dense scene indexed and unindexed images match byte for byte");
   Evidence(String.Format(System.Globalization.CultureInfo.InvariantCulture,"Dense 10002 • candidates {0} • 60 GDI draws at 640x360 • full {1:F3} ms/frame • indexed {2:F3} ms/frame",visible,times[0]*1000.0/60/Stopwatch.Frequency,times[1]*1000.0/60/Stopwatch.Frequency));
   var moving=game.Find("Prop9999");moving.SetWorld(150,120);game.Draw(g,image.Size);
   Expect(game.RenderCandidates>visible,"Moved object enters visible spatial bucket");
   game.Camera.Center(7200,7200);game.Draw(g,image.Size);
   Expect(game.Find("Probe")==probe&&dense.ResidentImageBytes<=1048576,"Camera changes keep simulation and bound decoded cache");
   var big=dense.Assets[0].Image;var small=dense.Assets[3].Image;
   Expect(dense.Assets[0].decodedImage==null&&small.Width>0&&dense.ResidentImageBytes<=1048576,"Image eviction recovers memory after oversized texture");
  }
  dense.Release();
 }
}
