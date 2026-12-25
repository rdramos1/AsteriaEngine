using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// A pack is a small project with chosen things and everything they need. Copy, paste and send use it.
public sealed class PackInfo {
 public string Kind="library",Base="",Origin="";
 public List<string> Roots=new List<string>();
}
public partial class Prefab {
 internal Prefab Twin(){var m=(Prefab)MemberwiseClone();m.Blueprint=Blueprint.Copy();if(AutoTile!=null)m.AutoTile=AutoTile.Copy();return m;}
}
sealed class PackResult {
 internal readonly List<object> Files=new List<object>();
 internal readonly List<Prefab> Objects=new List<Prefab>();
 internal readonly List<Item> Items=new List<Item>();
 internal int Extras;
}
public partial class Project {
 public PackInfo Pack;
 public bool ShouldSerializePack(){return Pack!=null;}
 static string Rebase(string path,string from,string to){
  path=path??"";return Inside(path,from)?JoinPath(to,path.Substring(from.Length).Trim('/')):path;
 }
 internal Project MakePack(string kind,string origin,IEnumerable<object> roots,IEnumerable<string> folders,IEnumerable<Item> items,string from){
  var assets=new HashSet<Asset>();var sources=new HashSet<Source>();var models=new HashSet<Prefab>();var brushes=new HashSet<SceneBrush>();
  var byId=Assets.ToDictionary(a=>a.ResourceId);
  Action<string> art=id=>{Asset a;if(!String.IsNullOrEmpty(id)&&byId.TryGetValue(id,out a))assets.Add(a);};
  Action<Source> code=null;Action<Prefab> model=null;
  code=s=>{
   if(s==null||!sources.Add(s))return;
   // Classes this script talks to.
   foreach(var other in Sources)if(!sources.Contains(other)&&Regex.IsMatch(s.Text??"",@"\b"+Regex.Escape(Path.GetFileNameWithoutExtension(other.Name))+@"\b"))code(other);
  };
  Action<Item> item=o=>{
   if(o.Art>=0&&o.Art<Assets.Count)assets.Add(Assets[o.Art]);if(o.Sound>=0&&o.Sound<Assets.Count)assets.Add(Assets[o.Sound]);
   art(o.AseResource);foreach(var c in o.Clips)foreach(var f in c.Frames)art(f.AssetId);foreach(var s in o.Sprites)art(s.Frame.AssetId);
   foreach(var link in o.Components){code(Sources.Find(s=>s.Id==link.Id));}
   if(!String.IsNullOrEmpty(o.PrefabId))model(Prefabs.Find(m=>m.Id==o.PrefabId));
  };
  model=m=>{
   if(m==null||!models.Add(m))return;item(m.Blueprint);if(m.AutoTile!=null){art(m.AutoTile.ImageId);foreach(var h in m.AutoTile.Storeys()){if(h.RampImage!="")art(h.RampImage);if(h.Image!="")art(h.Image);}model(Prefabs.Find(x=>x.Id==m.AutoTile.UnderId));}
   var b=ObjectBrush(m);if(b==null||!brushes.Add(b))return;
   foreach(var v in b.Variants){art(v.ImageId);model(Prefabs.Find(x=>x.Id==v.PrefabId));code(Sources.Find(x=>x.Id==v.ScriptId));}
  };
  var chosen=roots.ToList();
  foreach(var o in chosen.ToArray()){
   var a=o as Asset;if(a!=null){assets.Add(a);if(AseFile.IsArt(a.Name)){var auto=Prefabs.Find(m=>m.Blueprint.AseResource==a.ResourceId&&!IsObject(m));if(auto!=null){model(auto);chosen.Add(auto);}}}
   code(o as Source);model(o as Prefab);
  }
  var list=items.ToArray();foreach(var o in list)item(o);
  var order=Assets.Where(assets.Contains).ToList();var slot=new Dictionary<int,int>();for(int i=0;i<order.Count;i++)slot[Assets.IndexOf(order[i])]=i;
  Action<Item> fix=o=>{o.Art=slot[o.Art];o.Sound=o.Sound<0?-1:slot[o.Sound];};
  var pack=new Project{Pack=new PackInfo{Kind=kind,Base=from??"",Origin=origin??""}};
  pack.Assets.AddRange(order);pack.Sources.AddRange(Sources.Where(sources.Contains));
  foreach(var m in Prefabs.Where(models.Contains)){var twin=m.Twin();fix(twin.Blueprint);pack.Prefabs.Add(twin);}
  pack.SceneBrushes.AddRange(SceneBrushes.Where(brushes.Contains));
  if(kind=="objects")pack.ObjectFolders.AddRange(folders);else pack.Folders.AddRange(folders);
  var place=new Scene{Name="Pack",InfiniteWorld=true};place.Items.AddRange(list.Select(o=>{var c=o.Copy();fix(c);return c;}));pack.Scenes.Add(place);
  // A parent that was not copied is not a parent.
  var ids=new HashSet<string>(list.Select(o=>o.Id));foreach(var o in place.Items)if(!ids.Contains(o.ParentId??"")){int i=place.Items.IndexOf(o);var world=list[i];o.SetParent(null);o.ParentId="";o.X=world.X;o.Y=world.Y;o.Rotation=world.Rotation;}
  foreach(var o in chosen)pack.Pack.Roots.Add(IdOf(o));
  foreach(var o in place.Items)pack.Pack.Roots.Add(o.Id);
  return pack;
 }
 static string IdOf(object o){var a=o as Asset;if(a!=null)return a.ResourceId;var s=o as Source;if(s!=null)return s.Id;return ((Prefab)o).Id;}
 static string ClassOf(Source s){return Path.GetFileNameWithoutExtension(s.Name);}
 static bool SameBytes(byte[] a,byte[] b){if(a==b)return true;if(a==null||b==null||a.Length!=b.Length)return false;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])return false;return true;}
 // What is already here is reused. What was chosen on purpose always arrives as a new copy.
 internal PackResult Unpack(Project pack,string to,string group){
  var result=new PackResult();var info=pack.Pack;if(info==null)throw new InvalidDataException("Not a copied item.");
  var roots=new HashSet<string>(info.Roots);bool library=info.Kind=="library";
  var ids=new Dictionary<string,string>();var classes=new Dictionary<string,string>();
  var addAssets=new List<Asset>();var addSources=new HashSet<string>();var addModels=new HashSet<string>();var names=new Dictionary<string,string>();
  var slot=new int[pack.Assets.Count];
  Func<string> fresh=()=>Guid.NewGuid().ToString("N");
  Func<object,string> place=o=>library&&roots.Contains(IdOf(o))?Rebase(DirOf(o),info.Base,to):DirOf(o);
  // Images and sounds
  for(int i=0;i<pack.Assets.Count;i++){
   var a=pack.Assets[i];bool root=library&&roots.Contains(a.ResourceId);
   int at=Assets.FindIndex(x=>x.ResourceId==a.ResourceId);
   if(!root){
    int same=at>=0&&SameBytes(Assets[at].Data,a.Data)?at:Assets.FindIndex(x=>x.Audio==a.Audio&&!x.Missing&&SameBytes(x.Data,a.Data));
    if(same>=0){ids[a.ResourceId]=Assets[same].ResourceId;slot[i]=same;continue;}
   }
   ids[a.ResourceId]=at>=0?fresh():a.ResourceId;slot[i]=-1-addAssets.Count;addAssets.Add(a);
  }
  // Scripts. A class name exists only once in the project.
  var taken=new HashSet<string>(Sources.Select(s=>s.Name),StringComparer.OrdinalIgnoreCase);
  foreach(var s in pack.Sources){
   bool root=library&&roots.Contains(s.Id);var here=Sources.Find(x=>x.Id==s.Id);var named=Sources.Find(x=>String.Equals(x.Name,s.Name,StringComparison.OrdinalIgnoreCase));
   if(!root&&here!=null){ids[s.Id]=here.Id;continue;}
   if(!root&&named!=null&&named.Text==s.Text){ids[s.Id]=named.Id;continue;}
   ids[s.Id]=here!=null?fresh():s.Id;addSources.Add(s.Id);
   string stem=ClassOf(s),name=s.Name;for(int n=2;!taken.Add(name);n++)name=stem+n+".cs";
   names[s.Id]=name;if(name!=s.Name)classes[stem]=Path.GetFileNameWithoutExtension(name);
  }
  // Objects
  foreach(var m in pack.Prefabs){
   bool root=roots.Contains(m.Id);bool here=Prefabs.Any(x=>x.Id==m.Id);
   if(here&&!root){ids[m.Id]=m.Id;continue;}
   ids[m.Id]=here?fresh():m.Id;addModels.Add(m.Id);
  }
  foreach(var b in pack.SceneBrushes)if(SceneBrushes.Any(x=>x.Id==b.Id))ids[b.Id]=fresh();
  foreach(var o in pack.Scenes[0].Items)ids[o.Id]=fresh();
  // Every link is an ID, so changing the IDs in the text changes all links at once.
  string xml;using(var data=new MemoryStream()){Codec.Serialize(data,pack.Headers());xml=Encoding.UTF8.GetString(data.ToArray());}
  var swaps=ids.Where(x=>x.Key!=x.Value&&x.Key.Length>=8).ToDictionary(x=>x.Key,x=>x.Value);
  if(swaps.Count>0)xml=Regex.Replace(xml,"(?<![0-9A-Za-z])("+String.Join("|",swaps.Keys.OrderByDescending(k=>k.Length).Select(Regex.Escape))+")(?![0-9A-Za-z])",m=>swaps[m.Value]);
  Project moved;using(var data=new MemoryStream(Encoding.UTF8.GetBytes(xml)))moved=Deserialize(data);
  // Assets first: objects point to them by position.
  int first=Assets.Count;for(int i=0;i<slot.Length;i++)if(slot[i]<0)slot[i]=first-1-slot[i];
  foreach(var a in addAssets){
   string dir=place(a);bool root=roots.Contains(a.ResourceId);
   a.Name=FreeName(dir,a.Name);a.Folder=dir;a.ResourceId=ids[a.ResourceId];Assets.Add(a);
   if(library&&root)result.Files.Add(a);else result.Extras++;
  }
  for(int i=0;i<pack.Sources.Count;i++){
   var old=pack.Sources[i];if(!addSources.Contains(old.Id))continue;var s=moved.Sources[i];
   s.Folder=place(old);s.Name=names[old.Id];foreach(var c in classes)s.Text=Regex.Replace(s.Text??"",@"\b"+Regex.Escape(c.Key)+@"\b",c.Value);
   Sources.Add(s);if(library&&roots.Contains(old.Id))result.Files.Add(s);else result.Extras++;
  }
  Action<Item> fix=o=>{o.Art=slot[o.Art];o.Sound=o.Sound<0?-1:slot[o.Sound];};
  for(int i=0;i<pack.Prefabs.Count;i++){
   var old=pack.Prefabs[i];if(!addModels.Contains(old.Id))continue;var m=moved.Prefabs[i];bool root=roots.Contains(old.Id);
   fix(m.Blueprint);m.Folder=place(old);m.Name=FreeObject(m.Folder,old.Name);if(m.Blueprint.Name==old.Name)m.Blueprint.Name=m.Name;
   if(info.Kind=="objects"&&root)m.Group=Rebase(old.Group,info.Base,group);
   Prefabs.Add(m);if(info.Kind=="objects"&&root)result.Objects.Add(m);else if(!library)result.Extras++;
  }
  var born=new HashSet<string>(addModels.Select(id=>ids[id]));
  foreach(var b in moved.SceneBrushes)if(born.Contains(b.OwnerId))SceneBrushes.Add(b);
  foreach(var m in Prefabs)if(born.Contains(m.Id))SyncObjectBrush(m);
  foreach(var o in moved.Scenes[0].Items){fix(o);result.Items.Add(o);}
  if(library)foreach(var f in pack.Folders){var dir=Rebase(f,info.Base,to);if(dir!=""&&!Folders.Contains(dir,StringComparer.OrdinalIgnoreCase))Folders.Add(dir);}
  foreach(var f in pack.ObjectFolders){var dir=Rebase(f,info.Base,group);if(dir!=""&&!ObjectFolders.Contains(dir,StringComparer.OrdinalIgnoreCase))ObjectFolders.Add(dir);}
  return result;
 }
 string FreeObject(string dir,string name){
  string result=name;for(int n=2;Library().Any(o=>(DirOf(o)==dir)&&String.Equals(FileNameOf(o),result,StringComparison.OrdinalIgnoreCase));n++)result=name+" "+n;return result;
 }
}
