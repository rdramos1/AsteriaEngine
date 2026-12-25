using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using System.Threading;
using System.Security.Cryptography;

// Legacy XML compatibility. Asset bytes stay immutable during editing.
// Reimport replaces the entire array.
public partial class Asset {
 // kept: the picture still belongs to the open project. lent: who has the picture now.
 internal bool kept;internal Asset lent;
 internal Asset Header(){
  var h=(Asset)MemberwiseClone();
  h.Image=null;
  h.Data=null;h.derived=null;h.lent=null;h.kept=false;
  return h;
 }
}

public partial class Project {
 internal static readonly XmlSerializer Codec=new XmlSerializer(typeof(Project));

 internal Project Headers(){
  var h=(Project)MemberwiseClone();
  h.Assets=Assets.Select(a=>a.Header()).ToList();
  return h;
 }

 internal void Release(){
  foreach(var a in Assets){
   // While both projects exist the picture may be on screen. Only the last owner disposes it.
   if(a.decodedImage!=null&&!a.kept&&(a.lent==null||a.lent.decodedImage!=a.decodedImage))a.decodedImage.Dispose();
   a.decodedImage=null;a.lent=null;a.pool=null;
  }
 }

 internal static Project Deserialize(Stream stream){
  var options=new XmlReaderSettings();
  options.DtdProcessing=DtdProcessing.Prohibit;
  options.XmlResolver=null;
  options.MaxCharactersInDocument=512L*1024*1024;
  using(var reader=XmlReader.Create(stream,options))return (Project)Codec.Deserialize(reader);
 }

 internal void Check(){
  pictureIds=Pictures();try{CheckAll();}finally{pictureIds=null;}
 }
 void CheckAll(){
  if(Active<0||Active>=Scenes.Count)throw new InvalidDataException("Start scene not found.");
  var names=new HashSet<string>();
  foreach(var s in Sources){
   if(s==null||String.IsNullOrWhiteSpace(s.Id)||!names.Add(s.Id))throw new InvalidDataException("Duplicate or missing C# identifier.");
   if(s.Text==null)s.Text="";
  }
  foreach(var a in Assets){
   if(a==null||a.Data==null||a.Data.Length==0)throw new InvalidDataException("Empty or missing asset.");
  }
  foreach(var s in Scenes){
   if(s==null||s.Width<128||s.Width>8192||s.Height<128||s.Height>8192)
    throw new InvalidDataException("Scene dimensions must be 128 to 8192 pixels.");
   if(s.InfiniteWorld)s.CheckChunks();
   foreach(var o in s.Items)CheckItem(o);
  }
  CheckExtensions();
 }

 internal void CheckItem(Item o){
  if(o==null||o.Art<0||o.Art>=Assets.Count||Assets[o.Art].Audio)throw new InvalidDataException("Missing object image.");
  if(o.Sound<-1||o.Sound>=Assets.Count||(o.Sound>=0&&!Assets[o.Sound].Audio))
   throw new InvalidDataException("Invalid sound reference in "+o.Name);
  if(o.Width<1||o.Width>8192||o.Height<1||o.Height>8192)
   throw new InvalidDataException("Invalid dimensions in "+o.Name);
  if(o.Components.Any(c=>c==null||String.IsNullOrEmpty(c.Id)))throw new InvalidDataException("Invalid component in "+o.Name);
  CheckFrames(o);CheckItemExtensions(o);
 }
 partial void CheckExtensions();
 partial void CheckItemExtensions(Item o);

 internal void DecodeAll(){
  Check();
  try{
   var grids=Grids();
   foreach(var a in Assets){
    if(!a.kept)a.Decode();
    Size grid;if(a.Audio||a.Image==null||!grids.TryGetValue(a.ResourceId,out grid)||grid.Width<=a.Image.Width&&grid.Height<=a.Image.Height)continue;
    CheckSheet(a);
   }
   foreach(var a in Assets)a.kept=false;
  }catch{
   Release();throw;
  }
 }

