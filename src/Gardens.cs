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
  Message(Ui.T("Sky Gardens  •  F5  •  Left and right to move  •  Space or Z to jump"));
 }
 void VerifyGardens(string dir){
  SetProject(Project.Gardens(),null);
  p.Save(Path.Combine(dir,"Sky-Gardens.ely"));
  string exe=Path.Combine(dir,"Sky-Gardens.exe");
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
    if(i==hz&&hz==60)CaptureView(dir,"gardens-start");
    if(player.X>575&&player.X<585&&hz==60)CaptureView(dir,"gardens-jump");
    if(completed==6)break;
   }
   Evidence("Gardens • "+hz+" Hz • position "+player.X+","+player.Y+" • collected "+score+" • jumps "+jump+" • ground "+player.Body.Grounded);
   Expect(score==6&&completed==6&&mixer.Requests-before==6&&jump==3,"Gardens completed at "+hz+" Hz with three jumps and six flowers");
   StepOnce(true);Expect(result==hud.WinText&&result=="Garden lit up!","Level script determines victory");
   ClearControls();StopAudio();StopScripts();run=null;running=null;
  }
  bundle=null;built.Clear();SetProject(Project.ClassicFixture(),null);
 }
}
