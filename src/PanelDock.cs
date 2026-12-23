using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 readonly Dictionary<char,Form> detached=new Dictionary<char,Form>();
 void FloatPanel(char id){
  if(id=='S'||run!=null||detached.ContainsKey(id))return;
  var port=ports[id];
  var floating=new Form{Text=TabName(id)+"  •  Astéria",Icon=Icon,BackColor=panel,ShowInTaskbar=false,
   FormBorderStyle=FormBorderStyle.SizableToolWindow,StartPosition=FormStartPosition.CenterParent,KeyPreview=true,
   MinimumSize=new Size(340,260),ClientSize=new Size(Math.Max(360,Math.Min(880,port.Width)),Math.Max(365,Math.Min(730,port.Height)))};
  if(testing){floating.Opacity=0;floating.StartPosition=FormStartPosition.Manual;floating.Location=new Point(-30000,-30000);}
  detached[id]=floating;floating.Controls.Add(port);port.Dock=DockStyle.Fill;port.Visible=true;
  floating.Resize+=delegate{if(!floating.IsDisposed&&floating.WindowState!=FormWindowState.Minimized)FitPort(id,port.Width,port.Height);};
  floating.KeyDown+=(s,e)=>{if(Shortcut(e))e.SuppressKeyPress=true;};
  floating.FormClosing+=(s,e)=>{
   if(IsDisposed||Disposing||e.CloseReason==CloseReason.FormOwnerClosing)return;
   detached.Remove(id);port.Dock=DockStyle.None;Controls.Add(port);port.Enabled=run==null;
   if(run==null)ActivatePanel(id);else Arrange();
  };
  floating.Show(this);FitPort(id,port.Width,port.Height);Arrange();
 }
 // A leaf owns a tab order. Internal nodes split the available rectangle.
 sealed class DockGroup {
  internal DockGroup first,second;
  internal string tabs;
  internal char selected;
  internal bool vertical;
  internal int percent;
  internal Rectangle bounds;
  internal DockGroup(string ids){tabs=ids;selected=ids[0];}
  internal DockGroup(bool axis,int fraction,DockGroup a,DockGroup b){vertical=axis;percent=fraction;first=a;second=b;}
  internal string Encode(){
   if(tabs!=null)return tabs+" "+selected;
   return (vertical?"V":"D")+percent+" "+first.Encode()+" "+second.Encode();
  }
  internal static DockGroup Read(Queue<string> words,int depth){
   if(depth>7)throw new InvalidDataException();
   var id=words.Dequeue();
   if(id[0]=='V'||id[0]=='D'){
    int n=int.Parse(id.Substring(1));if(n<5||n>95)throw new InvalidDataException();
    return new DockGroup(id[0]=='V',n,Read(words,depth+1),Read(words,depth+1));
   }
   var current=words.Dequeue();if(current.Length!=1||!id.Contains(current))throw new InvalidDataException();
   return new DockGroup(id){selected=current[0]};
  }
  internal IEnumerable<DockGroup> Leaves(){
   if(tabs!=null)yield return this;
   else{foreach(var g in first.Leaves())yield return g;foreach(var g in second.Leaves())yield return g;}
  }
 }
 DockGroup layoutRoot;
 readonly Dictionary<char,Panel> ports=new Dictionary<char,Panel>();
 readonly Dictionary<char,Button> tabButtons=new Dictionary<char,Button>();
 readonly Dictionary<DockGroup,Panel> gutters=new Dictionary<DockGroup,Panel>();
 readonly Panel[] guides={new Panel(),new Panel(),new Panel(),new Panel()};
 readonly Label dropTip=new Label{AutoSize=true,Padding=new Padding(6)};
 bool arrangingDock,draggingTab;
 Point tabDown;
 char dragged;
 DockGroup targetGroup;
 int destination;
 string LayoutPath{get{return Path.Combine(testing?evidenceDir??Path.GetTempPath():Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria"),"panels-v1.txt");}}
 string TabName(char id){return id=='O'?BF("Objects","Objetos"):id=='G'?"Git":Ui.T(id=='H'?"Hierarchy":id=='S'?"Scene":id=='L'?"Library":id=='B'?"Brushes":id=='C'?"Console":id=='I'?"Inspector":"Canvas");}
 void StoreLayout(){
  if(layoutRoot==null||bundle!=null)return;
  try{
   string path=LayoutPath;Directory.CreateDirectory(Path.GetDirectoryName(path));
   var tmp=path+Guid.NewGuid().ToString("N");
   File.WriteAllText(tmp,layoutRoot.Encode());if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
  }catch(IOException){Message(Ui.T("Layout not saved"));}catch(UnauthorizedAccessException){Message(Ui.T("Layout not saved"));}
 }
 DockGroup DecodeLayout(string text){
  var q=new Queue<string>(text.Trim().Split(' '));var root=DockGroup.Read(q,0);
  string ids=new string(String.Concat(root.Leaves().Select(g=>g.tabs)).OrderBy(v=>v).ToArray());
  if(q.Count>0||(ids!="ABCHILS"&&ids!="ACHILS"&&ids!="ACHILOS"&&ids!="ACGHILOS"))throw new InvalidDataException();
  if(!ids.Contains("G")){var host=root.Leaves().First(g=>g.tabs.Contains("L"));host.tabs=host.tabs.Replace("L","LG");}
  if(!ids.Contains("O")){var host=root.Leaves().First(g=>g.tabs.Contains("H"));host.tabs=host.tabs.Replace("H","OH");host.selected='O';}
  if(ids=="ABCHILS"){
   var old=root.Leaves().First(g=>g.tabs.Contains("B"));
   old.tabs=old.tabs.Replace("B","");
   if(old.tabs.Length==0)root=ReplaceGroup(root,old,null);
   else if(old.selected=='B')old.selected=old.tabs.Contains("L")?'L':old.tabs[0];
  }
  return root;
 }
 void ResetDock(){
  foreach(var tool in detached.Values.ToArray())tool.Close();
  layoutRoot=DecodeLayout("V19 OH O V72 D62 S S LC L IA I");hideRight=hideLeft=large=false;focus.Text="⛶";
  Arrange();StoreLayout();
 }
 DockGroup GroupOf(char id){return layoutRoot.Leaves().First(g=>g.tabs.IndexOf(id)>=0);}
 void ActivatePanel(char id,bool user=false){
  if(layoutRoot==null)return;
  if(detached.ContainsKey(id)){detached[id].Activate();return;}
  if(id=='H'||id=='O')hideLeft=false;if(id=='I'||id=='A')hideRight=false;
  if(id!='S'&&large){large=false;focus.Text="⛶";}
  GroupOf(id).selected=id;
  Arrange();
  if(user){
   if(id=='A'&&run==null&&!layoutMode&&scene.Canvas.Created)SelectRect(null);

   if(id=='I'&&layoutMode)ExitLayout();
   StoreLayout();
  }
 }
 void InitDock(){
  if(bundle!=null)return;
  shelf.Visible=false;logTitle.Visible=false;
  foreach(char key in "OHSLGCIA"){
   char id=key;
   var port=new Panel{BackColor=panel,AutoScroll=id=='I'||id=='H'||id=='S'||id=='B'||id=='L'};
   ports.Add(id,port);Controls.Add(port);
   var tab=new SoftButton{Text=TabName(id),FlatStyle=FlatStyle.Flat,Font=Face(9,true),ForeColor=Color.White,TabStop=false,Cursor=Cursors.Hand,Tag=id};
   tab.FlatAppearance.BorderSize=0;Controls.Add(tab);tabButtons.Add(id,tab);
   if(id!='S'){var menu=ExtraMenu();Command(menu,Ui.T("Float panel"),()=>FloatPanel(id));tab.ContextMenuStrip=menu;}
   tab.MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Left)return;tabDown=tab.PointToScreen(e.Location);dragged=id;tab.Capture=true;};
   tab.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left&&dragged==id&&tab.Capture)DragTab(PointToClient(tab.PointToScreen(e.Location)));};
   tab.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left&&dragged==id)ReleaseTab();};
   tab.MouseCaptureChanged+=delegate{if(!tab.Capture&&dragged==id&&Control.MouseButtons!=MouseButtons.None)CancelDockDrag();};
  }
  foreach(var g in guides){Controls.Add(g);g.BackColor=mint;g.Visible=false;}
  Controls.Add(dropTip);dropTip.BackColor=mint;dropTip.ForeColor=ink;dropTip.Visible=false;
  Deactivate+=delegate{CancelDockDrag();};
  ports['H'].Controls.Add(left);ports['I'].Controls.Add(right);ports['A'].Controls.Add(rectDock);
  ports['S'].Controls.Add(bar);ports['S'].Controls.Add(view);
  ports['L'].Controls.Add(dock);brushDock.Hide();
  ports['C'].Controls.Add(output);output.Dock=DockStyle.Fill;ports['C'].Padding=new Padding(9);
  
  var canvasStart=Btn(ports['A'],Ui.T("Open Canvas"),12,14,200,EditCanvas);
  canvasStart.SendToBack();
  try{layoutRoot=DecodeLayout(File.ReadAllText(LayoutPath));}
  catch(Exception){layoutRoot=DecodeLayout("V19 OH O V72 D62 S S LC L IA I");}
  InitProjectBrowsers();InitObjectTree();InitGit();Arrange();DarkBars(this);
 }
 void CancelDockDrag(){
  dragged='\0';draggingTab=false;targetGroup=null;
  foreach(var line in guides)line.Hide();dropTip.Hide();
 }
 void DragTab(Point at){
  if(!draggingTab&&Rectangle.Inflate(new Rectangle(PointToClient(tabDown),Size.Empty),5,5).Contains(at))return;
  draggingTab=true;targetGroup=layoutRoot.Leaves().FirstOrDefault(g=>g.bounds.Contains(at));
  if(targetGroup==null){foreach(var l in guides)l.Hide();dropTip.Hide();return;}
  var r=targetGroup.bounds;double x=(double)(at.X-r.Left)/r.Width,y=(double)(at.Y-r.Top)/r.Height;
  destination=at.Y<r.Top+28?0:x<.24?1:x>.76?2:y<.26||at.Y<r.Top+44?3:y>.74?4:0;
  if(destination==1||destination==2){r.Width/=2;if(destination==2)r.X+=r.Width;}
  if(destination==3||destination==4){r.Height/=2;if(destination==4)r.Y+=r.Height;}
  guides[0].Bounds=new Rectangle(r.X,r.Y,r.Width,3);guides[1].Bounds=new Rectangle(r.X,r.Bottom-3,r.Width,3);
  guides[2].Bounds=new Rectangle(r.X,r.Y,3,r.Height);guides[3].Bounds=new Rectangle(r.Right-3,r.Y,3,r.Height);
  foreach(var l in guides){l.Show();l.BringToFront();}
  dropTip.Text=destination==0?BF("Group tabs","Agrupar abas"):BF("Split panel","Dividir painel");
  dropTip.Location=new Point(r.X+8,r.Y+8);dropTip.Show();dropTip.BringToFront();
 }
 void ReleaseTab(){
  char id=dragged;var target=targetGroup;int side=destination;bool move=draggingTab;CancelDockDrag();
  if(!move)ActivatePanel(id,true);
  else if(target!=null)MovePanel(id,target,side);
 }
 DockGroup ReplaceGroup(DockGroup node,DockGroup from,DockGroup to){
  if(node==from)return to;
  if(node.tabs==null){
   node.first=ReplaceGroup(node.first,from,to);node.second=ReplaceGroup(node.second,from,to);
   if(node.first==null)return node.second;if(node.second==null)return node.first;
  }
  return node;
 }
 void MovePanel(char id,DockGroup dest,int side){
  var source=GroupOf(id);if(source==dest&&source.tabs.Length==1)return;
  source.tabs=source.tabs.Replace(id.ToString(),"");
  if(source.tabs.Length==0)layoutRoot=ReplaceGroup(layoutRoot,source,null);
  else if(source.selected==id)source.selected=source.tabs[0];
  if(side==0){dest.tabs+=id;dest.selected=id;}
  else{
   var one=new DockGroup(id.ToString());bool before=side==1||side==3;
   layoutRoot=ReplaceGroup(layoutRoot,dest,new DockGroup(side<=2,50,before?one:dest,before?dest:one));
  }
  Arrange();StoreLayout();
 }
 // The inspector needs its full width, plus the scroll bar when it is short.
 int Inspectors(DockGroup node){return 306;}
 bool PanelEnabled(char id){return !detached.ContainsKey(id)&&(!large||id=='S')&&(!hideLeft||id!='H'&&id!='O')&&(!hideRight||id!='I'&&id!='A');}
 bool HasPanel(DockGroup node){return node.Leaves().Any(l=>l.tabs.Any(PanelEnabled));}
 void PositionGroup(DockGroup node,Rectangle r){
  if(node.tabs!=null){
   node.bounds=r;
   var tabs=node.tabs.Where(PanelEnabled).ToArray();if(tabs.Length==0)return;
   char activeId=tabs.Contains(node.selected)?node.selected:tabs[0];
   int x=r.X;
   foreach(char id in tabs){
    var button=tabButtons[id];button.Text=TabName(id);
    int w=Math.Max(1,Math.Min(100,r.Width/tabs.Length));
    button.SetBounds(x,r.Y,w,27);x+=w;button.BackColor=id==activeId?active:ink;button.ForeColor=id==activeId?Color.FromArgb(216,205,255):dim;button.Visible=true;
    var port=ports[id];port.SetBounds(r.X,r.Y+28,r.Width,Math.Max(1,r.Height-28));port.Visible=id==activeId;
    FitPort(id,port.Width,port.Height);
   }
   return;
  }
  if(!HasPanel(node.first)){PositionGroup(node.second,r);return;}
  if(!HasPanel(node.second)){PositionGroup(node.first,r);return;}
  node.bounds=r;bool v=node.vertical;int extent=(v?r.Width:r.Height)-6;
  int min=Math.Max(1,Math.Min(extent/2,v?176:112));
  int a=Math.Max(min,Math.Min(extent-min,(int)Math.Round(extent*node.percent/100d)));
  if(!v&&node.second.tabs!=null&&node.second.tabs.Contains("L")&&extent>=425)a=Math.Min(a,extent-199);
  if(v&&extent>=550){
   if(node.first.Leaves().Any(g=>g.tabs.Contains("H")||g.tabs.Contains("O")))a=Math.Max(a,236);
   if(node.second.Leaves().Any(g=>g.tabs.Contains("I")||g.tabs.Contains("A")))a=Math.Min(a,extent-Inspectors(node.second));
  }
  var l=r;var b=r;var seam=r;
  if(v){l.Width=a;b.X+=a+6;b.Width=Math.Max(1,extent-a);seam.X+=a;seam.Width=6;}
  else{l.Height=a;b.Y+=a+6;b.Height=Math.Max(1,extent-a);seam.Y+=a;seam.Height=6;}
  Panel grip;
  if(!gutters.TryGetValue(node,out grip)){
   grip=new Panel{BackColor=ink,Cursor=v?Cursors.VSplit:Cursors.HSplit};
   gutters[node]=grip;Controls.Add(grip);
   grip.MouseEnter+=delegate{grip.BackColor=mint;};grip.MouseLeave+=delegate{grip.BackColor=ink;};
   grip.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)grip.Capture=true;};
   grip.MouseMove+=(s,e)=>{
    if(!grip.Capture||e.Button!=MouseButtons.Left)return;
    var q=PointToClient(grip.PointToScreen(e.Location));var box=node.bounds;
    var n=100*(v?q.X-box.X:q.Y-box.Y)/Math.Max(1,(v?box.Width:box.Height)-6);
    n=Math.Max(5,Math.Min(95,n));if(node.percent!=n){node.percent=n;Arrange();}
   };
   grip.MouseUp+=delegate{grip.Capture=false;StoreLayout();};
  }
  grip.Bounds=seam;grip.Visible=true;PositionGroup(node.first,l);PositionGroup(node.second,b);
 }
 void ArrangeDock(int w,int h){
  if(arrangingDock||layoutRoot==null)return;
  arrangingDock=true;SuspendLayout();
  try{
   foreach(var pair in ports){if(!PanelEnabled(pair.Key)){if(!detached.ContainsKey(pair.Key))pair.Value.Hide();tabButtons[pair.Key].Hide();}}
   foreach(var leaf in layoutRoot.Leaves())leaf.bounds=Rectangle.Empty;
   foreach(var g in gutters.Keys.ToArray()){
    if(!InTree(layoutRoot,g)){gutters[g].Dispose();gutters.Remove(g);}
    else if(!HasPanel(g.first)||!HasPanel(g.second))gutters[g].Hide();
   }
   PositionGroup(layoutRoot,new Rectangle(5,53,w-10,h-83));
   if(p!=null)Dimensions();
  }finally{ResumeLayout();arrangingDock=false;}
 }
 bool InTree(DockGroup root,DockGroup n){return n==root||root.tabs==null&&(InTree(root.first,n)||InTree(root.second,n));}
 void FitPort(char id,int w,int h){
  var port=ports[id];var pt=port.AutoScrollPosition;
  if(id=='H'){
   left.SetBounds(pt.X,pt.Y,Math.Max(220,w-2),Math.Max(220,h-4));
   objects.SetBounds(6,68,left.Width-12,Math.Max(80,left.Height-113));
   sceneSearch.Width=Math.Max(60,left.Width-155);inView.Left=sceneSearch.Right+10;
   count.Left=left.Width-count.Width-12;
   foreach(Control c in left.Controls)if(c is Button)c.Top=left.Height-39;
  }else if(id=='O')FitObjectPane(w,h);
  else if(id=='G')FitGit(w,h);
  else if(id=='I'){
   right.SetBounds(pt.X,pt.Y,Math.Max(286,w-2-(h<456?17:0)),Math.Max(452,h-4));right.Visible=true;
   FitInspector(h);
  }else if(id=='A'){rectDock.SetBounds(0,0,w,h);rectDock.Visible=layoutMode;}
  else if(id=='S'){
   int cw=Math.Max(401,w);bar.SetBounds(pt.X,pt.Y,cw,40);
   focus.Left=cw-38;grid.Left=cw-111;scaleInfo.Left=cw-243;LayoutMaps();ShowSceneTool();
   view.SetBounds(pt.X,pt.Y+40,cw,Math.Max(96,h-40-(cw>w?18:0)));
   int bw=view.Height<430?330:310;
   brushInspector.AutoScroll=true;brushInspector.AutoScrollMinSize=new Size(306,426);
   brushInspector.SetBounds(cw-bw-6,0,bw,Math.Min(430,view.Height));brushSettings.Height=164;
  }else if(id=='L')FitBrowser(false,w,h,pt);
 }
 static int heightForList(int h){return h<666?64:h<780?96:128;}
}