 public static Project Load(string file){
  Project result;
  if(FolderProject.IsFolder(file)){FolderProject.Open(file,out result);return result;}
  using(var stream=File.OpenRead(file))result=Deserialize(stream);
  result.DecodeAll();
  return result;
 }
 public void Save(string file){SaveAtomic(file,null);}
 internal void SaveAtomic(string file,string previous,Func<bool> unchanged=null){
  Check();
  if(File.Exists(file)&&String.Equals(Path.GetExtension(file),".ely",StringComparison.OrdinalIgnoreCase)&&FolderProject.IsFolder(file))throw new IOException("Use FolderProject.Save for folder projects.");
  string dest=Path.GetFullPath(file);
  string temp=Path.Combine(Path.GetDirectoryName(dest),".asteria-"+Guid.NewGuid().ToString("N")+".tmp");
  bool created=false;
  try{
   using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan)){
    created=true;
    Codec.Serialize(fs,this);
    fs.Flush(true);
   }
   if(unchanged!=null&&!unchanged())throw new IOException("Another window modified this project. Use Save As to create a new file.");
   if(File.Exists(dest))File.Replace(temp,dest,previous);
   else File.Move(temp,dest);
   created=false;
  }finally{
   if(created&&File.Exists(temp))File.Delete(temp);
  }
 }
}

// Drag operations share PNGs, WAVs and bitmaps.
sealed class EditState {
 internal readonly byte[] Xml;
 internal readonly byte[][] Media;
 internal readonly string Summary;
 readonly string[] names;
 internal readonly DateTime When=DateTime.Now;
 internal int Selection;
 // Objects and tiles of each scene. Xml has everything else.
 readonly SceneSnapshot[] places;readonly SharedParts parts;
 internal long Weight{get{return Xml.Length+(first?0:places.Sum(s=>s.Weight));}}
 readonly bool first; // Later steps share almost everything with the first one.
 internal EditState(Project p,int selection,string summary,EditState prior=null){
  Selection=selection;Summary=summary;
  Media=p.Assets.Select(a=>a.Data).ToArray();
  first=prior==null;parts=prior==null?new SharedParts():prior.parts;
  var header=p.Headers();header.Scenes=new List<Scene>();places=new SceneSnapshot[p.Scenes.Count];
  for(int i=0;i<places.Length;i++){
   var scene=p.Scenes[i];var before=prior==null?-1:i<prior.names.Length&&prior.names[i]==scene.SceneId?i:Array.IndexOf(prior.names,scene.SceneId);
   var rest=new List<Item>();places[i]=new SceneSnapshot(scene,before<0?null:prior.places[before],parts,rest);header.Scenes.Add(scene.Shell(rest));
  }
  names=p.Scenes.Select(s=>s.SceneId).ToArray();
  using(var stream=new MemoryStream()){
   using(var writer=XmlWriter.Create(stream,new XmlWriterSettings{Indent=false,Encoding=new System.Text.UTF8Encoding(false)}))Project.Codec.Serialize(writer,header);
   Xml=stream.ToArray();
  }
 }
 internal Project Restore(bool decode,Project open=null,EditState now=null){return Build(decode,true,open,now);}
 // For writing a copy to disk. Shares the stored objects, so nobody may edit it.
 internal Project ForDisk(){return Build(false,false,null,null);}
 Project Build(bool decode,bool own,Project open,EditState now){
  Project result;
  using(var stream=new MemoryStream(Xml,false))result=Project.Deserialize(stream);
  if(result.Assets.Count!=Media.Length)throw new InvalidDataException("Incomplete history inventory.");
  for(int i=0;i<Media.Length;i++)result.Assets[i].Data=Media[i];
  for(int i=0;i<places.Length;i++){
   int same=now==null||open==null||i>=now.names.Length||i>=open.Scenes.Count||now.names[i]!=names[i]||open.Scenes[i].SceneId!=names[i]?-1:i;
   places[i].Fill(result.Scenes[i],own,same<0?null:now.places[i],same<0?null:open.Scenes[i]);
  }
  // Pictures that are already open and did not change do not need to be read again.
  if(decode&&open!=null){
   if(now==null)result.Check();var ready=new Dictionary<byte[],Asset>();foreach(var a in open.Assets)if(!a.Audio&&a.Data!=null&&a.decodedImage!=null&&a.pool==null)ready[a.Data]=a;
   foreach(var a in result.Assets){Asset from;if(!a.Audio&&ready.TryGetValue(a.Data,out from)&&from.Name==a.Name&&from.Missing==a.Missing){ready.Remove(a.Data);a.derived=from.derived;a.decodedImage=from.decodedImage;from.lent=a;a.kept=true;}}
   // Every step was a working project inside the editor. With the same pictures there is nothing to check again.
   if(now!=null&&result.Assets.All(a=>a.kept||a.Audio)){foreach(var s in result.Scenes)Item.BindHierarchy(s.Items);foreach(var a in result.Assets)if(a.Audio)a.Decode();else a.kept=false;return result;}
  }
  if(decode)result.DecodeAll();
  return result;
 }
 // Art edited in another program is not an undo step: every state keeps the new file.
 internal void Swap(byte[] old,byte[] next){for(int i=0;i<Media.Length;i++)if(Media[i]==old)Media[i]=next;}
 internal bool Same(EditState other){
  return other!=null&&other.Media.SequenceEqual(Media)&&SameContent(other);
 }
 internal bool SameContent(EditState other){
  return Xml.SequenceEqual(other.Xml)&&places.Length==other.places.Length&&places.Zip(other.places,(a,b)=>a.Same(b)).All(x=>x);
 }
}

