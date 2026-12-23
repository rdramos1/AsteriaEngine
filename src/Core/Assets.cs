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

public partial class Prefab {
 public string Id=Guid.NewGuid().ToString("N"),Name,Folder="";
 public Item Blueprint;
 public override string ToString(){return "◇   "+Name;}

 public Item Spawn(int x,int y){
  var item=Blueprint.NewInstance();
  item.SetParent(null);item.X=x;item.Y=y;item.PrefabId=Id;item.ObjectRevision=Revision;
  return item;
 }
 internal Item Restore(Item instance){
  var result=Spawn(instance.X,instance.Y);
  result.Id=instance.Id;result.ParentId=instance.ParentId;
  result.Name=instance.Name;
  result.Rotation=instance.Rotation;
  result.Layer=instance.Layer;
  return result;
 }
 internal void Update(Item source){
  Blueprint=source.NewInstance();Blueprint.SetParent(null);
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
   throw new InvalidDataException("Invalid file or folder name.");
  if(Library().Any(o=>!Object.ReferenceEquals(o,except)&&
     (DirOf(o)==folder||o is Source&&except is Source)&&String.Equals(FileNameOf(o),name,StringComparison.OrdinalIgnoreCase)))
   throw new InvalidDataException("That asset already exists. Choose another name or use Replace.");
  return name;
 }
 internal object RenameEntry(object resource,string text){
  string name=text.Trim();
  if(resource is string){
   string old=(string)resource;
   if(String.IsNullOrEmpty(old)||!Folders.Contains(old))throw new InvalidDataException("Cannot rename the root folder.");
   int pos=old.LastIndexOf('/');
   string parent=pos<0?"":old.Substring(0,pos);
   UniqueName(name,parent);
   string target=parent==""?name:parent+"/"+name;
   if(Folders.Any(d=>d!=old&&String.Equals(d,target,StringComparison.OrdinalIgnoreCase)))
    throw new InvalidDataException("Folder name already in use.");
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
   if(folder=="")hits.Add("Project root");
   foreach(var path in Folders.Where(d=>d.StartsWith(folder+"/",StringComparison.Ordinal)))hits.Add(path);
   foreach(var obj in Library().Where(o=>DirOf(o)==folder))hits.Add(FileNameOf(obj));
   return hits;
  }
  Func<Item,bool> referenced=o=>
   (slot>=0&&(o.Art==slot||o.Sound==slot))||
   (source!=null&&o.Components.Any(c=>c.Id==source.Id))||
   (definition!=null&&o.PrefabId==definition.Id);
  foreach(var s in Scenes)
   foreach(var o in s.Items.Where(referenced))hits.Add(s.Name+"   /   "+o.Name);
  foreach(var model in Prefabs)if(referenced(model.Blueprint))hits.Add("Prefab   /   "+model.Name);
  foreach(var brush in SceneBrushes)foreach(var v in brush.Variants)
   if(a!=null&&v.ImageId==a.ResourceId||definition!=null&&v.PrefabId==definition.Id||source!=null&&v.ScriptId==source.Id)hits.Add("Brush / "+brush.Name);
  if(definition!=null){
   foreach(var s in Scenes)foreach(var map in s.Maps)
    if(map.Cells.Any(c=>c.Template==definition.Id))hits.Add("Tilemap / "+s.Name+" / "+map.Name);
   foreach(var entry in Palette.Where(t=>t.Brush.Template==definition.Id))hits.Add("Material / "+entry.Name);
  }
  ExtraUses(resource,hits);
  return hits;
 }
 partial void ExtraUses(object asset,List<string> uses);
 internal void DeleteEntry(object resource){
  var uses=Uses(resource);
  if(uses.Count>0)throw new InvalidOperationException("This asset is still used in "+uses.Count+" places.\n"+String.Join("\n",uses.Take(8)));
  if(resource is string)Folders.Remove((string)resource);
  if(resource is Prefab)Prefabs.Remove((Prefab)resource);
  if(resource is Source)Sources.Remove((Source)resource);
  var a=resource as Asset;
  if(a!=null){
   int idx=Assets.IndexOf(a);if(idx<0)throw new ArgumentException("Unknown asset.");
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
  source.PrefabId=model.Id;source.ObjectRevision=model.Revision;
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
   throw new InvalidDataException("Missing or duplicate asset IDs.");
  var ids=new HashSet<string>();
  foreach(var prefab in Prefabs){
   if(prefab==null||String.IsNullOrEmpty(prefab.Id)||!ids.Add(prefab.Id)||prefab.Blueprint==null)
    throw new InvalidDataException("Missing or duplicate prefab.");
   if(!String.IsNullOrEmpty(prefab.Blueprint.PrefabId))throw new InvalidDataException("Nested prefabs are not supported.");
   CheckItem(prefab.Blueprint);
  }
  foreach(var s in Scenes){
   Item.BindHierarchy(s.Items);
   var keys=new HashSet<string>();
   foreach(var o in s.Items){
    if(String.IsNullOrEmpty(o.Id)||!keys.Add(o.Id))throw new InvalidDataException("Duplicate object IDs in "+s.Name);
    if(!String.IsNullOrEmpty(o.PrefabId)&&!ids.Contains(o.PrefabId))throw new InvalidDataException("Missing prefab in "+o.Name);
   }
  }
  ValidateWorld();
 }
 partial void ValidateWorld();
}
