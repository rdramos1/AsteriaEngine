using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

partial class Studio {
 Prefab AnimatedModel(Asset a){
  if(a==null||a.Audio||!AseFile.IsArt(a.Name))return null;
  return p.Prefabs.FirstOrDefault(m=>m.Blueprint.AseResource==a.ResourceId&&p.Assets[m.Blueprint.Art]==a);
 }
 void ImportDirectory(){
  using(var d=new FolderBrowserDialog{ShowNewFolderButton=false,Description=BF("Import a folder and its contents","Importar uma pasta e seu conteúdo")})
   if(d.ShowDialog(this)==DialogResult.OK)ImportBatch(new[]{d.SelectedPath},browsePath);
 }
 object[] ImportBatch(string[] paths,string destination){
  if(run!=null||bundle!=null)return new object[0];
  var dirs=new HashSet<string>(LibraryPaths(),StringComparer.OrdinalIgnoreCase);
  var names=new HashSet<string>(p.Library().Select(o=>JoinBrushPath(Project.DirOf(o),Project.FileNameOf(o))),StringComparer.OrdinalIgnoreCase);
  var scripts=new HashSet<string>(p.Sources.Select(s=>s.Name),StringComparer.OrdinalIgnoreCase);
  var files=new List<object>();var created=new List<object>();var folders=new List<string>();
  int images=p.Assets.Count,scanned=0,ignored=0;long bytes=0;
  Func<string,string,string> unique=(dir,original)=>{
   string name=original;int n=2;
   while(!names.Add(JoinBrushPath(dir,name)))name=Path.GetFileNameWithoutExtension(original)+" ("+(n++)+")"+Path.GetExtension(original);
   return name;
  };
  Action<string,string,int> collect=null;
  collect=(path,dir,depth)=>{
   if(++scanned>8192||depth>32)throw new IOException(BF("Selection is too large.","Seleção muito grande."));
   var flags=File.GetAttributes(path);
   if((flags&FileAttributes.ReparsePoint)!=0){ignored++;return;}
   if((flags&FileAttributes.Directory)!=0){
    string leaf=new DirectoryInfo(path).Name;
    if(leaf==".git"||leaf==".vs"){ignored++;return;}
    string sub=JoinBrushPath(dir,leaf);
    if(dirs.Add(sub))folders.Add(sub);
    foreach(var subpath in Directory.EnumerateFileSystemEntries(path).OrderBy(s=>s))collect(subpath,sub,depth+1);
    return;
   }
   string ext=Path.GetExtension(path).ToLowerInvariant(),name=Path.GetFileName(path);
   if(!new[]{".png",".bmp",".jpg",".jpeg",".gif",".cs",".wav",".ase",".aseprite"}.Contains(ext)){ignored++;return;}
   long size=new FileInfo(path).Length;
   if(size>67108864||(bytes+=size)>268435456)throw new IOException(BF("Import size limit exceeded.","Limite de importação excedido."));
   if(ext==".cs"){
    if(!scripts.Add(name)||!names.Add(JoinBrushPath(dir,name)))throw new IOException(Ui.T("Script name already used.")+" "+name);
    var s=new Source{Name=name,Folder=dir,Text=File.ReadAllText(path)};files.Add(s);created.Add(s);return;
   }
   var a=new Asset{Audio=ext==".wav",Folder=dir,Data=File.ReadAllBytes(path)};
   AseFile ase=null;
   if(ext==".aseprite"||ext==".ase"){
    ase=new AseFile(a.Data,a.ResourceId);a.derived=ase.png;a.Slices=ase.slices;
   }
   a.Name=unique(dir,name);files.Add(a);a.Decode();
   if(ase!=null){
    var model=new Prefab{Folder=dir,Name=unique(dir,Path.GetFileNameWithoutExtension(name))};
    model.Update(new Item{ComponentsOnly=true,Name=model.Name,Art=images,Width=ase.width,Height=ase.height,Layer=1,Clips=ase.clips,DefaultClip=ase.clips[0].Name});
    ase.Bind(model.Blueprint,a);files.Add(model);created.Add(model);
   }else created.Add(a);
   images++;
  };
  try{foreach(var path in paths)collect(path,destination,0);}
  catch{foreach(var a in files.OfType<Asset>())if(a.decodedImage!=null)a.decodedImage.Dispose();throw;}
  if(files.Count>0||folders.Count>0){
   FlushEdit();BeginBatch(Ui.T("Import assets"));
   try{
    p.Folders.AddRange(folders);p.Assets.AddRange(files.OfType<Asset>());p.Sources.AddRange(files.OfType<Source>());p.Prefabs.AddRange(files.OfType<Prefab>());
    assetFilter.Clear();RefreshMedia(folders.Count>0?(object)folders[0]:created.LastOrDefault());FillBrushes(Math.Max(0,presets.SelectedIndex),0);
   }finally{EndBatch();}
  }
  Message(BF("Imported ","Importados ")+files.Count+BF(" • skipped "," • ignorados ")+ignored);
  return created.ToArray();
 }
 void HookWindows(Control c,Func<string> folderPath){
  c.AllowDrop=true;
  DragEventHandler test=(s,e)=>{if(run==null&&bundle==null&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  c.DragEnter+=test;c.DragOver+=test;
  c.DragDrop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop))Safe(()=>ImportBatch((string[])e.Data.GetData(DataFormats.FileDrop),folderPath()));};
 }
 void SetupDrops(){
  HookWindows(cards,()=>browsePath);
  foreach(var c in new Control[]{view,objects,right,preview,attached}){
   var target=c;c.AllowDrop=true;
   DragEventHandler over=(s,e)=>{
    if(run!=null||bundle!=null)return;
    bool external=e.Data.GetDataPresent(DataFormats.FileDrop);
    bool inside=moving!=null&&e.Data.GetDataPresent(typeof(TreeNode));
    e.Effect=external||inside?DragDropEffects.Copy:DragDropEffects.None;
    if(target==objects&&objects.Items.Count!=0){
     int y=objects.PointToClient(new Point(e.X,e.Y)).Y;
     if(y<18)objects.TopIndex=Math.Max(0,objects.TopIndex-1);
     if(y>objects.Height-18)objects.TopIndex=Math.Min(objects.Items.Count-1,objects.TopIndex+1);
    }
   };
   c.DragEnter+=over;c.DragOver+=over;
   c.DragDrop+=(s,e)=>Safe(()=>{
    if(run!=null||bundle!=null)return;
    var point=target.PointToClient(new Point(e.X,e.Y));
    bool inspect=target!=view&&target!=objects;
    Item item=inspect?pick:null;
    if(target==objects){int i=objects.IndexFromPoint(point);if(i>=0)item=objects.Items[i] as Item;}
    Point world=target==view?Local(point):InsertionPoint();
    var files=moving==null?null:moving.ToArray();
    if(e.Data.GetDataPresent(DataFormats.FileDrop))files=ImportBatch((string[])e.Data.GetData(DataFormats.FileDrop),browsePath);
    if(files==null||files.Length==0)return;
    if(target==view)item=scene.Items.Where(o=>Selectable(o)&&Hit(o,world)).OrderBy(o=>o.Layer).LastOrDefault();
    DropResources(files,world,item,inspect,target==objects);
   });
  }
 }
 void DropResources(object[] files,Point world,Item item,bool inspector,bool hierarchy){
  if(item!=null&&(!scene.Items.Contains(item)||!Selectable(item)))return;
  if(inspector&&item==null){Message(BF("Select an object first.","Selecione um objeto."));return;}
  if(inspector&&files.Count(o=>o is Prefab||o is Asset&&!((Asset)o).Audio)>1||files.OfType<Asset>().Count(a=>a.Audio)>1){
   Message(BF("Use one sprite or sound per field.","Use uma imagem ou som por campo."));return;
  }
  var created=new List<Item>();
  FlushEdit();BeginBatch(BF("Drop assets","Soltar recursos"));
  try{
   foreach(var entry in files){
    var image=entry as Asset;var model=(entry as Prefab)??AnimatedModel(image);
    if(model==null&&(image==null||image.Audio))continue;
    if(inspector){
     item.StopAnimation();item.DefaultClip="";item.Art=model==null?p.Assets.IndexOf(image):model.Blueprint.Art;
     if(model!=null&&model.Blueprint.AseResource!=null){
      var draft=model.Blueprint.Copy();item.Clips=draft.Clips;item.DefaultClip=draft.DefaultClip;
      item.AseResource=draft.AseResource;item.AseVersion=draft.AseVersion;
     }
    }else{
     int x=world.X+created.Count%6*36,y=world.Y+created.Count/6*36;
     if(!scene.InfiniteWorld){x=Math.Max(0,Math.Min(W,x));y=Math.Max(0,Math.Min(H,y));}
     Item obj;
     if(model!=null){obj=model.Spawn(x,y);scene.Items.Add(obj);}
     else{var img=image.Image;float scale=Math.Min(1,Math.Min((float)Math.Min(W,8192)/img.Width,(float)Math.Min(H,8192)/img.Height));
      obj=p.Place(p.Assets.IndexOf(image),x,y,Math.Max(1,(int)(img.Width*scale)),Math.Max(1,(int)(img.Height*scale)),1,null);}
     if(hierarchy&&item!=null)obj.SetParent(item);
     created.Add(obj);
    }
   }
   var place=created.LastOrDefault()??item;
   if(place==null){Message(Ui.T("Drop the script or sound onto an object."));return;}
   foreach(var source in files.OfType<Source>())if(!place.Components.Any(l=>l.Id==source.Id))place.Components.Add(new Link{Id=source.Id});
   foreach(var a in files.OfType<Asset>().Where(a=>a.Audio))place.Sound=p.Assets.IndexOf(a);
   RefreshScene(place);if(created.Count>1)SetGroup(created);Changed();
  }finally{EndBatch();}
 }
}