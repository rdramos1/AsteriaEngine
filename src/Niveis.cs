using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Serialization;

public partial class Project {
 public int StartScene=-1;
 [XmlIgnore] internal int LaunchIndex{get{return StartScene>=0&&StartScene<Scenes.Count?StartScene:Active;}}
 internal void RemoveLevel(int index){
  if(Scenes.Count<=1)throw new InvalidOperationException("O projeto precisa de pelo menos uma cena.");
  if(index==StartScene)StartScene=-1;
  else if(StartScene>index)StartScene--;
  Scenes.RemoveAt(index);
  if(Active>index)Active--;
  Active=Math.Min(Active,Scenes.Count-1);
 }
 internal void MoveLevel(int delta){
  int next=Active+delta;
  if(next<0||next>=Scenes.Count)return;
  var current=Scenes[Active];Scenes[Active]=Scenes[next];Scenes[next]=current;
  if(StartScene==next)StartScene=Active;
  else if(StartScene==Active)StartScene=next;
  Active=next;
 }
 internal Scene DuplicateLevel(){
  var previous=Scenes[Active];
  var clone=new Scene{Name=previous.Name+" (cópia)",Width=previous.Width,Height=previous.Height,
    GravityX=previous.GravityX,GravityY=previous.GravityY,Camera=previous.Camera.Copy(),
    Layers=previous.Layers.Select(l=>l.Copy()).ToList()};
  for(int n=2;Scenes.Any(s=>string.Equals(s.Name,clone.Name,StringComparison.OrdinalIgnoreCase));n++)
   clone.Name=previous.Name+" ("+n+")";
  foreach(var obj in previous.Items){
   var other=obj.NewInstance();clone.Items.Add(other);
   if(previous.Camera.TargetId==obj.Id)clone.Camera.TargetId=other.Id;
  }
  foreach(var map in previous.Maps){
   clone.Maps.Add(new TilePlane{Name=map.Name,Number=map.Number,Size=map.Size,Cells=map.Cells.Select(c=>c.Copy()).ToList()});
  }
  Active=Scenes.Count;Scenes.Add(clone);return clone;
 }
}
partial class Studio {
 void SceneTools(ContextMenuStrip world){
  Command(world,"Duplicar cena",()=>{ExitPaint();p.DuplicateLevel();ResetView();RefreshScenes();Changed();});
  var start=Command(world,"Iniciar exportação nesta cena",()=>{p.StartScene=p.Active;Changed();Message("O jogo exportado iniciará em "+scene.Name);});
  var auto=Command(world,"Iniciar na cena aberta ao exportar",()=>{p.StartScene=-1;Changed();});
  world.Opening+=(s,e)=>{start.Checked=p.StartScene==p.Active;auto.Checked=p.StartScene<0;};
  Command(world,"Mover cena para trás",()=>ReorderScene(-1),"",()=>p.Active>0);
  Command(world,"Mover cena para frente",()=>ReorderScene(1),"",()=>p.Active+1<p.Scenes.Count);
  Command(world,"Excluir cena…",()=>{
   if(MessageBox.Show(this,"Excluir "+scene.Name+"? Verifique chamadas LoadScene nos scripts. Você poderá desfazer essa edição.","Excluir cena",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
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
  Expect(duplicate.Camera.TargetId==ship.Id&&first.Camera.TargetId!=ship.Id,"Duplicar cena reconecta a câmera ao novo barco");
  var count=first.Maps[0].Cells.Count;
  duplicate.Maps[0].Set(8,0,null);ship.Components[0].Disabled=true;
  Expect(first.Maps[0].Cells.Count==count&&!first.Items.First(o=>o.IsPlayer).Components[0].Disabled,"Mapa e componentes independentes entre cópias");
  ReorderScene(-1);ReorderScene(-1);
  Expect(p.LaunchIndex==1&&p.Scenes[p.LaunchIndex]==first&&scene==duplicate,"Reordenação mantém a referência de início");
  p.RemoveLevel(0);RefreshScenes();Changed();Expect(p.LaunchIndex==0&&scene==first,"Excluir cena ajusta índices");
  Jump(-1);Expect(p.Scenes.Count==3&&p.StartScene==1,"Desfazer restaura cena removida e destino");
  var file=Path.Combine(dir,"ordem.ely");p.Save(file);var copy=Project.Load(file);
  Expect(copy.Active==0&&copy.LaunchIndex==1&&copy.Scenes[1].Name==first.Name,"Cena inicial independe da cena editada");
  copy.Release();SetProject(Project.ClassicFixture(),null);
 }
}

