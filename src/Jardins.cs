using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing.Imaging;

partial class Studio {
 void OpenGardens(){
  if(!Confirm())return;
  SetProject(Project.Gardens(),null);SelectItem(scene.Items.First(o=>o.IsPlayer));
  Message("Jardins do Céu  •  F5  •  Esquerda e direita para andar  •  Espaço ou Z para saltar");
 }
 void VerifyGardens(string dir){
  SetProject(Project.Gardens(),null);
  p.Save(Path.Combine(dir,"Jardins-do-Ceu.ely"));
  string exe=Path.Combine(dir,"Jardins-do-Ceu.exe");
  Package(exe);CheckPlayer(exe);bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);
  foreach(int hz in new[]{30,60,90,120}){
   EnterScene(scene);int before=mixer.Requests;
   int[] jumps={266,554,1162};int jump=0;
   for(int i=0;i<hz*12;i++){
    keys.Clear();
    if(i>hz/3)PushKey(Keys.D);
    if(jump<jumps.Length&&player.X>=jumps[jump]&&player.Body.Grounded){PushKey(Keys.Space);jump++;}
    Motion(1f/hz);
    if(i==hz&&hz==60)CaptureView(dir,"jardins-inicio");
    if(player.X>575&&player.X<585&&hz==60)CaptureView(dir,"jardins-salto");
    if(completed==6)break;
   }
   Evidence("Jardins • "+hz+" Hz • posição "+player.X+","+player.Y+" • coletou "+score+" • saltos "+jump+" • solo "+player.Body.Grounded);
   Expect(score==6&&completed==6&&mixer.Requests-before==6&&jump==3,"Jardins concluídos a "+hz+" Hz com três saltos e seis flores");
   StepOnce(true);Expect(result==hud.WinText&&result=="Jardim iluminado!","Vitória definida pelo próprio C# da fase");
   ClearControls();StopAudio();StopScripts();run=null;running=null;
  }
  bundle=null;built.Clear();SetProject(Project.ClassicFixture(),null);
 }
}
