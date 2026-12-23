using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Reflection;
class DockChecks {
 [STAThread] static int Main(){
  try{Studio.DockTest();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
partial class Studio{
 static void EnsureDock(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("OK "+label);}
 internal static void DockTest(){
  testing=true;Application.EnableVisualStyles();
  evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AsteriaDock-"+Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"language.txt"));
  string saved;
  using(var f=new Studio()){f.CheckPanels();saved=f.layoutRoot.Encode();}
  using(var f=new Studio()){EnsureDock(f.layoutRoot.Encode()==saved,"Layout reload");f.ResetDock();EnsureDock(!f.tabButtons.ContainsKey('B')&&f.GroupOf('C')==f.GroupOf('L'),"Reset");}
 }
 void Shot(string file){
  Application.DoEvents();Refresh();using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));bmp.Save(Path.GetFullPath("Distribution/"+file+".png"));}
 }
 void MouseTest(Control c,string name,Point pt){
  c.GetType().GetMethod("OnMouse"+name,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(c,new object[]{new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0)});
 }
 void DropTab(char id,char dest,int side){
  var r=GroupOf(dest).bounds;var at=new Point(r.X+r.Width/2,r.Y+r.Height/2);
  if(side==1)at.X=r.X+5;if(side==2)at.X=r.Right-5;
  if(side==3)at.Y=r.Top+30;if(side==4)at.Y=r.Bottom-6;
  var tab=tabButtons[id];
  MouseTest(tab,"Down",new Point(8,8));MouseTest(tab,"Move",tab.PointToClient(PointToScreen(at)));
  EnsureDock(destination==side&&dropTip.Visible,"Dock preview "+side);MouseTest(tab,"Up",tab.PointToClient(PointToScreen(at)));
 }
 void OpenCard(Control card){
  typeof(Control).GetMethod("OnMouseClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(card,new object[]{new MouseEventArgs(MouseButtons.Left,1,8,8,0)});
 }
 void CheckPanels(){
  WindowState=FormWindowState.Normal;ShowInTaskbar=false;Opacity=0;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
  Size=new Size(1480,940);Arrange();
  foreach(var area in new[]{new Rectangle(0,0,1920,1040),new Rectangle(-1366,0,1366,728),new Rectangle(0,0,1024,680)}){
   var bounds=InitialFrame(area);
   EnsureDock(area.Contains(bounds)&&Math.Abs(bounds.Left*2+bounds.Width-area.Left*2-area.Width)<=1&&bounds.Width<=1180,"Centered "+bounds);
  }
  var data=Project.ClassicFixture();
  string[] folders={"Árvores","Caminhos","Construções","Efeitos","Fontes","Ícones","Vegetação","Texturas","Árvores/Pinheiros"};
  data.Folders.AddRange(folders);data.BrushFolders.AddRange(folders);
  foreach(var a in data.Assets.Take(5))a.Folder="";
  foreach(var a in data.Assets.Where(a=>!a.Audio).Take(4)){
   var b=new SceneBrush{Name=Path.GetFileNameWithoutExtension(a.Name)};b.AddSheet(a,1,1);data.SceneBrushes.Add(b);
  }
  SetProject(data,null);ChangeLanguage(true);ResetDock();
  EnsureDock(!shelf.Visible&&cards.Visible,"No sidebar");
  foreach(var sz in new[]{new Size(960,620),new Size(1180,760),new Size(1560,960)}){
   Size=sz;Arrange();Shot("Clean-"+sz.Width+"-pt-BR");EnsureDock(ports['S'].Visible&&view.Width>380,"Scene area "+view.Size);
  }
  Size=new Size(1480,940);Arrange();
  var grip=gutters[layoutRoot.second.first];
  MouseTest(grip,"Down",new Point(5,3));MouseTest(grip,"Move",new Point(5,-140));MouseTest(grip,"Up",new Point(5,3));
  EnsureDock(layoutRoot.second.first.percent<60,"Drag divider");
  FloatPanel('C');EnsureDock(detached.ContainsKey('C')&&ports['C'].FindForm()!=this,"Floating console");detached['C'].Close();
  EnsureDock(ports['C'].FindForm()==this,"Reattach on close");ActivatePanel('L');
  EnsureDock(DecodeLayout("V19 H H V72 D62 S S LBC B IA I").Encode()==layoutRoot.Encode().Replace("D"+layoutRoot.second.first.percent,"D62"),"Legacy selected brush tab");
  EnsureDock(!DecodeLayout("V30 B B HSLCIA L").Encode().Contains("B"),"Legacy separate brush pane");
  p.SceneBrushes[0].Area=true;
  var temp=p.Define(scene.Items[0],"Modelo","");RefreshTree(temp);Browse(false,"",false);
  EnsureDock(cards.Controls.Cast<Control>().Any(c=>c.Tag is SceneBrush)&&cards.Controls.Cast<Control>().Any(c=>c.Tag is Asset)&&cards.Controls.Cast<Control>().Any(c=>c.Tag is Prefab),"Combined Library");
  Shot("UnifiedLibrary-pt-BR");
  onlyFilter.PerformClick();EnsureDock(cards.Controls.Cast<Control>().All(c=>c.Tag is SceneBrush||c.Tag is string),"Brush filter");
  assetFilter.Text=p.SceneBrushes[0].Name;
  OpenCard(cards.Controls.Cast<Control>().First(c=>c.Tag is SceneBrush));
  EnsureDock(AreaMode&&galleryTools.Visible&&amountControl.Visible,"Paint from search");
  Shot("UnifiedPaint-pt-BR");stopBrush.PerformClick();EnsureDock(!Painting&&!galleryTools.Visible,"Stop paint");
  assetFilter.Clear();allFilter.PerformClick();
  Shot("Project-pt-BR");
  OpenCard(cards.Controls.Cast<Control>().Single(c=>Equals(c.Tag,"Árvores")));
  EnsureDock(browsePath=="Árvores"&&cards.Controls.Count==1,"Folder click");
  filesUI.previous.PerformClick();EnsureDock(browsePath=="","Back");
  var pair=p.Assets.Take(2).Cast<object>().ToArray();
  PressFile(pair[0],Keys.None,false,true);PressFile(pair[1],Keys.Control,false,true);
  var folder=cards.Controls.Cast<Control>().Single(c=>Equals(c.Tag,"Caminhos"));moving=selectedFiles.ToArray();
  var drop=new DragEventArgs(new DataObject(),1,1,1,DragDropEffects.Move,DragDropEffects.None);
  typeof(Control).GetMethod("OnDragDrop",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(folder,new object[]{drop});moving=null;
  EnsureDock(pair.All(a=>Project.DirOf(a)=="Caminhos"),"Group drop");
  Jump(-1);EnsureDock(p.Assets[0].Folder=="","Undo drop");
  Jump(1);EnsureDock(p.Assets[0].Folder=="Caminhos","Redo drop");
  Browse(false,"",true);assetFilter.Text=p.Assets[0].Name;EnsureDock(cards.Controls.Count==1,"Global search");assetFilter.Clear();
  filesUI.size.Value=128;EnsureDock(cards.Controls[0].Width==128,"Thumbnail scale");
  ShowBrushes(true);Shot("BrushBrowser-pt-BR");
  OpenCard(gallery.Controls.Cast<Control>().Single(c=>Equals(c.Tag,"Árvores")));
  EnsureDock(brushPath=="Árvores","Brush folder click");filesUI.up.PerformClick();
  foreach(int side in new[]{1,2,3,4}){ResetDock();DropTab('C','S',side);EnsureDock(GroupOf('C')!=GroupOf('S'),"Split");DropTab('C','S',0);EnsureDock(GroupOf('C')==GroupOf('S'),"Group");}
  ResetDock();DropTab('H','I',0);DropTab('C','L',2);DropTab('L','S',1);
  ActivatePanel('I');allFilter.PerformClick();ActivatePanel('L');Shot("Layout-pt-BR");
  foreach(var sz in new[]{new Size(1080,704),new Size(1366,768),new Size(1920,1080)}){
   Size=sz;Arrange();EnsureDock(ports.Values.Where(v=>v.Visible).All(v=>ClientRectangle.Contains(v.Bounds)),"Fit "+sz);
  }
  ResetDock();foreach(var obj in scene.Items){obj.Components.Clear();obj.Script=null;obj.Sound=-1;}Toggle();EnsureDock(run!=null&&view.Enabled&&view.Visible,"Play input enabled");Toggle();
  DropTab('C','H',0);ActivatePanel('H');
  ChangeLanguage(false);EnsureDock(tabButtons['H'].Text=="Hierarchy"&&onlyFilter.Text=="Brushes"&&allFilter.Text=="All","English tabs");
  StoreLayout();
 }
}