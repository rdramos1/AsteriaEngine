using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Linq;
using Asteria;
partial class Studio {
 // The parts that skip work must give the same answer as doing all of it.
 sealed class QuietProbe:Behaviour { public override void Start(){} }
 sealed class BusyProbe:Behaviour { public override void Update(float dt){} public override void OnEvent(SceneEvent e){} public override void OnTriggerExit(Item other){} }
 sealed class StepProbe:Behaviour { public override void FixedUpdate(float step){} public override void OnAnimationEnd(string clip){} }
 void CheckShortcuts(){
  var set=new ScriptSet();Behaviour quiet=new QuietProbe(),busy=new BusyProbe(),step=new StepProbe(),more=new BusyProbe();
  set.Add(quiet);set.Add(busy);set.Add(step);var before=set.Updates;set.Add(more);
  Expect(before.Count==1&&set.Updates.SequenceEqual(new[]{busy,more})&&set.Events.SequenceEqual(new[]{busy,more})&&set.Contacts.SequenceEqual(new[]{busy,more})&&set.Steps.Single()==step&&set.Ends.Single()==step,"Each call reaches only the scripts that write it, in scene order");
  set[1]=quiet;int gone=set.RemoveAll(b=>b==more);
  Expect(gone==1&&set.Count==3&&set.Updates.Count==0&&set.Contacts.Count==0&&set.Steps.Count==1,"Replaced and removed scripts leave the call lists");
  var random=new Random(7);var project=Project.ClassicFixture();var world=project.Scenes[0];var objects=new System.Collections.Generic.List<Item>();
  Func<Item> make=()=>new Item{Id=Guid.NewGuid().ToString("N"),Name="Prop",X=random.Next(-3000,3000),Y=random.Next(-3000,3000),Width=random.Next(4,random.Next(9)==0?900:90),Height=random.Next(4,90),Layer=random.Next(-2,4)};
  for(int i=0;i<900;i++)objects.Add(make());
  var kept=new ViewIndex();var renderer=new SceneRenderer();bool same=true,sorted=true;
  for(int round=0;round<140&&same&&sorted;round++){
   int kind=random.Next(6);
   if(kind==0)for(int i=random.Next(1,30);i>0;i--)objects.Insert(random.Next(objects.Count+1),make());
   else if(kind==1)objects.RemoveRange(random.Next(objects.Count-60),random.Next(1,50));
   else if(kind==2)foreach(var o in objects.Where(o=>random.Next(20)==0)){o.X+=random.Next(-400,400);o.Layer=random.Next(-2,4);}
   else if(kind==3&&round%9==0){objects.Clear();for(int i=0;i<400;i++)objects.Add(make());}
   else if(kind==4)objects[random.Next(objects.Count)]=objects[random.Next(objects.Count)];
   var order=renderer.OrderForDisplay(objects);sorted=order.SequenceEqual(objects.OrderBy(o=>o.Layer));
   var clip=new RectangleF(random.Next(-3000,3000),random.Next(-3000,3000),random.Next(50,1800),random.Next(50,1200));
   same=kept.Query(order,clip,world).SequenceEqual(new ViewIndex().Query(order,clip,world));
  }
  Expect(sorted,"Objects dealt by layer keep the order of a stable sort");
  Expect(same,"Visible index changed a little at a time matches a new one");
  project.Release();
 }
 void CheckDense(string dir){
  CheckShortcuts();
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
