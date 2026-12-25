using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

public partial class Asset {
 // The file is gone but something still uses it. A stand-in is shown and never written to disk.
 [DefaultValue(false)] public bool Missing;
}
public partial class Source {
 [DefaultValue(false)] public bool Missing;
}
// What changed on disk since the last look.
sealed class FolderChanges {
 internal readonly Dictionary<string,string> Moved=new Dictionary<string,string>(),Content=new Dictionary<string,string>(); // id -> new path
 internal readonly List<string> Added=new List<string>(),Gone=new List<string>(),NewFolders=new List<string>(),OldFolders=new List<string>(),Notes=new List<string>();
 internal int Updated,Kept,Removed;
 internal bool Structure{get{return Moved.Count+Added.Count+Gone.Count+NewFolders.Count+OldFolders.Count>0;}}
 internal bool Empty{get{return !Structure&&Content.Count==0;}}
}
public partial class Project {
 internal static readonly string[] FileTypes={".png",".bmp",".jpg",".jpeg",".gif",".cs",".wav",".ase",".aseprite"};
 internal static string JoinPath(string a,string b){return ((a??"")+"/"+(b??"")).Trim('/');}
 internal static bool Inside(string path,string parent){return parent==""||path==parent||(path??"").StartsWith(parent+"/",StringComparison.OrdinalIgnoreCase);}
 internal string FreeName(string dir,string name,object except=null){
  var used=new HashSet<string>(Library().Where(o=>o!=except&&String.Equals(DirOf(o),dir,StringComparison.OrdinalIgnoreCase)).Select(FileNameOf),StringComparer.OrdinalIgnoreCase);
  string stem=Path.GetFileNameWithoutExtension(name),ext=Path.GetExtension(name),result=name;
  for(int n=2;used.Contains(result);n++)result=stem+" ("+n+")"+ext;
  return result;
 }
 static byte[] StandIn(bool audio){
  using(var data=new MemoryStream()){
   if(audio)using(var w=new BinaryWriter(data)){
    foreach(int n in new[]{0x46464952,36+400,0x45564157,0x20746d66,16,65537,22050,44100,1048578,0x61746164,400})w.Write(n);w.Write(new byte[400]);w.Flush();return data.ToArray();
   }
   using(var bmp=new System.Drawing.Bitmap(64,64)){
    for(int y=0;y<64;y++)for(int x=0;x<64;x++)bmp.SetPixel(x,y,(x/16+y/16)%2==0?System.Drawing.Color.Magenta:System.Drawing.Color.Black);
    bmp.Save(data,System.Drawing.Imaging.ImageFormat.Png);
   }
   return data.ToArray();
  }
 }
 internal static byte[] StandInFor(bool audio){return StandIn(audio);}
 // New file found in a project folder. Aseprite files also bring their animated model.
 internal object TakeFile(string dir,string name,byte[] data){
  string ext=Path.GetExtension(name).ToLowerInvariant();
  if(ext==".cs"){
   if(Sources.Any(s=>String.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase)))throw new InvalidDataException("Script name already used. "+name);
   var script=new Source{Name=name,Folder=dir,Text=new System.Text.UTF8Encoding(false).GetString(data).TrimStart('\uFEFF')};Sources.Add(script);return script;
  }
  var a=new Asset{Name=name,Folder=dir,Data=data,Audio=ext==".wav"};AseFile art=null;
  if(AseFile.IsArt(name)){art=new AseFile(data,a.ResourceId);a.derived=art.png;a.Slices=art.slices;}
  a.Decode();Assets.Add(a);
  if(art!=null){
   var model=new Prefab{Folder=dir,Name=FreeName(dir,Path.GetFileNameWithoutExtension(name))};
   model.Update(new Item{ComponentsOnly=true,Name=model.Name,Art=Assets.Count-1,Width=art.width,Height=art.height,Layer=1,Clips=art.clips,DefaultClip=art.clips[0].Name});
   art.Bind(model.Blueprint,a);Prefabs.Add(model);
  }
  return a;
 }
 internal void Reload(Asset a,byte[] bytes){
  var next=a.Header();next.Data=bytes;next.Missing=false;next.Decode();
  try{CheckSheet(next);}catch{if(next.decodedImage!=null)next.decodedImage.Dispose();throw;}
  if(a.decodedImage!=null)a.decodedImage.Dispose();
  a.decodedImage=next.decodedImage;a.Data=bytes;a.derived=null;a.Missing=false;
  if(AseFile.IsArt(a.Name))RefreshAse(a,new AseFile(bytes,a.ResourceId));
 }
 // Links to an object whose file was deleted outside the editor.
 internal int DropLostObjects(){
  var ids=new HashSet<string>(Prefabs.Select(m=>m.Id));int n=0;
  foreach(var s in Scenes){
   foreach(var o in s.Items)if(!String.IsNullOrEmpty(o.PrefabId)&&!ids.Contains(o.PrefabId)){o.PrefabId="";n++;}
   foreach(var map in s.Maps)foreach(var cell in map.Cells)if(!String.IsNullOrEmpty(cell.Template)&&!ids.Contains(cell.Template)){cell.Template=cell.TemplateSprite=null;n++;}
  }
  SceneBrushes.RemoveAll(b=>!String.IsNullOrEmpty(b.OwnerId)&&!ids.Contains(b.OwnerId));
  foreach(var id in SceneBrushes.SelectMany(b=>b.Parts).Select(q=>q.ObjectId).Where(id=>id!=""&&!ids.Contains(id)).Distinct().ToArray())DropFromMixes(id);
  foreach(var b in SceneBrushes)b.Variants.RemoveAll(v=>!String.IsNullOrEmpty(v.PrefabId)&&!ids.Contains(v.PrefabId));
  return n;
 }
 // Links to files that nobody has anymore. Can happen when two people work at the same time.
 internal void HealLinks(){
  var have=new HashSet<string>(Assets.Select(a=>a.ResourceId));
  Action<string> need=id=>{if(!String.IsNullOrEmpty(id)&&have.Add(id))Assets.Add(new Asset{ResourceId=id,Name="missing-"+Math.Abs(id.GetHashCode()%1000000)+".png",Missing=true,Data=StandIn(false)});};
  foreach(var o in AllObjects()){foreach(var c in o.Clips)foreach(var f in c.Frames)need(f.AssetId);foreach(var s in o.Sprites)need(s.Frame.AssetId);}
  foreach(var m in Prefabs)if(m.AutoTile!=null){need(m.AutoTile.ImageId);foreach(var h in m.AutoTile.Storeys()){need(h.RampImage);need(h.Image);}}
  foreach(var b in SceneBrushes)foreach(var v in b.Variants)need(v.ImageId);
  foreach(var t in Palette)need(t.Brush.Image);
  foreach(var s in Scenes){
   foreach(var map in s.Maps)foreach(var c in map.Cells)need(c.Image);
   var ids=new HashSet<string>(s.Items.Select(o=>o.Id));foreach(var o in s.Items)if(!String.IsNullOrEmpty(o.ParentId)&&!ids.Contains(o.ParentId))o.ParentId="";
  }
  if(Active<0||Active>=Scenes.Count)Active=0;
 }
 // Windows needs valid names and one file per name in each folder.
 internal int TidyNames(){
  int changed=0;Func<string,string> clean=text=>{
   var s=new string((text??"").Select(c=>Path.GetInvalidFileNameChars().Contains(c)||c=='/'||c=='\\'||":*?\"<>|".IndexOf(c)>=0||c<32?'_':c).ToArray()).Trim().TrimEnd('.',' ');
   if(s=="")s="asset";if(Regex.IsMatch(s,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",RegexOptions.IgnoreCase))s="_"+s;return s;
  };
  Func<string,string> path=dir=>String.Join("/",(dir??"").Replace('\\','/').Split('/').Where(x=>x.Trim()!="").Select(clean));
  Folders=Folders.Select(path).Where(x=>x!="").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  // One spelling per folder: Windows does not tell upper from lower case.
  var spelling=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);foreach(var f in Folders)spelling[f]=f;
  foreach(var o in Library()){string dir=path(DirOf(o)),known;if(spelling.TryGetValue(dir,out known))dir=known;else spelling[dir]=dir;if(dir!=DirOf(o)){SetDir(o,dir);changed++;}}
  var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var o in Library().ToArray()){
   string old=FileNameOf(o),name=clean(old);var a=o as Asset;
   if(o is Source&&!name.EndsWith(".cs",StringComparison.OrdinalIgnoreCase))name+=".cs";
   if(a!=null&&!FileTypes.Contains(Path.GetExtension(name).ToLowerInvariant())&&a.Data!=null&&a.Data.Length>3)name+=a.Audio?".wav":a.Data[0]==0x89?".png":a.Data[0]==0xFF?".jpg":a.Data[0]==0x47?".gif":".bmp";
   string dir=DirOf(o),stem=Path.GetFileNameWithoutExtension(name),ext=Path.GetExtension(name),kind=o is Prefab?"*":"";
   if(o is Prefab){stem=name;ext="";}
   for(int n=2;!used.Add(kind+dir+"/"+name);n++)name=stem+" ("+n+")"+ext;
   if(name==old)continue;changed++;
   if(a!=null){foreach(var w in Scenes.SelectMany(s=>s.Canvas.Widgets))if(w.ImageId==a.Name)w.ImageId=a.ResourceId;a.Name=name;}
   if(o is Source)((Source)o).Name=name;if(o is Prefab)((Prefab)o).Name=name;
  }
  return changed;
 }
}
public sealed partial class FolderProject {
 // Which file on disk belongs to each asset, script and object.
 Dictionary<string,string> files=new Dictionary<string,string>(),staging;
 HashSet<string> dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> arrived=new HashSet<string>();
 readonly Dictionary<string,string> texts=new Dictionary<string,string>(),waiting=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase),skipped=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 List<string> arrivals=new List<string>();
 string archive;
 internal readonly List<string> Notes=new List<string>();
 internal bool Immediate;
 static bool Listed(string key){var ext=Path.GetExtension(key).ToLowerInvariant();return ext==".prefab"||Project.FileTypes.Contains(ext);}
 static string DirOfKey(string key){int cut=key.LastIndexOf('/');return cut<7?"":key.Substring(7,cut-7);}
 static string NameOfKey(string key){return key.Substring(key.LastIndexOf('/')+1);}
 internal string FileOf(string id){string key;return files.TryGetValue(id,out key)?Resolve(key):null;}
 internal string DirectoryOf(string dir){return Resolve(dir==""?"Assets":"Assets/"+dir);}
 // Every usable file under Assets, by project path, with its time and size.
 Dictionary<string,string> Scan(HashSet<string> folders){
  var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var stack=new Stack<KeyValuePair<DirectoryInfo,string>>();var top=new DirectoryInfo(Path.Combine(root,"Assets"));if(!top.Exists)return found;
  stack.Push(new KeyValuePair<DirectoryInfo,string>(top,""));int count=0;
  while(stack.Count>0){
   var next=stack.Pop();if(next.Value.Split('/').Length>32)continue;
   FileSystemInfo[] entries;try{entries=next.Key.GetFileSystemInfos();}catch(IOException){continue;}catch(UnauthorizedAccessException){continue;}
   foreach(var e in entries){
    if(e.Name.StartsWith(".")||e.Name.StartsWith("~")||(e.Attributes&FileAttributes.ReparsePoint)!=0||++count>60000)continue;
    string path=Project.JoinPath(next.Value,e.Name);
    if((e.Attributes&FileAttributes.Directory)!=0){
     // Leftovers of the old layout: one coded folder per file.
     if(Regex.IsMatch(e.Name,"^[0-9a-fA-F]{32}$"))continue;
     try{LibraryFile(path,"check");}catch(InvalidDataException){continue;}
     folders.Add(path);stack.Push(new KeyValuePair<DirectoryInfo,string>((DirectoryInfo)e,path));continue;
    }
    if(!Listed(e.Name))continue;
    try{LibraryFile(next.Value,e.Name);}catch(InvalidDataException){continue;}
    var file=(FileInfo)e;found["Assets/"+path]=file.LastWriteTimeUtc.Ticks+":"+file.Length;
   }
  }
  // Palette materials live in this folder. It is not part of the Library unless something else is there.
  if(!dirs.Contains("Materials")&&!found.Keys.Any(k=>k.StartsWith("Assets/Materials/",StringComparison.OrdinalIgnoreCase))&&!folders.Any(f=>f.StartsWith("Materials/",StringComparison.OrdinalIgnoreCase)))folders.RemoveWhere(f=>f.Equals("Materials",StringComparison.OrdinalIgnoreCase));
  return found;
 }
 static byte[] ReadShared(string path){
  using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   if(stream.Length>67108864)throw new IOException("Import size limit exceeded.");
   var data=new byte[(int)stream.Length];int at=0;while(at<data.Length){int n=stream.Read(data,at,data.Length-at);if(n==0)throw new IOException("Incomplete file");at+=n;}return data;
  }
 }
 string HashOf(string key,Dictionary<string,string> cache){
  string hash;if(cache.TryGetValue(key,out hash))return hash;
  try{hash=Digest(ReadShared(Resolve(key)));}catch(IOException){hash="";}catch(UnauthorizedAccessException){hash="";}
  return cache[key]=hash;
 }
 // Same content first, then the same file name when only one matches.
 string FindMoved(string key,string hash,HashSet<string> free,Dictionary<string,string> cache){
  string ext=Path.GetExtension(key),name=NameOfKey(key);var same=free.Where(f=>Path.GetExtension(f).Equals(ext,StringComparison.OrdinalIgnoreCase)).ToArray();
  var named=same.Where(f=>NameOfKey(f).Equals(name,StringComparison.OrdinalIgnoreCase)).ToArray();
  if(!String.IsNullOrEmpty(hash)){var match=named.Concat(same).FirstOrDefault(f=>HashOf(f,cache)==hash);if(match!=null)return match;}
  return named.Length==1?named[0]:null;
 }

 // Opening: match the list in Settings with what is really in the folders.
 void Reconcile(XmlDocument doc){
  var top=doc.DocumentElement;var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var cache=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(XmlElement f in top.SelectNodes("Folders/string"))dirs.Add(f.InnerText);
  var disk=Scan(folders);var free=new HashSet<string>(disk.Keys,StringComparer.OrdinalIgnoreCase);var lost=new List<KeyValuePair<XmlElement,string>>();
  foreach(XmlElement e in top.SelectNodes("Scenes/Scene").Cast<XmlElement>().ToArray()){
   string key="Scenes/"+e.GetAttribute("name")+".scene",id="";try{id=XmlMerge.Identity(ReadShared(Resolve(key)));}catch(IOException){}
   if(id==e.GetAttribute("ref"))continue;
   if(top.SelectNodes("Scenes/Scene").Count<2)break;
   Notes.Add("- "+key);e.ParentNode.RemoveChild(e);
  }
  // Two people may add different files with the same name. The content tells who is who.
  var claimed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var entries=top.SelectNodes("Assets/Asset|Sources/Source|Prefabs/Prefab|Palette/TilePreset").Cast<XmlElement>().ToArray();
  Func<XmlElement,string> keyOf=e=>e.Name=="TilePreset"?"":e.Name=="Prefab"?LibraryFile(e.GetAttribute("folder"),e.GetAttribute("name")+".prefab"):LibraryFile(Value(e,"Folder"),Value(e,"Name"));
  foreach(var pack in entries.Where(e=>e.Name!="TilePreset").GroupBy(keyOf,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1)){
   if(!free.Contains(pack.Key))continue;
   var owner=pack.FirstOrDefault(e=>e.Name=="Prefab"?PrefabId(pack.Key)==e.GetAttribute("ref"):e.GetAttribute("hash")==HashOf(pack.Key,cache))??pack.First();
   foreach(var e in pack)if(e!=owner)lost.Add(new KeyValuePair<XmlElement,string>(e,pack.Key));
  }
  foreach(XmlElement e in entries){
   if(lost.Any(l=>l.Key==e))continue;
   string key;bool model=e.Name=="Prefab";
   if(e.Name=="TilePreset"){if(!File.Exists(Resolve("Assets/Materials/"+e.GetAttribute("name")+".mat")))e.ParentNode.RemoveChild(e);continue;}
   key=model?LibraryFile(e.GetAttribute("folder"),e.GetAttribute("name")+".prefab"):LibraryFile(Value(e,"Folder"),Value(e,"Name"));
   if(!model&&e["Missing"]!=null)e.RemoveChild(e["Missing"]);
   if(free.Remove(key)||File.Exists(Resolve(key)))continue;
   lost.Add(new KeyValuePair<XmlElement,string>(e,key));
  }
  foreach(var pair in lost){
   var e=pair.Key;string key=pair.Value,found=null;
   if(e.Name=="Prefab"){
    found=free.Where(f=>f.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).OrderBy(f=>NameOfKey(f)==NameOfKey(key)?0:1).FirstOrDefault(f=>PrefabId(f)==e.GetAttribute("ref"));
    if(found==null){Notes.Add("- "+key);e.ParentNode.RemoveChild(e);continue;}
    var name=NameOfKey(found);e.SetAttribute("folder",DirOfKey(found));e.SetAttribute("name",name.Substring(0,name.Length-7));
   }else{
    found=FindMoved(key,e.GetAttribute("hash"),free,cache);
    if(found==null){Notes.Add("- "+key);var mark=doc.CreateElement("Missing");mark.InnerText="true";e.AppendChild(mark);continue;}
    e["Folder"].InnerText=DirOfKey(found);e["Name"].InnerText=NameOfKey(found);
   }
   free.Remove(found);Notes.Add("> "+found);
  }
  arrivals=free.Where(f=>!f.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).OrderBy(f=>f).ToList();
  foreach(var group in new[]{"Folders","BrushFolders"}){
   var list=top[group];if(list==null){list=doc.CreateElement(group);top.AppendChild(list);}
   foreach(XmlElement f in list.SelectNodes("string"))if(!folders.Contains(f.InnerText))list.RemoveChild(f);
   if(group=="Folders")foreach(var f in folders.Where(x=>!list.SelectNodes("string").Cast<XmlElement>().Any(k=>k.InnerText.Equals(x,StringComparison.OrdinalIgnoreCase))).OrderBy(x=>x)){var add=doc.CreateElement("string");add.InnerText=f;list.AppendChild(add);}
  }
  dirs=folders;
 }
 string PrefabId(string key){try{return Value(Parse(ReadShared(Resolve(key))).DocumentElement,"Id");}catch(Exception){return "";}}
 void Welcome(Project project){
  foreach(var id in project.Assets.Where(a=>a.Missing&&project.Uses(a).Count==0).Select(a=>a.ResourceId).ToArray())project.DeleteEntry(project.Assets.Find(a=>a.ResourceId==id));
  foreach(var s in project.Sources.Where(s=>s.Missing&&project.Uses(s).Count==0).ToArray())project.DeleteEntry(s);
  foreach(var s in project.Sources)texts[s.Id]=s.Text;
  foreach(var key in arrivals){
   try{Adopt(project,key,Read(key));Notes.Add("+ "+key);}
   catch(Exception e){baseline.Remove(key);times.Remove(key);skipped[key]=Stamp(Resolve(key));Notes.Add("! "+key+": "+e.GetBaseException().Message);}
  }
  arrivals.Clear();
 }
 void Adopt(Project project,string key,byte[] data){
  var entry=project.TakeFile(DirOfKey(key),NameOfKey(key),data);var a=entry as Asset;var s=entry as Source;
  string id=a!=null?a.ResourceId:s.Id;files[id]=key;arrived.Add(id);if(s!=null)texts[id]=s.Text;
 }

 // While the editor is open: what changed since the last look. Files must be still for one round.
 bool Still(string key,string stamp){
  string before;if(Immediate)return true;
  if(waiting.TryGetValue(key,out before)&&before==stamp){waiting.Remove(key);return true;}
  waiting[key]=stamp;return false;
 }
 internal FolderChanges Look(Project project,bool canRedo){
  var changes=new FolderChanges();if(!readable)return changes;
  var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var disk=Scan(folders);var cache=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  var live=new HashSet<string>(project.Assets.Select(a=>a.ResourceId).Concat(project.Sources.Select(s=>s.Id)).Concat(project.Prefabs.Select(m=>m.Id)));
  // Undoing past the arrival of a file does not remove the file.
  if(!canRedo)foreach(var id in arrived.Where(i=>!live.Contains(i)).ToArray()){string key;arrived.Remove(id);if(files.TryGetValue(id,out key)){files.Remove(id);baseline.Remove(key);times.Remove(key);}}
  var free=new HashSet<string>(disk.Keys,StringComparer.OrdinalIgnoreCase);foreach(var key in files.Values)free.Remove(key);
  foreach(var pair in files.ToArray()){
   string stamp,known;bool model=pair.Value.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase);
   if(!disk.TryGetValue(pair.Value,out stamp)){
    if(File.Exists(Resolve(pair.Value)))continue;
    if(!Still(pair.Value,"gone"))continue;
    string hash;baseline.TryGetValue(pair.Value,out hash);
    string found=model?free.Where(f=>f.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)).FirstOrDefault(f=>PrefabId(f)==pair.Key):FindMoved(pair.Value,hash,free,cache);
    if(found!=null){free.Remove(found);changes.Moved[pair.Key]=found;}else changes.Gone.Add(pair.Key);
    continue;
   }
   if(model||!times.TryGetValue(pair.Value,out known)||known==stamp)continue;
   string skip;if(skipped.TryGetValue(pair.Value,out skip)&&skip==stamp)continue;
   if(!Still(pair.Value,stamp))continue;
   string now=HashOf(pair.Value,cache);if(now=="")continue;
   if(now==baseline[pair.Value]){times[pair.Value]=stamp;continue;}
   changes.Content[pair.Key]=pair.Value;
  }
  // A file that came back to where something was waiting for it.
  foreach(var o in project.Library()){
   var a=o as Asset;var s=o as Source;if(a!=null?!a.Missing:s==null||!s.Missing)continue;
   string key=LibraryFile(Project.DirOf(o),Project.FileNameOf(o));if(free.Remove(key))changes.Content[a!=null?a.ResourceId:s.Id]=key;
  }
  var mine=new HashSet<string>(project.Library().Where(o=>!(o is Prefab)).Select(o=>"Assets/"+Project.JoinPath(Project.DirOf(o),Project.FileNameOf(o))),StringComparer.OrdinalIgnoreCase);
  foreach(var key in free.OrderBy(k=>k)){
   string skip;if(key.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase)||mine.Contains(key)||skipped.TryGetValue(key,out skip)&&skip==disk[key]||!Still(key,disk[key]))continue;
   changes.Added.Add(key);
  }
  changes.NewFolders.AddRange(folders.Where(f=>!dirs.Contains(f)));changes.OldFolders.AddRange(dirs.Where(f=>!folders.Contains(f)));
  dirs=folders;return changes;
 }
 internal void Apply(Project project,FolderChanges changes,Action<byte[],byte[]> swap){
  foreach(var pair in changes.Content){
   string key=pair.Value,stamp=Stamp(Resolve(key));byte[] data=null;
   try{
    data=ReadShared(Resolve(key));var a=project.Assets.Find(x=>x.ResourceId==pair.Key);var s=project.Sources.Find(x=>x.Id==pair.Key);string hash;
    baseline.TryGetValue(key,out hash);
    if(a!=null){
     // Changed here and there at once. Saving will ask, nothing is overwritten.
     if(!a.Missing&&hash!=null&&Digest(a.Data)!=hash){changes.Notes.Add("! "+key);continue;}
     var old=a.Data;project.Reload(a,data);if(swap!=null)swap(old,data);
    }else if(s!=null){
     string text=utf8.GetString(data).TrimStart('\uFEFF'),known;
     if(!s.Missing&&texts.TryGetValue(s.Id,out known)&&known!=s.Text&&text!=s.Text){changes.Notes.Add("! "+key);continue;}
     s.Text=text;s.Missing=false;texts[s.Id]=text;
    }
    files[pair.Key]=key;baseline[key]=Digest(data);times[key]=stamp;skipped.Remove(key);changes.Updated++;
   }catch(Exception e){skipped[key]=stamp;changes.Notes.Add("! "+key+": "+e.GetBaseException().Message);}
  }
  foreach(var pair in changes.Moved){
   string old=files[pair.Key],key=pair.Value;var o=Find(project,pair.Key);string hash;
   bool model=o is Prefab;string name=NameOfKey(key);if(model)name=name.Substring(0,name.Length-7);
   if(o!=null&&String.Equals(LibraryFile(Project.DirOf(o),Project.FileNameOf(o)+(model?".prefab":"")),old,StringComparison.OrdinalIgnoreCase)){
    Project.SetDir(o,DirOfKey(key));if(o is Asset)((Asset)o).Name=name;else if(o is Source)((Source)o).Name=name;else{((Prefab)o).Name=name;((Prefab)o).Blueprint.Name=name;}
   }
   if(baseline.TryGetValue(old,out hash)){baseline.Remove(old);times.Remove(old);baseline[key]=hash;times[key]=Stamp(Resolve(key));}
   files[pair.Key]=key;
  }
  foreach(var id in changes.Gone){
   string key=files[id];files.Remove(id);baseline.Remove(key);times.Remove(key);arrived.Remove(id);var o=Find(project,id);if(o==null)continue;
   // Still used: it stays in the project and is written again on save.
   if(project.Uses(o).Count>0)changes.Kept++;else{project.DeleteEntry(o);changes.Removed++;}
  }
  foreach(var key in changes.Added.ToArray()){
   string stamp=Stamp(Resolve(key));
   try{var data=ReadShared(Resolve(key));Adopt(project,key,data);baseline[key]=Digest(data);times[key]=stamp;}
   catch(Exception e){changes.Added.Remove(key);skipped[key]=stamp;changes.Notes.Add("! "+key+": "+e.GetBaseException().Message);}
  }
  foreach(var f in changes.NewFolders)if(!project.Folders.Contains(f,StringComparer.OrdinalIgnoreCase))project.Folders.Add(f);
  foreach(var f in changes.OldFolders)if(!project.Library().Any(o=>Project.Inside(Project.DirOf(o),f))){project.Folders.RemoveAll(x=>Project.Inside(x,f));project.BrushFolders.RemoveAll(x=>Project.Inside(x,f));}
 }
 static object Find(Project p,string id){return (object)p.Assets.Find(a=>a.ResourceId==id)??(object)p.Sources.Find(s=>s.Id==id)??p.Prefabs.Find(m=>m.Id==id);}
 internal void Forget(object o){var a=o as Asset;var s=o as Source;if(a!=null)arrived.Remove(a.ResourceId);if(s!=null)arrived.Remove(s.Id);}

 // Old layout: one coded folder per file. Rewrites it with the folders of the Library and keeps the old files in Library.
 internal string Reorganize(Project project){
  if(readable)return null;
  project.TidyNames();string box="Library/Old layout "+DateTime.Now.ToString("yyyy-MM-dd HHmmss");
  foreach(var key in new[]{manifest,settings}){var copy=Resolve(box+"/"+key);Directory.CreateDirectory(Path.GetDirectoryName(copy));File.Copy(Resolve(key),copy);}
  readable=true;archive=box;
  try{Save(project);}catch{readable=false;throw;}finally{archive=null;}
  return Resolve(box);
 }
 void Retire(IEnumerable<string> old,string place){
  foreach(var key in old){
   try{
    string prior=Resolve(key);if(!File.Exists(prior)||Digest(File.ReadAllBytes(prior))!=baseline[key])continue;
    string backup=Resolve(place+"/"+key);Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Move(prior,backup);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
 // Folders that left the project also leave the disk, but only when nothing is inside.
 void SweepFolders(Project project,bool layout){
  var keep=new HashSet<string>(project.Folders.Concat(project.BrushFolders).Concat(project.SceneBrushes.Select(b=>b.Folder??"")),StringComparer.OrdinalIgnoreCase);
  var candidates=layout?Directory.GetDirectories(Resolve("Assets"),"*",SearchOption.AllDirectories).Concat(Directory.Exists(Resolve("Prefabs"))?new[]{Resolve("Prefabs")}:new string[0]).Concat(Directory.GetDirectories(Resolve("Scenes"),"*",SearchOption.AllDirectories)).ToArray()
   :dirs.Where(d=>!keep.Any(k=>Project.Inside(k,d))).Select(d=>Path.Combine(root,"Assets",d.Replace('/',Path.DirectorySeparatorChar))).ToArray();
  string assets=Resolve("Assets")+Path.DirectorySeparatorChar;
  foreach(var dir in candidates.OrderByDescending(d=>d.Length)){
   if(dir.StartsWith(assets)&&keep.Any(k=>Project.Inside(k,dir.Substring(assets.Length).Replace(Path.DirectorySeparatorChar,'/'))))continue;
   try{if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  var now=new HashSet<string>(StringComparer.OrdinalIgnoreCase);Scan(now);dirs=now;
 }
}