sealed class Timeline {
 readonly List<EditState> states=new List<EditState>();
 int index=-1;
 EditState saved;
 internal int Count{get{return states.Count;}}
 internal int Position{get{return index;}}
 internal EditState At(int i){return states[i];}
 internal bool IsSaved(int i){return states[i]==saved;}
 internal bool CanUndo{get{return index>0;}}
 internal bool CanRedo{get{return index+1<states.Count;}}
 internal EditState Current{get{return index<0?null:states[index];}}
 internal bool Dirty{get{return saved!=Current;}}
 internal void Swap(byte[] old,byte[] next){foreach(var s in states)s.Swap(old,next);}
 internal void Clean(){saved=Current;}
 internal void ForgetSaved(){saved=null;}
 internal void Reset(Project project,int sel){
  states.Clear();index=0;
  states.Add(new EditState(project,sel,"Open project"));
  Clean();
 }
 internal bool Record(Project project,int sel,string label){
  var next=new EditState(project,sel,label,Current);
  if(next.Same(Current))return false;
  if(CanRedo){
   if(saved!=null&&states.IndexOf(saved)>index)saved=null;
   states.RemoveRange(index+1,states.Count-index-1);
  }
  states.Add(next);index=states.Count-1;
  Trim();
  return true;
 }
 void Trim(){
  long xml=0,media=0;
  var counted=new HashSet<byte[]>();
  for(int i=index;i>=0;i--){
   xml+=states[i].Weight;
   foreach(var bytes in states[i].Media)if(counted.Add(bytes))media+=bytes.Length;
   if(i<index-1&&(index-i>=80||xml>48L*1024*1024||media>192L*1024*1024)){
    if(saved!=null&&states.IndexOf(saved)<=i)saved=null;
    states.RemoveRange(0,i+1);index-=i+1;
    break;
   }
  }
 }
 internal EditState Target(int direction){
  if(index+direction<0||index+direction>=states.Count)throw new ArgumentOutOfRangeException("direction");
  return states[index+direction];
 }
 internal void Advance(int direction){index+=direction;}
}

// One writer per document. The UI submits immutable snapshots.
// Background workers never touch WinForms controls or user bitmaps.
sealed class RecoverySession {
 readonly object gate=new object();
 internal readonly string Recent,Previous;
 EditState next;
 bool writing;
 string error;
 internal RecoverySession(string folder){
  var token=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
  Recent=Path.Combine(folder,token+".ely");
  Previous=Path.Combine(folder,token+"-previous.ely");
 }
 internal string LastError{get{lock(gate)return error;}}
 // Big projects write less often, so the copy never takes more than a small part of the time.
 TimeSpan lastCost;DateTime lastDone;
 internal bool Rested{get{lock(gate)return !writing&&DateTime.UtcNow-lastDone>=TimeSpan.FromSeconds(Math.Min(300,lastCost.TotalSeconds*15));}}
 internal bool Busy{get{lock(gate)return writing;}}
 internal void Queue(EditState state){
  lock(gate){
   next=state;
   if(writing)return;
   writing=true;
   ThreadPool.QueueUserWorkItem(SaveLoop);
  }
 }
 void SaveLoop(object simulated){
  Thread.CurrentThread.Priority=ThreadPriority.BelowNormal;try{SaveAll();}finally{Thread.CurrentThread.Priority=ThreadPriority.Normal;}
 }
 void SaveAll(){
  for(;;){
   EditState work;
   lock(gate){
    work=next;next=null;
    if(work==null){writing=false;Monitor.PulseAll(gate);return;}
   }
   string failure=null;
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(Recent));
    var spent=System.Diagnostics.Stopwatch.StartNew();
    work.ForDisk().SaveAtomic(Recent,Previous);
    lock(gate){lastCost=spent.Elapsed;lastDone=DateTime.UtcNow;}
   }catch(Exception e){failure=e.GetBaseException().Message;}
   lock(gate)error=failure;
  }
 }
 internal void Join(){lock(gate)while(writing)Monitor.Wait(gate);}
 internal void Discard(){
  Join();
  foreach(var own in new[]{Recent,Previous}){
   try{if(File.Exists(own))File.Delete(own);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
