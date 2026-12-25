using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Objects panel: every reusable object, with its components as child nodes.
partial class Studio {
 sealed class ObjectPart {
  internal Prefab Model;
  internal string Kind,Id="";
 }
 const string PlaceholderName="Objeto vazio.png";
 readonly TreeView objectTree=new TreeView();
 readonly Panel objectPane=new Panel();
 readonly TextBox objectSearch=new TextBox();
 readonly Label objectInfo=new Label(),objectEmpty=new Label();
 readonly HashSet<string> openNodes=new HashSet<string>();
 readonly Dictionary<string,int> objectCounts=new Dictionary<string,int>();
 ContextMenuStrip objectMenu;
 Button newObjectButton,applyAllButton;
 bool objectsReady,fillingObjects,countsStale=true;
 // Tests answer the "apply to all" question here: 0 cancel, 1 object only, 2 all, 3 all and reset.
 Func<Prefab,int> applyAnswer;

 static string ShortId(Prefab m){return m.Id.Length>8?m.Id.Substring(0,8):m.Id;}
 void InitObjectTree(){
  if(bundle!=null)return;
  ports['O'].Controls.Add(objectPane);objectPane.BackColor=panel;
  newObjectButton=Btn(objectPane,"",6,6,92,()=>NewObjectDialog(SelectedObjectFolder(),null));newObjectButton.BackColor=panel;newObjectButton.ForeColor=mint;newObjectButton.Font=Face(9,true);
  Put(objectPane,objectSearch,108,12,100,22);StyleField(objectSearch);
  Put(objectPane,objectTree,6,46,210,300);
  objectTree.BackColor=ink;objectTree.BorderStyle=BorderStyle.None;objectTree.HideSelection=false;objectTree.ItemHeight=27;
  objectTree.ShowLines=false;objectTree.Indent=17;objectTree.DrawMode=TreeViewDrawMode.OwnerDrawText;objectTree.AllowDrop=true;
  Put(objectPane,objectEmpty,20,110,180,90);objectEmpty.BackColor=ink;objectEmpty.ForeColor=dim;objectEmpty.TextAlign=ContentAlignment.MiddleCenter;objectEmpty.Padding=new Padding(16);
  Put(objectPane,objectInfo,8,350,200,22);objectInfo.ForeColor=dim;objectInfo.Font=Face(8.5f);objectInfo.AutoEllipsis=true;objectInfo.TextAlign=ContentAlignment.MiddleLeft;
  applyAllButton=Btn(objectPane,"",6,374,200,()=>UpdateAllWithId(SelectedObject()));applyAllButton.Font=Face(8.5f);
  objectMenu=ExtraMenu();objectTree.ContextMenuStrip=objectEmpty.ContextMenuStrip=objectMenu;
  objectMenu.Opening+=(s,e)=>{if(run!=null){e.Cancel=true;return;}BuildObjectMenu();e.Cancel=false;};
  objectSearch.TextChanged+=delegate{RebuildObjectTree();};
  objectSearch.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){objectSearch.Clear();e.SuppressKeyPress=true;}};
  objectTree.AfterExpand+=(s,e)=>{if(!fillingObjects)openNodes.Add(NodeKey(e.Node.Tag));};
  objectTree.AfterCollapse+=(s,e)=>{if(!fillingObjects)openNodes.Remove(NodeKey(e.Node.Tag));};
  objectTree.AfterSelect+=delegate{ShowObjectInfo();};
  objectTree.MouseDown+=(s,e)=>{
   var node=objectTree.GetNodeAt(e.Location);
   if(e.Button==MouseButtons.Right){objectTree.SelectedNode=node;objectTree.Focus();ShowObjectInfo();}
  };
  objectTree.NodeMouseClick+=(s,e)=>{
   if(e.Button!=MouseButtons.Left||run!=null||objectTree.HitTest(e.Location).Location==TreeViewHitTestLocations.PlusMinus)return;
   objectTree.SelectedNode=e.Node;Safe(()=>ClickObjectNode(e.Node.Tag));
  };
  objectTree.NodeMouseDoubleClick+=(s,e)=>{
   var part=e.Node.Tag as ObjectPart;
   if(part!=null&&e.Button==MouseButtons.Left)BeginInvoke(new Action(()=>Safe(()=>EditPart(part.Model,part.Kind,part.Id))));
  };
  objectTree.DrawNode+=DrawObjectNode;
  objectTree.ItemDrag+=(s,e)=>{
   var node=e.Item as TreeNode;var model=node==null?null:node.Tag as Prefab;
   if(model==null||run!=null||e.Button!=MouseButtons.Left)return;
   ExitPaint();moving=new object[]{model};
   try{objectTree.DoDragDrop(node,DragDropEffects.Copy|DragDropEffects.Move);}finally{moving=null;}
  };
  DragEventHandler over=(s,e)=>{
   e.Effect=DragDropEffects.None;if(run!=null)return;
   var node=objectTree.GetNodeAt(objectTree.PointToClient(new Point(e.X,e.Y)));object tag=node==null?null:node.Tag;
   if(moving!=null&&moving.Length==1&&moving[0] is Prefab){if(tag==null||tag is string)e.Effect=DragDropEffects.Move;}
   else if(ModelOf(tag)!=null&&(e.Data.GetDataPresent(DataFormats.FileDrop)||moving!=null&&moving.Any(o=>o is Asset||o is Source)))e.Effect=DragDropEffects.Copy;
  };
  objectTree.DragEnter+=over;objectTree.DragOver+=over;
  objectTree.DragDrop+=(s,e)=>{
   var node=objectTree.GetNodeAt(objectTree.PointToClient(new Point(e.X,e.Y)));object tag=node==null?null:node.Tag;
   var items=moving==null?null:moving.ToArray();
   var paths=e.Data.GetDataPresent(DataFormats.FileDrop)?(string[])e.Data.GetData(DataFormats.FileDrop):null;
   BeginInvoke(new Action(()=>Safe(()=>{
    if(items!=null&&items.Length==1&&items[0] is Prefab){MoveObject((Prefab)items[0],tag as string??"");return;}
    var model=ModelOf(tag);if(model==null)return;
    if(paths!=null)items=ImportBatch(paths,browsePath);
    if(items!=null&&items.Length>0)DropIntoObject(model,items);
   })));
  };
  objectsReady=true;ObjectTexts();RebuildObjectTree();
 }
 void ObjectTexts(){
  if(!objectsReady)return;
  newObjectButton.Text=BF("+ Object","+ Objeto");applyAllButton.Text=BF("Update all with this ID…","Atualizar todos com este ID…");
  objectEmpty.Text=BF("Right-click here to create your first object.","Clique com o botão direito aqui para criar o primeiro objeto.");
  hints.SetToolTip(objectSearch,BF("Search objects","Buscar objetos"));
  hints.SetToolTip(applyAllButton,BF("Send the object as it is now to every item in all scenes that has its ID","Envia o objeto como está agora para todos os itens com o ID dele, em todas as cenas"));
  RebuildObjectTree();
 }
 void FitObjectPane(int w,int h){
  objectPane.SetBounds(0,0,Math.Max(200,w),Math.Max(180,h));
  int width=objectPane.Width,height=objectPane.Height;
  objectSearch.SetBounds(110,13,Math.Max(40,width-124),20);
  objectTree.SetBounds(6,46,width-12,Math.Max(60,height-46-68));
  objectEmpty.Bounds=objectTree.Bounds;
  objectInfo.SetBounds(8,height-62,width-16,22);applyAllButton.SetBounds(6,height-38,width-12,32);
  objectPane.Invalidate();
 }
 static Prefab ModelOf(object tag){var part=tag as ObjectPart;return part==null?tag as Prefab:part.Model;}
 Prefab SelectedObject(){return objectTree.SelectedNode==null?null:ModelOf(objectTree.SelectedNode.Tag);}
 string SelectedObjectFolder(){
  var tag=objectTree.SelectedNode==null?null:objectTree.SelectedNode.Tag;
  var model=ModelOf(tag);return model!=null?model.Group??"":tag as string??"";
 }
 static string NodeKey(object tag){
  var part=tag as ObjectPart;if(part!=null)return "p:"+part.Model.Id+":"+part.Kind+":"+part.Id;
  var model=tag as Prefab;return model!=null?"o:"+model.Id:"f:"+tag;
 }
 IEnumerable<ObjectPart> Parts(Prefab m){
  var o=m.Blueprint;
  foreach(var sprite in o.Sprites)yield return new ObjectPart{Model=m,Kind="content",Id=sprite.Id};
  foreach(var clip in o.Clips)yield return new ObjectPart{Model=m,Kind="animation",Id=clip.Name};
  if(o.Animator.States.Count>0)yield return new ObjectPart{Model=m,Kind="animator"};
  if(o.Collidable||o.IsTrigger)yield return new ObjectPart{Model=m,Kind="collider"};
  if(o.Body.Mode!=Asteria.BodyMode.Manual)yield return new ObjectPart{Model=m,Kind="body"};
  foreach(var link in o.Components)yield return new ObjectPart{Model=m,Kind="script",Id=link.Id};
  if(m.AutoTile!=null)yield return new ObjectPart{Model=m,Kind="autotile"};
  if(p.ObjectBrush(m)!=null)yield return new ObjectPart{Model=m,Kind="brush"};
 }
 string PartName(string kind){
  switch(kind){
   case "content":return BF("Content","Conteúdo");
   case "animation":return BF("Animation","Animação");
   case "animator":return BF("Animator","Animador");
   case "collider":return BF("Collider","Colisor");
   case "body":return BF("Rigid body","Corpo rígido");
   case "autotile":return "Autotiling";
   case "brush":return BF("Brush","Pincel");
   default:return "Script C#";
  }
 }
 string PartText(ObjectPart part){
  var o=part.Model.Blueprint;string name=PartName(part.Kind);
  switch(part.Kind){
   case "content":var sprite=o.Sprites.Find(s=>s.Id==part.Id);return (sprite==null?name:sprite.Name)+(o.Sprites.Count>1&&part.Id==o.ObjectSpriteId?"  ★":"");
   case "animation":return part.Id;
   case "animator":return name+"  ("+o.Animator.States.Count+")";
   case "collider":return o.IsTrigger?name+"  ("+BF("trigger","gatilho")+")":name;
   case "autotile":return name+"  ("+part.Model.AutoTile.Rules.Count+" tiles"+(part.Model.AutoTile.High==null?"":BF(" + high"," + alto"))+(part.Model.AutoTile.Low==null?"":BF(" + low"," + baixo"))+")";
   case "script":
    var source=Lookup(part.Id);var link=o.Components.Find(c=>c.Id==part.Id);
    return (source==null?Ui.T("Missing"):source.Name)+(link!=null&&link.Disabled?"  ("+BF("off","desligado")+")":"");
   default:return name;
  }
 }
 static string PartGlyph(string kind){
  switch(kind){
   case "content":return "▣";case "animation":return "▶";case "animator":return "◆";case "collider":return "□";
   case "body":return "●";case "autotile":return "▦";case "brush":return "✎";default:return "C#";
  }
 }
 static Color PartColor(string kind){
  switch(kind){
   case "content":return Color.FromArgb(255,203,110);case "animation":return Color.FromArgb(129,199,255);case "animator":return Color.FromArgb(150,170,255);
   case "collider":return Color.SpringGreen;case "body":return Color.FromArgb(255,150,130);case "autotile":return Color.FromArgb(138,255,218);
   case "brush":return Color.FromArgb(255,170,225);default:return Color.FromArgb(191,176,255);
  }
 }
 IEnumerable<string> ObjectFolders(){
  var used=new HashSet<string>(StringComparer.Ordinal);
  foreach(var dir in p.ObjectFolders.Concat(p.Prefabs.Where(p.IsObject).Select(m=>m.Group??"")))for(var d=dir;d!="";d=ParentBrushPath(d))used.Add(d);
  return used.OrderBy(d=>d.Length).ThenBy(d=>d,StringComparer.OrdinalIgnoreCase);
 }
 void RebuildObjectTree(){
  if(!objectsReady||p==null||fillingObjects)return;
  string selected=objectTree.SelectedNode==null?"":NodeKey(objectTree.SelectedNode.Tag),term=objectSearch.Text.Trim();
  var top=objectTree.TopNode==null?"":NodeKey(objectTree.TopNode.Tag);
  fillingObjects=true;objectTree.BeginUpdate();
  try{
   objectTree.Nodes.Clear();
   var dirs=new Dictionary<string,TreeNode>();
   if(term=="")foreach(var dir in ObjectFolders()){
    var parent=ParentBrushPath(dir);
    var node=(parent!=""&&dirs.ContainsKey(parent)?dirs[parent].Nodes:objectTree.Nodes).Add(dir.Split('/').Last());node.Tag=dir;dirs[dir]=node;
   }
   foreach(var model in p.Prefabs.Where(p.IsObject).OrderBy(m=>m.Name,StringComparer.CurrentCultureIgnoreCase)){
    if(term!=""&&(model.Name??"").IndexOf(term,StringComparison.CurrentCultureIgnoreCase)<0&&!model.Id.StartsWith(term,StringComparison.OrdinalIgnoreCase))continue;
    var node=(term==""&&!String.IsNullOrEmpty(model.Group)?dirs[model.Group].Nodes:objectTree.Nodes).Add(model.Name);node.Tag=model;
    foreach(var part in Parts(model))node.Nodes.Add(new TreeNode(PartText(part)){Tag=part});
   }
   TreeNode pickNode=null,topNode=null;
   foreach(var node in AllObjectNodes().ToArray()){
    string key=NodeKey(node.Tag);
    if(openNodes.Contains(key)&&node.Nodes.Count>0)node.Expand();
    if(key==selected)pickNode=node;if(key==top)topNode=node;
   }
   if(pickNode!=null)objectTree.SelectedNode=pickNode;
   if(topNode!=null)objectTree.TopNode=topNode;
  }finally{objectTree.EndUpdate();fillingObjects=false;}
  bool none=objectTree.Nodes.Count==0;objectEmpty.Visible=none;objectTree.Visible=!none;
  countsStale=true;ShowObjectInfo();
 }
 IEnumerable<TreeNode> AllObjectNodes(){foreach(TreeNode n in objectTree.Nodes)foreach(var child in Nodes(n))yield return child;}
 void RevealObject(Prefab model,string kind=null,string id=null){
  if(model==null||!objectsReady)return;
  if(!p.IsObject(model)){model.InObjects=true;Changed();}
  objectSearch.Clear();
  for(var dir=model.Group??"";dir!="";dir=ParentBrushPath(dir))openNodes.Add("f:"+dir);
  openNodes.Add("o:"+model.Id);RebuildObjectTree();ActivatePanel('O');
  var node=AllObjectNodes().FirstOrDefault(n=>kind==null?n.Tag==model:n.Tag is ObjectPart&&((ObjectPart)n.Tag).Model==model&&((ObjectPart)n.Tag).Kind==kind&&(id==null||((ObjectPart)n.Tag).Id==id));
  if(node!=null){objectTree.SelectedNode=node;node.EnsureVisible();}
 }
 void CountObjects(){
  if(!countsStale)return;
  countsStale=false;objectCounts.Clear();
  Action<string,int> close=(id,many)=>{if(id==null)return;int n;objectCounts.TryGetValue(id,out n);objectCounts[id]=n+many;};
  foreach(var level in p.Scenes){
   // Neighbours are usually the same object.
   string last=null;int run=0;Action<string> add=id=>{if(id==last){run++;return;}close(last,run);last=id;run=1;};
   foreach(var item in level.Items)if(!String.IsNullOrEmpty(item.PrefabId))add(item.PrefabId);
   foreach(var map in level.Maps)foreach(var cell in map.Cells)if(AutoTile.IsAuto(cell)&&cell.Part!=HighGround.Cliff&&cell.Part!=AutoTile.Between)add(cell.Template);
   close(last,run);
  }
 }
 int LinkedCount(Prefab m){int n;CountObjects();return m!=null&&objectCounts.TryGetValue(m.Id,out n)?n:0;}
 void ObjectsChanged(){if(!objectsReady)return;countsStale=true;ShowObjectInfo();objectTree.Invalidate();}
 void ShowObjectInfo(){
  if(!objectsReady||p==null)return;
  var model=SelectedObject();if(model!=null&&!p.Prefabs.Contains(model))model=null;
  int n=model==null?0:LinkedCount(model);
  objectInfo.Text=model==null?p.Prefabs.Count(p.IsObject)+(p.Prefabs.Count(p.IsObject)==1?BF(" object"," objeto"):BF(" objects"," objetos")):"ID "+ShortId(model)+"   •   "+n+BF(" in scenes"," nas cenas");
  hints.SetToolTip(objectInfo,model==null?"":"ID "+model.Id);
  applyAllButton.Enabled=model!=null&&n>0&&run==null;
 }
 void DrawObjectNode(object sender,DrawTreeNodeEventArgs e){
  if(e.Node==null||e.Bounds.Height<1||p==null)return;
  var g=e.Graphics;bool marked=e.Node==objectTree.SelectedNode;var model=e.Node.Tag as Prefab;var part=e.Node.Tag as ObjectPart;
  bool armed=armedObject!=null&&model==armedObject;
  var r=new Rectangle(e.Bounds.Left,e.Bounds.Top,Math.Max(1,objectTree.ClientSize.Width-e.Bounds.Left),e.Bounds.Height);
  using(var fill=new SolidBrush(marked?active:ink))g.FillRectangle(fill,r);
  if(marked)using(var stripe=new SolidBrush(mint))g.FillRectangle(stripe,r.Left,r.Top,3,r.Height);
  var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
  int x=r.Left+6,right=r.Right-6;
  if(model!=null){
   DrawObjectThumb(g,model,new Rectangle(x,r.Top+3,r.Height-6,r.Height-6));x+=r.Height;
   int n=LinkedCount(model);
   if(armed){TextRenderer.DrawText(g,"✎",Font,new Rectangle(right-20,r.Top,20,r.Height),PartColor("brush"),flags);right-=22;}
   if(n>0){string text="×"+n;int w=TextRenderer.MeasureText(text,objectInfo.Font).Width;TextRenderer.DrawText(g,text,objectInfo.Font,new Rectangle(right-w,r.Top,w,r.Height),dim,flags);right-=w+2;}
  }else if(part!=null){
   var piece=part.Kind=="content"?part.Model.Blueprint.Sprites.Find(s=>s.Id==part.Id):null;var clip=part.Kind=="animation"?part.Model.Blueprint.Clips.Find(c=>c.Name==part.Id):null;
   var frame=piece!=null?piece.Frame:clip!=null&&clip.Frames.Count>0?clip.Frames[0]:null;
   if(frame!=null&&p.Prefabs.Contains(part.Model)&&mediaById.ContainsKey(frame.AssetId)&&mediaById[frame.AssetId].Image!=null){DrawFrame(g,frame,new RectangleF(x,r.Top+3,r.Height-6,r.Height-6),true);if(clip!=null)TextRenderer.DrawText(g,"▶",objectInfo.Font,new Rectangle(right-16,r.Top,16,r.Height),PartColor("animation"),flags);}
   else TextRenderer.DrawText(g,PartGlyph(part.Kind),part.Kind=="script"?objectInfo.Font:Font,new Rectangle(x-2,r.Top,25,r.Height),PartColor(part.Kind),TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);x+=25;
  }else{
   using(var folder=new SolidBrush(Color.FromArgb(255,203,110))){g.FillRectangle(folder,x,r.Top+8,8,4);g.FillRectangle(folder,x,r.Top+10,17,10);}x+=22;
  }
  TextRenderer.DrawText(g,e.Node.Text,Font,new Rectangle(x,r.Top,Math.Max(1,right-x),r.Height),marked?Color.White:part!=null?Color.Silver:Color.Gainsboro,flags);
 }
 void DrawObjectThumb(Graphics g,Prefab model,Rectangle box){
  if(!p.Prefabs.Contains(model))return; // Undo repaints before the tree is rebuilt.
  var item=model.Blueprint;Asset art=null;Rectangle region=Rectangle.Empty;
  if(!mediaById.ContainsKey(p.Assets[item.Art].ResourceId)||mediaById[p.Assets[item.Art].ResourceId]!=p.Assets[item.Art])return;
  var frame=item.SelectedSprite!=null?item.SelectedSprite.Frame:null;
  if(model.AutoTile!=null&&model.AutoTile.Rules.Count>0&&mediaById.TryGetValue(model.AutoTile.ImageId,out art)){
   var rule=model.AutoTile.Match(255,0,0);region=new TileCell{Columns=model.AutoTile.Columns,Rows=model.AutoTile.Rows,Column=rule.Column,Row=rule.Row}.Region(art.Image);
  }else if(frame!=null&&mediaById.TryGetValue(frame.AssetId,out art))region=frame.Region(art.Image);
  else if(item.Art>=0&&item.Art<p.Assets.Count){art=p.Assets[item.Art];frame=item.CurrentFrame;if(frame!=null&&mediaById.ContainsKey(frame.AssetId)){art=mediaById[frame.AssetId];region=frame.Region(art.Image);}else region=new Rectangle(Point.Empty,art.Image.Size);}
  if(art==null||region.Width<1||region.Height<1)return;
  region=TightRegion(art.Image,region);
  float k=Math.Min((float)box.Width/region.Width,(float)box.Height/region.Height),w=region.Width*k,h=region.Height*k;
  var mode=g.InterpolationMode;if(k>=1)g.InterpolationMode=InterpolationMode.NearestNeighbor;
  g.DrawImage(art.Image,new RectangleF(box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2,w,h),region,GraphicsUnit.Pixel);g.InterpolationMode=mode;
 }

 // Context menu ---------------------------------------------------------
 ToolStripMenuItem Entry(ToolStripItemCollection target,string text,Action action,bool enabled=true){
  var item=new ToolStripMenuItem((text??"").Replace("&","&&")){ForeColor=enabled?Color.WhiteSmoke:Color.FromArgb(110,112,126),BackColor=panel,Enabled=enabled,Padding=new Padding(9,4,9,4)};
  if(action!=null)item.Click+=delegate{BeginInvoke(new Action(()=>Safe(action)));};
  target.Add(item);return item;
 }
 ToolStripMenuItem Branch(ToolStripItemCollection target,string text){
  var item=Entry(target,text,null);var drop=(ToolStripDropDownMenu)item.DropDown;
  drop.ShowImageMargin=false;drop.BackColor=panel;drop.Renderer=objectMenu!=null?objectMenu.Renderer:new ToolStripProfessionalRenderer(new Palette());return item;
 }
 void BuildObjectMenu(){
  while(objectMenu.Items.Count>0)objectMenu.Items[0].Dispose();
  var items=objectMenu.Items;var tag=objectTree.SelectedNode==null?null:objectTree.SelectedNode.Tag;
  var part=tag as ObjectPart;var model=ModelOf(tag);var dir=tag as string;
  Action line=()=>items.Add(new ToolStripSeparator());
  if(part!=null){
   Entry(items,(part.Kind=="script"?BF("Edit C#","Editar C#"):BF("Configure…","Configurar…")),()=>EditPart(model,part.Kind,part.Id));
   if(part.Kind=="script"){
    var link=model.Blueprint.Components.Find(c=>c.Id==part.Id);
    Entry(items,BF("Fields…","Campos…"),()=>ScriptFields(model,part.Id),Lookup(part.Id)!=null);
    Entry(items,link!=null&&link.Disabled?BF("Turn on","Ligar"):BF("Turn off","Desligar"),()=>ToggleScript(model,part.Id));
   }
   if(part.Kind=="brush"||part.Kind=="autotile")Entry(items,BF("Paint in scene","Pintar na cena"),()=>ArmObject(model),p.ObjectBrush(model)!=null);
   Entry(items,BF("Copy component","Copiar componente"),()=>CopyNode(part,false),CanCopyPart(part));
   Entry(items,BF("Remove from object","Remover do objeto"),()=>RemovePart(model,part.Kind,part.Id));return;
  }
  if(model!=null){
   var add=Branch(items,BF("Add","Adicionar")).DropDownItems;
   var present=new HashSet<string>(Parts(model).Select(x=>x.Kind));
   foreach(var kind in new[]{"content","animation"}){var k=kind;Entry(add,PartGlyph(k)+"   "+PartName(k)+"…",()=>EditPart(model,k,""));}
   var code=Branch(add,"C#  "+BF("Script","Script")).DropDownItems;
   Entry(code,BF("New script…","Novo script…"),()=>NewObjectScript(model));
   var free=p.Sources.Where(s=>!model.Blueprint.Components.Any(c=>c.Id==s.Id)).ToArray();
   if(free.Length>0)code.Add(new ToolStripSeparator());
   foreach(var source in free.Take(30)){var src=source;Entry(code,src.Name,()=>AttachToObject(model,src));}
   add.Add(new ToolStripSeparator());
   foreach(var kind in new[]{"collider","body","animator","autotile","brush"}){var k=kind;Entry(add,PartGlyph(k)+"   "+PartName(k),()=>EditPart(model,k,""),!present.Contains(k));}
   line();
   int n=LinkedCount(model);
   Entry(items,BF("Paint in scene","Pintar na cena"),()=>ArmObject(model),present.Contains("brush"));
   Entry(items,BF("Insert one into scene","Colocar um na cena"),()=>{ExitPaint();InsertAt(model,InsertionPoint());});
   line();
   Entry(items,BF("Update all with this ID…","Atualizar todos com este ID…")+(n>0?"  ("+n+")":""),()=>UpdateAllWithId(model),n>0);
   Entry(items,BF("Select all with this ID","Selecionar todos com este ID"),()=>SelectSameId(model.Id),scene.Items.Any(i=>i.PrefabId==model.Id));
   Entry(items,BF("Copy ID","Copiar ID"),()=>Clipboard.SetText(model.Id));
   line();
   Entry(items,BF("Properties…","Propriedades…"),()=>ObjectProperties(model));
   Entry(items,Ui.T("Rename…"),()=>RenameObject(model));
   CopyEntries(items,model);
   Entry(items,Ui.T("Duplicate"),()=>{var copy=DuplicateObject(model);RevealObject(copy);});
   Entry(items,Ui.T("Delete"),()=>DeleteObject(model));
   line();
  }
  string where=model!=null?model.Group??"":dir??"";
  Entry(items,BF("New object…","Novo objeto…"),()=>NewObjectDialog(where,null));
  Entry(items,BF("New folder…","Nova pasta…"),()=>NewObjectFolder(where));
  if(model==null){line();CopyEntries(items,dir);}
  if(dir!=null){
   line();Entry(items,Ui.T("Rename…"),()=>RenameObjectFolder(dir));
   Entry(items,BF("Delete folder…","Excluir pasta…"),()=>DeleteObjectFolder(dir));
  }
 }
 bool ObjectKeys(KeyEventArgs e){
  if(!objectsReady||!objectTree.Focused||run!=null)return false;
  var tag=objectTree.SelectedNode==null?null:objectTree.SelectedNode.Tag;var part=tag as ObjectPart;var model=tag as Prefab;var dir=tag as string;
  Action act=null;
  if(e.KeyData==Keys.Delete)act=part!=null?(Action)(()=>RemovePart(part.Model,part.Kind,part.Id)):model!=null?(Action)(()=>DeleteObject(model)):dir!=null?(Action)(()=>DeleteObjectFolder(dir)):()=>{};
  else if(e.KeyData==(Keys.Control|Keys.C))act=()=>CopyNode(tag,false);
  else if(e.KeyData==(Keys.Control|Keys.X))act=()=>CopyNode(tag,true);
  else if(e.KeyData==(Keys.Control|Keys.V))act=()=>PasteNode(tag);
  else if(e.KeyData==(Keys.Control|Keys.D)&&model!=null)act=()=>RevealObject(DuplicateObject(model));
  else if(e.KeyData==Keys.F2)act=model!=null?(Action)(()=>RenameObject(model)):dir!=null?(Action)(()=>RenameObjectFolder(dir)):()=>{};
  else if(e.KeyData==Keys.Enter&&part!=null)act=()=>EditPart(part.Model,part.Kind,part.Id);
  else if(e.KeyData==Keys.Enter&&model!=null)act=()=>ArmObject(model);
  if(act==null)return false;
  Safe(act);return true;
 }

 // Object operations ----------------------------------------------------
 int PlaceholderArt(){
  int slot=p.Assets.FindIndex(a=>a.Name==PlaceholderName&&String.IsNullOrEmpty(a.Folder));if(slot>=0)return slot;
  using(var bmp=new Bitmap(64,64))using(var g=Graphics.FromImage(bmp))using(var data=new MemoryStream()){
   g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var pen=new Pen(Color.FromArgb(200,191,176,255),2)){
    pen.DashStyle=DashStyle.Dash;g.DrawRectangle(pen,3,3,57,57);pen.DashStyle=DashStyle.Solid;
    g.DrawPolygon(pen,new[]{new Point(32,15),new Point(47,23),new Point(47,41),new Point(32,49),new Point(17,41),new Point(17,23)});
    g.DrawLines(pen,new[]{new Point(17,23),new Point(32,31),new Point(47,23)});g.DrawLine(pen,32,31,32,49);
   }
   bmp.Save(data,System.Drawing.Imaging.ImageFormat.Png);
   return p.Assets.IndexOf(p.Add(PlaceholderName,data.ToArray(),false));
  }
 }
 bool IsPlaceholder(int art){return art>=0&&art<p.Assets.Count&&p.Assets[art].Name==PlaceholderName;}
 Prefab NewObject(string folder,Asset image=null,string name=null){
  if(run!=null||bundle!=null)return null;
  if(name==null)return NewObjectDialog(folder,image);
  p.UniqueName(name,"");ExitPaint();FlushEdit();BeginBatch(BF("New object","Novo objeto"));
  Prefab model;
  try{
   var draft=new Item{Name=name,ComponentsOnly=true,Layer=1,Width=64,Height=64,Art=image==null?PlaceholderArt():p.Assets.IndexOf(image)};
   if(image!=null){AddObjectSprite(draft,image);FitToContents(draft);}
   model=SaveObject(null,name,"",draft,new List<Source>(),false);model.Group=folder??"";Changed();
  }finally{EndBatch();}
  RevealObject(model);
  Message(BF("Object created • right-click it to add components.","Objeto criado • clique nele com o botão direito para adicionar componentes."));
  return model;
 }
 void FitToContents(Item draft){
  var first=draft.SelectedSprite??draft.Sprites.FirstOrDefault();if(first==null)return;
  draft.ObjectSpriteId=first.Id;
  var asset=p.Assets.First(a=>a.ResourceId==first.Frame.AssetId);var size=first.Frame.Region(asset.Image);
  draft.Art=p.Assets.IndexOf(asset);draft.Width=Math.Max(1,Math.Min(8192,size.Width));draft.Height=Math.Max(1,Math.Min(8192,size.Height));
 }
 // 0 cancels, 1 changes only the object, 2 updates every item with the same ID, 3 also drops manual tweaks.
 int AskApply(Prefab model){
  int n=LinkedCount(model);if(n==0)return 1;
  if(applyAnswer!=null)return applyAnswer(model);
  int answer=0;
  using(var d=Config(BF("Apply change","Aplicar mudança"),196)){
   d.ClientSize=new Size(500,196);
   var title=Title(d,model.Name+"     ID "+ShortId(model),18,12,464);title.ForeColor=mint;title.AutoEllipsis=true;
   Put(d,new Label{Text=BF("There are "+n+" items with this ID in the scenes. Change them too?","Há "+n+(n==1?" item":" itens")+" com este ID nas cenas. Mudar "+(n==1?"ele":"todos")+" também?")},18,46,464,42);
   var reset=Put(d,new CheckBox{Text=BF("Also overwrite what I changed by hand on each item","Também sobrescrever o que mudei à mão em cada item")},18,92,464,28);
   d.CancelButton=Btn(d,Ui.T("Cancel"),18,146,104,d.Close);
   Btn(d,BF("Object only","Só no objeto"),190,146,130,()=>{answer=1;d.DialogResult=DialogResult.OK;});
   d.AcceptButton=Btn(d,BF("Change all","Mudar todos")+" ("+n+")",328,146,154,()=>{answer=reset.Checked?3:2;d.DialogResult=DialogResult.OK;},true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
  return answer;
 }
 bool CommitObject(Prefab model,Item draft,List<Source> scripts=null,Action<int> extra=null,string kind=null,string part=null){
  if(run!=null||model==null||!p.Prefabs.Contains(model))return false;
  int answer=AskApply(model);if(answer==0)return false;
  ExitPaint();FlushEdit();BeginBatch(BF("Object • ","Objeto • ")+model.Name);
  try{
   if(extra!=null)extra(answer);
   if(SaveObject(model,model.Name,model.Folder,draft,scripts??new List<Source>(),answer>=2,answer==3)==null)return false;
  }finally{EndBatch();}
  RevealObject(model,kind,part);return true;
 }
 void UpdateAllWithId(Prefab model){
  if(model==null||run!=null||LinkedCount(model)==0)return;
  CommitObject(model,model.Blueprint.Copy());
 }
 void EditPart(Prefab model,string kind,string id){
  if(run!=null||model==null||!p.Prefabs.Contains(model))return;
  ExitPaint();var d=model.Blueprint.Copy();bool ok=false;
  switch(kind){
   case "autotile":AutoTileDialog(model);return;
   case "brush":ObjectBrushDialog(model);return;
   case "script":var source=Lookup(id);if(source!=null)Edit(source);return;
   case "content":ContentDialog(model,id);return;
   case "animation":ClipDialog(model,id);return;
   case "animator":
    if(d.Animator.States.Count==0)d.Animator.States.Add(new Asteria.State2D{Name="Idle",Clip=d.DefaultClip});
    ok=EditAnimatorFor(d);break;
   case "collider":if(!d.Collidable)FitCollider(d);ok=ColliderDialog(d,model.Name);break;
   case "body":if(d.Body.Mode==Asteria.BodyMode.Manual)d.Body.Mode=Asteria.BodyMode.Dynamic;ok=BodyDialog(d,model.Name);break;
  }
  if(ok)CommitObject(model,d,null,null,kind);
 }
 bool HaveImages(){
  Func<bool> any=()=>p.Assets.Any(a=>!a.Audio&&a.Name!=PlaceholderName);
  if(!any())Import();
  return any();
 }
 void RemovePart(Prefab model,string kind,string id){
  if(run!=null||model==null||!p.Prefabs.Contains(model))return;
  var d=model.Blueprint.Copy();
  switch(kind){
   case "content":
    d.Sprites.RemoveAll(s=>s.Id==id);if(d.ObjectSpriteId==id){d.ObjectSpriteId="";if(d.Sprites.Count>0)FitToContents(d);}break;
   case "animation":RenameClip(d,id,"");d.Clips.RemoveAll(c=>c.Name==id);break;
   case "animator":d.Animator.States.Clear();d.Animator.Transitions.Clear();d.Animator.Keys.Clear();break;
   case "collider":d.Collidable=d.IsTrigger=false;d.ColliderWidth=d.ColliderHeight=d.OffsetX=d.OffsetY=0;break;
   case "body":d.Body.Mode=Asteria.BodyMode.Manual;break;
   case "script":d.Components.RemoveAll(c=>c.Id==id);break;
   case "autotile":case "brush":
    ExitPaint();FlushEdit();BeginBatch(BF("Remove ","Remover ")+PartName(kind));
    try{
     if(kind=="brush")p.SceneBrushes.RemoveAll(b=>b.OwnerId==model.Id);
     else{model.AutoTile=null;p.SyncObjectBrush(model);}
     RefreshTree(model);Changed();
    }finally{EndBatch();}
    RevealObject(model);return;
  }
  CommitObject(model,d);
 }
 void NewObjectScript(Prefab model,string name=null){
  bool asked=name==null;if(asked)name=Ask(BF("New C# class","Nova classe C#"),"Behaviour"+(p.Sources.Count+1));
  if(name=="")return;
  if(!Regex.IsMatch(name,@"^[A-Za-z_][A-Za-z_0-9]*$"))throw new Exception(Ui.T("Enter a class name without spaces or extension."));
  if(p.Sources.Any(s=>String.Equals(s.Name,name+".cs",StringComparison.OrdinalIgnoreCase)))throw new Exception(Ui.T("Script name already used."));
  var source=new Source{Name=name+".cs",Folder=p.Folders.Contains("Scripts")||p.Folders.Count==0?"Scripts":"",Text="using Asteria;\r\n\r\npublic class "+name+" : Behaviour\r\n{\r\n    public override void Start() { }\r\n    public override void Update(float dt) { }\r\n}\r\n"};
  var d=model.Blueprint.Copy();d.Components.Add(new Link{Id=source.Id});
  if(CommitObject(model,d,new List<Source>{source},null,"script")&&asked)Edit(p.Sources.First(s=>s.Id==source.Id));
 }
 void AttachToObject(Prefab model,Source source){
  if(source==null||model.Blueprint.Components.Any(c=>c.Id==source.Id))return;
  var d=model.Blueprint.Copy();d.Components.Add(new Link{Id=source.Id});CommitObject(model,d,null,null,"script");
 }
 void ScriptFields(Prefab model,string id){
  var d=model.Blueprint.Copy();var link=d.Components.Find(c=>c.Id==id);var source=Lookup(id);
  if(link!=null&&source!=null)ComponentFields(model.Name,link,source,()=>CommitObject(model,d,null,null,"script"));
 }
 void ToggleScript(Prefab model,string id){
  var d=model.Blueprint.Copy();var link=d.Components.Find(c=>c.Id==id);if(link==null)return;
  link.Disabled=!link.Disabled;CommitObject(model,d,null,null,"script");
 }
 void SelectSameId(string id){
  if(String.IsNullOrEmpty(id))return;
  ExitPaint();SetGroup(scene.Items.Where(i=>i.PrefabId==id&&Selectable(i)));view.Focus();
 }
 void RenameObject(Prefab model,string name=null){
  if(name==null)name=Ask(BF("Rename object","Renomear objeto"),model.Name);
  if(name==""||name==model.Name)return;
  p.UniqueName(name,model.Folder??"",model);ExitPaint();FlushEdit();
  model.Name=name;model.Blueprint.Name=name;p.SyncObjectBrush(model);RefreshTree(model);Track(BF("Rename object","Renomear objeto"));RevealObject(model);
 }
 void MoveObject(Prefab model,string dest){
  if(model==null||(model.Group??"")==dest)return;
  ExitPaint();FlushEdit();
  model.Group=dest;RefreshTree(model);Track(BF("Move object","Mover objeto"));RevealObject(model);
 }
 void NewObjectFolder(string parent,string name=null){
  if(name==null)name=Ask(BF("New folder","Nova pasta"),BF("Folder","Pasta"));
  if(name=="")return;
  if(name=="."||name==".."||name.Contains("/")||name.Contains("\\"))throw new Exception(Ui.T("Enter a name without slashes."));
 string dest=JoinBrushPath(parent,name);
  if(ObjectFolders().Any(s=>String.Equals(s,dest,StringComparison.OrdinalIgnoreCase)))throw new Exception(Ui.T("Folder already exists."));
  FlushEdit();p.ObjectFolders.Add(dest);if(parent!="")openNodes.Add("f:"+parent);RebuildObjectTree();Track(BF("New folder","Nova pasta"));
 }
 void MoveObjectFolder(string from,string to){
  Func<string,string> remap=s=>UnderBrushPath(s??"",from)?(to+(s??"").Substring(from.Length)).Trim('/'):s;
  ExitPaint();FlushEdit();
  foreach(var model in p.Prefabs)model.Group=remap(model.Group);
  p.ObjectFolders=p.ObjectFolders.Select(remap).Where(s=>!String.IsNullOrEmpty(s)).Distinct().ToList();
  RebuildObjectTree();Track(BF("Object folder","Pasta de objetos"));
 }
 void RenameObjectFolder(string dir){
  string name=Ask(Ui.T("Rename…"),dir.Split('/').Last());if(name==""||name==dir.Split('/').Last())return;
  if(name=="."||name==".."||name.Contains("/")||name.Contains("\\"))throw new Exception(Ui.T("Enter a name without slashes."));
  string dest=JoinBrushPath(ParentBrushPath(dir),name);
  if(ObjectFolders().Any(s=>s!=dir&&String.Equals(s,dest,StringComparison.OrdinalIgnoreCase)))throw new Exception(Ui.T("Folder already exists."));
  MoveObjectFolder(dir,dest);
 }
 // The objects inside go one level up. Nothing is deleted.
 void DeleteObjectFolder(string dir){
  p.ObjectFolders.Remove(dir);MoveObjectFolder(dir,ParentBrushPath(dir));
 }
 // Items can leave with the object or stay in the scene without a link.
 void DeleteObject(Prefab model,int answer=-1){
  if(run!=null||model==null||!p.Prefabs.Contains(model))return;
  int n=LinkedCount(model);
  if(answer<0){
   answer=0;
   using(var d=Config(BF("Delete object","Excluir objeto"),160)){
    d.ClientSize=new Size(500,160);
    var title=Title(d,model.Name+"     ID "+ShortId(model),18,12,464);title.ForeColor=mint;title.AutoEllipsis=true;
    Put(d,new Label{Text=n==0?BF("Delete this object?","Excluir este objeto?"):BF("There are "+n+" items with this ID in the scenes. What about them?","Há "+n+(n==1?" item":" itens")+" com este ID nas cenas. O que fazer com "+(n==1?"ele?":"eles?"))},18,46,464,44);
    d.CancelButton=Btn(d,Ui.T("Cancel"),18,110,104,d.Close);
    if(n>0)Btn(d,BF("Keep items","Manter na cena"),180,110,146,()=>{answer=1;d.DialogResult=DialogResult.OK;});
    Btn(d,n==0?Ui.T("Delete"):BF("Delete all","Excluir tudo")+" ("+n+")",334,110,148,()=>{answer=2;d.DialogResult=DialogResult.OK;},true);
    PrepareTestDialog(d);d.ShowDialog(this);
   }
  }
  if(answer==0)return;
  var other=p.SceneBrushes.FirstOrDefault(b=>b.OwnerId!=model.Id&&!b.Uses(model.Id)&&b.Variants.Any(v=>v.PrefabId==model.Id));
  if(other!=null)throw new InvalidOperationException(BF("This object is still used by the old brush ","Este objeto ainda é usado pelo pincel antigo ")+other.Name+".");
  if(p.Palette.Any(t=>t.Brush.Template==model.Id)||p.Scenes.Any(s=>s.Maps.Any(m=>m.Cells.Any(c=>c.Template==model.Id&&!AutoTile.IsAuto(c)))))
   throw new InvalidOperationException(BF("This object is still used by an old tilemap.","Este objeto ainda é usado por um tilemap antigo."));
  ExitPaint();FlushEdit();BeginBatch(BF("Delete object","Excluir objeto"));
  try{
   p.SceneBrushes.RemoveAll(b=>b.OwnerId==model.Id);p.DropFromMixes(model.Id);
   foreach(var level in p.Scenes){
    if(answer==2){
     var gone=new HashSet<Item>(level.Items.Where(i=>i.PrefabId==model.Id));
     foreach(var child in level.Items)if(child.Parent!=null&&gone.Contains(child.Parent)&&!gone.Contains(child))child.SetParent(null);
     level.Items.RemoveAll(gone.Contains);
     foreach(var map in level.Maps)foreach(var cell in map.Cells.Where(c=>AutoTile.Uses(c,model.Id)).ToArray())map.Set(cell.X,cell.Y,null);
    }else{
     foreach(var item in level.Items)if(item.PrefabId==model.Id)item.PrefabId="";
     foreach(var map in level.Maps)foreach(var cell in map.Cells)if(AutoTile.Uses(cell,model.Id)){cell.Template=null;if(cell.Part==AutoTile.Between)cell.Part=0;}
    }
   }
   p.DeleteEntry(model);RefreshTree("");RefreshScene(pick!=null&&scene.Items.Contains(pick)?pick:null);Changed();
  }finally{EndBatch();}
 }
}
