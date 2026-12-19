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
  var file=Path.Combine(dir,"Rota-das-Estrelas.ely");p.Save(file);
  var copy=Project.Load(file);
  Expect(copy.Prefabs.Count==1&&copy.Scenes.Count==2&&copy.Scenes.All(level=>level.Items.Count(o=>o.PrefabId==copy.Prefabs[0].Id)==3),"Rota com seis instâncias em duas cenas");
  copy.Release();
  var exe=Path.Combine(dir,"Rota-das-Estrelas.exe");
  p.Active=1;Package(exe);CheckPlayer(exe);
  Expect(p.Active==1,"Exportação preserva cena editada");
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);
  Expect(p.Active==0,"Jogo empacotado inicia na cena definida");
  int sounds=mixer.Requests;
  EnterScene(scene);
  Expect(hud.Caption==scene.Name&&hud.GoalLabel=="Prismas"&&hud.Remaining>0,"Placar configurado no Start do script de fase");
  Sail(237,348);Sail(465,348);Sail(465,134);Sail(790,134);
  Expect(hud.Hint.Contains("+1")&&hud.Remaining>0,"Aviso emitido pelo C# ao coletar");
  Expect(completed==3&&score==3&&pending==p.Scenes[1],"Travessia via mensagens C# após três coletas navegando com as teclas");
  var next=pending;StopScripts();ClearControls();StopAudio();EnterScene(next);
  Expect(score==0&&gameCamera.Target==player,"Segunda câmera segue o novo barco após a troca");
  Sail(237,230);Sail(275,135);Sail(466,135);Sail(466,193);Sail(466,377);Sail(790,377);Sail(790,236);
  hud.AutomaticVictory=false;StepOnce(true);
  Expect(result=="","Script pode assumir controle da vitória");
  hud.AutomaticVictory=true;StepOnce(true);
  Expect(score==3&&completed==3&&mixer.Requests==sounds+6&&result.Contains("venceu"),"Rota concluída por ações do teclado com seis sons e vitória");
  Toggle();bundle=null;built.Clear();
  SetProject(Project.Route(),null);SelectCrystal();
  CaptureView(dir,"rota");
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(Point.Empty,Size));shot.Save(Path.Combine(dir,"rota-editor.png"));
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
  throw new InvalidOperationException("Rota bloqueada em "+player.X+","+player.Y+" até "+x+","+y);
 }
}
