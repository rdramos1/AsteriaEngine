using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

// Copy, paste and send between explorers, projects and open editors.
partial class Studio {
 const string PackFormat="AsteriaPack";
 static IDataObject testClipboard;
 string[] cutPaths;string cutPack;Prefab copiedPartOwner;Item copiedPartItem;ObjectPart copiedPart;
 static string ShareRoot{get{return testing?Path.Combine(evidenceDir,"share"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","Share");}}
 static string OpenRoot{get{return Path.Combine(ShareRoot,"Open");}}
 static int ProcessNumber{get{return Process.GetCurrentProcess().Id;}}
 static IDataObject Clip(){if(testing)return testClipboard;try{return Clipboard.GetDataObject();}catch(System.Runtime.InteropServices.ExternalException){return null;}}
 static void SetClip(DataObject data){if(testing)testClipboard=data;else Clipboard.SetDataObject(data,true,5,60);}
 static string PackFile(){
  var data=Clip();if(data==null||!data.GetDataPresent(PackFormat))return null;
  // Raw bytes, so any running copy of the editor can read them.
  var raw=data.GetData(PackFormat) as MemoryStream;if(raw==null)return null;
  var file=System.Text.Encoding.UTF8.GetString(raw.ToArray()).TrimEnd('\0');
  try{return Path.GetDirectoryName(file)==ShareRoot&&File.Exists(file)?file:null;}catch(ArgumentException){return null;}
 }
 static void MarkPack(DataObject data,string file){data.SetData(PackFormat,false,new MemoryStream(System.Text.Encoding.UTF8.GetBytes(file)));}
 static bool HasPack(){return PackFile()!=null;}
 static int PackToken(){var f=PackFile();return f==null?0:Path.GetFileName(f).GetHashCode();}
 static bool HasFiles(){var data=Clip();return data!=null&&data.GetDataPresent(DataFormats.FileDrop);}
 string WritePack(Project pack){
  Directory.CreateDirectory(ShareRoot);
  // Old copies are only temporary files.
  foreach(var old in Directory.GetFileSystemEntries(ShareRoot,"copy-*"))try{if(File.GetLastWriteTimeUtc(old)<DateTime.UtcNow.AddDays(-2)){if(Directory.Exists(old))Directory.Delete(old,true);else File.Delete(old);}}catch(IOException){}catch(UnauthorizedAccessException){}
  string file=Path.Combine(ShareRoot,"copy-"+Guid.NewGuid().ToString("N")+".ely");pack.SaveAtomic(file,null);return file;
 }
 string ProjectLabel{get{return path==null?Ui.T("Untitled"):Path.GetFileNameWithoutExtension(path);}}

 // Library --------------------------------------------------------------
 Project PackFiles(){
  var roots=p.Library().Where(selectedFiles.Contains).ToList();var folders=new List<string>();string from=browsePath;
  var dir=selectedFiles.Count==1?selectedFiles.First() as string:null;
  if(dir==null&&roots.Count==0&&tree.ContainsFocus&&browsePath!="")dir=browsePath;
  if(!String.IsNullOrEmpty(dir)){
   from=ParentBrushPath(dir);folders.AddRange(LibraryPaths().Where(f=>UnderBrushPath(f,dir)));if(!folders.Contains(dir))folders.Add(dir);
   roots.AddRange(p.Library().Where(o=>!(o is Prefab)&&UnderBrushPath(Project.DirOf(o),dir)));
  }else if(roots.Count>0&&roots.Select(Project.DirOf).Distinct().Count()==1)from=Project.DirOf(roots[0]);
  else if(roots.Count>0)from=""; // Search results keep their own folders.
  if(roots.Count==0&&folders.Count==0)return null;
  var pack=p.MakePack("library",ProjectLabel,roots.Where(o=>!(o is Prefab)||!p.IsObject((Prefab)o)),folders,new Item[0],from);
  return pack;
 }
 void CopyFiles(bool cut){
  if(run!=null)return;FlushEdit();
  var pack=PackFiles();if(pack==null){Message(BF("Select something to copy.","Selecione algo para copiar."));return;}
  string file=WritePack(pack);var data=new DataObject();MarkPack(data,file);
  // Windows Explorer and other programs receive ordinary files.
  var outside=Path.Combine(ShareRoot,"copy-"+Path.GetFileNameWithoutExtension(file).Substring(5)+"-files");var top=new HashSet<string>();
  foreach(var o in pack.Library()){
   var a=o as Asset;var s=o as Source;string id=a!=null?a.ResourceId:s!=null?s.Id:null;if(id==null||!pack.Pack.Roots.Contains(id))continue;
   string dir=Project.DirOf(o),rel=Project.JoinPath(UnderBrushPath(dir,pack.Pack.Base)||pack.Pack.Base==""?dir.Substring(pack.Pack.Base.Length).Trim('/'):"",Project.FileNameOf(o));
   try{
    string target=Path.Combine(outside,rel.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(target));
    if(a!=null)File.WriteAllBytes(target,a.Data);else File.WriteAllText(target,s.Text);top.Add(Path.Combine(outside,rel.Split('/')[0]));
   }catch(ArgumentException){}catch(IOException){}catch(NotSupportedException){}
  }
  if(top.Count>0){var list=new StringCollection();list.AddRange(top.ToArray());data.SetFileDropList(list);}
  SetClip(data);
  cutPack=cut?file:null;cutPaths=cut?selectedFiles.Select(o=>o as string??Key(o)).ToArray():null;
  int n=pack.Pack.Roots.Count;string what=n==1?BF("1 item","1 item"):n+BF(" items"," itens");
  Message(what+(cut?BF(" cut • paste in another folder"," recortado(s) • cole em outra pasta"):BF(" copied • paste here, in another Astéria or in Windows"," copiado(s) • cole aqui, em outra Astéria ou no Windows")));
 }
 static string Key(object o){var a=o as Asset;if(a!=null)return "#"+a.ResourceId;var s=o as Source;if(s!=null)return "#"+s.Id;return "#"+((Prefab)o).Id;}
 void PasteFiles(string dest){
  if(run!=null||bundle!=null)return;
  string file=PackFile();
  if(file!=null&&file==cutPack&&cutPaths!=null){
   var moved=p.Library().Where(o=>cutPaths.Contains(Key(o))).ToArray();var dirs=cutPaths.Where(c=>!c.StartsWith("#")&&LibraryPaths().Contains(c)).ToArray();cutPack=null;cutPaths=null;
   if(moved.Length+dirs.Length==0){PastePack(dest,SelectedObjectFolder());return;}
   if(moved.Length>0)MoveSelection(moved,dest);
   foreach(var dir in dirs){string to=JoinBrushPath(dest,dir.Split('/').Last());if(!UnderBrushPath(dest,dir)&&to!=dir)ChangeBrushFolder(dir,to);}
   return;
  }
  if(file!=null){PastePack(dest,SelectedObjectFolder());return;}
  var data=Clip();
  if(HasFiles()){ImportBatch((string[])data.GetData(DataFormats.FileDrop),dest);return;}
  Message(BF("Nothing to paste.","Nada para colar."));
 }
 void DuplicateFiles(){
  if(run!=null)return;FlushEdit();var pack=PackFiles();if(pack==null)return;
  var file=WritePack(pack);try{OpenPack(file,pack.Pack.Base,"",BF("Duplicate","Duplicar"));}finally{File.Delete(file);}
 }
 void FileCopyActions(ContextMenuStrip menu,Func<string> dest,bool selected){
  Func<bool> any=()=>run==null&&bundle==null&&selectedFiles.Any(o=>!(o is string)||(string)o!="");
  if(selected){
   Command(menu,BF("Copy","Copiar"),()=>CopyFiles(false),"Ctrl+C",any);
   Command(menu,BF("Cut","Recortar"),()=>CopyFiles(true),"Ctrl+X",any);
  }
  Command(menu,BF("Paste","Colar"),()=>PasteFiles(dest()),"Ctrl+V",()=>run==null&&bundle==null&&(HasPack()||HasFiles()));
  if(selected){Command(menu,Ui.T("Duplicate"),DuplicateFiles,"Ctrl+D",any);SendMenu(menu.Items,menu,PackFiles,any);}
  Command(menu,BF("Show in Windows Explorer","Mostrar no Explorador do Windows"),()=>ShowOnDisk(selected&&selectedFiles.Count>0?selectedFiles.First():(object)dest()),"",()=>folder!=null&&folder.UsesLibraryPaths);
 }
 void ShowOnDisk(object target){
  if(folder==null)return;string file=null,dir=target as string;
  var a=target as Asset;var s=target as Source;if(a!=null)file=folder.FileOf(a.ResourceId);if(s!=null)file=folder.FileOf(s.Id);
  if(file!=null&&File.Exists(file)){Process.Start("explorer.exe","/select,\""+file+"\"");return;}
  if(dir==null)dir=target==null?null:Project.DirOf(target);
  string place=dir==null?Path.GetDirectoryName(folder.FileName):folder.DirectoryOf(dir);
  if(!Directory.Exists(place)){Message(BF("Save the project to create this folder on disk.","Salve o projeto para criar esta pasta no disco."));return;}
  Process.Start("explorer.exe","\""+place+"\"");
 }

 // Objects --------------------------------------------------------------
 Project PackObjects(object tag){
  var model=ModelOf(tag);var dir=tag as string;
  if(model!=null)return p.MakePack("objects",ProjectLabel,new object[]{model},new string[0],new Item[0],model.Group??"");
  if(String.IsNullOrEmpty(dir))return null;
  return p.MakePack("objects",ProjectLabel,p.Prefabs.Where(m=>p.IsObject(m)&&UnderBrushPath(m.Group??"",dir)),ObjectFolders().Where(f=>UnderBrushPath(f,dir)),new Item[0],ParentBrushPath(dir));
 }
 static bool CanCopyPart(ObjectPart part){return part!=null&&new[]{"content","animation","collider","body","script"}.Contains(part.Kind);}
 void CopyNode(object tag,bool cut){
  if(run!=null||tag==null)return;var part=tag as ObjectPart;
  if(part!=null){
   if(!CanCopyPart(part)){Message(BF("This component cannot be copied alone. Copy the object.","Este componente não dá para copiar sozinho. Copie o objeto."));return;}
   copiedPart=part;copiedPartItem=part.Model.Blueprint.Copy();copiedPartOwner=part.Model;SetClip(new DataObject(DataFormats.UnicodeText,PartName(part.Kind)));
   Message(PartName(part.Kind)+BF(" copied • select another object and paste"," copiado • selecione outro objeto e cole"));return;
  }
  FlushEdit();var pack=PackObjects(tag);if(pack==null)return;copiedPart=null;
  string file=WritePack(pack);var data=new DataObject();MarkPack(data,file);SetClip(data);
  cutPack=cut?file:null;cutPaths=cut?new[]{tag as string!=null?"@"+tag:Key(tag)}:null;
  Message((tag is string?((string)tag).Split('/').Last():((Prefab)tag).Name)+(cut?BF(" cut"," recortado"):BF(" copied • paste here or in another Astéria"," copiado • cole aqui ou em outra Astéria")));
 }
 void PasteNode(object tag){
  if(run!=null||bundle!=null)return;var target=ModelOf(tag);string group=target!=null?target.Group??"":tag as string??"";
  if(copiedPart!=null&&!HasPack()){if(target!=null)PastePart(target);else Message(BF("Select an object to receive the component.","Selecione o objeto que vai receber o componente."));return;}
  string file=PackFile();
  if(file!=null&&file==cutPack&&cutPaths!=null){
   string what=cutPaths[0];cutPack=null;cutPaths=null;
   if(what.StartsWith("@")){string dir=what.Substring(1),to=JoinBrushPath(group,dir.Split('/').Last());if(to!=dir&&!UnderBrushPath(group,dir)){if(ObjectFolders().Contains(to))throw new Exception(Ui.T("Folder already exists."));MoveObjectFolder(dir,to);}return;}
   var model=p.Prefabs.Find(m=>Key(m)==what);if(model!=null){MoveObject(model,group);return;}
  }
  if(file!=null){PastePack(browsePath,group);return;}
  if(HasFiles()&&target!=null){var items=ImportBatch((string[])Clip().GetData(DataFormats.FileDrop),browsePath);if(items.Length>0)DropIntoObject(target,items);return;}
  Message(BF("Nothing to paste.","Nada para colar."));
 }
 void PastePart(Prefab target){
  var from=copiedPartItem;var d=target.Blueprint.Copy();string id=copiedPart.Id;
  Func<string,bool> here=asset=>p.Assets.Any(a=>a.ResourceId==asset);
  switch(copiedPart.Kind){
   case "content":
    var sprite=from.Sprites.Find(s=>s.Id==id);if(sprite==null||!here(sprite.Frame.AssetId))throw new InvalidOperationException(Ui.T("Missing copied resource"));
    sprite=sprite.Copy();sprite.Id=Guid.NewGuid().ToString("N");sprite.Name=UniqueText(sprite.Name,d.Sprites.Select(s=>s.Name));if(sprite.Animation!=null&&!d.Clips.Any(c=>c.Name==sprite.Animation))sprite.Animation="";
    d.Sprites.Add(sprite);if(d.Sprites.Count==1)FitToContents(d);id=sprite.Id;break;
   case "animation":
    var clip=from.Clips.Find(c=>c.Name==id);if(clip==null||clip.Frames.Any(f=>!here(f.AssetId)))throw new InvalidOperationException(Ui.T("Missing copied resource"));
    clip=clip.Copy();clip.Name=UniqueText(clip.Name,d.Clips.Select(c=>c.Name));d.Clips.Add(clip);id=clip.Name;break;
   case "collider":d.Collidable=from.Collidable;d.IsTrigger=from.IsTrigger;d.ColliderWidth=from.ColliderWidth;d.ColliderHeight=from.ColliderHeight;d.OffsetX=from.OffsetX;d.OffsetY=from.OffsetY;d.Body.Shape=from.Body.Shape;break;
   case "body":var shape=d.Body.Shape;d.Body=from.Body.Copy();d.Body.Shape=shape;break;
   case "script":
    var link=from.Components.Find(c=>c.Id==id);if(link==null||Lookup(id)==null)throw new InvalidOperationException(Ui.T("Missing copied resource"));
    d.Components.RemoveAll(c=>c.Id==id);d.Components.Add(link.Copy());break;
  }
  CommitObject(target,d,null,null,copiedPart.Kind,id==""?null:id);
 }
 void CopyEntries(ToolStripItemCollection items,object tag){
  bool any=tag is Prefab||!String.IsNullOrEmpty(tag as string);
  if(any){Entry(items,BF("Copy","Copiar"),()=>CopyNode(tag,false)).ShortcutKeyDisplayString="Ctrl+C";Entry(items,BF("Cut","Recortar"),()=>CopyNode(tag,true)).ShortcutKeyDisplayString="Ctrl+X";}
  Entry(items,(tag is Prefab&&copiedPart!=null&&!HasPack()?BF("Paste component","Colar componente"):BF("Paste","Colar")),()=>PasteNode(tag),HasPack()||tag is Prefab&&(copiedPart!=null||HasFiles())).ShortcutKeyDisplayString="Ctrl+V";
  if(any)FillSend(Branch(items,BF("Send to open editor","Enviar para outro editor aberto")).DropDownItems,()=>PackObjects(tag));
 }

 // Scene ----------------------------------------------------------------
 int ShareItems(Item[] set){
  try{var file=WritePack(p.MakePack("items",ProjectLabel,new object[0],new string[0],set,""));var data=new DataObject();MarkPack(data,file);SetClip(data);return PackToken();}
  catch(IOException){return 0;}catch(UnauthorizedAccessException){return 0;}catch(System.Runtime.InteropServices.ExternalException){return 0;}
 }

 // Receiving ------------------------------------------------------------
 void PastePack(string dest,string group){string file=PackFile();if(file!=null)OpenPack(file,dest,group,BF("Paste","Colar"));}
 void OpenPack(string file,string dest,string group,string title){
  if(run!=null||bundle!=null)return;
  var pack=Project.Load(file);var used=new HashSet<Asset>();PackResult result;string origin=pack.Pack==null?"":pack.Pack.Origin,kind=pack.Pack==null?"":pack.Pack.Kind;
  try{
   ExitPaint();FlushEdit();BeginBatch(title);
   try{
    result=p.Unpack(pack,dest??"",group??"");used.UnionWith(p.Assets);
    if(result.Items.Count>0){
     var at=InsertionPoint();var tops=result.Items.Where(o=>String.IsNullOrEmpty(o.ParentId)).ToArray();int cx=(tops.Min(o=>o.X)+tops.Max(o=>o.X))/2,cy=(tops.Min(o=>o.Y)+tops.Max(o=>o.Y))/2;
     Item.BindHierarchy(result.Items);foreach(var o in tops)o.SetWorld(o.X-cx+at.X,o.Y-cy+at.Y);scene.Items.AddRange(result.Items);
    }
    p.Check();
    RefreshMedia(result.Files.FirstOrDefault()??(object)(LibraryPaths().Contains(dest??"")?dest:""));
    FillBrushes(Math.Max(0,Math.Min(presets.SelectedIndex,p.SceneBrushes.Count-1)),0);RebuildObjectTree();
    if(result.Items.Count>0){RefreshScene(result.Items.Last());SetGroup(result.Items.Where(o=>o.Parent==null));}
    Changed();
   }catch{
    // Nothing half pasted stays in the project.
    batch=0;unfinished=false;changeName=null;used.UnionWith(pack.Assets);historyJump=true;
    try{SetProject(history.Current.Restore(true),path);dirty=history.Dirty;Caption();}finally{historyJump=false;}
    throw;
   }finally{EndBatch();}
  }finally{foreach(var a in pack.Assets)if(!used.Contains(a)&&a.decodedImage!=null)a.decodedImage.Dispose();}
  if(kind=="library"&&result.Files.Count>0){selectedFiles.Clear();selectedFiles.UnionWith(result.Files);RefreshSelection();}
  if(result.Objects.Count>0){RevealObject(result.Objects[0]);if(!testing)objectTree.Focus();}else if(kind=="library"&&!testing)cards.Focus();
  int n=result.Files.Count+result.Objects.Count+result.Items.Count;
  Message(n+BF(" pasted"," colado(s)")+(result.Extras>0?BF(" • came along: "," • vieram junto: ")+result.Extras:"")+(origin!=""&&origin!=ProjectLabel?BF(" • from "," • de ")+origin:""));
 }

 // Other open editors ---------------------------------------------------
 sealed class OpenEditor {internal int Id;internal string Name,Folder;}
 readonly Timer mailTimer=new Timer{Interval=900};string announced;
 static string MailBox(int id){return Path.Combine(OpenRoot,id+".inbox");}
 void InitShare(){
  if(bundle!=null)return;
  mailTimer.Tick+=delegate{try{Announce();ReadMail();}catch(IOException){}catch(UnauthorizedAccessException){}};
  if(!testing)mailTimer.Start();
  cards.MouseDown+=delegate{if(run==null&&!cards.ContainsFocus)cards.Focus();};
  FormClosed+=delegate{mailTimer.Dispose();try{File.Delete(Path.Combine(OpenRoot,ProcessNumber+".txt"));if(Directory.Exists(MailBox(ProcessNumber)))Directory.Delete(MailBox(ProcessNumber),true);}catch(IOException){}catch(UnauthorizedAccessException){}};
 }
 // Tells the other windows that this one is open and which project it has.
 void Announce(){
  if(p==null)return;string text=ProjectLabel+"\n"+(path==null?"":Path.GetDirectoryName(path));string file=Path.Combine(OpenRoot,ProcessNumber+".txt");
  if(text==announced&&File.Exists(file)){if(DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromSeconds(3))File.SetLastWriteTimeUtc(file,DateTime.UtcNow);return;}Directory.CreateDirectory(OpenRoot);File.WriteAllText(file,text);announced=text;
 }
 static List<OpenEditor> Editors(){
  var list=new List<OpenEditor>();if(!Directory.Exists(OpenRoot))return list;
  foreach(var file in Directory.GetFiles(OpenRoot,"*.txt")){
   int id;if(!Int32.TryParse(Path.GetFileNameWithoutExtension(file),out id)||id==ProcessNumber)continue;
   try{
    // Each window renews its file every few seconds. A crashed one stops doing it.
    if(DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromSeconds(12)){File.Delete(file);continue;}
    var lines=File.ReadAllLines(file);list.Add(new OpenEditor{Id=id,Name=lines.Length>0?lines[0]:"?",Folder=lines.Length>1?lines[1]:""});
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return list;
 }
 void Send(OpenEditor target,Func<Project> make){
  if(run!=null)return;FlushEdit();var pack=make();if(pack==null){Message(BF("Select something to send.","Selecione algo para enviar."));return;}
  Directory.CreateDirectory(MailBox(target.Id));pack.SaveAtomic(Path.Combine(MailBox(target.Id),DateTime.UtcNow.Ticks+".ely"),null);
  Message(BF("Sent to ","Enviado para ")+target.Name);
 }
 void ReadMail(){
  string box=MailBox(ProcessNumber);
  if(!Directory.Exists(box)||run!=null||busy||drag||stroking||regionActive||boxActive||moving!=null||origin!=null||rotating||!testing&&(!Enabled||Application.OpenForms.Cast<Form>().Any(f=>f.Modal)||inputs.Any(i=>i.Focused)))return;
  foreach(var file in Directory.GetFiles(box,"*.ely").OrderBy(f=>f)){
   try{OpenPack(file,browsePath,"",BF("Received from another editor","Recebido de outro editor"));}
   catch(Exception e){Message(BF("Could not receive: ","Não consegui receber: ")+e.GetBaseException().Message);}
   finally{File.Delete(file);}
  }
 }
 void FillSend(ToolStripItemCollection items,Func<Project> make){
  var others=Editors();
  if(others.Count==0){Entry(items,BF("No other Astéria is open","Nenhuma outra Astéria aberta"),null,false);return;}
  foreach(var other in others){
   var target=other;bool twin=others.Count(o=>o.Name==other.Name)>1;
   Entry(items,other.Name+(other.Folder!=""&&(twin||other.Name==ProjectLabel)?"   ("+other.Folder+")":""),()=>Send(target,make));
  }
 }
 void SendMenu(ToolStripItemCollection items,ContextMenuStrip menu,Func<Project> make,Func<bool> can){
  var branch=Branch(items,BF("Send to open editor","Enviar para outro editor aberto"));FillSendLater(branch,make);
  menu.Opening+=delegate{branch.Enabled=can();branch.DropDownItems.Clear();FillSend(branch.DropDownItems,make);};
 }
 void FillSendLater(ToolStripMenuItem branch,Func<Project> make){Entry(branch.DropDownItems,"…",null,false);}

 // Project folder -------------------------------------------------------
 void TellFiles(IEnumerable<string> notes){
  var list=notes.ToArray();Func<char,int> count=c=>list.Count(n=>n[0]==c);var parts=new List<string>();
  if(count('+')>0)parts.Add(count('+')+BF(" new"," novo(s)"));if(count('>')>0)parts.Add(count('>')+BF(" moved"," movido(s)"));if(count('-')>0)parts.Add(count('-')+BF(" missing"," sumido(s)"));
  if(count('=')>0)Message(BF("The last save was interrupted. It was finished now.","O último salvamento foi interrompido. Terminei ele agora."));
  if(parts.Count>0)Message(BF("Project folder: ","Pasta do projeto: ")+String.Join(", ",parts));
  foreach(var n in list.Where(n=>n[0]=='!').Take(5))Message(BF("Skipped ","Ignorado ")+n.Substring(2));
 }
 // Brings what changed in Windows into the open project without losing unsaved work.
 void SyncFolder(bool saving){
  if(folder==null||gitBusy||!folder.UsesLibraryPaths||run!=null||bundle!=null||stroking||regionActive||batch>0)return;
  folder.Immediate=testing||saving;var changes=folder.Look(p,history.CanRedo);if(changes.Empty)return;
  FlushEdit();bool clean=!dirty;object keep=selectedFiles.Count==1&&!(selectedFiles.First() is string)?selectedFiles.First():null;string place=browsePath;
  StopAudio();preview.Image=thumb.Image=null;
  BeginBatch(BF("Project folder","Pasta do projeto"));
  try{
   folder.Apply(p,changes,history.Swap);
   RefreshMedia(keep!=null&&p.Library().Contains(keep)?keep:LibraryPaths().Contains(place)?place:"");RebuildObjectTree();
  }finally{EndBatch();}
  if(clean&&!changes.Structure){history.Clean();dirty=false;Caption();}
  var text=new List<string>();
  if(changes.Added.Count>0)text.Add(changes.Added.Count+BF(" new"," novo(s)"));if(changes.Updated>0)text.Add(changes.Updated+BF(" updated"," atualizado(s)"));if(changes.Moved.Count>0)text.Add(changes.Moved.Count+BF(" moved"," movido(s)"));
  if(changes.Removed>0)text.Add(changes.Removed+BF(" removed"," removido(s)"));if(changes.Kept>0)text.Add(changes.Kept+BF(" still in use, kept in the project"," ainda em uso, mantido(s) no projeto"));
  if(changes.NewFolders.Count+changes.OldFolders.Count>0&&text.Count==0)text.Add(BF("folders updated","pastas atualizadas"));
  if(text.Count>0)Message(BF("Project folder: ","Pasta do projeto: ")+String.Join(", ",text));
  foreach(var n in changes.Notes.Take(5))Message(n.Contains(": ")?BF("Skipped ","Ignorado ")+n.Substring(2):BF("Changed here and on disk, nothing was replaced: ","Mudou aqui e no disco, nada foi trocado: ")+n.Substring(2));
 }
 void OrganizeFolders(bool opening){
  if(folder==null||folder.UsesLibraryPaths||run!=null)return;
  var text=BF("This project still keeps each file in a coded folder. Organize it now, with the same folders you see in the Library?\n\nImages, sounds and scripts go to Assets with their own names. Links do not change. The old layout is kept inside the project, in the Library folder.",
   "Este projeto ainda guarda cada arquivo numa pasta com código. Quer organizar agora, com as mesmas pastas que você vê na Biblioteca?\n\nImagens, sons e scripts vão para Assets com o nome deles. Nenhuma ligação muda. A organização antiga fica guardada dentro do projeto, na pasta Library.");
  if(!testing&&MessageBox.Show(this,text,BF("Project folders","Pastas do projeto"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes){if(opening)Message(BF("You can do it later in File → Organize project folders.","Dá para fazer depois em Arquivo → Organizar as pastas do projeto."));return;}
  FlushEdit();Cursor=Cursors.WaitCursor;string box;
  try{box=folder.Reorganize(p);}finally{Cursor=Cursors.Default;}
  diskVersion=VersionOf(path);RefreshTree("");if(unfinished||history.Current!=null)Track(BF("Organize folders","Organizar pastas"));history.Clean();dirty=false;queued=null;if(recovery!=null)recovery.Discard();Caption();ShowHistory();RebuildObjectTree();
  Message(BF("Folders organized. Old layout kept in ","Pastas organizadas. A organização antiga ficou em ")+box);
 }
}
