using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Globalization;
using Asteria;
class ViewBench{
 [STAThread] static int Main(){try{Studio.RunBench();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}
class BenchFollow:Behaviour{
 public override void Start(){Camera.Follow(Self);Camera.Snap();}
 public override void Update(float dt){if(Camera.Target!=Self)Camera.Follow(Self);Self.X++;}
}
partial class Studio{
 const BindingFlags PrivateField=BindingFlags.NonPublic|BindingFlags.Instance;
 static Project MakeBench(bool world,bool gpu,int n){
  var data=Project.ClassicFixture();data.Sources.Clear();var s=data.Scenes[0];s.Items.Clear();s.Width=s.Height=8000;s.InfiniteWorld=world;s.Graphics.OpenGL=gpu;
  s.Camera.Width=384;s.Camera.Height=216;s.Camera.ZoomPercent=250;s.Camera.ShowGuide=false;s.SetYSorting(1,true);
  var src=new Source{Name="BenchFollow.cs",Text="using Asteria; public class BenchFollow:Behaviour{public override void Start(){Camera.Follow(Self);Camera.Snap();}public override void Update(float dt){if(Camera.Target!=Self)Camera.Follow(Self);Self.X++;}}"};data.Sources.Add(src);
  var hero=new Item{Collidable=Environment.GetEnvironmentVariable("AST_SOLID")=="1",Name="CameraHero",X=4000,Y=4000,Layer=2,Art=2,Width=24,Height=24,ComponentsOnly=true};hero.Components.Add(new Link{Id=src.Id});s.Items.Add(hero);s.Camera.TargetId=hero.Id;
  for(int i=0;i<n;i++){
   var o=new Item{Name="Prop",X=24+i%160*50,Y=24+i/160*50,Layer=1,Art=1,Width=36,Height=42,ComponentsOnly=true,Collidable=i%2==0,ColliderWidth=10,ColliderHeight=10};
   s.Items.Add(o);
  }
  return data;
 }
 static void SampleView(string label,Action step,Action draw,Func<string> info){
  const int samples=48;long sim=0,paint=0;var times=new double[samples];
  for(int i=-10;i<samples;i++){
   long a=Stopwatch.GetTimestamp();step();long b=Stopwatch.GetTimestamp();draw();long c=Stopwatch.GetTimestamp();
   if(i>=0){sim+=b-a;paint+=c-b;times[i]=(c-a)*1000.0/Stopwatch.Frequency;}
  }
  Array.Sort(times);double k=1000.0/Stopwatch.Frequency/samples;
  Console.WriteLine("{0} {1} sim={2:F3} draw={3:F3} median={4:F3} p95={5:F3}",label,info(),sim*k,paint*k,times[24],times[45]);
 }
 internal static void RunBench(){
  CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
  testing=true;Application.EnableVisualStyles();evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AstBench"+Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"lang"));
  using(var f=new Studio())f.ViewTest();
 }
 void ViewTest(){
  WindowState=FormWindowState.Normal;Size=new Size(1450,800);Arrange();
  using(var bmp=new Bitmap(768,432))using(var g=Graphics.FromImage(bmp)){
   foreach(int n in new[]{512,20000})foreach(bool inf in new[]{false,true})foreach(bool gl in new[]{false,true}){
    if(Environment.GetEnvironmentVariable("AST_SOLID")=="1"&&(n!=20000||inf))continue;
    if(n==512&&(inf||gl))continue;
    string label=n+" "+(inf?"infinite":"fixed");
    var data=MakeBench(inf,gl,n);
    using(var game=new Game2D(data)){
     game.Attach("CameraHero",()=>new BenchFollow());game.Start();
     var renderer=(SceneRenderer)typeof(Game2D).GetField("renderer",PrivateField).GetValue(game);
     SampleView("SDK "+label,()=>game.Step(.016f),()=>game.Draw(g,bmp.Size),()=>game.Backend+" "+renderer.run.Count+"/"+game.RenderCandidates+"/"+renderer.drawnCount);
     if(!gl&&n==20000&&!inf)bmp.Save(Path.Combine("Evidence","sdk-"+Environment.GetEnvironmentVariable("AST_FRAME")+".png"));
     if(game.Camera.Target==null||game.Camera.Target.X!=4058)throw new Exception("SDK camera");
    }
    SetProject(data,null);view.Size=bmp.Size;editorZoom=inf?5:96;pan=PointF.Empty;
    Action draw=()=>{g.ResetTransform();g.ResetClip();Draw(g);g.ResetTransform();g.ResetClip();};
    Func<string> info=()=>drawing.Backend+" "+(run??scene.Items).Count+"/"+drawing.Candidates+"/"+drawnCount;
    if(!gl)SampleView("Editor "+label,()=>{},draw,info);
    EnterScene(scene);view.Size=bmp.Size;SampleView("F5 "+label,()=>Motion(.016f),draw,info);
    if(!gl&&n==20000&&!inf)bmp.Save(Path.Combine("Evidence","f5-"+Environment.GetEnvironmentVariable("AST_FRAME")+".png"));
    if(gameCamera.Target==null||gameCamera.Target.X!=4058)throw new Exception("F5 camera");
    StopScripts();run=null;running=null;chunks=null;built.Clear();
   }
   if(Environment.GetEnvironmentVariable("AST_SOLID")=="1")return;
   SetProject(MakeBench(false,false,5000),null);
   string file=Path.Combine(evidenceDir,"Profile.exe");Package(file);CheckPlayer(file);
   bundle=Assembly.Load(File.ReadAllBytes(file));SetProject(GameProject(bundle),null);EnterScene(scene);view.Size=bmp.Size;
   SampleView("Export fixed",()=>Motion(.016f),()=>{g.ResetClip();g.ResetTransform();Draw(g);},()=>drawing.Backend+" "+run.Count+"/"+drawing.Candidates+"/"+drawnCount);
   if(gameCamera.Target.X!=4058)throw new Exception("export camera");StopScripts();bundle=null;
  }
 }
}