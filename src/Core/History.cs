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
 internal Asset Header(){
  var h=(Asset)MemberwiseClone();
  h.Image=null;
  h.Data=null;h.derived=null;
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
   if(a.decodedImage!=null)a.decodedImage.Dispose();
   a.decodedImage=null;a.pool=null;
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
   foreach(var a in Assets){a.Decode();CheckSheet(a);}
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
 internal readonly DateTime When=DateTime.Now;
 internal int Selection;
 internal EditState(Project p,int selection,string summary){
  Selection=selection;Summary=summary;
  Media=p.Assets.Select(a=>a.Data).ToArray();
  using(var stream=new MemoryStream()){
   using(var writer=XmlWriter.Create(stream,new XmlWriterSettings{Indent=false,Encoding=new System.Text.UTF8Encoding(false)}))Project.Codec.Serialize(writer,p.Headers());
   Xml=stream.ToArray();
  }
 }
 internal Project Restore(bool decode){
  Project result;
  using(var stream=new MemoryStream(Xml,false))result=Project.Deserialize(stream);
  if(result.Assets.Count!=Media.Length)throw new InvalidDataException("Incomplete history inventory.");
  for(int i=0;i<Media.Length;i++)result.Assets[i].Data=Media[i];
  if(decode)result.DecodeAll();
  return result;
 }
 // Art edited in another program is not an undo step: every state keeps the new file.
 internal void Swap(byte[] old,byte[] next){for(int i=0;i<Media.Length;i++)if(Media[i]==old)Media[i]=next;}
 internal bool Same(EditState other){
  return other!=null&&other.Media.SequenceEqual(Media)&&Xml.SequenceEqual(other.Xml);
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
  var next=new EditState(project,sel,label);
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
   xml+=states[i].Xml.Length;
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
  for(;;){
   EditState work;
   lock(gate){
    work=next;next=null;
    if(work==null){writing=false;Monitor.PulseAll(gate);return;}
   }
   string failure=null;
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(Recent));
    work.Restore(false).SaveAtomic(Recent,Previous);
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
