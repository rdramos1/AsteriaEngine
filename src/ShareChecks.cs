using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 static byte[] Tint(Color color,int size=24){using(var bmp=new Bitmap(size,size))using(var g=Graphics.FromImage(bmp))using(var data=new MemoryStream()){g.Clear(color);bmp.Save(data,System.Drawing.Imaging.ImageFormat.Png);return data.ToArray();}}
 void Pick(params object[] files){selectedFiles.Clear();selectedFiles.UnionWith(files);}
 Prefab Hero(){
  // An object with content, animation, script and brush.
  var hero=NewObject("",p.Assets[2],"Hero");var d=hero.Blueprint.Copy();
  d.Clips.Add(new SpriteClip{Name="Run",Frames={new SpriteFrame{AssetId=p.Assets[3].ResourceId}}});d.Components.Add(new Link{Id=p.Sources[0].Id});d.Collidable=true;d.ColliderWidth=31;CommitObject(hero,d);
  SaveObjectBrush(hero,DefaultObjectBrush(hero),false);NewObjectFolder("","Team");MoveObject(hero,"Team");return hero;
 }
 void VerifyShare(string dir){
  applyAnswer=m=>2;testClipboard=null;SetProject(Project.ClassicFixture(),null);
  // Library: copy, paste, cut, duplicate
  p.Folders.Add("Shelf");p.Folders.Add("Shelf/Inner");RefreshTree("");var a=p.Assets[1];var inner=p.Add("Leaf.png",Tint(Color.Green),false);inner.Folder="Shelf/Inner";RefreshTree("");
  Browse(false,"Sprites",false);Pick(a);int steps=history.Count,count=p.Assets.Count;CopyFiles(false);PasteFiles("Shelf");
  var copy=p.Assets.Last();Expect(p.Assets.Count==count+1&&copy.Folder=="Shelf"&&copy.Name==a.Name&&copy.ResourceId!=a.ResourceId&&copy.Image!=null&&a.Folder=="Sprites","Pasted file is an independent copy in the chosen folder");
  PasteFiles("Shelf");Expect(p.Assets.Last().Name=="Island (2).png"&&p.Assets.Last().Folder=="Shelf","Pasting twice gives a free name");
  Jump(-1);Expect(p.Assets.Count==count+1,"One paste is one undo step");
  Browse(false,"Shelf",false);Pick(p.Assets.Last());DuplicateFiles();Expect(p.Assets.Last().Name=="Island (2).png"&&p.Assets.Last().Folder=="Shelf","Duplicate stays in the folder");
  var drop=testClipboard;Pick(p.Assets.Last());Expect(((DataObject)drop).GetFileDropList().Count==1&&File.Exists(((DataObject)drop).GetFileDropList()[0]),"Copied files can be pasted in Windows");
  Browse(false,"",false);Pick("Shelf");CopyFiles(false);PasteFiles("Sounds");
  Expect(p.Folders.Contains("Sounds/Shelf/Inner")&&p.Assets.Any(x=>x.Folder=="Sounds/Shelf/Inner"&&x.Name=="Leaf.png")&&p.Assets.Count(x=>x.Folder=="Sounds/Shelf")==2,"A folder is copied with everything inside");
  Browse(false,"Sprites",false);var moving1=p.Assets[3];string keep=moving1.ResourceId;Pick(moving1);count=p.Assets.Count;CopyFiles(true);PasteFiles("Shelf");
  Expect(p.Assets.Count==count&&p.Assets.Single(x=>x.ResourceId==keep).Folder=="Shelf","Cut and paste moves without changing the ID");
  Pick(p.Sources[0]);CopyFiles(false);PasteFiles("Scripts");
  Expect(p.Sources.Count==2&&p.Sources[1].Name=="Sailboat2.cs"&&p.Sources[1].Text.Contains("class Sailboat2")&&p.Sources[0].Text.Contains("class Sailboat "),"Copied script gets its own class name");
  // Objects panel
  SetProject(Project.ClassicFixture(),null);var hero=Hero();
  CopyNode(hero,false);PasteNode("Team");var twin=p.Prefabs.Last();
  Expect(p.Prefabs.Count==2&&twin.Name=="Hero 2"&&twin.Group=="Team"&&twin.Id!=hero.Id&&p.ObjectBrush(twin)!=null&&p.ObjectBrush(twin)!=p.ObjectBrush(hero)&&p.ObjectBrush(twin).Variants.All(v=>v.PrefabId==twin.Id)&&p.Assets.Count==6&&p.Sources.Count==1,"Pasted object has its own ID and brush and reuses images and scripts");
  CopyNode("Team",false);PasteNode("Team");Expect(ObjectFolders().Contains("Team/Team")&&p.Prefabs.Count(m=>m.Group=="Team/Team")==2,"Object folder is copied with its objects");
  CopyNode(twin,true);PasteNode("");Expect(twin.Group==""&&p.Prefabs.Count==4,"Cut object moves to another folder");
  var bare=NewObject("",null,"Bare");CopyNode(Parts(hero).First(x=>x.Kind=="collider"),false);PasteNode(bare);CopyNode(Parts(hero).First(x=>x.Kind=="animation"),false);PasteNode(bare);PasteNode(bare);CopyNode(Parts(hero).First(x=>x.Kind=="script"),false);PasteNode(bare);
  Expect(bare.Blueprint.ColliderWidth==31&&bare.Blueprint.Collidable&&bare.Blueprint.Clips.Select(c=>c.Name).SequenceEqual(new[]{"Run","Run 2"})&&bare.Blueprint.Components.Count==1,"Components are copied between objects");
  // Another project
  hero=p.Prefabs.First(m=>m.Name=="Hero");string heroId=hero.Id;CopyNode("Team",false);
  var other=new Project();other.Scenes.Add(new Scene{Name="Empty"});SetProject(other,null);PasteNode("");
  hero=p.Prefabs.FirstOrDefault(m=>m.Id==heroId);
  Expect(hero!=null&&hero.Group=="Team"&&p.Assets[hero.Blueprint.Art].Name=="Sailboat.png"&&p.Assets.Any(x=>x.ResourceId==hero.Blueprint.Clips[0].Frames[0].AssetId)&&p.Sources.Count==1&&hero.Blueprint.Components[0].Id==p.Sources[0].Id&&p.ObjectBrush(hero)!=null&&p.Assets.All(x=>x.Image!=null||x.Audio),"Object reaches another project with image, animation, script and brush");
  int had=p.Assets.Count;PasteNode("");Expect(p.Assets.Count==had&&p.Sources.Count==1,"Pasting again does not repeat what is already there");
  p.Check();var saved=Path.Combine(dir,"pasted.ely");p.Save(saved);var again=Project.Load(saved);Expect(again.Prefabs.Count==p.Prefabs.Count&&again.Pack==null,"Pasted project opens again");again.Release();
  // Scene items between projects
  SetProject(Project.ClassicFixture(),null);var boat=scene.Items.Last();var crystal=scene.Items.First(i=>i.Sound>=0);crystal.SetParent(boat);int apart=crystal.X-boat.X;SetGroup(new[]{boat});CopyGroup();
  other=new Project();other.Scenes.Add(new Scene{Name="Empty",InfiniteWorld=true});SetProject(other,null);PasteGroup();
  Expect(scene.Items.Count==2&&scene.Items[0].Id!=boat.Id&&p.Sources.Count==1&&p.Assets.Count(x=>x.Audio)==1&&scene.Items.Count(i=>i.Parent!=null)==1,"Scene items reach another project with parent, sound and script");
  var child=scene.Items.First(i=>i.Parent!=null);Expect(child.X-child.Parent.X==apart&&p.Assets[child.Sound].Audio,"Pasted items keep their distance and sound");
  PasteGroup();Expect(scene.Items.Count==4&&p.Assets.Count==3,"Pasting scene items again reuses the files");
  // A copy that cannot be used leaves nothing behind
  File.WriteAllText(Path.Combine(ShareRoot,"copy-bad.ely"),"nope");var broken=new DataObject();MarkPack(broken,Path.Combine(ShareRoot,"copy-bad.ely"));testClipboard=broken;bool refused=false;
  try{PasteFiles("");}catch(Exception){refused=true;}Expect(refused&&p.Assets.Count==3&&scene.Items.Count==4,"A broken copy changes nothing");
  // Another open editor
  SetProject(Project.ClassicFixture(),null);Announce();Expect(File.Exists(Path.Combine(OpenRoot,ProcessNumber+".txt"))&&Editors().Count==0,"An editor does not list itself");
  File.WriteAllText(Path.Combine(OpenRoot,"999999.txt"),"Gone\n");Expect(Editors().Count==1,"Open editors are listed");File.SetLastWriteTimeUtc(Path.Combine(OpenRoot,"999999.txt"),DateTime.UtcNow.AddMinutes(-1));Expect(Editors().Count==0&&!File.Exists(Path.Combine(OpenRoot,"999999.txt")),"Closed editors leave the list");
  Browse(false,"Sprites",false);Pick(p.Assets[1],p.Assets[2]);Send(new OpenEditor{Id=ProcessNumber,Name="Me"},PackFiles);
  other=new Project();other.Scenes.Add(new Scene{Name="Empty"});SetProject(other,null);ReadMail();
  Expect(p.Assets.Count==2&&p.Assets[0].Name=="Island.png"&&Directory.GetFiles(MailBox(ProcessNumber)).Length==0,"Sent files arrive in the other editor once");
  Jump(-1);Expect(p.Assets.Count==0,"Receiving can be undone");
 }
 void VerifyProjectFolder(string dir){
  applyAnswer=m=>2;var project=Project.ClassicFixture();project.Assets[4].Folder="Sprites/Traps";project.Folders.Add("Sprites/Traps");project.Folders.Add("Empty");
  string root2=Path.Combine(dir,"Legacy"),file=Path.Combine(root2,"Legacy.ely");FolderProject.Create(file,project,false);project.Release();
  Func<string,string> at=x=>Path.Combine(root2,"Assets",x.Replace('/',Path.DirectorySeparatorChar));
  OpenDocument(file);string island=p.Assets[1].ResourceId;Expect(!folder.UsesLibraryPaths&&Directory.GetDirectories(at("Sprites")).Any(x=>Path.GetFileName(x).Length==32),"Old layout opens");
  OrganizeFolders(false);
  Expect(folder.UsesLibraryPaths&&!dirty&&File.Exists(at("Sprites/Island.png"))&&File.Exists(at("Sprites/Traps/Mine.png"))&&File.Exists(at("Scripts/Sailboat.cs"))&&Directory.Exists(at("Empty"))&&!Directory.GetDirectories(at("Sprites")).Any(x=>Path.GetFileName(x).Length==32),"Files get their names and folders on disk");
  var old=Directory.GetDirectories(Path.Combine(root2,"Library"),"Old layout*").Single();var backup=Project.Load(Path.Combine(old,"Legacy.ely"));Expect(backup.Assets.Count==6&&backup.Scenes[0].Items.Count==scene.Items.Count,"Old layout is kept complete");backup.Release();
  OpenDocument(file);Expect(p.Assets.Any(x=>x.ResourceId==island)&&!dirty&&folder.Look(p,false).Empty,"Reorganized project opens clean");
  // Windows Explorer: new files and folders
  Directory.CreateDirectory(at("Art/Trees"));File.WriteAllBytes(at("Art/Trees/Oak.png"),Tint(Color.Brown));File.WriteAllText(at("Scripts/Wind.cs"),"using Asteria;\npublic class Wind : Behaviour {}\n");File.WriteAllText(at("Art/notes.txt"),"x");
  SyncFolder(false);
  Expect(p.Assets.Any(x=>x.Name=="Oak.png"&&x.Folder=="Art/Trees"&&x.Image!=null)&&p.Sources.Any(s=>s.Name=="Wind.cs")&&LibraryPaths().Contains("Art/Trees")&&Nodes(root).Any(n=>(n.Tag as string)=="Art/Trees"),"New folders and files appear in the Library");
  SyncFolder(false);Expect(p.Assets.Count==7,"Nothing arrives twice");ManualSave(file);
  // Move, rename and edit outside
  string oak=p.Assets.Last().ResourceId;Directory.CreateDirectory(at("World"));File.Move(at("Sprites/Island.png"),at("World/Isle.png"));SyncFolder(false);
  var moved=p.Assets.Single(x=>x.ResourceId==island);Expect(moved.Folder=="World"&&moved.Name=="Isle.png"&&p.Assets.Count==7,"Moving and renaming in Windows keeps the ID");
  ManualSave(file);scene.Name="Unsaved";Changed();var red=Tint(Color.Red,128);File.WriteAllBytes(at("World/Isle.png"),red);SyncFolder(false);
  Expect(p.Assets.Single(x=>x.ResourceId==island).Image.GetPixel(9,9).ToArgb()==Color.Red.ToArgb()&&scene.Name=="Unsaved"&&dirty,"Art edited in another program arrives without losing unsaved work");
  Jump(-1);Expect(scene.Name!="Unsaved"&&p.Assets.Single(x=>x.ResourceId==island).Data.SequenceEqual(red),"Undo does not bring old art back");Jump(1);ManualSave(file);Expect(File.ReadAllBytes(at("World/Isle.png")).SequenceEqual(red),"Saving keeps the edited art");
  // Delete outside
  File.Delete(at("Art/Trees/Oak.png"));File.Delete(at("Sprites/Crystal.png"));SyncFolder(false);
  Expect(!p.Assets.Any(x=>x.ResourceId==oak)&&p.Assets.Any(x=>x.Name=="Crystal.png"),"Unused files leave and used ones stay");ManualSave(file);Expect(File.Exists(at("Sprites/Crystal.png")),"A used file is written again on save");
  // Same things while the editor is closed
  string mine=p.Assets.Single(x=>x.Name=="Mine.png").ResourceId,shell=p.Assets.Single(x=>x.Name=="Crystal.png").ResourceId;SetProject(Project.ClassicFixture(),null);
  Directory.Move(at("Sprites/Traps"),at("Danger"));File.Delete(at("Sprites/Crystal.png"));File.WriteAllBytes(at("Danger/Spike.png"),Tint(Color.Gray));File.WriteAllText(at("Danger/bad.png"),"not an image");
  OpenDocument(file);var ghost=p.Assets.Single(x=>x.ResourceId==shell);
  Expect(p.Assets.Single(x=>x.ResourceId==mine).Folder=="Danger"&&p.Assets.Any(x=>x.Name=="Spike.png")&&!LibraryPaths().Contains("Sprites/Traps"),"Folder renamed while closed is followed");
  Expect(ghost.Missing&&ghost.Image!=null&&!p.Assets.Any(x=>x.Name=="bad.png"),"A missing file opens with a stand-in and a bad file is skipped");
  scene.Name="After";Changed();ManualSave(file);Expect(!File.Exists(at("Sprites/Crystal.png")),"The stand-in is not written to disk");
  File.WriteAllBytes(at("Sprites/Crystal.png"),Tint(Color.Cyan,128));SyncFolder(false);ghost=p.Assets.Single(x=>x.ResourceId==shell);Expect(!ghost.Missing&&ghost.Image.GetPixel(5,5).ToArgb()==Color.Cyan.ToArgb(),"A returned file takes its place again");
  // Editor to disk
  var tree1=NewObject("",p.Assets.Single(x=>x.Name=="Spike.png"),"Spikes");MoveSelection(new object[]{p.Assets.Single(x=>x.Name=="Spike.png")},"Empty");ManualSave(file);
  Expect(File.Exists(at("Empty/Spike.png"))&&!File.Exists(at("Danger/Spike.png"))&&File.Exists(at("Spikes.prefab")),"Moves made in the editor reach the disk");
  string spikes=tree1.Id;File.Move(at("Spikes.prefab"),at("Danger/Thorns.prefab"));OpenDocument(file);Expect(p.Prefabs.Any(m=>m.Id==spikes&&m.Name=="Thorns"),"Object file renamed in Windows keeps its ID");
  File.Delete(at("Danger/Thorns.prefab"));OpenDocument(file);Expect(!p.Prefabs.Any(m=>m.Id==spikes),"Project opens without a deleted object file");
  ManualSave(file);var fin=Project.Load(file);Expect(fin.Assets.Count==p.Assets.Count,"Final state opens again");fin.Release();
  // Undo past an arrival and drop of a duplicate script
  File.WriteAllBytes(at("Late.png"),Tint(Color.Olive));SyncFolder(false);Jump(-1);Expect(!p.Assets.Any(x=>x.Name=="Late.png"),"Arrival can be undone");ManualSave(file);Expect(File.Exists(at("Late.png")),"Undo and save never remove the file");
  SetProject(Project.ClassicFixture(),null);applyAnswer=null;
 }
}
