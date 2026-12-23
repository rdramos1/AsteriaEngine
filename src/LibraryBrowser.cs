using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.IO;

// TreeView normally selects a single node before ItemDrag. Capture the file
// gesture first, keeping the native folder, keyboard and expander behavior.
sealed class AssetTree : TreeView {
 internal Action<TreeNode,Keys,bool> Press;
 internal Action<TreeNode> ReleaseFile,BeginFiles;
 TreeNode pressed;
 internal void CancelPress(){if(pressed!=null){pressed=null;Capture=false;}}
 Point origin;
 protected override void WndProc(ref Message message){
  int msg=message.Msg;
  if(Press!=null&&(msg==0x201||msg==0x204)){
   var point=new Point(message.LParam.ToInt32());
   var node=GetNodeAt(point);
   if(node!=null&&!(node.Tag is string)){
    CancelPress();Keys keys=HierarchyList.ClickKeys(message.WParam);
    Focus();Press(node,keys,msg==0x204);
    if(msg==0x201&&keys==Keys.None){pressed=node;origin=point;Capture=true;}
    return;
   }
  }
  if(pressed!=null&&msg==0x200){
   if((message.WParam.ToInt64()&1)==0){CancelPress();return;}
   var point=new Point(message.LParam.ToInt32());
   if(Math.Abs(point.X-origin.X)+Math.Abs(point.Y-origin.Y)>=7){
    var node=pressed;pressed=null;Capture=false;BeginFiles(node);
   }
   return;
  }
  if(pressed!=null&&msg==0x202){
   var node=pressed;pressed=null;Capture=false;ReleaseFile(node);return;
  }
  if(msg==0x215)pressed=null;
  base.WndProc(ref message);
 }
 internal void Gesture(Point pt){
  var press=Message.Create(Handle,0x201,new IntPtr(1),new IntPtr((pt.Y<<16)|pt.X));
  WndProc(ref press);
  var move=Message.Create(Handle,0x200,new IntPtr(1),new IntPtr((pt.Y<<16)|(pt.X+14)));
  WndProc(ref move);
 }
 internal void FeedDrag(DragEventArgs e,bool drop){if(drop)OnDragDrop(e);else OnDragOver(e);}
}
partial class Studio {
 readonly HashSet<object> selectedFiles=new HashSet<object>();
 object rangeOrigin,pendingSingle;
 bool settingPrimary;
 string browsePath="";
 readonly Timer scrollDrag=new Timer{Interval=65};
 TreeNode highlight;
 Point dragPoint;
 int hoverTicks;
 object[] moving;
 IEnumerable<object> TreeFiles(){
  for(TreeNode n=root;n!=null;n=n.NextVisibleNode)if(!(n.Tag is string))yield return n.Tag;
 }
 object[] FileOrder(bool thumbnails){
  if(thumbnails)return cards.Controls.Cast<Control>().Where(c=>c.Visible&&!(c.Tag is string)&&!(c.Tag is SceneBrush)).Select(c=>c.Tag).ToArray();
  return TreeFiles().ToArray();
 }
 void RefreshSelection(){
  foreach(var n in Nodes(root)){
   n.BackColor=n==highlight?mint:selectedFiles.Contains(n.Tag)?active:ink;
   if(n.Tag is string)n.ForeColor=n==highlight?ink:n==root?mint:Color.FromArgb(255,211,130);
  }
  hints.SetToolTip(tree,Ui.T("Assets")+" / "+browsePath);hints.SetToolTip(selection,Ui.T("Assets")+" / "+browsePath);
  selection.Text=selectedFiles.Count>1?selectedFiles.Count+Ui.T(" selected"):Ui.T("Assets")+(browsePath==""?"":"  /  "+browsePath)+(Resource() is string||Resource()==null?"":"   ›   "+Project.FileNameOf(Resource()));
  cards.Invalidate(true);tree.Invalidate();
 }
 void NavigationChanged(){
  if(settingPrimary)return;
  var item=Resource();selectedFiles.Clear();rangeOrigin=pendingSingle=null;
  if(item!=null&&!(item is string)){selectedFiles.Add(item);rangeOrigin=item;}
  brushPath=browsePath=Folder();FilterCards();RefreshSelection();
 }
 void MakePrimary(object obj){
  var n=Nodes(root).FirstOrDefault(node=>Object.Equals(node.Tag,obj))??root;
  settingPrimary=true;
  try{tree.SelectedNode=n;n.EnsureVisible();}finally{settingPrimary=false;}
  RefreshSelection();
 }
 void PressFile(object obj,Keys modifiers,bool right,bool fromCards){
  pendingSingle=null;
  if(right&&selectedFiles.Contains(obj)){MakePrimary(obj);return;}
  bool ctrl=!right&&(modifiers&Keys.Control)!=0,shift=!right&&(modifiers&Keys.Shift)!=0;
  if(shift){
   var list=FileOrder(fromCards);int a=Array.IndexOf(list,rangeOrigin),b=Array.IndexOf(list,obj);
   if(a<0){a=b;rangeOrigin=obj;}
   if(!ctrl)selectedFiles.Clear();
   if(a>=0&&b>=0)for(int i=Math.Min(a,b);i<=Math.Max(a,b);i++)selectedFiles.Add(list[i]);
   if(rangeOrigin==null)rangeOrigin=obj;
  }else if(ctrl){
   if(!selectedFiles.Add(obj))selectedFiles.Remove(obj);rangeOrigin=obj;
  }else{
   if(selectedFiles.Contains(obj)&&selectedFiles.Count>1)pendingSingle=obj;
   else{selectedFiles.Clear();selectedFiles.Add(obj);}
   rangeOrigin=obj;
  }
  MakePrimary(selectedFiles.Contains(obj)?obj:selectedFiles.FirstOrDefault()??(object)browsePath);
 }
 void ReleaseSelection(object obj){
  if(pendingSingle==obj){selectedFiles.Clear();selectedFiles.Add(obj);rangeOrigin=obj;MakePrimary(obj);}
  pendingSingle=null;
 }
 void SelectAllFiles(bool thumbnails){
  var order=FileOrder(thumbnails);
  selectedFiles.Clear();selectedFiles.UnionWith(order);rangeOrigin=order.FirstOrDefault();pendingSingle=null;
  MakePrimary(rangeOrigin??(object)browsePath);
 }
 void ParentFolder(){
  var index=browsePath.LastIndexOf('/');
  string parent=index<0?"":browsePath.Substring(0,index);
  assetFilter.Clear();tree.SelectedNode=Nodes(root).First(n=>Object.Equals(n.Tag,parent));tree.SelectedNode.EnsureVisible();
  NavigationChanged();cards.Focus();
 }
 bool AssetKeys(KeyEventArgs e){
  if(run!=null||bundle!=null||(!tree.ContainsFocus&&!cards.ContainsFocus))return false;
  if(e.Control&&e.KeyCode==Keys.A){SelectAllFiles(cards.ContainsFocus);return true;}
  if(e.KeyData==(Keys.Control|Keys.C)){Safe(()=>CopyFiles(false));return true;}
  if(e.KeyData==(Keys.Control|Keys.X)){Safe(()=>CopyFiles(true));return true;}
  if(e.KeyData==(Keys.Control|Keys.V)){Safe(()=>PasteFiles(browsePath));return true;}
  if(e.KeyData==(Keys.Control|Keys.D)){Safe(DuplicateFiles);return true;}
  if(e.KeyCode==Keys.Back||e.Alt&&e.KeyCode==Keys.Up){ParentFolder();return true;}
  if(e.Control&&e.Shift&&e.KeyCode==Keys.M){Safe(MoveChooser);return true;}
  if(e.KeyCode==Keys.Delete){
   if(selectedFiles.Count==1){
    var folder=selectedFiles.First() as string;
    if(folder!=null&&folder!="")Safe(()=>RemoveLibraryFolder(folder));
    else Safe(RemoveResource);
   }
   return true;
  }
  return false;
 }
 void MoveChooser(){
  if(selectedFiles.Count==0)return;
  using(var d=Config(Ui.T("Move to folder…"),360)){
   var list=Put(d,new ListBox{IntegralHeight=false},12,12,344,280);
   list.Items.Add(Ui.T("Assets"));foreach(var path in LibraryPaths().OrderBy(v=>v))list.Items.Add(path);
   list.SelectedIndex=0;
   Action apply=()=>{MoveSelection(selectedFiles.ToArray(),list.SelectedIndex==0?"":(string)list.SelectedItem);d.Close();};
   Btn(d,Ui.T("Cancel"),12,307,128,d.Close);Btn(d,Ui.T("Move"),205,307,151,apply,true);
   list.DoubleClick+=(s,e)=>Safe(apply);d.ShowDialog(this);
  }
 }
 void MoveSelection(object[] files,string dest){
  if(files.Length==0||run!=null||dest==null||dest!=""&&!LibraryPaths().Contains(dest))return;
  var entries=new HashSet<object>(p.Library());
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var obj in files){
   if(!entries.Contains(obj))throw new IOException(Ui.T("The asset list changed. Select the files again."));
   string name=Project.FileNameOf(obj);
   if(!names.Add(name)||entries.Any(other=>other!=obj&&String.Equals(Project.DirOf(other),dest,StringComparison.OrdinalIgnoreCase)&&String.Equals(Project.FileNameOf(other),name,StringComparison.OrdinalIgnoreCase))||
      p.Folders.Any(path=>String.Equals(path,(dest+"/"+name).TrimStart('/'),StringComparison.OrdinalIgnoreCase)))
    throw new IOException(Ui.T("Nothing moved. Duplicate name: ")+name);
  }
  if(files.All(obj=>Project.DirOf(obj)==dest))return;
  FlushEdit();
  foreach(var obj in files)Project.SetDir(obj,dest);
  assetFilter.Clear();RefreshTree(files[0]);
  selectedFiles.UnionWith(files);rangeOrigin=files[0];browsePath=dest;FilterCards();RefreshSelection();
  Track(Ui.T("Move assets"));FlushEdit();Message(files.Length+Ui.T(" moved to ")+(dest==""?Ui.T("Assets"):dest));
 }
 void SetHighlight(TreeNode node){
  if(highlight==node)return;
  if(highlight!=null){highlight.BackColor=ink;highlight.ForeColor=highlight==root?mint:Color.FromArgb(255,211,130);}
  highlight=node;hoverTicks=0;
  if(node!=null){node.BackColor=mint;node.ForeColor=ink;}
  tree.Invalidate();
 }
 TreeNode DropFolder(Point pt){
  if(!tree.ClientRectangle.Contains(pt))return null;
  var n=tree.GetNodeAt(pt);return n!=null&&n.Tag is string?n:null;
 }
 void DragPulse(){
  if(moving==null||!tree.ClientRectangle.Contains(dragPoint)){LeaveTree();return;}
  var top=tree.TopNode;if(top==null)return;
  int edge=Math.Min(25,tree.Height/4);
  TreeNode step=dragPoint.Y<edge?top.PrevVisibleNode:dragPoint.Y>=tree.Height-edge?top.NextVisibleNode:null;
  if(step!=null)tree.TopNode=step;
  SetHighlight(DropFolder(dragPoint));
  if(highlight!=null&&++hoverTicks>=8&&!highlight.IsExpanded&&highlight.Nodes.Count>0){
   highlight.Expand();SetHighlight(DropFolder(dragPoint));
  }
 }
 void LeaveTree(){scrollDrag.Stop();SetHighlight(null);}
 readonly Timer gridScroll=new Timer{Interval=38};
 void ScrollFilesAt(Point point){
  if((moving==null&&draggedEntry==null)||!cards.ClientRectangle.Contains(point))return;
  int dy=point.Y<25?-24:point.Y>cards.ClientSize.Height-25?24:0;
  if(dy!=0)cards.AutoScrollPosition=new Point(0,Math.Max(0,-cards.AutoScrollPosition.Y+dy));
 }
 void StageDrag(object obj){
  pendingSingle=null;
  if(!selectedFiles.Contains(obj))PressFile(obj,Keys.None,false,false);
  moving=p.Library().Where(selectedFiles.Contains).ToArray();
 }
 Action<IDataObject> simulatedDrop;
 void DragSelection(Control origin,TreeNode node){
  if(node==null||node.Tag is string||run!=null)return;
  StageDrag(node.Tag);gridScroll.Start();
  try{
   if(testing&&simulatedDrop!=null)simulatedDrop(new DataObject(node));
   else origin.DoDragDrop(node,DragDropEffects.Copy|DragDropEffects.Move);
  }
  finally{gridScroll.Stop();LeaveTree();moving=null;pendingSingle=dragFile=null;}
 }
 void StartBrowser(){
  gridScroll.Tick+=delegate{ScrollFilesAt(cards.PointToClient(Cursor.Position));};FormClosed+=delegate{gridScroll.Dispose();};
  tree.DrawMode=TreeViewDrawMode.OwnerDrawText;
  tree.DrawNode+=(s,e)=>{
   if(e.Node==null||e.Bounds.Height<1)return;
   var node=e.Node;
   bool target=node==highlight,marked=selectedFiles.Contains(node.Tag)||node==tree.SelectedNode;
   var bounds=new Rectangle(e.Bounds.Left,e.Bounds.Top,Math.Max(1,tree.ClientSize.Width-e.Bounds.Left),e.Bounds.Height);
   using(var fill=new SolidBrush(target?mint:marked?active:ink))e.Graphics.FillRectangle(fill,bounds);
   if(marked&&!target)using(var stripe=new SolidBrush(mint))e.Graphics.FillRectangle(stripe,bounds.Left,bounds.Top,3,bounds.Height);
   var fg=target?ink:marked?Color.White:node.ForeColor.IsEmpty?Color.Gainsboro:node.ForeColor;
   var text=(target?"→  ":"")+node.Text;
   TextRenderer.DrawText(e.Graphics,text,tree.Font,new Rectangle(bounds.Left+5,bounds.Top,Math.Max(1,bounds.Width-6),bounds.Height),fg,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  };
  tree.Press=(node,keys,right)=>PressFile(node.Tag,keys,right,false);
  tree.ReleaseFile=node=>ReleaseSelection(node.Tag);
  tree.BeginFiles=node=>DragSelection(tree,node);
  tree.AllowDrop=true;
  tree.DragOver+=(s,e)=>{
   if(moving==null||run!=null){e.Effect=DragDropEffects.None;return;}
   dragPoint=tree.PointToClient(new Point(e.X,e.Y));
   SetHighlight(DropFolder(dragPoint));scrollDrag.Start();
   e.Effect=highlight==null?DragDropEffects.None:DragDropEffects.Move;
  };
  tree.DragLeave+=(s,e)=>LeaveTree();
  tree.DragDrop+=(s,e)=>{
   var target=DropFolder(tree.PointToClient(new Point(e.X,e.Y)));
   var source=moving;LeaveTree();
   if(target!=null&&source!=null)Safe(()=>MoveSelection(source,(string)target.Tag));
  };
  scrollDrag.Tick+=(s,e)=>DragPulse();
  FormClosed+=(s,e)=>scrollDrag.Dispose();
  hints.SetToolTip(tree,Ui.T("Ctrl: toggle • Shift: range • Ctrl+A: all • Backspace: up"));
 }
 void HookCard(Control card,object obj){
  HookWindows(card,()=>browsePath);card.ContextMenuStrip=tree.ContextMenuStrip;
  var model=obj as Prefab;
  if(model!=null){
   DragEventHandler accept=(s,e)=>{if(run==null&&moving!=null&&moving.Any(o=>o is Source||o is Asset&&!((Asset)o).Audio))e.Effect=DragDropEffects.Copy;};
   card.DragEnter+=accept;card.DragOver+=accept;
   card.DragDrop+=(s,e)=>{if(moving!=null&&e.Effect==DragDropEffects.Copy)Safe(()=>DropIntoObject(model,moving.ToArray()));};
  }
  card.MouseDown+=(s,e)=>{
   if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
   if(freeMode||gridModeActive)ExitPaint();dragFile=null;var keys=ModifierKeys;card.Focus();PressFile(obj,keys,e.Button==MouseButtons.Right,true);
   if(e.Button==MouseButtons.Left&&(keys&(Keys.Control|Keys.Shift))==0){dragFile=obj;dragStart=e.Location;}
  };
  card.MouseMove+=(s,e)=>{
   if(dragFile!=obj||e.Button!=MouseButtons.Left||Math.Abs(e.X-dragStart.X)+Math.Abs(e.Y-dragStart.Y)<8)return;
   dragFile=null;DragSelection(card,Nodes(root).FirstOrDefault(n=>n.Tag==obj));
  };
  card.MouseUp+=(s,e)=>{if(dragFile==obj)ReleaseSelection(obj);dragFile=null;};
 }
}
