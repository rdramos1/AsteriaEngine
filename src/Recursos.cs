using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;

partial class Studio {
 readonly TextBox assetFilter=new TextBox{BorderStyle=BorderStyle.FixedSingle};
 readonly Label filterLabel=new Label();
 object dragFile;
 Point dragStart;
 Prefab Linked{get{return pick==null?null:p.Prefabs.FirstOrDefault(f=>f.Id==pick.PrefabId);}}
 bool HasResource(){return Resource()!=null&&(!(Resource() is string)||(string)Resource()!="");}
 void RefreshMedia(object selected){
  busy=true;
  sound.Items.Clear();sound.Items.Add("Sem áudio");
  foreach(var a in p.Assets)if(a.Audio)sound.Items.Add(a);
  RefreshTree(selected??"");busy=false;
  RefreshScene(pick);
  Changed();
 }
 void NewPrefab(){
  if(pick==null)return;
  var text=Ask("Criar prefab da seleção",pick.Nome+" • modelo");
  if(text=="")return;
  var model=p.Define(pick,text,Folder());
  RefreshMedia(model);
  Message("Prefab criado. Duplo clique na miniatura para gerar uma instância.");
 }
 void RevertPrefab(){
  var template=Linked;
  if(template==null)return;
  int index=scene.Items.IndexOf(pick);
  scene.Items[index]=template.Restore(pick);
  RefreshScene(scene.Items[index]);Changed();
 }
 void UpdatePrefab(){
  var template=Linked;if(template==null)return;
  if(MessageBox.Show(this,"Atualizar as instâncias de "+template.Name+" em todas as cenas?\nSerão preservados nome, posição, rotação e camada. Os demais ajustes locais serão substituídos.","Aplicar ao prefab",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  int n=p.Propagate(template,pick);RefreshMedia(template);
  Message("Modelo atualizado em "+n+" outras instâncias.");
 }
 void DetachPrefab(){
  if(Linked==null)return;pick.PrefabId="";RefreshScene(pick);Changed();
 }
 void RenameResource(){
  object resource=Resource();if(!HasResource())return;
  string name=Ask("Renomear recurso",Project.FileNameOf(resource));
  if(name!="")RefreshMedia(p.RenameEntry(resource,name));
 }
 void RemoveResource(){
  var r=Resource();if(!HasResource())return;
  if(p.Uses(r).Count!=0){ShowUses();return;}
  if(MessageBox.Show(this,"Remover "+Project.FileNameOf(r)+" do projeto? O arquivo original no disco será preservado.","Recursos",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  StopAudio();preview.Image=thumb.Image=null;p.DeleteEntry(r);RefreshMedia("");
 }
 void ShowUses(){
  object r=Resource();if(!HasResource())return;
  var usage=p.Uses(r);
  using(var d=Config("Referências",330)){
   Title(d,Project.FileNameOf(r)+"    •    "+usage.Count,14,12,345);
   var list=Put(d,new ListBox{BorderStyle=BorderStyle.None,HorizontalScrollbar=true},14,52,340,250);
   list.BackColor=ink;
   foreach(var hit in usage)list.Items.Add(hit);
   if(usage.Count==0)list.Items.Add("Sem referências no projeto.");
   d.ShowDialog(this);
  }
 }
 void ReplaceMedia(Asset a,byte[] bytes){
  var replacement=a.Header();replacement.Data=bytes;replacement.Decode();
  try{p.CheckSheet(replacement);}catch{if(replacement.Image!=null)replacement.Image.Dispose();throw;}
  StopAudio();
  if(a.Image!=null){thumb.Image=preview.Image=null;a.Image.Dispose();}
  a.Image=replacement.Image;a.Data=bytes;
  RefreshMedia(a);
 }
 void Reimport(){
  var a=Resource() as Asset;var script=Resource() as Source;
  if(a==null&&script==null)return;
  using(var d=new OpenFileDialog{Title="Substituir o conteúdo mantendo as referências",Filter=script!=null?"C#|*.cs":a.Audio?"WAV PCM|*.wav":"Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   if(script!=null){script.Text=File.ReadAllText(d.FileName);RefreshMedia(script);}
   else ReplaceMedia(a,File.ReadAllBytes(d.FileName));
  }
 }
 void SaveResource(){
  var r=Resource();var a=r as Asset;var src=r as Source;
  if(src!=null){ExportSource(src,src.Text);return;}
  if(a==null)return;
  using(var d=new SaveFileDialog{FileName=Path.GetFileName(a.Name),Title="Exportar cópia"}){
   if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllBytes(d.FileName,a.Data);
  }
 }
 void InsertAt(object selected,Point position){
  int x=Math.Max(0,Math.Min(W,position.X)),y=Math.Max(0,Math.Min(H,position.Y));
  var model=selected as Prefab;
  if(model!=null){
   var o=model.Spawn(x,y);scene.Items.Add(o);RefreshScene(o);Changed();return;
  }
  var a=selected as Asset;
  if(a==null||a.Audio){
   var target=scene.Items.OrderBy(o=>o.Camada).LastOrDefault(o=>Selectable(o)&&Hit(o,position));
   if(target==null){Message("Solte o script ou som sobre um objeto.");return;}
   SelectItem(target);
   if(a!=null){pick.Sound=p.Assets.IndexOf(a);SelectItem(pick);Changed();}
   else if(selected is Source)Attach((Source)selected);
   return;
  }
  float k=Math.Min(1,Math.Min((float)W/a.Image.Width,(float)H/a.Image.Height));
  RefreshScene(p.Place(p.Assets.IndexOf(a),x,y,Math.Max(1,(int)(a.Image.Width*k)),Math.Max(1,(int)(a.Image.Height*k)),1,null));Changed();
 }
 void SelectResource(object obj){
  var node=Nodes(root).FirstOrDefault(n=>n.Tag==obj);
  if(node!=null){tree.SelectedNode=node;node.EnsureVisible();}
 }
 void CardDrag(Control card,object obj){
  card.MouseDown+=(s,e)=>{
   if(e.Button==MouseButtons.Right){SelectResource(obj);card.ContextMenuStrip=tree.ContextMenuStrip;return;}
   if(e.Button==MouseButtons.Left){dragFile=obj;dragStart=e.Location;}
  };
  card.MouseMove+=(s,e)=>{
   if(dragFile!=obj||e.Button!=MouseButtons.Left)return;
   if(Math.Abs(e.X-dragStart.X)+Math.Abs(e.Y-dragStart.Y)<8)return;
   dragFile=null;
   var node=Nodes(root).FirstOrDefault(n=>n.Tag==obj);
   if(node!=null)card.DoDragDrop(node,DragDropEffects.Copy|DragDropEffects.Move);
  };
  card.MouseUp+=(s,e)=>dragFile=null;
 }
 ContextMenuStrip ExtraMenu(){
  var menu=new ContextMenuStrip{ShowImageMargin=false,ForeColor=Color.WhiteSmoke,BackColor=panel,Renderer=new ToolStripProfessionalRenderer(new Palette())};
  menus.Add(menu);return menu;
 }
 void ContentActions(ContextMenuStrip content){
  Command(content,"Renomear…",RenameResource,"",HasResource);
  Command(content,"Onde é usado?",ShowUses,"",HasResource);
  Command(content,"Substituir conteúdo…",Reimport,"",()=>Resource() is Asset||Resource() is Source);
  Command(content,"Exportar recurso…",SaveResource,"",()=>Resource() is Asset||Resource() is Source);
  Command(content,"Remover recurso",RemoveResource,"",HasResource);
 }
 void PrefabActions(ContextMenuStrip list){
  Command(list,"Criar prefab da seleção…",NewPrefab,"",()=>pick!=null);
  Command(list,"Aplicar ao prefab…",UpdatePrefab,"",()=>Linked!=null);
  Command(list,"Restaurar do prefab",RevertPrefab,"",()=>Linked!=null);
  Command(list,"Desvincular prefab",DetachPrefab,"",()=>Linked!=null);
 }
 void SetupAssets(ContextMenuStrip edit,ContextMenuStrip content){
  edit.Items.Add(new ToolStripSeparator());PrefabActions(edit);
  content.Items.Add(new ToolStripSeparator());ContentActions(content);
  var local=ExtraMenu();tree.ContextMenuStrip=local;
  Command(local,"Abrir / inserir",Insert);ContentActions(local);
  tree.NodeMouseClick+=(s,e)=>{if(e.Button==MouseButtons.Right)tree.SelectedNode=e.Node;};
  objects.ContextMenuStrip=ExtraMenu();
  objects.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right){int index=objects.IndexFromPoint(e.Location);if(index>=0)objects.SelectedIndex=index;}};
  PrefabActions(objects.ContextMenuStrip);
  Put(dock,filterLabel,245,7,54,24);filterLabel.Text="Buscar";filterLabel.ForeColor=dim;filterLabel.TextAlign=ContentAlignment.MiddleRight;
  Put(dock,assetFilter,305,8,128,24);assetFilter.BackColor=ink;
  assetFilter.TextChanged+=(s,e)=>FilterCards();
  assetFilter.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){assetFilter.Clear();e.SuppressKeyPress=true;}};
  view.AllowDrop=true;
  view.DragOver+=(s,e)=>e.Effect=run==null&&bundle==null&&e.Data.GetDataPresent(typeof(TreeNode))?DragDropEffects.Copy:DragDropEffects.None;
  view.DragDrop+=(s,e)=>{
   if(run!=null||bundle!=null)return;
   var node=e.Data.GetData(typeof(TreeNode)) as TreeNode;
   if(node!=null&&node.TreeView==tree&&!(node.Tag is string))
    Safe(()=>InsertAt(node.Tag,Local(view.PointToClient(new Point(e.X,e.Y)))));
  };
 }
 void FilterCards(){
  string term=assetFilter.Text.Trim();
  cards.SuspendLayout();
  foreach(Control card in cards.Controls){
   var name=Project.DirOf(card.Tag)+"/"+Project.FileNameOf(card.Tag);
   card.Visible=term==""||name.IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0;
  }
  cards.AutoScrollPosition=Point.Empty;
  cards.ResumeLayout();
 }
 void LayoutAssets(){
  assetFilter.Left=dock.Width-223;
  filterLabel.Left=assetFilter.Left-62;
  selection.Width=Math.Max(8,filterLabel.Left-selection.Left-3);
 }
}
partial class Studio {
 void VerifyResources(string dir){
  SetProject(Project.ClassicFixture(),null);
  p.Folders.Add("Modelos");p.Folders.Add("Modelos/Barcos");
  var template=p.Define(pick,"Barco padrão","Modelos/Barcos");
  RefreshMedia(template);
  var rootObject=pick;
  InsertAt(template,new Point(600,190));
  var child=pick;
  child.Grau=271;child.Camada=20;child.Nome="Vigia";
  Expect(child.Id!=rootObject.Id&&child.PrefabId==template.Id&&child.X==600&&child.Y==190,"Instância ligada tem identidade e transformação próprias");
  var extra=new Scene{Name="Estaleiro"};p.Scenes.Add(extra);
  extra.Items.Add(template.Spawn(126,152));
  rootObject.Components[0].Fields.Add(new Setting{Name="Speed",Value="90"});
  rootObject.Largura=57;
  int n=p.Propagate(template,rootObject);
  var propagated=scene.Items.Last();
  Expect(n==2&&propagated.Largura==57&&propagated.X==600&&propagated.Camada==20&&propagated.Nome=="Vigia"&&propagated.Grau==271,"Aplicar ao prefab em duas cenas conserva posições, ângulos, camadas e nomes");
  propagated.Components[0].Fields[0].Value="150";
  Expect(extra.Items[0].Components[0].Fields[0].Value=="90"&&template.Blueprint.Components[0].Fields[0].Value=="90","As instâncias não compartilham listas mutáveis de campos");
  RefreshScene(propagated);Changed();
  RevertPrefab();
  Expect(pick.Components[0].Fields[0].Value=="90","Restaurar a partir do prefab");
  DetachPrefab();
  Expect(String.IsNullOrEmpty(pick.PrefabId)&&p.Uses(template).Count==2,"Desvincular sem apagar o sprite");
  RefreshMedia(p.RenameEntry("Modelos","Objetos"));
  Expect(template.Folder=="Objetos/Barcos"&&p.Folders.Contains("Objetos/Barcos"),"Renomear pasta propaga caminhos filhos");
  bool refused=false;try{p.DeleteEntry(p.Assets[2]);}catch(InvalidOperationException){refused=true;}
  Expect(refused&&p.Assets.Count==6,"Proteção de recurso usado no projeto e no prefab");
  var img=p.Assets[2];string oldID=img.ResourceId;
  var first=img.Data;
  ReplaceMedia(img,p.Assets[3].Data);
  Expect(p.Assets[2].ResourceId==oldID&&Object.ReferenceEquals(p.Assets[2].Data,p.Assets[3].Data),"Reimportação mantém identificadores");
  Jump(-1);
  Expect(Object.ReferenceEquals(p.Assets[2].Data,first)&&p.Assets[2].Image!=null,"Desfazer reimportação restaura o bitmap anterior");
  string projectPath=Path.Combine(dir,"prefabs.ely");
  p.Save(projectPath);SetProject(Project.Load(projectPath),projectPath);
  Expect(p.Prefabs.Count==1&&p.Prefabs[0].Folder=="Objetos/Barcos","Prefab e suas alterações persistem no projeto");
  var discard=p.Add("Sem uso.png",p.Assets[3].Data,false);
  var after=p.Add("Outra.png",p.Assets[2].Data,false);
  var added=p.Place(7,20,100,20,20,10,"Cenário");
  p.DeleteEntry(discard);
  Expect(added.Art==6&&p.Assets[added.Art]==after,"Remover recurso sem uso remapeia referências posteriores");
  p.Check();
  SetProject(Project.ClassicFixture(),null);
  assetFilter.Text="Veleiro";
  Expect(cards.Controls.Cast<Control>().Count(c=>c.Visible)==2,"Busca encontra imagem e script por nome");
  assetFilter.Clear();
 }
}
