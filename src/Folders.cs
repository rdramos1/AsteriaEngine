using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Xml;

partial class Studio {
 FolderProject folder;
 readonly Timer folderTimer=new Timer{Interval=1500};
 bool conflictShown;
 void InitFolders(){
  folderTimer.Tick+=(s,e)=>{
   if(folder==null||gitBusy||moving!=null||run!=null||busy||drag||origin!=null||rotating||!Enabled||Application.OpenForms.Count>1||inputs.Any(i=>i.Focused))return;
   var watched=folder;if(folder.UsesLibraryPaths&&!folder.Glance())return;
   try{SyncFolder(false);RefreshExternal();watched.Settled();}catch(Exception ex){if(!conflictShown)Message(Ui.T("External reload failed")+" • "+ex.GetBaseException().Message);conflictShown=true;}
  };
  if(!testing&&bundle==null)folderTimer.Start();
  FormClosed+=(s,e)=>folderTimer.Dispose();
 }
 void OpenArgument(string file){
  string full=Path.GetFullPath(file);
  if(!String.Equals(Path.GetExtension(full),".ely",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Expected an .ely project.");
  OpenDocument(full);
 }
 void OpenDocument(string file){
  Project next;FolderProject storage=null;
  if(FolderProject.IsFolder(file))storage=FolderProject.Open(file,out next);
  else next=Project.Load(file);
  SetProject(next,file);folder=storage;conflictShown=false;
  if(folder!=null&&folder.Notes.Count>0){TellFiles(folder.Notes);folder.Notes.Clear();}
  if(folder!=null&&!folder.UsesLibraryPaths&&!testing&&bundle==null)OrganizeFolders(true);
  gitBehind=0;gitWait=3;gitStale=true;ShowGit();if(IsHandleCreated&&!testing)BeginInvoke(new Action(OfferUpdate));
 }
 void SaveFolderCopy(){
  using(var dialog=new FolderBrowserDialog{Description=Ui.T("Choose a new folder or an empty folder"),ShowNewFolderButton=true}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   string name=new DirectoryInfo(dialog.SelectedPath).Name;
   FlushEdit();
   folder=FolderProject.Create(Path.Combine(dialog.SelectedPath,name+".ely"),p);
   path=folder.FileName;RememberProject(path);diskVersion=VersionOf(path);dirty=false;history.Clean();queued=null;conflictShown=false;
   if(recovery!=null)recovery.Discard();
   Caption();ShowHistory();Message(Ui.T("Project saved to ")+path);
  }
 }
 void RefreshExternal(){
  if(!folder.Changed(false)){conflictShown=false;return;}
  if(dirty||unfinished||batch>0){
   if(!conflictShown)Message(Ui.T("External changes pending. Save as folder to preserve both versions."));
   conflictShown=true;return;
  }
  var selected=pick==null?null:pick.Id;
  OpenDocument(path);
  var match=scene.Items.Find(i=>i.Id==selected);if(match!=null)SelectItem(match);
  Message(Ui.T("External changes loaded"));
 }
 void CheckFolders(string dir){
  var project=Project.ClassicFixture();
  var boat=project.Scenes[0].Items.Last();
  var prefab=new Prefab{Name="Boat"};prefab.Update(boat);project.Prefabs.Add(prefab);
  project.Palette.Add(new TilePreset{Name="Ocean",Brush=new TileCell{Image=project.Assets[0].ResourceId}});
  var clip=new SpriteClip();clip.Frames.Add(new SpriteFrame{AssetId=project.Assets[boat.Art].ResourceId});boat.Clips.Add(clip);
  var original=Path.Combine(dir,"original.ely");project.Save(original);var version=VersionOf(original);
  string root=Path.Combine(dir,"FolderGame"),file=Path.Combine(root,"FolderGame.ely");
  FolderProject.Create(file,project);
  Expect(new FileInfo(file).Length<256&&File.Exists(Path.Combine(root,".gitignore"))&&Directory.GetFiles(Path.Combine(root,"Settings","Animations"),"*.xml",SearchOption.AllDirectories).Length==1,"Compact manifest, animation and Git rules");
  var settings=Path.Combine(root,"Settings","Project.xml");
  var doc=new XmlDocument{XmlResolver=null};doc.Load(settings);
  var assets=doc.DocumentElement["Assets"];assets.PrependChild(assets.LastChild);doc.Save(settings);
  OpenArgument(file);
  Expect(p.Assets[scene.Items.Last().Art].ResourceId==project.Assets[boat.Art].ResourceId&&p.Prefabs[0].Id==prefab.Id&&p.Palette.Count==1&&scene.Items.Last().Clips.Count==1,"Reordered assets resolve by ID across folder round trip");
  var script=Directory.GetFiles(root,"*.cs",SearchOption.AllDirectories).Single();
  File.AppendAllText(script,"\n// external");
  SyncFolder(false);RefreshExternal();
  Expect(p.Sources[0].Text.EndsWith("// external")&&p.Sources[0].Id==project.Sources[0].Id,"External script refresh keeps stable ID");
  scene.Name="Local";p.Sources[0].Text+="\n// here";Changed();File.AppendAllText(script,"\n// concurrent");
  SyncFolder(false);RefreshExternal();bool blocked=false;
  try{ManualSave(file);}catch(IOException){blocked=true;}
  Expect(blocked&&scene.Name=="Local"&&p.Sources[0].Text.EndsWith("// here")&&File.ReadAllText(script).EndsWith("// concurrent")&&VersionOf(original)==version,"Concurrent edit blocked, external and original data intact");
  OpenDocument(file);scene.Name="Updated";Changed();ManualSave(file);
  var copy=Project.Load(file);
  Expect(copy.Scenes[0].Name=="Updated"&&copy.Sources[0].Text.EndsWith("// concurrent"),"Folder save and runtime reload");
  copy.Release();project.Release();
  var dest=Path.Combine(dir,"FolderGame.exe");Package(dest);CheckPlayer(dest);
  SetProject(Project.ClassicFixture(),null);
 }
}
