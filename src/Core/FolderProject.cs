using System;
using System.IO;
using System.Linq;
using System.Xml;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;

public partial class Scene {
 public string SceneId=Guid.NewGuid().ToString("N");
}

// A folder is an editable representation of the same project used by the player.
// Paths are derived locally, never followed from arbitrary manifest attributes.
public sealed partial class FolderProject {
 bool readable;
 public bool UsesLibraryPaths{get{return readable;}}
 static string LibraryFile(string dir,string name){
  string path=String.IsNullOrEmpty(dir)?name:dir+"/"+name;
  foreach(var part in path.Split('/')){
   if(String.IsNullOrWhiteSpace(part)||part.TrimEnd(' ','.')!=part||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
      System.Text.RegularExpressions.Regex.IsMatch(part,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))
    throw new InvalidDataException("Invalid Windows name: "+part);
  }
  if(name.Contains("/"))throw new InvalidDataException("Invalid filename");
  return "Assets/"+path;
 }
 const string marker="AsteriaFolder";
 const string settings="Settings/Project.xml";
 static readonly UTF8Encoding utf8=new UTF8Encoding(false,true);
 readonly Dictionary<string,string> baseline=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,string> times=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 readonly string root,manifest;
 FolderProject(string file){
  FileName=Path.GetFullPath(file);root=Path.GetDirectoryName(FileName);manifest=Path.GetFileName(FileName);
  if(!String.Equals(Path.GetExtension(file),".ely",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Expected an .ely manifest.");
 }
 public string FileName{get;private set;}
 static XmlReaderSettings Rules(){return new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=536870912};}
 public static bool IsFolder(string file){
  using(var stream=File.OpenRead(file))
  using(var reader=XmlReader.Create(stream,Rules())){reader.MoveToContent();return reader.Name==marker;}
 }
 static XmlDocument Parse(byte[] bytes){
  var doc=new XmlDocument{XmlResolver=null};
  using(var input=new MemoryStream(bytes))
  using(var reader=XmlReader.Create(input,Rules()))doc.Load(reader);
  return doc;
 }
 static string Digest(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","");}
 static string Key(string id){
  if(String.IsNullOrWhiteSpace(id))throw new InvalidDataException("Missing stable ID.");
  Guid g;return Guid.TryParse(id,out g)?g.ToString("N"):Digest(utf8.GetBytes(id));
 }
 static string Leaf(string name){
  var clean=new string((name??"").Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c).ToArray()).Trim().TrimEnd('.');
  if(clean.Length==0)clean="asset";
  if(clean.Length>72)clean=clean.Substring(0,48)+Path.GetExtension(clean).Substring(0,Math.Min(12,Path.GetExtension(clean).Length));
  if(System.Text.RegularExpressions.Regex.IsMatch(clean,@"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase))clean="_"+clean;
  return clean;
 }
 string Resolve(string relative){
  string current=root;
  foreach(string part in relative.Split('/')){
   if(part.Length==0||part=="."||part==".."||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new InvalidDataException("Invalid project path.");
   current=Path.Combine(current,part);
   if((File.Exists(current)||Directory.Exists(current))&&(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)
    throw new IOException("Linked project files are not supported: "+relative);
  }
  return current;
 }
 static string Stamp(string path){
  var info=new FileInfo(path);return info.Exists?info.LastWriteTimeUtc.Ticks+":"+info.Length:"missing";
 }
 // Looks at the disk away from the window. With many files this takes seconds on some computers.
 internal int Epoch;
 volatile bool looking;volatile string seen;volatile bool suspect;DateTime nextLook=DateTime.MinValue;string calm;int seenEpoch=-1;
 internal bool Restless{get{return waiting.Count>0;}}
 // True when something on disk may have changed and the window has to look closer.
 internal bool Glance(){
  if(looking)return false;
  if(seen!=null&&seenEpoch==Epoch&&(suspect||seen!=calm||Restless))return true;
  if(DateTime.UtcNow<nextLook)return false;
  int epoch=Epoch;var expected=times.ToArray();looking=true;
  System.Threading.ThreadPool.QueueUserWorkItem(delegate{
   var spent=System.Diagnostics.Stopwatch.StartNew();
   try{
    bool odd=false;
    foreach(var group in expected.GroupBy(k=>k.Key.Contains("/")?k.Key.Substring(0,k.Key.LastIndexOf('/')):"")){
     var found=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);var dir=new DirectoryInfo(Path.Combine(root,group.Key.Replace('/',Path.DirectorySeparatorChar)));
     if(dir.Exists)foreach(var f in dir.EnumerateFiles())found[f.Name]=f.LastWriteTimeUtc.Ticks+":"+f.Length;
     foreach(var k in group){string stamp;if(!found.TryGetValue(k.Key.Substring(k.Key.LastIndexOf('/')+1),out stamp)||stamp!=k.Value){odd=true;break;}}
     if(odd)break;
    }
    var text=new StringBuilder();var assets=new DirectoryInfo(Path.Combine(root,"Assets"));
    if(assets.Exists)foreach(var e in assets.EnumerateFileSystemInfos("*",SearchOption.AllDirectories).OrderBy(e=>e.FullName,StringComparer.Ordinal)){var f=e as FileInfo;text.Append(e.FullName).Append('|');if(f!=null)text.Append(f.LastWriteTimeUtc.Ticks).Append(':').Append(f.Length);text.Append('\n');}
    suspect=odd;seenEpoch=epoch;seen=Digest(utf8.GetBytes(text.ToString()));
   }catch(IOException){seenEpoch=epoch;suspect=true;seen="";}catch(UnauthorizedAccessException){seenEpoch=epoch;suspect=true;seen="";}
   nextLook=DateTime.UtcNow.AddMilliseconds(Math.Max(1200,spent.ElapsedMilliseconds*20));looking=false;
  });
  return false;
 }
 // The window looked: nothing else to do until the next change.
 internal void Settled(){calm=seen;seen=null;}
 public bool Changed(bool verifyContents){
  foreach(var item in baseline){
   var path=Resolve(item.Key);
   if(verifyContents){
    if(!File.Exists(path)||Digest(File.ReadAllBytes(path))!=item.Value)return true;
   }else if(Stamp(path)!=times[item.Key])return true;
  }
  return false;
 }
 byte[] Read(string key){
  string file=Resolve(key);var before=Stamp(file);var bytes=File.ReadAllBytes(file);
  baseline.Add(key,Digest(bytes));times.Add(key,before);return bytes;
 }
 static string Value(XmlNode node,string key){
  var child=node[key];if(child==null)throw new InvalidDataException("Missing field: "+key);
  return child.InnerText;
 }
 static void Exchange(XmlElement node,string key,bool writing,Dictionary<string,byte[]> output,FolderProject input){
  if(writing){
   output.Add(key,XmlMerge.Text(node));node.RemoveAll();node.SetAttribute("file",key);
  }else{
   var replacement=Parse(input.Read(key)).DocumentElement;
   if(replacement.Name!=node.Name)throw new InvalidDataException("Unexpected document: "+key);
   node.ParentNode.ReplaceChild(node.OwnerDocument.ImportNode(replacement,true),node);
  }
 }
 static void Split(XmlDocument doc,Dictionary<string,byte[]> output,FolderProject input,Project model){
  bool writing=output!=null;
  var top=doc.DocumentElement;
  if(top.Name!="Project")throw new InvalidDataException("Expected project settings.");
  var ids=new List<string>();
  foreach(XmlElement asset in top.SelectNodes("Assets/Asset")){
   string id=Value(asset,"ResourceId");
   var key=input.readable?LibraryFile(Value(asset,"Folder"),Value(asset,"Name")):"Assets/"+(Value(asset,"Audio")=="true"?"Audio":"Sprites")+"/"+Key(id)+"/"+Leaf(Value(asset,"Name"));
   bool lost=input.readable&&asset["Missing"]!=null&&asset["Missing"].InnerText=="true";
   if(writing){if(!lost){var bytes=model.Assets[ids.Count].Data;output.Add(key,bytes);if(input.readable){asset.SetAttribute("hash",Digest(bytes));input.staging[id]=key;}}}
   else{
    var data=doc.CreateElement("Data");data.InnerText=Convert.ToBase64String(lost?Project.StandInFor(Value(asset,"Audio")=="true"):input.Read(key));asset.AppendChild(data);
    if(!lost)input.files[id]=key;
   }
   ids.Add(id);
  }
  foreach(XmlElement source in top.SelectNodes("Sources/Source")){
   string name=Leaf(Value(source,"Name"));if(!name.EndsWith(".cs",StringComparison.OrdinalIgnoreCase))name+=".cs";
   if(input.readable)name=Value(source,"Name");
   var key=input.readable?LibraryFile(Value(source,"Folder"),name):"Assets/Scripts/"+Key(Value(source,"Id"))+"/"+name;
   bool lost=input.readable&&source["Missing"]!=null&&source["Missing"].InnerText=="true";string sid=Value(source,"Id");
   if(writing){if(!lost){var bytes=utf8.GetBytes(Value(source,"Text"));output.Add(key,bytes);if(input.readable){source.SetAttribute("hash",Digest(bytes));input.staging[sid]=key;}}source.RemoveChild(source["Text"]);}
   else{
    var text=doc.CreateElement("Text");text.InnerText=lost?"// "+key:utf8.GetString(input.Read(key)).TrimStart('\uFEFF');source.AppendChild(text);if(!lost)input.files[sid]=key;
   }
  }
  if(writing)References(doc,ids,true,output,input);
  foreach(string group in new[]{"Scenes","Prefabs","Palette"}){
   var nodes=top.SelectNodes(group+"/*").Cast<XmlElement>().ToArray();
   foreach(var node in nodes){
    string field=group=="Scenes"?"SceneId":group=="Prefabs"?"Id":"MaterialId";
    var id=writing?Value(node,field):node.GetAttribute("ref");
    var key=(group=="Palette"?(input.readable?"Settings/Materials":"Assets/Materials"):group)+"/"+Key(id)+".xml";
    string folderName="",modelName="";
    if(group=="Prefabs"&&input.readable){
     folderName=writing?Value(node,"Folder"):node.GetAttribute("folder");
     modelName=writing?Value(node,"Name"):node.GetAttribute("name");
     key=LibraryFile(folderName,modelName+".prefab");if(writing)input.staging[id]=key;else input.files[id]=key;
    }
    if(input.readable&&group!="Prefabs"){
     modelName=writing?Leaf(node["Name"]==null?group:Value(node,"Name")):node.GetAttribute("name");
     var prefix=group=="Scenes"?"Scenes/":"Assets/Materials/";string ext=group=="Scenes"?".scene":".mat";
     if(!writing&&Leaf(modelName)!=modelName)throw new InvalidDataException("Invalid resource name.");
     if(writing){string stem=modelName;for(int n=2;output.ContainsKey(prefix+modelName+ext);n++)modelName=stem+" "+n;}
     key=prefix+modelName+ext;
    }
    if(!writing){
     var stored=Parse(input.Read(key)).DocumentElement;
     if(stored.Name!=node.Name||Value(stored,field)!=id)throw new InvalidDataException("Identity mismatch: "+key);
     // The file may have been renamed or moved outside the editor.
     if(group=="Prefabs"&&input.readable){if(stored["Folder"]!=null)stored["Folder"].InnerText=folderName;if(stored["Name"]!=null)stored["Name"].InnerText=modelName;}
     if(group=="Scenes")ChunkFiles(stored,input.readable?modelName:id,null,null,input);
     node.ParentNode.ReplaceChild(doc.ImportNode(stored,true),node);
    }else{if(group=="Scenes"&&node["InfiniteWorld"]!=null&&node["InfiniteWorld"].InnerText=="true")ChunkFiles(node,input.readable?modelName:id,model.Scenes.First(s=>s.SceneId==id),output,input);
     Exchange(node,key,true,output,input);node.SetAttribute("ref",id);
     if(input.readable){if(group=="Prefabs")node.SetAttribute("folder",folderName);node.SetAttribute("name",modelName);}}
   }
  }
  if(!writing)References(doc,ids,false,output,input);
 }
 static void References(XmlDocument doc,List<string> ids,bool writing,Dictionary<string,byte[]> output,FolderProject input){
  foreach(XmlElement font in doc.SelectNodes("/Project/Scenes/Scene/Canvas/FontData")){
   string key=(input.readable?"Settings/Fonts/":"Assets/Fonts/")+Key(Value(font.ParentNode.ParentNode,"SceneId"))+".ttf";
   if(writing){output.Add(key,Convert.FromBase64String(font.InnerText));font.InnerText="";font.SetAttribute("file",key);}
   else{font.RemoveAll();font.InnerText=Convert.ToBase64String(input.Read(key));}
  }
  var places=new Dictionary<string,int>();for(int i=ids.Count-1;i>=0;i--)places[ids[i]]=i;
  var links=new List<string[]>();if(!writing&&input.readable)input.links=links;
  // Two queries: a union would sort the whole document.
  foreach(XmlElement node in doc.SelectNodes("/Project/Scenes/Scene/Items/Item").Cast<XmlElement>().Concat(doc.SelectNodes("/Project/Prefabs/Prefab/Blueprint").Cast<XmlElement>()).ToArray()){
   foreach(var field in new[]{"Art","Sound"}){
    var value=Value(node,field);
    if(field=="Sound"&&value=="-1")continue;
    if(writing)node[field].InnerText=ids[int.Parse(value)];
    else{
     int slot;if(!places.TryGetValue(value,out slot))slot=-1;
     if(slot<0){
      // Someone deleted this file while another person was using it. A stand-in keeps the project open.
      if(!input.readable)throw new InvalidDataException("Unknown asset: "+value);
      slot=ids.Count;ids.Add(value);places[value]=slot;var list=doc.DocumentElement["Assets"];var lost=doc.CreateElement("Asset");list.AppendChild(lost);
      foreach(var pair in new[]{new[]{"ResourceId",value},new[]{"Folder",""},new[]{"Name","missing-"+Digest(utf8.GetBytes(value)).Substring(0,6)+(field=="Sound"?".wav":".png")},new[]{"Data",Convert.ToBase64String(Project.StandInFor(field=="Sound"))},new[]{"Audio",field=="Sound"?"true":"false"},new[]{"Missing","true"}}){var part=doc.CreateElement(pair[0]);part.InnerText=pair[1];lost.AppendChild(part);}
     }
     node[field].InnerText=slot.ToString();
    }
   }
   if(input.readable&&node.Name=="Item"){
    var link=new string[2];
    foreach(var field in new[]{"Clips","Sprites"}){
     var data=node[field];if(data==null)continue;
     // The list is put back after the project is read, once per object.
     if(!writing&&data.GetAttribute("file").StartsWith(SharedFolder,StringComparison.Ordinal)){link[field=="Clips"?0:1]=data.GetAttribute("file");data.RemoveAllAttributes();}
    }
    if(!writing)links.Add(link);
   }
   var clips=node["Clips"];
   if(clips!=null&&(writing?clips.HasChildNodes:clips.HasAttribute("file"))){
    var owner=node.ParentNode.ParentNode;
    var scope=node.Name=="Blueprint"?"Prefab-"+Key(Value(node.ParentNode,"Id")):Key(Value(owner,"SceneId"));
    Exchange(clips,(input.readable?"Settings/Animations/":"Assets/Animations/")+Digest(utf8.GetBytes(scope+Key(Value(node,"Id")))).Substring(0,32)+".xml",writing,output,input);
   }
  }
 }
 // Painted copies have the same animations and contents. One file, named by its content, serves all of them.
 const string SharedFolder="Settings/Shared/";
 static readonly System.Xml.Serialization.XmlSerializer clipCodec=new System.Xml.Serialization.XmlSerializer(typeof(List<SpriteClip>),new System.Xml.Serialization.XmlRootAttribute("Clips")),
  spriteCodec=new System.Xml.Serialization.XmlSerializer(typeof(List<ObjectSprite>),new System.Xml.Serialization.XmlRootAttribute("Sprites"));
 // One entry per object of the scenes, in order: files of its animations and contents.
 List<string[]> links;
 sealed class SharedFiles {
  readonly Dictionary<string,List<KeyValuePair<object,string>>> known=new Dictionary<string,List<KeyValuePair<object,string>>>();
  internal readonly Dictionary<string,byte[]> Files=new Dictionary<string,byte[]>();
  internal string Put<T>(string model,List<T> data,System.Xml.Serialization.XmlSerializer codec) where T:class {
   if(data.Count==0)return null;
   string id=typeof(T).Name+model;List<KeyValuePair<object,string>> list;if(!known.TryGetValue(id,out list))known.Add(id,list=new List<KeyValuePair<object,string>>());
   foreach(var pair in list)if(Twin.List((List<T>)pair.Key,data))return pair.Value;
   XmlDocument doc;using(var stream=new MemoryStream()){codec.Serialize(stream,data);doc=Parse(stream.ToArray());}
   doc.DocumentElement.RemoveAllAttributes();var bytes=XmlMerge.Text(doc.DocumentElement);string key=SharedFolder+Digest(bytes).Substring(0,32)+".xml";
   Files[key]=bytes;list.Add(new KeyValuePair<object,string>(data,key));return key;
  }
 }
 static List<T> ReadShared<T>(string key,Dictionary<string,object> known,FolderProject input,System.Xml.Serialization.XmlSerializer codec){
  object data;
  if(!known.TryGetValue(key,out data)){
   if(!System.Text.RegularExpressions.Regex.IsMatch(key,"^"+SharedFolder+"[0-9A-F]{32}[.]xml$"))throw new InvalidDataException("Invalid shared file: "+key);
   using(var stream=new MemoryStream(input.Read(key)))using(var reader=XmlReader.Create(stream,Rules()))known.Add(key,data=codec.Deserialize(reader));
  }
  return (List<T>)data;
 }
 void GiveShared(Project project){
  if(links==null)return;var known=new Dictionary<string,object>();int at=0;
  foreach(var o in project.Scenes.SelectMany(s=>s.Items)){
   var link=links[at++];
   if(link[0]!=null)o.Clips=ReadShared<SpriteClip>(link[0],known,this,clipCodec).Select(c=>c.Copy()).ToList();
   if(link[1]!=null)o.Sprites=ReadShared<ObjectSprite>(link[1],known,this,spriteCodec).Select(c=>c.Copy()).ToList();
  }
  links=null;
 }
 public static FolderProject Open(string file,out Project project){return OpenForPlay(file,out project,0);}
 internal static FolderProject OpenForPlay(string file,out Project project,int megabytes){
  var folder=new FolderProject(file);
  folder.FinishSave();
  var header=Parse(folder.Read(folder.manifest)).DocumentElement;
  folder.readable=header.GetAttribute("format")=="2"||header.GetAttribute("format")=="3";
  if(header.Name!=marker||!folder.readable&&header.GetAttribute("format")!="1")throw new InvalidDataException("Unsupported folder format.");
  var doc=Parse(folder.Read(settings));if(folder.readable)folder.Reconcile(doc);Split(doc,null,folder,null);
  using(var memory=new MemoryStream(utf8.GetBytes(doc.OuterXml)))project=Project.Deserialize(memory);
  doc=null;folder.GiveShared(project);
  if(folder.readable){project.DropLostObjects();project.HealLinks();}
  folder.CacheArt(project);
  if(megabytes>0)project.StreamImages(megabytes);else project.DecodeAll();
  if(folder.readable)folder.Welcome(project);
  try{if(folder.Changed(false))throw new IOException("Project changed during import.");}
  catch{project.Release();throw;}
  return folder;
 }
 public static FolderProject Create(string file,Project project){return Create(file,project,true);}
 internal static FolderProject Create(string file,Project project,bool named){
  var folder=new FolderProject(file);
  if(Directory.Exists(folder.root)&&Directory.EnumerateFileSystemEntries(folder.root).Any())throw new IOException("Choose a new or empty project directory.");
  Directory.CreateDirectory(folder.root);
  folder.readable=named;
  foreach(var dir in new[]{"Assets","Scenes","Settings","Library","Build"})
   Directory.CreateDirectory(folder.Resolve(dir));
  using(var stream=new FileStream(folder.Resolve(".gitignore"),FileMode.CreateNew))using(var writer=new StreamWriter(stream))writer.Write("/Library/\n/Build/\n*.asteria-tmp\n");
  folder.Save(project);return folder;
 }
 // The journal is written only after every new file is complete on disk.
 void FinishSave(){
  try{
   string note=Resolve(journal),dir=Path.GetDirectoryName(note);if(!Directory.Exists(dir))return;
   if(File.Exists(note)){
    var lines=File.ReadAllLines(note);
    if(lines.Length>0&&lines[lines.Length-1]=="end")foreach(var line in lines.Take(lines.Length-1)){
     int cut=line.IndexOf('\t');if(cut<1||line.IndexOfAny(new[]{'/','\\'},0,cut)>=0)continue;
     string from=Path.Combine(dir,line.Substring(0,cut)),to=Resolve(line.Substring(cut+1));if(!File.Exists(from))continue;
     Directory.CreateDirectory(Path.GetDirectoryName(to));if(File.Exists(to))File.Replace(from,to,null);else File.Move(from,to);
    }
    File.Delete(note);Notes.Add("= ");
   }
   // Leftovers of saves that never got to the end.
   foreach(var old in Directory.GetFiles(dir,"*.asteria-tmp*"))if(File.GetLastWriteTimeUtc(old)<DateTime.UtcNow.AddMinutes(-30))File.Delete(old);
  }catch(UnauthorizedAccessException){}
 }
 void CacheArt(Project project){
  foreach(var a in project.Assets.Where(v=>!v.Audio&&!v.Missing&&AseFile.IsArt(v.Name))){
   string revision=Digest(a.Data);
   if(readable&&a.ArtCacheHash!=null&&revision==a.ArtSourceHash){
    try{
     string path=Resolve("Library/Art/"+revision+".png");
     if(File.Exists(path)&&new FileInfo(path).Length<134217728){
      byte[] cached=File.ReadAllBytes(path);
      if(Digest(cached)==a.ArtCacheHash){a.derived=cached;continue;}
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
   }
   var art=new AseFile(a.Data,a.ResourceId);a.derived=art.png;project.RefreshAse(a,art);
   a.ArtSourceHash=revision;a.ArtCacheHash=Digest(art.png);
   if(!readable)continue;
   // The cache is dispensable. A locked or read-only folder must still open.
   try{
    string target=Resolve("Library/Art/"+Digest(a.Data)+".png");Directory.CreateDirectory(Path.GetDirectoryName(target));
    if(!File.Exists(target))using(var stream=new FileStream(target,FileMode.CreateNew,FileAccess.Write))stream.Write(art.png,0,art.png.Length);
   }catch(UnauthorizedAccessException){}catch(IOException){}
  }
 }
 // Told how many files are ready while saving.
 internal Action<int,int> Progress;
 const string journal="Library/saving.txt";
 public void Save(Project project){
  if(readable)CacheArt(project);
  project.Check();
  var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  XmlDocument doc;
  var header=project.Headers();var shared=new SharedFiles();var given=new List<string[]>();
  if(readable){
   var none=new List<SpriteClip>();var empty=new List<ObjectSprite>();
   foreach(var o in project.Scenes.SelectMany(s=>s.Items))given.Add(new[]{shared.Put(o.PrefabId??"",o.Clips,clipCodec),shared.Put(o.PrefabId??"",o.Sprites,spriteCodec)});
   // Only what repeats. Small projects stay as they were.
   var uses=given.SelectMany(l=>l).Where(k=>k!=null).GroupBy(k=>k).ToDictionary(g=>g.Key,g=>g.Count());
   foreach(var link in given)for(int i=0;i<2;i++)if(link[i]!=null&&uses[link[i]]<4){shared.Files.Remove(link[i]);link[i]=null;}
   int next=0;header.Scenes=project.Scenes.Select(s=>s.WithItems(s.Items.Select(o=>{var link=given[next++];return link[0]==null&&link[1]==null?o:o.Slim(link[0]==null?o.Clips:none,link[1]==null?o.Sprites:empty);}).ToList())).ToList();
  }
  using(var stream=new MemoryStream()){
   Project.Codec.Serialize(stream,header);stream.Position=0;doc=new XmlDocument{XmlResolver=null};using(var reader=XmlReader.Create(stream,Rules()))doc.Load(reader);
  }
  if(readable){
   int at=0;foreach(XmlElement scene in doc.DocumentElement["Scenes"].ChildNodes)foreach(XmlElement node in scene["Items"].ChildNodes){
    var link=given[at++];if(link[0]!=null)node["Clips"].SetAttribute("file",link[0]);
    if(link[1]!=null){var part=node["Sprites"];if(part==null)node.AppendChild(part=doc.CreateElement("Sprites"));part.SetAttribute("file",link[1]);}
   }
   foreach(var pair in shared.Files)files.Add(pair.Key,pair.Value);
  }
  staging=new Dictionary<string,string>();Split(doc,files,this,project);
  files.Add(settings,XmlMerge.Text(doc.DocumentElement));
  files.Add(manifest,utf8.GetBytes("<AsteriaFolder format=\""+(!readable?"1":files.Keys.Any(k=>k.StartsWith(SharedFolder,StringComparison.Ordinal))?"3":"2")+"\" settings=\"Settings/Project.xml\" />"));
  if(Changed(true))throw new IOException("External edits detected. Save a copy in a new folder.");
  if(readable)foreach(var path in project.Folders.Concat(project.BrushFolders).Concat(project.SceneBrushes.Select(b=>b.Folder)).Distinct()){
   if(!String.IsNullOrEmpty(path))Directory.CreateDirectory(Path.GetDirectoryName(Resolve(LibraryFile(path,"check"))));
  }
  // Stage changed files beside their destinations, commit settings last and roll back on failure.
  var pending=new List<string>();var done=new Stack<string>();
  Directory.CreateDirectory(Resolve("Library"));
  string prefix=Guid.NewGuid().ToString("N").Substring(0,12);
  Func<string,string> temp=k=>Resolve("Library/"+prefix+Digest(utf8.GetBytes(k)).Substring(0,12)+".asteria-tmp");
  try{
   int ready=0;
   foreach(var key in files.Keys.OrderBy(k=>k==manifest?2:k==settings?1:0)){
    if(Progress!=null&&(ready++%20==0||ready==files.Count))Progress(ready,files.Count);
    string path=Resolve(key),hash;
    if(baseline.TryGetValue(key,out hash)&&hash==Digest(files[key]))continue;
    if(hash==null&&File.Exists(path)){
     if(Digest(File.ReadAllBytes(path))==Digest(files[key]))continue;
     throw new IOException("Untracked file already exists: "+key);
    }
    Directory.CreateDirectory(Path.GetDirectoryName(path));
    using(var stream=new FileStream(temp(key),FileMode.CreateNew,FileAccess.Write)){
     pending.Add(key);stream.Write(files[key],0,files[key].Length);stream.Flush(true);
    }
   }
   // From here on an interrupted save is finished when the project opens again.
   if(pending.Count>0)using(var stream=new FileStream(Resolve(journal),FileMode.Create,FileAccess.Write)){var lines=utf8.GetBytes(String.Join("\n",pending.Select(k=>Path.GetFileName(temp(k))+"\t"+k))+"\nend");stream.Write(lines,0,lines.Length);stream.Flush(true);}
   foreach(var key in pending){
    var path=Resolve(key);
    if(baseline.ContainsKey(key)){
     if(Digest(File.ReadAllBytes(path))!=baseline[key])throw new IOException("Concurrent change: "+key);
     File.Replace(temp(key),path,temp(key)+".old");
    }else File.Move(temp(key),path);
    done.Push(key);
   }
  }catch{
   foreach(var key in done){
    var path=Resolve(key);
    if(Digest(File.ReadAllBytes(path))!=Digest(files[key]))continue;
    if(baseline.ContainsKey(key))File.Replace(temp(key)+".old",path,null);
    else File.Delete(path);
   }
   throw;
  }finally{
   if(File.Exists(Resolve(journal)))File.Delete(Resolve(journal));
   foreach(var key in pending)if(File.Exists(temp(key)))File.Delete(temp(key));
  }
  foreach(var key in done){
   var backup=temp(key)+".old";
   if(File.Exists(backup)&&Digest(File.ReadAllBytes(backup))==baseline[key])File.Delete(backup);
  }
  // A cleared region must be reusable after reopening. Archive only unchanged,
  // previously tracked chunk files after the manifest transaction commits.
  // Files that came from disk and left through undo stay where they are.
  var stay=new HashSet<string>(this.files.Where(f=>arrived.Contains(f.Key)&&!staging.ContainsKey(f.Key)).Select(f=>f.Value),StringComparer.OrdinalIgnoreCase);
  Retire(baseline.Keys.Where(k=>(archive!=null&&k!=manifest&&k!=settings||k.StartsWith("Scenes/",StringComparison.Ordinal)&&(k.Contains("/Chunks/")||readable&&k.EndsWith(".scene"))||readable&&(k.StartsWith("Assets/",StringComparison.Ordinal)||k.StartsWith("Settings/Animations/",StringComparison.Ordinal)))&&!files.ContainsKey(k)&&!stay.Contains(k)).ToArray(),archive??"Library/Retired/"+prefix);
  Epoch++;baseline.Clear();times.Clear();
  foreach(var pair in files){baseline.Add(pair.Key,Digest(pair.Value));times.Add(pair.Key,Stamp(Resolve(pair.Key)));}
  if(!readable)return;
  this.files=staging;arrived.RemoveWhere(id=>!staging.ContainsKey(id));texts.Clear();foreach(var s in project.Sources)texts[s.Id]=s.Text;
  SweepFolders(project,archive!=null);
 }
}
