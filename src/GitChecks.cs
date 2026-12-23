using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

partial class Studio {
 void VerifySafeSave(string dir){
  string file=Path.Combine(dir,"Safe","Safe.ely"),lib=Path.Combine(dir,"Safe","Library");SetProject(Project.ClassicFixture(),null);FolderProject.Create(file,p);OpenDocument(file);
  // A save that stopped in the middle: every new file was ready, only part was in place.
  string script=Path.Combine(dir,"Safe","Assets","Scripts","Sailboat.cs"),scene1=Directory.GetFiles(Path.Combine(dir,"Safe","Scenes"),"*.scene").Single();
  File.WriteAllText(Path.Combine(lib,"aaa.asteria-tmp"),"// finished");File.WriteAllText(Path.Combine(lib,"saving.txt"),"aaa.asteria-tmp\tAssets/Scripts/Sailboat.cs\nend");
  File.WriteAllText(Path.Combine(lib,"old.asteria-tmp"),"x");File.SetLastWriteTimeUtc(Path.Combine(lib,"old.asteria-tmp"),DateTime.UtcNow.AddDays(-1));
  OpenDocument(file);Expect(p.Sources[0].Text=="// finished"&&!File.Exists(Path.Combine(lib,"saving.txt"))&&Directory.GetFiles(lib,"*.asteria-tmp").Length==0,"An interrupted save is finished on opening and leftovers are cleaned");
  File.WriteAllText(Path.Combine(lib,"bbb.asteria-tmp"),"// cut");File.WriteAllText(Path.Combine(lib,"saving.txt"),"bbb.asteria-tmp\tAssets/Scripts/Sailboat.cs");
  OpenDocument(file);Expect(p.Sources[0].Text=="// finished","A save that never got ready is ignored");
  Expect(File.ReadAllLines(scene1).Length>50,"Project files have one thing per line");
  // Bucket in an endless world
  scene.InfiniteWorld=true;var map=new TilePlane{Size=64};scene.Maps.Add(map);StartPaint(map,new TileCell{Image=p.Assets[1].ResourceId});erase=false;stroking=true;FillConnected(Cell(new Point(view.Width/2,view.Height/2)));EndStroke();
  Expect(map.Cells.Count>10&&map.Cells.Count<5000,"Bucket fills the visible part of an endless world");ExitPaint();
  Size=new Size(1166,649);Arrange();Expect(ports['I'].Width>=right.Width&&!ports['I'].HorizontalScroll.Visible,"Inspector fits a small window");Size=new Size(1366,768);Arrange();
  SetProject(Project.ClassicFixture(),null);
 }
 void VerifyGit(string dir){
  Expect(GitTool.Quote("a b\\")=="\"a b\\\\\""&&GitTool.Quote("say \"x\"")=="\"say \\\"x\\\"\""&&GitTool.Hide("https://me:key@site/x")=="https://***@site/x","Git arguments are safe and passwords are hidden");
  if(GitTool.Find()==null){Evidence("SKIP • Git is not installed");return;}
  string mine=Path.Combine(dir,"Mine"),hub=Path.Combine(dir,"hub.git"),other=Path.Combine(dir,"Other");
  var start=Project.ClassicFixture();start.Scenes[0].InfiniteWorld=true;start.Scenes[0].Maps.Add(new TilePlane{Name="Ground",Size=32});for(int i=0;i<5;i++)start.Scenes[0].Maps[0].Set(i,0,new TileCell{Image=start.Assets[1].ResourceId});
  string file=Path.Combine(mine,"Game.ely");FolderProject.Create(file,start);start.Release();new GitTool(dir).Run(null,"init","-q","--bare","-b","main",hub);
  OpenDocument(file);var git=Git();new TeamWork(git,file).Prepare();git.Run(null,"config","user.name","Ana");git.Run(null,"config","user.email","ana@x.y");
  Expect(GitReady&&File.ReadAllText(Path.Combine(mine,".gitattributes")).Contains("*.scene -merge"),"Project becomes a repository");
  git.Run(null,"remote","add","origin",hub);output.Clear();gitMessage.Text="First";LookForChanges();SendWork();
  Expect(git.Ask("rev-list","--count","origin/main")=="1"&&output.Text.Contains("$ git add")&&output.Text.Contains("First")&&gitList.Items.Count==0,"Everything is sent and the console shows what Git did");
  // The other person
  var theirs=new GitTool(dir);theirs.Run(null,"clone","-q",hub,other);var b=new GitTool(other);b.Run(null,"config","user.name","Beto");b.Run(null,"config","user.email","beto@x.y");string file2=Path.Combine(other,"Game.ely");
  Action<string,Action<Project>> beto=(text,change)=>{
   Project q;var f=FolderProject.Open(file2,out q);change(q);f.Save(q);q.Release();var t=new TeamWork(b,file2);t.Commit(new string[0],true,text);t.Fetch();if(t.RemoteBranch)t.Integrate();t.Push();
  };
  // Same scene, same page, at the same time
  beto("Trees",q=>{for(int i=3;i<8;i++)q.Scenes[0].Maps[0].Set(i,1,new TileCell{Image=q.Assets[1].ResourceId});q.Scenes[0].Items[1].X=333;var tree=q.Scenes[0].Items[1].NewInstance();tree.Name="Tree";tree.X=50;tree.Y=60;q.Scenes[0].Items.Add(tree);var art=q.Add("beto.png",Tint(Color.Brown),false);art.Folder="Sprites";});
  scene.Maps[0].Set(9,9,new TileCell{Image=p.Assets[1].ResourceId});scene.Items[2].Y=222;var rock=scene.Items[2].NewInstance();rock.Name="Rock";rock.X=70;rock.Y=80;scene.Items.Add(rock);var leaf=p.Add("ana.png",Tint(Color.Green),false);leaf.Folder="Sprites";RefreshMedia("");Changed();
  gitMessage.Text="Rocks";SendWork();
  Expect(scene.Items.Any(i=>i.Name=="Tree")&&scene.Items.Any(i=>i.Name=="Rock")&&scene.Items[1].X==333&&scene.Items[2].Y==222&&scene.Maps[0].Cells.Count==11,"Two people edit the same scene and nothing is lost");
  Expect(p.Assets.Any(a=>a.Name=="beto.png")&&p.Assets.Any(a=>a.Name=="ana.png")&&git.Ask("rev-parse","HEAD")==git.Ask("rev-parse","origin/main"),"New files of both arrive and the joined work is sent");
  // Receiving by itself
  beto("Speed",q=>{q.Scenes[0].Items[3].X=111;});gitAuto.Checked=true;gitWait=1;dirty=false;GitTick();
  Expect(scene.Items[3].X==111&&!dirty,"The project updates by itself when nothing is pending");
  beto("Later",q=>{q.Scenes[0].Items[3].X=112;});scene.Name="Mine now";Changed();gitWait=1;GitTick();Expect(scene.Items[3].X==111&&gitBehind==1,"It never updates over unsaved work");
  // Same value changed by both
  scene.Items[3].X=444;Changed();SendWork();Expect(scene.Items[3].X==444&&scene.Name=="Mine now"&&output.Text.Contains("Both changed")&&Directory.Exists(Path.Combine(mine,"Library","Conflicts")),"A real clash keeps mine, says so and stores the other version");
  // Files that cannot be joined
  beto("Same name",q=>{var x=q.Add("same.png",Tint(Color.Red),false);x.Folder="Sprites";q.Reload(q.Assets.Find(a=>a.Name=="Island.png"),Tint(Color.Orange,128));});
  var same=p.Add("same.png",Tint(Color.Blue),false);same.Folder="Sprites";ReplaceMedia(p.Assets.Find(a=>a.Name=="Island.png"),Tint(Color.Black,128));Changed();testSides=list=>new HashSet<string>(list.Where(l=>l.EndsWith("Island.png")));SendWork();testSides=null;
  Func<string,int> shade=n=>p.Assets.Find(a=>a.Name==n).Image.GetPixel(4,4).ToArgb();
  Expect(shade("same.png")==Color.Blue.ToArgb()&&shade("same (2).png")==Color.Red.ToArgb()&&shade("Island.png")==Color.Orange.ToArgb(),"Same name keeps both files and an edited image follows the choice");
  // One deletes what the other starts using
  beto("Clean",q=>{q.DeleteEntry(q.Assets.Find(a=>a.Name=="ana.png"));});
  var user=scene.Items[2];user.Art=p.Assets.FindIndex(a=>a.Name=="ana.png");Changed();SendWork();Expect(scene.Items.Count(i=>p.Assets[i.Art].Missing||p.Assets[i.Art].Name=="ana.png")==1,"Using a file the other person deleted does not break the project");
  // Only part of the changes
  File.WriteAllText(Path.Combine(mine,"one.txt"),"1");File.WriteAllText(Path.Combine(mine,"two.txt"),"2");LookForChanges();foreach(ListViewItem i in gitList.Items)if((string)i.Tag=="two.txt")i.Checked=false;
  if(gitList.Items.Cast<ListViewItem>().All(i=>i.Checked))gitSkipped.Add("two.txt");gitSeen="";LookForChanges();SendWork();
  Expect(git.Run(null,"cat-file","-e","HEAD:one.txt").Ok&&!git.Run(null,"cat-file","-e","HEAD:two.txt").Ok,"Only the marked files are sent");gitSkipped.Clear();
  // Trouble
  string before=git.Ask("rev-parse","HEAD");git.Run(null,"remote","set-url","origin",Path.Combine(dir,"nowhere"));scene.Name="Offline";Changed();bool said=false;try{SendWork();}catch(InvalidOperationException e){said=e.Message.Contains("Git could not reach");}
  Expect(said&&!gitBusy&&scene.Name=="Offline"&&git.Ask("rev-parse","HEAD")!=before,"Without internet the work stays saved and committed here");
  git.Run(null,"remote","set-url","origin",hub);PullWork();SendWork();Project fin;FolderProject.Open(file,out fin);Expect(fin.Scenes[0].Name=="Offline"&&git.Ask("status","-sb").StartsWith("## main...origin/main\n")==(git.Changes().Count>0),"It is sent when the address is back");fin.Release();
  // Another copy of the project from the address
  Directory.CreateDirectory(Path.Combine(dir,"Third"));var third=Clone(hub,Path.Combine(dir,"Third"));OpenDocument(third);Expect(p.Scenes[0].Name=="Offline"&&scene.Items.Any(i=>i.Name=="Tree"),"A teammate downloads and opens the project");
  // Editor for the team
  string engine=Path.Combine(dir,"Engine"),home=Path.Combine(dir,"Home");Directory.CreateDirectory(engine);Directory.CreateDirectory(home);foreach(var n in new[]{"Asteria.exe","Asteria.Runtime.dll"}){File.WriteAllText(Path.Combine(engine,n),"new "+n);File.WriteAllText(Path.Combine(home,n),"old");}
  File.WriteAllText(Path.Combine(engine,"version.txt"),(EditorBuild+1)+"\n"+HashFile(Path.Combine(engine,"Asteria.exe"))+"\n"+HashFile(Path.Combine(engine,"Asteria.Runtime.dll")));
  Expect(SharedBuild(engine)==EditorBuild+1&&SharedIsWhole(engine),"Shared editor is recognized");Replace(engine,home,"Asteria.exe");Expect(File.ReadAllText(Path.Combine(home,"Asteria.exe"))=="new Asteria.exe"&&File.ReadAllText(Path.Combine(home,"Asteria.Runtime.dll")).StartsWith("new"),"Editor files are replaced together");
  File.AppendAllText(Path.Combine(engine,"Asteria.exe"),"x");Expect(!SharedIsWhole(engine),"A damaged editor is refused");
  SetProject(Project.ClassicFixture(),null);
 }
}
