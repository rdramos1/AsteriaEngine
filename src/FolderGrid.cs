using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Studio {
 sealed class PathBar {
  internal readonly Panel strip=new Panel();
  internal readonly FlowLayoutPanel crumbs=new FlowLayoutPanel{WrapContents=false};
  internal readonly TrackBar size=new TrackBar{Minimum=68,Maximum=156,Value=87,TickStyle=TickStyle.None,AutoSize=false};
  internal readonly Stack<string> back=new Stack<string>();
  internal Button previous,up,create,action;
  internal TextBox search;
  internal string last;
 }
 readonly PathBar filesUI=new PathBar(),brushUI=new PathBar();
 readonly TextBox brushSearch=new TextBox{BorderStyle=BorderStyle.FixedSingle};
 Button brushPaths;
 bool browserReady,brushOnly,paintingControls,libraryTree;
 object draggedEntry;
 void ToggleLibraryTree(){
  libraryTree=!libraryTree;
  if(tree.Parent!=dock)dock.Controls.Add(tree);
  FitBrowser(false,dock.Width,dock.Height,dock.Location);
 }
 void MoveCardGesture(Control c,object entry){
  Point? origin=null;
  c.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)origin=e.Location;};
  c.MouseUp+=delegate{origin=null;};
  c.MouseMove+=(s,e)=>{
   if(run!=null||e.Button!=MouseButtons.Left||!origin.HasValue||Math.Abs(origin.Value.X-e.X)+Math.Abs(origin.Value.Y-e.Y)<10)return;
   origin=null;draggedEntry=entry;gridScroll.Start();
   try{c.DoDragDrop(new DataObject("Asteria.LibraryEntry","item"),DragDropEffects.Move);}
   finally{draggedEntry=null;gridScroll.Stop();}
  };
 }
 Button allFilter,onlyFilter;
 bool BrushCardFocused{get{return cards.ContainsFocus&&cards.Controls.Cast<Control>().Any(c=>c.Focused&&c.Tag is SceneBrush);}}
 string[] LibraryPaths(){return p.Folders.Concat(BrushPaths()).Where(s=>!String.IsNullOrEmpty(s)).Distinct().ToArray();}
 void FilterColors(){
  allFilter.Text=BF("All","Todos");onlyFilter.Text=Ui.T("Brushes");
  allFilter.BackColor=brushOnly?panel:active;onlyFilter.BackColor=brushOnly?active:panel;
  allFilter.ForeColor=brushOnly?dim:mint;onlyFilter.ForeColor=brushOnly?mint:dim;
 }
 void SetBrushFilter(bool only){
  brushOnly=only;FilterColors();selectedFiles.Clear();rangeOrigin=pendingSingle=null;MakePrimary(browsePath);Populate();
 }
 void PaintTools(bool visible){
  if(!browserReady||paintingControls==visible)return;
  paintingControls=visible;galleryTools.Visible=visible;
  if(visible)galleryTools.BringToFront();
 }

 void InitProjectBrowsers(){
  libraryTab.Hide();brushTab.Hide();prev.Hide();next.Hide();selection.Hide();filterLabel.Hide();
  cards.WrapContents=gallery.WrapContents=true;cards.AutoScroll=gallery.AutoScroll=true;
  brushDock.Hide();galleryTools.Hide();cards.Show();assetFilter.Show();
  InitPathBar(false);SetupDrops();
  var bar=filesUI.strip;
  allFilter=Btn(bar,"All",370,1,62,()=>SetBrushFilter(false));
  onlyFilter=Btn(bar,"Brushes",434,1,79,()=>SetBrushFilter(true));
  bar.Controls.Add(addBrushCard);addBrushCard.Hide();allFilter.Hide();onlyFilter.Hide();
  view.Controls.Add(galleryTools);galleryTools.SetBounds(8,8,345,38);galleryTools.Cursor=Cursors.Default;
  browserReady=true;FilterColors();
 }
 void InitPathBar(bool brushes){
  var path=brushes?brushUI:filesUI;
  var host=brushes?brushDock:dock;var strip=path.strip;host.Controls.Add(strip);
  path.search=brushes?brushSearch:assetFilter;strip.Controls.Add(path.search);path.search.BackColor=ink;
  path.previous=Btn(strip,"‹",2,1,30,()=>{if(path.back.Count>0)Browse(brushes,path.back.Pop(),false);});
  path.up=Btn(strip,"↑",34,1,30,()=>Browse(brushes,ParentBrushPath(brushes?brushPath:browsePath),true));
  path.create=Btn(strip,Ui.T("+ Folder"),66,1,84,()=>{if(brushes)EditBrushFolder(false);else NewFolder();});
  if(!brushes){
   var menu=ExtraMenu();Command(menu,Ui.T("+ Folder"),NewFolder);Command(menu,Ui.T("+ C# script"),()=>CreateCode(false));cards.ContextMenuStrip=menu;
  }
  if(!brushes){var back=cards.ContextMenuStrip;back.Items.Add(new ToolStripSeparator());FileCopyActions(back,()=>browsePath,false);}
  path.action=brushes?addBrushCard:Btn(strip,Ui.T("Import"),152,1,86,Import);
  strip.Controls.Add(path.action);path.action.SetBounds(152,1,86,30);
  var more=brushes?folderActions:Btn(strip,"•••",240,1,32,()=>FileMenu());
  strip.Controls.Add(more);more.SetBounds(240,1,32,30);
  strip.Controls.Add(path.crumbs);strip.Controls.Add(path.size);
  strip.Controls.Add(new Label{Text=Ui.T("Search"),ForeColor=dim,AutoSize=false,Name="query",TextAlign=ContentAlignment.MiddleRight});
  path.size.ValueChanged+=delegate{ResizeCards(brushes);};
  hints.SetToolTip(path.previous,BF("Back","Voltar"));hints.SetToolTip(path.up,Ui.T("Parent folder"));
  hints.SetToolTip(path.size,BF("Thumbnail size","Tamanho das miniaturas"));
  if(brushes){strip.Controls.Add(galleryTools);folderUp.Hide();brushPaths.Hide();}
  else{HookFolderDrop(path.up,()=>ParentBrushPath(browsePath));}
 }
 void FileMenu(){
  var menu=ExtraMenu();menus.Remove(menu);
  Command(menu,BF("Toggle project tree","Mostrar/ocultar árvore do projeto"),ToggleLibraryTree);
  Command(menu,BF("Import folder…","Importar pasta…"),ImportDirectory);
  Command(menu,Ui.T("Folder actions"),FolderMenu);
  Command(menu,Ui.T("+ C# script"),()=>CreateCode(false));
  Command(menu,Ui.T("Open / insert"),Insert);
  Command(menu,Ui.T("Stop audio"),StopAudio);
  Command(menu,Ui.T("Move to folder…"),MoveChooser,"",()=>selectedFiles.Count>0);
  menu.Closed+=delegate{BeginInvoke((Action)(()=>menu.Dispose()));};
  menu.Show(filesUI.action,80,30);
 }
 void Browse(bool brushes,string dest,bool remember){
  if(run!=null)return;
  var ui=filesUI;string current=browsePath;
  if(freeMode||gridModeActive)ExitPaint();
  if(remember&&current!=dest)ui.back.Push(current);
  ui.search.Clear();
  var node=Nodes(root).FirstOrDefault(n=>Object.Equals(n.Tag,dest));
  if(node==null&&LibraryPaths().Contains(dest)){RefreshTree(dest);return;}
  if(node==null)node=root;
  tree.SelectedNode=node;NavigationChanged();if(!testing)cards.Focus();
 }
 void Breadcrumbs(bool brushes){
  if(!browserReady)return;
  var ui=brushes?brushUI:filesUI;var path=brushes?brushPath:browsePath;
  ui.previous.Enabled=ui.back.Count>0;ui.up.Enabled=path!="";
  var names=new[]{Ui.T(brushes?"Brushes":"Assets")}.Concat(path.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries)).ToArray();
  string token=String.Join("/",names)+"@"+ui.crumbs.Width;if(ui.last==token)return;
  ui.last=token;ui.crumbs.SuspendLayout();
  while(ui.crumbs.Controls.Count>0)ui.crumbs.Controls[0].Dispose();
  for(int i=0;i<names.Length;i++){
   string dest=String.Join("/",names.Skip(1).Take(i));
   var label=new Label{Text=(i==0?"":"›  ")+names[i],Width=Math.Max(26,Math.Min(TextRenderer.MeasureText(names[i],Font).Width+24,Math.Max(30,ui.crumbs.Width/names.Length-3))),Height=27,Margin=new Padding(0),ForeColor=i==names.Length-1?mint:Color.Gainsboro,Cursor=Cursors.Hand,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
   label.Click+=delegate{Browse(brushes,dest,true);};ui.crumbs.Controls.Add(label);hints.SetToolTip(label,dest==""?names[0]:dest);
   if(!brushes)HookFolderDrop(label,()=>dest);
  }
  ui.crumbs.ResumeLayout();
 }
 void HookFolderDrop(Control control,Func<string> path){
  control.AllowDrop=true;var bg=control.BackColor;
  DragEventHandler over=(s,e)=>{if((moving!=null||draggedEntry!=null)&&run==null){control.BackColor=active;e.Effect=DragDropEffects.Move;}else e.Effect=DragDropEffects.None;};
  control.DragEnter+=over;control.DragOver+=over;control.DragLeave+=delegate{control.BackColor=bg;};
  control.DragDrop+=(s,e)=>{
   control.BackColor=bg;if(run!=null)return;
   if(draggedEntry!=null){
    var b=draggedEntry as SceneBrush;string from=draggedEntry as string,to=path();
    if(b!=null)Safe(()=>ChangeBrushFolder(null,to,b));
    else if(from!=null&&!UnderBrushPath(to,from))Safe(()=>ChangeBrushFolder(from,JoinBrushPath(to,from.Split('/').Last())));
    return;
   }
   if(moving==null)return;
   string dest=path();var batch=moving.ToArray();e.Effect=DragDropEffects.Move;Safe(()=>MoveSelection(batch,dest));
  };
  HookWindows(control,path);
 }
 void FitBrowser(bool brushes,int w,int h,Point offset){
  if(!browserReady)return;
  var host=brushes?brushDock:dock;var flow=brushes?gallery:cards;var ui=brushes?brushUI:filesUI;
  int width=Math.Max(366,w),height=Math.Max(118,h-(width>w?18:0));
  host.SetBounds(offset.X,offset.Y,width,height);
  int rows=63;
  ui.strip.SetBounds(0,0,width,rows);
  int y=rows-29;
  ui.size.SetBounds(width-93,y+2,88,26);
  int searchWidth=Math.Min(178,Math.Max(72,width/5));
  ui.search.SetBounds(width-99-searchWidth,y+6,searchWidth,24);
  ui.strip.Controls["query"].SetBounds(ui.search.Left-62,y,57,26);
  ui.strip.Controls["query"].Visible=width>392;
  ui.crumbs.SetBounds(8,y,Math.Max(56,ui.search.Left-(width>392?76:14)),28);
  if(height<rows+48)host.Height=rows+48;
  int treeWidth=libraryTree&&width>=480?Math.Min(244,width/3):0;
  if(tree.Parent==dock){
   tree.Visible=treeWidth!=0;
   if(tree.Visible)tree.SetBounds(4,rows,treeWidth-4,Math.Max(45,height-rows-3));
  }
  flow.SetBounds(treeWidth+4,rows,width-treeWidth-8,Math.Max(45,height-rows-3));
  Breadcrumbs(brushes);
 }
 void ResizeCards(bool brushes){
  var flow=brushes?gallery:cards;var ui=brushes?brushUI:filesUI;
  flow.SuspendLayout();foreach(Control c in flow.Controls){c.Size=new Size(ui.size.Value,ui.size.Value-6);c.Invalidate();}flow.ResumeLayout();
 }
 void AddFolders(bool brushes){
  var flow=brushes?gallery:cards;string path=brushes?brushPath:browsePath;
  var values=brushOnly?BrushPaths():LibraryPaths();
  var term=(brushes?brushSearch:assetFilter).Text.Trim();
  foreach(var name in values.Where(n=>!String.IsNullOrEmpty(n)&&(term==""?ParentBrushPath(n)==path:n.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)).Distinct().OrderBy(x=>x)){
   string dest=name;var card=new Surface{Tag=dest,Cursor=Cursors.Hand,BackColor=panel,Margin=new Padding(3)};
   card.Paint+=(s,e)=>{
    int k=card.Width;float z=k/100f;var g=e.Graphics;g.Clear(panel);if(card.BackColor!=panel)EditorShape.Fill(g,Rectangle.Inflate(card.ClientRectangle,-1,-1),card.BackColor,10);g.ScaleTransform(z,z);
    using(var back=new SolidBrush(Color.FromArgb(207,144,59)))using(var front=new SolidBrush(Color.FromArgb(255,203,110))){
     g.FillRectangle(back,23,15,22,10);g.FillRectangle(back,23,21,52,32);
     g.FillPolygon(front,new[]{new Point(23,54),new Point(27,26),new Point(79,26),new Point(75,54)});
    }
    g.ResetTransform();TextRenderer.DrawText(g,dest.Split('/').Last(),Font,new Rectangle(3,k*58/100,k-6,card.Height-k*58/100),Color.WhiteSmoke,TextFormatFlags.HorizontalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
   };
   card.MouseEnter+=delegate{card.BackColor=selectedFiles.Contains(dest)?active:tile;};
   card.MouseLeave+=delegate{card.BackColor=selectedFiles.Contains(dest)?active:panel;};
   card.MouseDown+=(s,e)=>{
    if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
    foreach(Control prior in flow.Controls)if(prior.Tag is string)prior.BackColor=panel;
    selectedFiles.Clear();selectedFiles.Add(dest);MakePrimary(dest);card.BackColor=active;card.Focus();
   };
   card.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Browse(brushes,dest,true);};
   var actions=new ContextMenuStrip();
   Command(actions,BF("Open folder","Abrir pasta"),()=>Browse(brushes,dest,true));
   FileCopyActions(actions,()=>dest,true);
   Command(actions,BF("Delete folder…","Excluir pasta…"),()=>RemoveLibraryFolder(dest));
   card.ContextMenuStrip=actions;card.Disposed+=delegate{menus.Remove(actions);actions.Dispose();};
   MoveCardGesture(card,dest);hints.SetToolTip(card,dest);if(!brushes)HookFolderDrop(card,()=>dest);
   flow.Controls.Add(card);
  }
  Breadcrumbs(brushes);
 }
}