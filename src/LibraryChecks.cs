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
  SetProject(data,null);ShowBrushes(false);assetFilter.Text=".";
  
  var a=p.Assets[0];var b=p.Assets[1];var c=p.Assets[2];
  string key=a.ResourceId,ship=c.ResourceId,script=p.Sources[0].Id;
  PressFile(a,Keys.None,false,true);PressFile(c,Keys.Shift,false,true);
  Expect(selectedFiles.SetEquals(new object[]{a,b,c}),"Shift interval includes both endpoints");
  PressFile(b,Keys.Control,false,true);PressFile(p.Sources[0],Keys.Control,false,true);
  Expect(selectedFiles.SetEquals(new object[]{a,c,p.Sources[0]}),"Ctrl toggles assets and scripts");
  var source=Nodes(root).First(n=>n.Tag==a);
  assetFilter.Clear();selectedFiles.UnionWith(new object[]{a,c,p.Sources[0]});
  simulatedDrop=payload=>{
   Expect(moving.Length==3,"Drag starts without collapsing the existing selection");
   var dest=cards.Controls.Cast<Control>().Single(card=>Equals(card.Tag,"Shelf 41"));
   Expect(dest.Top>cards.Height,"Folder starts outside viewport");
   for(int i=0;i<100&&dest.Bottom>cards.Height;i++)ScrollFilesAt(new Point(14,cards.ClientSize.Height-3));
   Expect(dest.Bottom<=cards.Height&&dest.Top>=0,"Scroll to a folder outside viewport");
   var args=new DragEventArgs(payload,1,1,1,DragDropEffects.Move,DragDropEffects.None);
   typeof(Control).GetMethod("OnDragDrop",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(dest,new object[]{args});
   Expect(selectedFiles.Count==3&&selectedFiles.All(o=>Project.DirOf(o)=="Shelf 41"),"Batch grid drop");
  };
  try{DragSelection(cards,source);}finally{simulatedDrop=null;}
  Expect(moving==null&&!gridScroll.Enabled&&p.Assets[0].Folder=="Shelf 41","Drag cleanup");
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
  cards.AutoScrollPosition=new Point(0,500);StageDrag(p.Assets[0]);
  for(int i=0;i<100;i++)ScrollFilesAt(new Point(12,4));moving=null;
  Expect(cards.AutoScrollPosition.Y==0,"Top edge scroll");
  SetProject(Project.ClassicFixture(),null);
 }
}
