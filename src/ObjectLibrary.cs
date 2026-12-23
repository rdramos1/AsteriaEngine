using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

partial class Studio {
 void ObjectActions(ContextMenuStrip menu){
  Prefab target=null;
  var edit=Command(menu,Ui.T("Edit object…"),()=>ObjectEditor(target));
  var reveal=Command(menu,BF("Show in Objects panel","Mostrar na aba Objetos"),()=>RevealObject(target));
  var insert=Command(menu,Ui.T("Insert into scene"),()=>InsertAt(target,InsertionPoint()));
  var copy=Command(menu,Ui.T("Duplicate object"),()=>DuplicateObject(target));
  var update=Command(menu,BF("Update all with this ID…","Atualizar todos com este ID…"),()=>UpdateAllWithId(target));
  menu.Opening+=delegate{
   target=(menu.SourceControl==tree?Resource():menu.SourceControl==null?null:menu.SourceControl.Tag) as Prefab;
   edit.Available=insert.Available=copy.Available=update.Available=reveal.Available=target!=null&&run==null;
   update.Enabled=target!=null&&LinkedCount(target)>0;
  };
 }
 void ObjectBrushCodeDialog(Prefab model){
  if(model==null||run!=null)return;
  var links=model.Blueprint.Components.Where(c=>!c.Disabled&&Lookup(c.Id)!=null).ToArray();
  if(links.Length==0)return;
  using(var d=Config(BF("Configure brush with C#","Configurar pincel por C#"),172)){
   var script=Put(d,new GraphiteCombo(),14,16,338,28);InitList(script);
   foreach(var link in links)script.Items.Add(Lookup(link.Id).Name);
   script.SelectedIndex=0;
   var grid=Put(d,new CheckBox{Text=BF("Tilemap brush","Pincel de tilemap")},14,58,270,27);
   Btn(d,Ui.T("Cancel"),14,118,131,d.Close);
   Btn(d,BF("Create brush","Criar pincel"),187,118,165,()=>{
    var link=links[script.SelectedIndex];var source=Lookup(link.Id);
    if(MessageBox.Show(d,BF("Run ConfigureBrush in "+source.Name+"? C# runs with your account permissions.","Executar ConfigureBrush em "+source.Name+"? O código roda com as permissões da sua conta."),
      Ui.T("C# components"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    CreateObjectBrush(model,grid.Checked,link);d.Close();
   },true);
   d.ShowDialog(this);
  }
 }
 void ConfigureObjectBrush(Prefab model,SceneBrush brush,Link link){
  var source=Lookup(link.Id);
  var type=Build(source.Name,source.Text);
  if(type.GetMethod("ConfigureBrush",new[]{typeof(SceneBrush)}).DeclaringType==typeof(Asteria.Behaviour))
   throw new InvalidOperationException(BF("Override ConfigureBrush(SceneBrush brush) in the script.","Sobrescreva ConfigureBrush(SceneBrush brush) no script."));
  var component=(Asteria.Behaviour)Activator.CreateInstance(type);
  component.Self=model.Blueprint.Copy();
  ApplyComponentFields(component,link);
  component.ConfigureBrush(brush);
  if(brush.Variants.Count==0)throw new InvalidOperationException(BF("Keep at least one brush variant.","Mantenha ao menos uma variante no pincel."));
  foreach(var variant in brush.Variants){
   var asset=p.Assets.FirstOrDefault(a=>!a.Audio&&a.ResourceId==variant.ImageId);
   if(asset==null||variant.Columns<=0||variant.Rows<=0||variant.Columns>asset.Image.Width||variant.Rows>asset.Image.Height||
      variant.Column<0||variant.Row<0||variant.Column>=variant.Columns||variant.Row>=variant.Rows||
      variant.Width<1||variant.Height<1||variant.Width>8192||variant.Height>8192||variant.Weight<0||
      (!String.IsNullOrEmpty(variant.PrefabId)&&!p.Prefabs.Any(f=>f.Id==variant.PrefabId)))
    throw new InvalidOperationException(BF("Invalid brush variant: ","Variante de pincel inválida: ")+variant.Name);
  }
 }
 void CreateObjectBrush(Prefab model,bool grid,Link script=null){
  if(model==null||run!=null)return;
  var basis=model.Name+(grid?BF(" Tiles"," Blocos"):BF(" Objects"," Objetos"));
  string name=basis;
  for(int n=2;p.SceneBrushes.Any(b=>b.Name==name&&b.Folder==model.Folder);n++)name=basis+" "+n;
  var brush=model.CreateBrush(p,name,grid);
  if(grid){
   var size=brush.Variants.Select(v=>v.Cell().Region(p.Assets.First(a=>a.ResourceId==v.ImageId).Image).Size).First();
   brush.CellSize=Math.Max(4,Math.Min(1024,size.Width));
  }
  if(script!=null)ConfigureObjectBrush(model,brush,script);
  ExitPaint();p.SceneBrushes.Add(brush);
  FillBrushes(p.SceneBrushes.Count-1,0);Changed();RefreshTree(model);Message(BF("Brush created: ","Pincel criado: ")+name);
 }
 void DropIntoObject(Prefab model,object[] resources){
  var draft=model.Blueprint.Copy();
  var art=resources.OfType<Asset>().Concat(resources.OfType<Prefab>().Where(m=>!String.IsNullOrEmpty(m.Blueprint.AseResource)).Select(m=>p.Assets[m.Blueprint.Art]));
  foreach(var a in art.Where(a=>!a.Audio))AddObjectSprite(draft,a);
  foreach(var source in resources.OfType<Source>())
   if(!draft.Components.Any(c=>c.Id==source.Id))draft.Components.Add(new Link{Id=source.Id});
  if(draft.Sprites.Count>0&&model.Blueprint.Sprites.Count==0&&IsPlaceholder(draft.Art))FitToContents(draft);
  CommitObject(model,draft);
 }
 string FreeObjectName(string basis,string folder){
  string candidate=basis;
  for(int i=2;p.Library().Any(a=>Project.DirOf(a)==folder&&String.Equals(Project.FileNameOf(a),candidate,StringComparison.OrdinalIgnoreCase));i++)candidate=basis+" "+i;
  return candidate;
 }
 Prefab DuplicateObject(Prefab obj){
  if(obj==null||!p.Prefabs.Contains(obj))return null;
  var draft=obj.Blueprint.Copy();draft.Name=FreeObjectName(obj.Name,obj.Folder);
  FlushEdit();BeginBatch(Ui.T("Duplicate object"));
  try{
   var copy=SaveObject(null,draft.Name,obj.Folder,draft,new List<Source>(),false);
   var paint=p.ObjectBrush(obj);
   if(copy!=null)copy.Group=obj.Group;
   if(copy!=null&&(paint!=null||obj.AutoTile!=null)){
    if(obj.AutoTile!=null)copy.AutoTile=obj.AutoTile.Copy();
    if(paint!=null){var twin=paint.Duplicate();twin.OwnerId=copy.Id;p.SceneBrushes.Add(twin);p.SyncObjectBrush(copy);}
    RebuildObjectTree();Changed();
   }
   return copy;
  }finally{EndBatch();}
 }
 Prefab SaveObject(Prefab model,string name,string folder,Item draft,List<Source> scripts,bool sync,bool resetOverrides=false){
  if(run!=null||model!=null&&!p.Prefabs.Contains(model))return null;
  name=p.UniqueName(name.Trim(),folder,model);
  var value=draft.Copy();value.Name=name;value.SetParent(null);value.PrefabId="";value.ObjectRevision=0;
  value.X=value.Y=0;p.CheckItem(value);value.Animator.Validate(value);
  var ids=new HashSet<string>(value.Components.Select(c=>c.Id));
  var pending=scripts.Where(s=>ids.Contains(s.Id)).ToArray();
  if(ids.Any(id=>!pending.Any(s=>s.Id==id)&&!p.Sources.Any(s=>s.Id==id)))throw new InvalidDataException(Ui.T("Missing copied resource"));
  foreach(var src in pending)if(!p.Sources.Any(s=>s.Id==src.Id)){
   p.UniqueName(src.Name,src.Folder);
   if(p.Sources.Any(s=>String.Equals(s.Name,src.Name,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException(Ui.T("Script name already used."));
  }
  FlushEdit();BeginBatch(Ui.T("Object"));
  try{
   int applied=0;
   if(model==null){
    model=new Prefab{Name=name,Folder=folder,InObjects=true};model.Update(value);p.Prefabs.Add(model);
   }else{applied=p.PublishObject(model,value,sync,resetOverrides);model.Name=name;p.SyncObjectBrush(model);}
   foreach(var staged in pending){
    var original=p.Sources.FirstOrDefault(s=>s.Id==staged.Id);
    if(original==null)p.Sources.Add(staged);else original.Text=staged.Text;
   }
   string selected=pick==null?null:pick.Id;
   var selectedIds=new HashSet<string>(groupItems.Select(i=>i.Id));
   assetFilter.Clear();RefreshTree(model);
   if(sync){
    RefreshScene(scene.Items.FirstOrDefault(i=>i.Id==selected));
    if(selectedIds.Count>1)SetGroup(scene.Items.Where(i=>selectedIds.Contains(i.Id)).OrderBy(i=>i.Id==selected?1:0));
   }
   Changed();
   Message(Ui.T("Object")+"  •  "+name+(sync?BF("  •  Updated: ","  •  Atualizadas: ")+applied:""));
   return model;
  }finally{EndBatch();}
 }
 void ObjectEditor(Prefab model){
  if(run!=null||bundle!=null)return;
  var images=p.Assets.Where(a=>!a.Audio).ToArray();
  if(images.Length==0){MessageBox.Show(this,BF("Import a sprite first.","Importe uma imagem primeiro."),Ui.T("Object"));return;}
  var folder=model==null?browsePath:model.Folder;
  var initial=Resource() as Asset;if(initial==null||initial.Audio)initial=images[0];
  var obj=model==null?new Item{Name=FreeObjectName(Ui.T("Object"),folder),Art=p.Assets.IndexOf(initial),ComponentsOnly=true,Layer=1,Width=initial.Image.Width,Height=initial.Image.Height}:model.Blueprint.Copy();
  var sources=p.Sources.Select(s=>new Source{Id=s.Id,Name=s.Name,Folder=s.Folder,Text=s.Text}).ToList();
  using(var d=Config(model==null?Ui.T("New object…"):Ui.T("Edit object…"),546))
  using(var timer=new Timer{Interval=40}){
   d.ClientSize=new Size(798,546);d.KeyPreview=true;
   Title(d,Ui.T("Object")+"   /   "+(folder==""?Ui.T("Assets"):folder),18,10,342).ForeColor=mint;
   var name=Put(d,new TextBox{Text=model==null?obj.Name:model.Name,Name="ObjectName"},20,47,328,25);StyleField(name);
   var previewBox=Put(d,new Surface(),16,84,338,242);previewBox.BackColor=ink;
   previewBox.Paint+=(sender,e)=>{
    var g=e.Graphics;var img=p.Assets[obj.Art].Image;var src=new Rectangle(Point.Empty,img.Size);
    var frame=obj.CurrentFrame;
    if(frame!=null){
     var asset=p.Assets.FirstOrDefault(a=>a.ResourceId==frame.AssetId);
     if(asset!=null){img=asset.Image;src=frame.Region(img);}
    }
    float k=Math.Min(300f/Math.Max(1,obj.Width),206f/Math.Max(1,obj.Height));
    var box=new RectangleF(169-obj.Width*k/2,121-obj.Height*k/2,obj.Width*k,obj.Height*k);
    g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    g.DrawImage(img,box,src,GraphicsUnit.Pixel);
    if(obj.Collidable)using(var pen=new Pen(mint,2)){pen.DashStyle=DashStyle.Dash;g.DrawRectangle(pen,169+(obj.OffsetX-obj.BoxWidth*.5f)*k,121+(obj.OffsetY-obj.BoxHeight*.5f)*k,obj.BoxWidth*k,obj.BoxHeight*k);}
   };
   Action replay=()=>{
    obj.StopAnimation();
    obj.StartDefaultAnimation();
    previewBox.Invalidate();
   };
   timer.Tick+=delegate{if(obj.Playing!=null){obj.AdvanceAnimation(.04);previewBox.Invalidate();}};
   var sprite=Put(d,new GraphiteCombo{Name="Sprite"},16,340,292,28);InitList(sprite);
   foreach(var a in images)sprite.Items.Add((a.Folder+"/"+a.Name).TrimStart('/'));
   sprite.SelectedIndex=Array.IndexOf(images,p.Assets[obj.Art]);
   BrowseImageButton(d,sprite,images,316,339);
   Func<int,int,int,int,NumericUpDown> number=(x,w,v,min)=>Put(d,new NumericUpDown{Minimum=min,Maximum=8192,Value=Math.Min(8192,Math.Max(min,v)),BackColor=tile},x,402,w,26);
   Title(d,Ui.T("Width"),16,373,104);Title(d,Ui.T("Height"),132,373,104);Title(d,Ui.T("Layer"),248,373,104);
   var width=number(16,100,obj.Width,1);var height=number(132,100,obj.Height,1);
   var layer=number(248,106,0,-8192);layer.Minimum=Int32.MinValue;layer.Maximum=Int32.MaxValue;layer.Value=obj.Layer;
   Action dimensions=()=>{obj.Width=(int)width.Value;obj.Height=(int)height.Value;obj.Layer=(int)layer.Value;previewBox.Invalidate();};
   dimensions();width.ValueChanged+=delegate{dimensions();};height.ValueChanged+=delegate{dimensions();};layer.ValueChanged+=delegate{dimensions();};
   sprite.SelectedIndexChanged+=delegate{
    var a=images[sprite.SelectedIndex];obj.Art=p.Assets.IndexOf(a);
    if(model==null){width.Value=Math.Min(8192,a.Image.Width);height.Value=Math.Min(8192,a.Image.Height);}
    if(obj.SelectedSprite==null)obj.StopAnimation();previewBox.Invalidate();
   };
   var keyboard=Put(d,new CheckBox{Text=Ui.T("Keyboard movement"),Checked=obj.KeyboardControl},16,440,192,30);
   var camera=Put(d,new CheckBox{Text=Ui.T("Camera target"),Checked=obj.CameraTarget},211,440,151,30);
   Title(d,BF("Behaviour and physics","Comportamento e física"),383,10,388).ForeColor=mint;
   Btn(d,Ui.T("Animation…"),380,42,186,()=>{AnimationEditorFor(obj);replay();});
   Btn(d,Ui.T("Animator"),576,42,198,()=>{EditAnimatorFor(obj);replay();});
   Btn(d,Ui.T("Collider…"),380,82,186,()=>{EditBoxFor(obj);previewBox.Invalidate();});
   Btn(d,BF("Rigid body…","Corpo rígido…"),576,82,198,()=>EditBodyFor(obj));
   Title(d,Ui.T("C# components"),383,127,205).ForeColor=mint;
   var available=Put(d,new GraphiteCombo{Name="Sources"},380,164,260,28);InitList(available);
   var linked=Put(d,new ListBox{Name="Components"},380,205,394,92);InitList(linked);
   Action refresh=()=>{
    var old=linked.SelectedIndex;linked.Items.Clear();available.Items.Clear();
    foreach(var s in sources)if(!obj.Components.Any(l=>l.Id==s.Id))available.Items.Add(s);
    foreach(var l in obj.Components)linked.Items.Add((l.Disabled?"OFF    ":"C#    ")+sources.First(s=>s.Id==l.Id).Name);
    if(available.Items.Count>0)available.SelectedIndex=0;
    if(linked.Items.Count>0)linked.SelectedIndex=Math.Max(0,Math.Min(old,linked.Items.Count-1));
   };
   Action edit=()=>{if(linked.SelectedIndex>=0)EditSource(sources.First(s=>s.Id==obj.Components[linked.SelectedIndex].Id),null,true);};
   Btn(d,Ui.T("+ Attach"),648,160,126,()=>{
    var s=available.SelectedItem as Source;if(s==null)return;
    obj.Components.Add(new Link{Id=s.Id});refresh();linked.SelectedIndex=obj.Components.Count-1;
   });
   Btn(d,Ui.T("+ C# script"),620,124,154,()=>{
    string id=Ask(BF("New C# class","Nova classe C#"),"Behaviour"+(sources.Count+1));if(id=="")return;
    if(!Regex.IsMatch(id,@"^[A-Za-z_][A-Za-z_0-9]*$"))throw new Exception(Ui.T("Enter a class name without spaces or extension."));
    if(sources.Any(other=>String.Equals(other.Name,id+".cs",StringComparison.OrdinalIgnoreCase)))throw new Exception(Ui.T("Script name already used."));
    var s=new Source{Name=id+".cs",Folder=folder,Text="using Asteria;\r\n\r\npublic class "+id+" : Behaviour\r\n{\r\n    public override void Start() { }\r\n    public override void Update(float dt) { }\r\n}\r\n"};
    sources.Add(s);obj.Components.Add(new Link{Id=s.Id});refresh();linked.SelectedIndex=obj.Components.Count-1;edit();
   });
   linked.DoubleClick+=delegate{edit();};
   Btn(d,Ui.T("Edit"),380,302,81,edit);
   Btn(d,Ui.T("Fields"),469,302,88,()=>{
    if(linked.SelectedIndex<0)return;
    var link=obj.Components[linked.SelectedIndex];
    ComponentFields(obj.Name,link,sources.First(s=>s.Id==link.Id),()=>{});
   });
   Btn(d,BF("On / Off","Ativar / desativar"),565,302,100,()=>{if(linked.SelectedIndex>=0){var l=obj.Components[linked.SelectedIndex];l.Disabled=!l.Disabled;refresh();}});
   Btn(d,Ui.T("Remove"),674,302,100,()=>{if(linked.SelectedIndex>=0){obj.Components.RemoveAt(linked.SelectedIndex);refresh();}});
   var tag=Put(d,new TextBox{Text=obj.Tag},445,350,316,24);StyleField(tag);Title(d,"Tag",382,345,55);
   var contents=Btn(d,BF("▣   Contents","▣   Conteúdo"),380,385,394,()=>{EditObjectSprites(obj,d);replay();});
   hints.SetToolTip(contents,BF("Images, sprite sheets and animations","Imagens, atlas e animações"));
   var sync=Put(d,new CheckBox{Text=BF("Update linked instances in all scenes","Atualizar instâncias em todas as cenas"),Visible=model!=null},380,439,390,31);
   var reset=Put(d,new CheckBox{Text=BF("Reset instance properties","Redefinir propriedades das instâncias"),Visible=false},380,464,391,25);
   sync.CheckedChanged+=delegate{reset.Visible=sync.Checked;};
   var cancel=Btn(d,Ui.T("Cancel"),479,491,133,d.Close);d.CancelButton=cancel;
   var save=Btn(d,BF("Save object","Salvar objeto"),621,491,153,()=>{
    dimensions();obj.Tag=tag.Text;obj.KeyboardControl=keyboard.Checked;obj.CameraTarget=camera.Checked;
    SaveObject(model,name.Text,folder,obj,sources,sync.Checked,sync.Checked&&reset.Checked);d.DialogResult=DialogResult.OK;
   },true);save.Name="SaveObject";d.AcceptButton=save;
   refresh();replay();timer.Start();PrepareTestDialog(d);d.ShowDialog(this);timer.Stop();
  }
 }
}