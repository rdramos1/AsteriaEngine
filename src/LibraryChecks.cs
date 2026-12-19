using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;

partial class Studio {
 int BrowserProbe(string dir){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
  Size=new Size(1366,768);Arrange();Ui.Load(Path.Combine(dir,"language.txt"));ChangeLanguage(true);
  VerifyBrowser(dir);Evidence("End • code 0");return 0;
 }
 void VerifyBrowser(string dir){
  var data=Project.ClassicFixture();
  for(int i=0;i<64;i++)data.Folders.Add("Shelf "+i.ToString("00"));
  data.Folders.Add("Shelf 41/Inside");
  data.Folders.Add("Shelf 41/Inside/Sub");
  SetProject(data,null);tree.ExpandAll();
  var a=p.Assets[0];var b=p.Assets[1];var c=p.Assets[2];
  string key=a.ResourceId,ship=c.ResourceId,script=p.Sources[0].Id;
  PressFile(a,Keys.None,false,true);PressFile(c,Keys.Shift,false,true);
  Expect(selectedFiles.SetEquals(new object[]{a,b,c}),"Shift interval includes both endpoints");
  PressFile(b,Keys.Control,false,true);PressFile(p.Sources[0],Keys.Control,false,true);
  Expect(selectedFiles.SetEquals(new object[]{a,c,p.Sources[0]}),"Ctrl toggles assets and scripts");
  var source=Nodes(root).First(n=>n.Tag==a);
  var dest=Nodes(root).Single(n=>Object.Equals(n.Tag,"Shelf 41"));
  dest.Collapse();tree.TopNode=root;source.EnsureVisible();
  var start=new Point(source.Bounds.Left+4,source.Bounds.Top+8);
  simulatedDrop=(payload)=>{
  Expect(moving.Length==3,"Drag starts without collapsing the existing selection");
  Expect(!dest.IsVisible,"Move target starts outside viewport");
  Func<Point,DragEventArgs> dragArgs=at=>{
   var xy=tree.PointToScreen(at);
   return new DragEventArgs(payload,1,xy.X,xy.Y,DragDropEffects.Move,DragDropEffects.None);
  };
  var edge=dragArgs(new Point(14,tree.ClientSize.Height-4));
  tree.FeedDrag(edge,false);
  var elapsed=Stopwatch.StartNew();
  while((!dest.IsVisible||dest.Bounds.Top>tree.Height-59)&&elapsed.ElapsedMilliseconds<8500){Application.DoEvents();System.Threading.Thread.Sleep(5);}
  Expect(dest.IsVisible&&tree.TopNode!=root,"Stationary drag at bottom scrolls to an initially offscreen folder");
  // Move away from the hot zone, then expand by dwelling on the collapsed target.
  var pt=new Point(dest.Bounds.Left+6,dest.Bounds.Top+8);
  var over=dragArgs(pt);tree.FeedDrag(over,false);
  elapsed.Restart();while(!dest.IsExpanded&&elapsed.ElapsedMilliseconds<2200){Application.DoEvents();System.Threading.Thread.Sleep(5);}
  Expect(dest.IsExpanded&&highlight==dest&&over.Effect==DragDropEffects.Move,"Hover expands and highlights drop target");
  using(var shot=new Bitmap(Width,Height)){DrawToBitmap(shot,new Rectangle(Point.Empty,Size));shot.Save(Path.Combine(dir,"Explorer.png"));}
  tree.FeedDrag(dragArgs(new Point(dest.Bounds.Left+6,dest.Bounds.Top+8)),true);
  Expect(selectedFiles.Count==3&&selectedFiles.All(o=>Project.DirOf(o)=="Shelf 41")&&!scrollDrag.Enabled,"Drop moves every selected entry exactly once and stops scrolling");
  };
  try{tree.Gesture(start);}finally{simulatedDrop=null;}
  Expect(moving==null&&p.Assets[0].Folder=="Shelf 41","Mouse press, drag threshold, drop and cleanup through the tree control");
  Func<Point,DragEventArgs> args=position=>{var point=tree.PointToScreen(position);return new DragEventArgs(new DataObject(),1,point.X,point.Y,DragDropEffects.Move,DragDropEffects.None);};
  var watch=Stopwatch.StartNew();
  Jump(-1);
  Expect(p.Assets[0].Folder=="Sprites"&&p.Assets[2].Folder=="Sprites"&&p.Sources[0].Folder=="Scripts","Batch undo is a single operation");
  Jump(1);
  string path=Path.Combine(dir,"Browser","Browser.ely");
  FolderProject.Create(path,p);var copy=Project.Load(path);
  Expect(copy.Assets[0].ResourceId==key&&copy.Assets[2].ResourceId==ship&&copy.Sources[0].Id==script&&copy.Scenes[0].Items.Last().Components[0].Id==script&&copy.Assets[0].Folder=="Shelf 41"&&copy.Assets[2].Folder=="Shelf 41"&&copy.Sources[0].Folder=="Shelf 41","Redo and reopen retain asset IDs and component references");copy.Release();
  var duplicate=p.Add(p.Assets[0].Name,p.Assets[0].Data,false);duplicate.Folder="Sprites";
  bool blocked=false;try{MoveSelection(new object[]{p.Assets[3],duplicate},"Shelf 41");}catch(IOException){blocked=true;}
  Expect(blocked&&p.Assets[3].Folder=="Sprites"&&duplicate.Folder=="Sprites","Duplicate name aborts entire batch before mutation");
  p.DeleteEntry(duplicate);RefreshTree("Shelf 41");assetFilter.Text="sailboat";cards.Controls.Cast<Control>().First(k=>k.Visible).Focus();
  Expect(AssetKeys(new KeyEventArgs(Keys.Control|Keys.A))&&selectedFiles.Count==2,"Ctrl+A in cards selects visible search matches");
  assetFilter.Focus();Expect(!AssetKeys(new KeyEventArgs(Keys.Control|Keys.A)),"Ctrl+A stays in text inputs");
  ParentFolder();Expect(browsePath==""&&assetFilter.Text=="","Parent navigation clears search");
  tree.ExpandAll();tree.TopNode=Nodes(root).Last();var prior=tree.TopNode;
  StageDrag(p.Assets[0]);tree.TopNode=prior;
  tree.FeedDrag(args(new Point(12,4)),false);
  watch.Restart();while(tree.TopNode!=root&&watch.ElapsedMilliseconds<8500){Application.DoEvents();System.Threading.Thread.Sleep(5);}
  LeaveTree();moving=null;
  Expect(prior!=root&&tree.TopNode==root,"Top-edge scrolling reaches the root");
  SetProject(Project.ClassicFixture(),null);
 }
}
