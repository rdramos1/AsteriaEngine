using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;

public partial class Asset {
 public string ResourceId=Guid.NewGuid().ToString("N");
}

public partial class Item {
 public string Id=Guid.NewGuid().ToString("N");
 public string PrefabId="";
 internal Item NewInstance(){
  var item=Copy();
  item.Id=Guid.NewGuid().ToString("N");
  return item;
 }
}

public class Prefab {
 public string Id=Guid.NewGuid().ToString("N"),Name,Folder="";
 public Item Blueprint;
 public override string ToString(){return "◇   "+Name;}

 public Item Spawn(int x,int y){
  var item=Blueprint.NewInstance();
  item.X=x;item.Y=y;item.PrefabId=Id;
  return item;
 }
 internal Item Restore(Item instance){
  var result=Spawn(instance.X,instance.Y);
  result.Id=instance.Id;
  result.Nome=instance.Nome;
  result.Grau=instance.Grau;
  result.Camada=instance.Camada;
  return result;
 }
 internal void Update(Item source){
  Blueprint=source.NewInstance();
  Blueprint.PrefabId="";
 }
}

public partial class Project {
 public List<Prefab> Prefabs=new List<Prefab>();

 internal IEnumerable<object> Library(){
  foreach(var a in Assets)yield return a;
  foreach(var script in Sources)yield return script;
  foreach(var template in Prefabs)yield return template;
 }
 internal static string FileNameOf(object resource){
  var a=resource as Asset;
  if(a!=null)return a.Name;
  var script=resource as Source;
  if(script!=null)return script.Name;
  var template=resource as Prefab;
  if(template!=null)return template.Name;
  var folder=resource as string??"";
  return folder.Substring(folder.LastIndexOf('/')+1);
 }
 internal static string DirOf(object resource){
  var a=resource as Asset;
  if(a!=null)return a.Folder??"";
  var script=resource as Source;
  if(script!=null)return script.Folder??"";
  var template=resource as Prefab;
  if(template!=null)return template.Folder??"";
  return resource as string??"";
 }
 internal static void SetDir(object resource,string folder){
  if(resource is Asset)((Asset)resource).Folder=folder;
  if(resource is Source)((Source)resource).Folder=folder;
  if(resource is Prefab)((Prefab)resource).Folder=folder;
 }
 internal string UniqueName(string name,string folder,object except=null){
  if(name==null||name.Trim()==""||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||name.Trim()=="."||name.Trim()=="..")
   throw new InvalidDataException("Nome de arquivo ou pasta inválido.");
  if(Library().Any(o=>!Object.ReferenceEquals(o,except)&&
     (DirOf(o)==folder||o is Source&&except is Source)&&String.Equals(FileNameOf(o),name,StringComparison.OrdinalIgnoreCase)))
   throw new InvalidDataException("Já existe um recurso com esse nome. Escolha outro nome ou use Substituir.");
  return name;
 }
 internal object RenameEntry(object resource,string text){
  string name=text.Trim();
  if(resource is string){
   string old=(string)resource;
   if(String.IsNullOrEmpty(old)||!Folders.Contains(old))throw new InvalidDataException("Não é possível renomear a raiz.");
   int pos=old.LastIndexOf('/');
   string parent=pos<0?"":old.Substring(0,pos);
   UniqueName(name,parent);
   string target=parent==""?name:parent+"/"+name;
   if(Folders.Any(d=>d!=old&&String.Equals(d,target,StringComparison.OrdinalIgnoreCase)))
    throw new InvalidDataException("Uma pasta já utiliza esse nome.");
   Func<string,string> remap=f=>f==old||f.StartsWith(old+"/",StringComparison.Ordinal)?target+f.Substring(old.Length):f;
   for(int i=0;i<Folders.Count;i++)Folders[i]=remap(Folders[i]);
   foreach(object file in Library())SetDir(file,remap(DirOf(file)));
   return target;
  }
  if(resource is Source&&!name.EndsWith(".cs",StringComparison.OrdinalIgnoreCase))name+=".cs";
  if(resource is Asset){
   var ext=Path.GetExtension(FileNameOf(resource));
   if(!name.EndsWith(ext,StringComparison.OrdinalIgnoreCase))name+=ext;
  }
  UniqueName(name,DirOf(resource),resource);
  if(resource is Asset)((Asset)resource).Name=name;
  if(resource is Source)((Source)resource).Name=name;
  if(resource is Prefab)((Prefab)resource).Name=name;
  return resource;
 }
 internal IEnumerable<Item> AllObjects(){
  foreach(var s in Scenes)foreach(var item in s.Items)yield return item;
  foreach(var template in Prefabs)yield return template.Blueprint;
 }
 internal List<string> Uses(object resource){
  var hits=new List<string>();
  var a=resource as Asset;
  int slot=a==null?-1:Assets.IndexOf(a);
  var source=resource as Source;
  var definition=resource as Prefab;
  var folder=resource as string;
  if(folder!=null){
   if(folder=="")hits.Add("Raiz do projeto");
   foreach(var path in Folders.Where(d=>d.StartsWith(folder+"/",StringComparison.Ordinal)))hits.Add(path);
   foreach(var obj in Library().Where(o=>DirOf(o)==folder))hits.Add(FileNameOf(obj));
   return hits;
  }
  Func<Item,bool> referenced=o=>
   (slot>=0&&(o.Art==slot||o.Sound==slot))||
   (source!=null&&o.Components.Any(c=>c.Id==source.Id))||
   (definition!=null&&o.PrefabId==definition.Id);
  foreach(var s in Scenes)
   foreach(var o in s.Items.Where(referenced))hits.Add(s.Name+"   /   "+o.Nome);
  foreach(var model in Prefabs)if(referenced(model.Blueprint))hits.Add("Prefab   /   "+model.Name);
  ExtraUses(resource,hits);
  return hits;
 }
 partial void ExtraUses(object asset,List<string> uses);
 internal void DeleteEntry(object resource){
  var uses=Uses(resource);
  if(uses.Count>0)throw new InvalidOperationException("O recurso ainda é usado em "+uses.Count+" locais.\n"+String.Join("\n",uses.Take(8)));
  if(resource is string)Folders.Remove((string)resource);
  if(resource is Prefab)Prefabs.Remove((Prefab)resource);
  if(resource is Source)Sources.Remove((Source)resource);
  var a=resource as Asset;
  if(a!=null){
   int idx=Assets.IndexOf(a);if(idx<0)throw new ArgumentException("Recurso desconhecido.");
   Assets.RemoveAt(idx);
   foreach(var obj in AllObjects()){
    if(obj.Art>idx)obj.Art--;
    if(obj.Sound>idx)obj.Sound--;
   }
   if(a.Image!=null)a.Image.Dispose();
  }
 }
 internal Prefab Define(Item source,string name,string folder){
  var model=new Prefab{Name=UniqueName(name,folder),Folder=folder};
  model.Update(source);Prefabs.Add(model);
  source.PrefabId=model.Id;
  return model;
 }
 internal int Propagate(Prefab template,Item origin){
  template.Update(origin);int updates=0;
  foreach(var s in Scenes)for(int i=0;i<s.Items.Count;i++){
   var o=s.Items[i];
   if(o.PrefabId==template.Id&&o!=origin){s.Items[i]=template.Restore(o);updates++;}
  }
  return updates;
 }
 partial void CheckExtensions(){
  if(Assets.Any(a=>String.IsNullOrEmpty(a.ResourceId))||Assets.Select(a=>a.ResourceId).Distinct().Count()!=Assets.Count)
   throw new InvalidDataException("Identificadores de recursos vazios ou duplicados.");
  var ids=new HashSet<string>();
  foreach(var prefab in Prefabs){
   if(prefab==null||String.IsNullOrEmpty(prefab.Id)||!ids.Add(prefab.Id)||prefab.Blueprint==null)
    throw new InvalidDataException("Prefab ausente ou duplicado.");
   if(!String.IsNullOrEmpty(prefab.Blueprint.PrefabId))throw new InvalidDataException("Um prefab não pode conter outro prefab.");
   CheckItem(prefab.Blueprint);
  }
  foreach(var s in Scenes){
   var keys=new HashSet<string>();
   foreach(var o in s.Items){
    if(String.IsNullOrEmpty(o.Id)||!keys.Add(o.Id))throw new InvalidDataException("Objetos com ID repetido em "+s.Name);
    if(!String.IsNullOrEmpty(o.PrefabId)&&!ids.Contains(o.PrefabId))throw new InvalidDataException("Prefab ausente em "+o.Nome);
   }
  }
  ValidateWorld();
 }
 partial void ValidateWorld();
}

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





