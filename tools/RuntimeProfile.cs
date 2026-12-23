using System;
using System.Diagnostics;
using System.Linq;
using System.Drawing;
using Asteria;
class RuntimeProfile{
 class Active:Behaviour{
  public static int updates;
  public override void Update(float dt){updates++;Self.X++;if(Self.X>7700)Self.X=7000;}
 }
 [STAThread]static int Main(){
  foreach(bool scripted in new[]{false,true})foreach(bool animated in new[]{false,true}){
   var p=Project.ClassicFixture();var s=p.Scenes[0];s.Width=s.Height=8000;s.Camera.Width=384;s.Camera.Height=216;s.Camera.ZoomPercent=250;
   s.Items.Clear();s.SetYSorting(1,true);
   for(int i=0;i<2000;i++){
    var o=new Item{Art=1,Name="Offscreen",X=7000,Y=100+i,Layer=1,Width=16,Height=16,ComponentsOnly=true};
    if(animated){
     var clip=new SpriteClip{Name="Loop",Loop=true};foreach(var a in p.Assets.Take(2))clip.Frames.Add(new SpriteFrame{AssetId=a.ResourceId,Duration=80});
     o.Clips.Add(clip);o.DefaultClip=clip.Name;
    }
    s.Items.Add(o);
   }
   using(var game=new Game2D(p))using(var bitmap=new Bitmap(384,216))using(var g=Graphics.FromImage(bitmap)){
    Active.updates=0;if(scripted)game.Attach("Offscreen",()=>new Active());game.Start();
    for(int j=0;j<10;j++)game.Step(.016f);
    var sw=Stopwatch.StartNew();for(int j=0;j<100;j++)game.Step(.016f);sw.Stop();game.Draw(g,bitmap.Size);
    if(game.DrawnSprites!=0||game.RenderCandidates!=0||scripted&&Active.updates!=220000||animated&&!game.Find("Offscreen").Animated)return 2;
    Console.WriteLine("OK 2000 offscreen scripts={0} animation={1} callbacks={2} step={3:F3}ms candidates={4} drawn={5}",scripted,animated,Active.updates,sw.Elapsed.TotalMilliseconds/100,game.RenderCandidates,game.DrawnSprites);
   }
  }
  return 0;
 }
}