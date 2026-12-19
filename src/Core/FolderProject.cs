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
public sealed class FolderProject {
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
   output.Add(key,utf8.GetBytes(node.OuterXml));node.RemoveAll();node.SetAttribute("file",key);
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
   var key="Assets/"+(Value(asset,"Audio")=="true"?"Audio":"Sprites")+"/"+Key(id)+"/"+Leaf(Value(asset,"Name"));
   if(writing)output.Add(key,model.Assets[ids.Count].Data);
   else{
    var data=doc.CreateElement("Data");data.InnerText=Convert.ToBase64String(input.Read(key));asset.AppendChild(data);
   }
   ids.Add(id);
  }
  foreach(XmlElement source in top.SelectNodes("Sources/Source")){
   string name=Leaf(Value(source,"Name"));if(!name.EndsWith(".cs",StringComparison.OrdinalIgnoreCase))name+=".cs";
   var key="Assets/Scripts/"+Key(Value(source,"Id"))+"/"+name;
   if(writing){output.Add(key,utf8.GetBytes(Value(source,"Text")));source.RemoveChild(source["Text"]);}
   else{
    var text=doc.CreateElement("Text");text.InnerText=utf8.GetString(input.Read(key)).TrimStart('\uFEFF');source.AppendChild(text);
   }
  }
  if(writing)References(doc,ids,true,output,input);
  foreach(string group in new[]{"Scenes","Prefabs","Palette"}){
   var nodes=top.SelectNodes(group+"/*").Cast<XmlElement>().ToArray();
   foreach(var node in nodes){
    string field=group=="Scenes"?"SceneId":group=="Prefabs"?"Id":"MaterialId";
    var id=writing?Value(node,field):node.GetAttribute("ref");
    var key=(group=="Palette"?"Assets/Materials":group)+"/"+Key(id)+".xml";
    if(!writing){
     var stored=Parse(input.Read(key)).DocumentElement;
     if(stored.Name!=node.Name||Value(stored,field)!=id)throw new InvalidDataException("Identity mismatch: "+key);
     node.ParentNode.ReplaceChild(doc.ImportNode(stored,true),node);
    }else{Exchange(node,key,true,output,input);node.SetAttribute("ref",id);}
   }
  }
  if(!writing)References(doc,ids,false,output,input);
 }
 static void References(XmlDocument doc,List<string> ids,bool writing,Dictionary<string,byte[]> output,FolderProject input){
  foreach(XmlElement font in doc.SelectNodes("/Project/Scenes/Scene/Canvas/FontData")){
   string key="Assets/Fonts/"+Key(Value(font.ParentNode.ParentNode,"SceneId"))+".ttf";
   if(writing){output.Add(key,Convert.FromBase64String(font.InnerText));font.InnerText="";font.SetAttribute("file",key);}
   else{font.RemoveAll();font.InnerText=Convert.ToBase64String(input.Read(key));}
  }
  foreach(XmlElement node in doc.SelectNodes("/Project/Scenes/Scene/Items/Item|/Project/Prefabs/Prefab/Blueprint")){
   foreach(var field in new[]{"Art","Sound"}){
    var value=Value(node,field);
    if(field=="Sound"&&value=="-1")continue;
    if(writing)node[field].InnerText=ids[int.Parse(value)];
    else{
     int slot=ids.IndexOf(value);if(slot<0)throw new InvalidDataException("Unknown asset: "+value);
     node[field].InnerText=slot.ToString();
    }
   }
   var clips=node["Clips"];
   if(clips!=null&&(writing?clips.HasChildNodes:clips.HasAttribute("file"))){
    var owner=node.ParentNode.ParentNode;
    var scope=node.Name=="Blueprint"?"Prefab-"+Key(Value(node.ParentNode,"Id")):Key(Value(owner,"SceneId"));
    Exchange(clips,"Assets/Animations/"+Digest(utf8.GetBytes(scope+Key(Value(node,"Id")))).Substring(0,32)+".xml",writing,output,input);
   }
  }
 }
 public static FolderProject Open(string file,out Project project){return OpenForPlay(file,out project,0);}
 internal static FolderProject OpenForPlay(string file,out Project project,int megabytes){
  var folder=new FolderProject(file);
  var header=Parse(folder.Read(folder.manifest)).DocumentElement;
  if(header.Name!=marker||header.GetAttribute("format")!="1")throw new InvalidDataException("Unsupported folder format.");
  var doc=Parse(folder.Read(settings));Split(doc,null,folder,null);
  using(var memory=new MemoryStream(utf8.GetBytes(doc.OuterXml)))project=Project.Deserialize(memory);
  if(megabytes>0)project.StreamImages(megabytes);else project.DecodeAll();
  try{if(folder.Changed(false))throw new IOException("Project changed during import.");}
  catch{project.Release();throw;}
  return folder;
 }
 public static FolderProject Create(string file,Project project){
  var folder=new FolderProject(file);
  if(Directory.Exists(folder.root)&&Directory.EnumerateFileSystemEntries(folder.root).Any())throw new IOException("Choose a new or empty project directory.");
  Directory.CreateDirectory(folder.root);
  foreach(var dir in new[]{"Assets/Sprites","Assets/Audio","Assets/Scripts","Assets/Animations","Assets/Materials","Assets/Fonts","Scenes","Prefabs","Settings","Library","Build"})
   Directory.CreateDirectory(folder.Resolve(dir));
  using(var stream=new FileStream(folder.Resolve(".gitignore"),FileMode.CreateNew))using(var writer=new StreamWriter(stream))writer.Write("/Library/\n/Build/\n*.asteria-tmp\n");
  folder.Save(project);return folder;
 }
 public void Save(Project project){
  project.Check();
  var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
  XmlDocument doc;
  using(var stream=new MemoryStream()){
   Project.Codec.Serialize(stream,project.Headers());doc=Parse(stream.ToArray());
  }
  Split(doc,files,null,project);
  files.Add(settings,utf8.GetBytes(doc.DocumentElement.OuterXml));
  files.Add(manifest,utf8.GetBytes("<AsteriaFolder format=\"1\" settings=\"Settings/Project.xml\" />"));
  if(Changed(true))throw new IOException("External edits detected. Save a copy in a new folder.");
  // Stage changed files beside their destinations, commit settings last and roll back on failure.
  var pending=new List<string>();var done=new Stack<string>();
  Directory.CreateDirectory(Resolve("Library"));
  string prefix=Guid.NewGuid().ToString("N").Substring(0,12);
  Func<string,string> temp=k=>Resolve("Library/"+prefix+Digest(utf8.GetBytes(k)).Substring(0,12)+".asteria-tmp");
  try{
   foreach(var key in files.Keys.OrderBy(k=>k==manifest?2:k==settings?1:0)){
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
   foreach(var key in pending)if(File.Exists(temp(key)))File.Delete(temp(key));
  }
  foreach(var key in done){
   var backup=temp(key)+".old";
   if(File.Exists(backup)&&Digest(File.ReadAllBytes(backup))==baseline[key])File.Delete(backup);
  }
  baseline.Clear();times.Clear();
  foreach(var pair in files){baseline.Add(pair.Key,Digest(pair.Value));times.Add(pair.Key,Stamp(Resolve(pair.Key)));}
 }
}
