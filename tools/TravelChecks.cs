using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Linq;
using Asteria;
class TravelChecks{
 [STAThread]static int Main(){try{Studio.TravelTest();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}
public class TravelMotion:Behaviour{
 public override void Start(){Camera.Follow(Self);Camera.Snap();}
 public override void Update(float dt){
  if(Camera.Target!=Self)Camera.Follow(Self);
  Move(4*Input.Axis("Left","Right"),4*Input.Axis("Up","Down"));
 }
}
partial class Studio{
 static Project Route(bool builtIn,bool infinite){
  var data=Project.ClassicFixture();var s=data.Scenes[0];s.Items.Clear();data.Sources.Clear();
  s.Width=s.Height=8000;s.InfiniteWorld=infinite;s.Camera.Width=384;s.Camera.Height=216;s.Camera.ZoomPercent=250;
  var hero=new Item{Name="Actor",X=16,Y=16,ComponentsOnly=true,CameraTarget=true,KeyboardControl=builtIn,Collidable=true,Art=2,Width=16,Height=16};
  hero.Body.ClampCollider=true;s.Items.Add(hero);
  if(!builtIn){
   var src=new Source{Name="TravelMotion.cs",Text="using Asteria; public class TravelMotion:Behaviour{public override void Start(){Camera.Follow(Self);Camera.Snap();} public override void Update(float dt){if(Camera.Target!=Self)Camera.Follow(Self);Move(4*Input.Axis(\"Left\",\"Right\"),4*Input.Axis(\"Up\",\"Down\"));}}"};
   data.Sources.Add(src);hero.Components.Add(new Link{Id=src.Id});
  }
  if(infinite){
   var m=new TilePlane{Number=1,Name="Walls",Size=32};s.Maps.Add(m);
   for(int i=-12;i<=12;i++){
    var tile=new TileCell{Image=data.Assets[1].ResourceId,Solid=true};
    m.Set(i*32+5,10,tile);m.Set(10,i*32+5,tile);
    s.Items.Add(new Item{Name="Side",X=i*1024+128,Y=-128,Width=32,Height=32,Collidable=true,Art=1,ComponentsOnly=true});
   }
   m.Set(321,0,new TileCell{Image=data.Assets[1].ResourceId,Solid=true});
   s.Items.Add(new Item{Name="Stop",X=16,Y=-10320,Width=16,Height=16,Collidable=true,ComponentsOnly=true,Art=1});
  }
  return data;
 }
 static void Travel(string mode,Camera2D cam,Action<Keys,bool> key,Action tick,bool inf){
  var a=cam.Target;if(a==null)throw new Exception(mode+" target");
  Action<Keys,int,int,int> press=(k,count,dx,dy)=>{
   key(k,true);
   for(int i=0;i<count;i++){
    int x=a.X,y=a.Y;tick();
    if(a.X!=x+dx||a.Y!=y+dy||inf&&(cam.X!=a.X||cam.Y!=a.Y))throw new Exception(mode+" "+k+" start="+x+","+y+" now="+a.X+","+a.Y+" cam="+cam.X+","+cam.Y);
   }
   key(k,false);
  };
  if(inf){
   foreach(var pair in new[]{Keys.D,Keys.S}){
    var neg=pair==Keys.D?Keys.A:Keys.W;int x=pair==Keys.D?4:0,y=4-x;
    press(pair,2400,x,y);press(neg,4800,-x,-y);press(pair,2400,x,y);
   }
   press(Keys.D,2562,4,0);press(Keys.D,4,0,0);press(Keys.A,2562,-4,0);
   press(Keys.W,2580,0,-4);press(Keys.W,4,0,0);
  }else{press(Keys.A,2,-4,0);press(Keys.A,4,0,0);press(Keys.D,1996,4,0);press(Keys.D,4,0,0);}
  Console.WriteLine("PASS "+mode+" "+(inf?"±9600 XY both ways, solid tile and object":"fixed limits"));
 }
 public static void TravelTest(){
  testing=true;evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AstMove"+Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"lang"));Application.EnableVisualStyles();
  using(var f=new Studio())f.RunTravel();
 }
 void RunTravel(){
  Size=new Size(1200,750);Arrange();
  var moving=Route(false,true);var level=moving.Scenes[0];var migrant=level.Items[0];
  migrant.Components.Clear();migrant.CameraTarget=false;level.Camera.StartX=level.Camera.StartY=16;
  using(var game=new Game2D(moving)){
   game.Start();var actor=game.Find("Actor");game.Camera.Follow(actor);game.Camera.Snap();
   for(int i=0;i<640;i++){
    actor.X+=8;game.Step(.016f);
    if(game.Find("Actor")!=actor)throw new Exception("Follow target unloaded at "+actor.X);
   }
   for(int i=0;i<640;i++){actor.X-=8;game.Step(.016f);}
   if(game.Find("Actor")!=actor||game.Camera.X!=actor.X)throw new Exception("target identity");
   Console.WriteLine("PASS late camera target across source chunk and back");
  }
  foreach(bool builtIn in new[]{false,true})foreach(bool inf in new[]{true,false}){
   var p1=Route(builtIn,inf);string tag=builtIn?" keyboard":" Move";
   using(var game=new Game2D(p1)){
    if(!builtIn)game.Attach("Actor",()=>new TravelMotion());
    game.Start();Travel("SDK"+tag,game.Camera,game.SetKey,()=>game.Step(.016f),inf);
   }
   SetProject(p1,null);EnterScene(scene);
   Action<Keys,bool> key=(k,on)=>{if(on)PushKey(k);else keys.Remove(k);};
   Action tick=()=>{SampleControls(.016f);Motion(.016f);};
   Travel("F5"+tag,gameCamera,key,tick,inf);
   StopScripts();ClearControls();run=null;running=null;chunks=null;built.Clear();
   if(!inf)continue;
   string exe=Path.Combine(evidenceDir,"Temp"+builtIn+".exe");Package(exe);CheckPlayer(exe);
   bundle=Assembly.Load(File.ReadAllBytes(exe));SetProject(GameProject(bundle),null);EnterScene(scene);
   Travel("Export"+tag,gameCamera,key,tick,inf);
   StopScripts();ClearControls();run=null;running=null;chunks=null;built.Clear();bundle=null;
  }
 }
}