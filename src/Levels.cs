using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Serialization;

partial class Studio {
 void SceneTools(ContextMenuStrip world){
  Command(world,Ui.T("Duplicate scene"),()=>{ExitPaint();p.DuplicateLevel();ResetView();RefreshScenes();Changed();});
  var start=Command(world,Ui.T("Start exported game here"),()=>{p.StartScene=p.Active;Changed();Message(Ui.T("Exported game will start in ")+scene.Name);});
  var auto=Command(world,Ui.T("Start in scene open at export"),()=>{p.StartScene=-1;Changed();});
  world.Opening+=(s,e)=>{start.Checked=p.StartScene==p.Active;auto.Checked=p.StartScene<0;};
  Command(world,Ui.T("Move scene earlier"),()=>ReorderScene(-1),"",()=>p.Active>0);
  Command(world,Ui.T("Move scene later"),()=>ReorderScene(1),"",()=>p.Active+1<p.Scenes.Count);
  Command(world,Ui.T("Delete scene…"),()=>{
   if(MessageBox.Show(this,Ui.T("Delete ")+scene.Name+Ui.T("? Check LoadScene calls in scripts. You can undo this edit."),Ui.T("Delete scene"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   ExitPaint();p.RemoveLevel(p.Active);ResetView();RefreshScenes();Changed();
  },"",()=>p.Scenes.Count>1);
  world.Items.Add(new ToolStripSeparator());
 }
 void ReorderScene(int delta){
  ExitPaint();p.MoveLevel(delta);RefreshScenes();Changed();
 }
 void VerifyLevelTools(string dir){
  SetProject(Project.Route(),null);
  p.StartScene=0;
  var first=scene;var duplicate=p.DuplicateLevel();RefreshScenes();Changed();
  var ship=duplicate.Items.First(o=>o.IsPlayer);
  Expect(duplicate.Camera.TargetId==ship.Id&&first.Camera.TargetId!=ship.Id,"Duplicating scene reconnects camera to new boat");
  var count=first.Maps[0].Cells.Count;
  duplicate.Maps[0].Set(8,0,null);ship.Components[0].Disabled=true;
  Expect(first.Maps[0].Cells.Count==count&&!first.Items.First(o=>o.IsPlayer).Components[0].Disabled,"Independent maps and components in copies");
  ReorderScene(-1);ReorderScene(-1);
  Expect(p.LaunchIndex==1&&p.Scenes[p.LaunchIndex]==first&&scene==duplicate,"Reordering preserves start reference");
  p.RemoveLevel(0);RefreshScenes();Changed();Expect(p.LaunchIndex==0&&scene==first,"Deleting scene adjusts indices");
  Jump(-1);Expect(p.Scenes.Count==3&&p.StartScene==1,"Undo restores deleted scene and destination");
  var file=Path.Combine(dir,"order.ely");p.Save(file);var copy=Project.Load(file);
  Expect(copy.Active==0&&copy.LaunchIndex==1&&copy.Scenes[1].Name==first.Name,"Start scene independent of edited scene");
  copy.Release();SetProject(Project.ClassicFixture(),null);
 }
}
