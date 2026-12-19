using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Studio {
 void VerifyRoute(string dir){
  var project=Project.Route();
  SetProject(project,null);SelectCrystal();
  var file=Path.Combine(dir,"Star-Route.ely");p.Save(file);
  var copy=Project.Load(file);
  Expect(copy.Prefabs.Count==1&&copy.Scenes.Count==2&&copy.Scenes.All(level=>level.Items.Count(o=>o.PrefabId==copy.Prefabs[0].Id)==3),"Route with six instances in two scenes");
  copy.Release();
  var exe=Path.Combine(dir,"Star-Route.exe");
  p.Active=1;Package(exe);CheckPlayer(exe);
  Expect(p.Active==1,"Export preserves edited scene");
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);
  Expect(p.Active==0,"Packaged game starts in designated scene");
  int sounds=mixer.Requests;
  EnterScene(scene);
  Expect(hud.Caption==scene.Name&&hud.GoalLabel=="Prisms"&&hud.Remaining>0,"Level script sets HUD in Start");
  Sail(237,348);Sail(465,348);Sail(465,134);Sail(790,134);
  Expect(hud.Hint.Contains("+1")&&hud.Remaining>0,"C# notice on pickup");
  Expect(completed==3&&score==3&&pending==p.Scenes[1],"Scene transition via C# messages after three keyboard pickups");
  var next=pending;StopScripts();ClearControls();StopAudio();EnterScene(next);
  Expect(score==0&&gameCamera.Target==player,"Second camera follows new boat after transition");
  Sail(237,230);Sail(275,135);Sail(466,135);Sail(466,193);Sail(466,377);Sail(790,377);Sail(790,236);
  hud.AutomaticVictory=false;StepOnce(true);
  Expect(result=="","Script controls victory");
  hud.AutomaticVictory=true;StepOnce(true);
  Expect(score==3&&completed==3&&mixer.Requests==sounds+6&&result.Contains("win"),"Route completed via keyboard actions with six sounds and victory");
  Toggle();bundle=null;built.Clear();
  SetProject(Project.Route(),null);SelectCrystal();
  CaptureView(dir,"route");
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(Point.Empty,Size));shot.Save(Path.Combine(dir,"route-editor.png"));
  }
  SetProject(Project.ClassicFixture(),null);
 }
 void Sail(int x,int y){
  for(int step=0;step<240;step++){
   ClearControls();
   if(Math.Abs(player.X-x)>2)PushKey(player.X<x?Keys.D:Keys.A);
   if(Math.Abs(player.Y-y)>2)PushKey(player.Y<y?Keys.S:Keys.W);
   if(keys.Count==0){Motion(1f/60);return;}
   Motion(1f/60);
  }
  throw new InvalidOperationException("Route blocked at "+player.X+","+player.Y+" to "+x+","+y);
 }
}
