using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Handle the initial row hit before native drag tracking can change the caret.
// The rows live here and only the ones on screen are drawn, so a scene can have any number of objects.
sealed class HierarchyList:Control {
 internal sealed class RowList {
  internal List<object> All=new List<object>();
  internal int Count{get{return All.Count;}}internal object this[int i]{get{return All[i];}}
  internal bool Contains(object row){return All.Contains(row);}
  internal int IndexOf(object row){return row==null?-1:All.IndexOf(row);}
 }
 internal readonly RowList Items=new RowList();
 internal int ItemHeight=26;int first,chosen=-1,wheel;readonly VScrollBar bar=new VScrollBar{Visible=false,Cursor=Cursors.Default,TabStop=false};
 internal event EventHandler SelectedIndexChanged;internal event DrawItemEventHandler DrawItem;
 internal HierarchyList(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);TabStop=true;
  Controls.Add(bar);bar.ValueChanged+=delegate{if(bar.Value!=first){first=bar.Value;Invalidate();}};
 }
 int Shown{get{return Math.Max(1,Height/ItemHeight);}}
 int Last{get{return Math.Max(0,Items.Count-Shown);}}
 internal int RowWidth{get{return Math.Max(1,ClientSize.Width-(bar.Visible?bar.Width:0));}}
 internal int TopIndex{get{return first;}set{int n=Math.Max(0,Math.Min(Last,value));if(n==first)return;first=n;if(bar.Visible)bar.Value=n;Invalidate();}}
 internal int SelectedIndex{
  get{return chosen;}
  set{int n=value<0||value>=Items.Count?-1:value;if(n==chosen)return;chosen=n;Reveal();Invalidate();if(SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}
 }
 internal object SelectedItem{get{return chosen<0?null:Items[chosen];}set{SelectedIndex=Items.IndexOf(value);}}
 void Reveal(){if(chosen<0)return;if(chosen<first)TopIndex=chosen;else if(chosen>=first+Shown)TopIndex=chosen-Shown+1;}
 // Keeps the place of the scroll and the selected row.
 internal void SetRows(List<object> rows){
  var now=SelectedItem;Items.All=rows;chosen=now==null?-1:chosen<rows.Count&&rows[chosen]==now?chosen:rows.IndexOf(now);Fit();Invalidate();
 }
 void Fit(){
  first=Math.Max(0,Math.Min(Last,first));bool need=Items.Count>Shown;
  if(need){bar.SetBounds(ClientSize.Width-bar.Width,0,bar.Width,ClientSize.Height);bar.Minimum=0;bar.LargeChange=Shown;bar.SmallChange=1;bar.Maximum=Items.Count-1;bar.Value=first;}
  if(bar.Visible!=need)bar.Visible=need;
 }
 internal int IndexFromPoint(Point at){if(at.X<0||at.Y<0||at.X>=RowWidth||at.Y>=Height)return -1;int n=first+at.Y/ItemHeight;return n<Items.Count?n:-1;}
 protected override void OnResize(EventArgs e){base.OnResize(e);if(Items!=null&&bar!=null)Fit();}
 protected override void OnPaint(PaintEventArgs e){
  e.Graphics.Clear(BackColor);
  for(int i=first,y=0;i<Items.Count&&y<Height;i++,y+=ItemHeight){
   var row=new Rectangle(0,y,RowWidth,ItemHeight);if(!e.ClipRectangle.IntersectsWith(row)||DrawItem==null)continue;
   DrawItem(this,new DrawItemEventArgs(e.Graphics,Font,row,i,i==chosen?DrawItemState.Selected:DrawItemState.None));
  }
 }
 protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);wheel+=e.Delta;int n=wheel/40;wheel-=n*40;TopIndex-=n;}
 protected override bool IsInputKey(Keys key){var k=key&Keys.KeyCode;return k==Keys.Up||k==Keys.Down||base.IsInputKey(key);}
 protected override void OnKeyDown(KeyEventArgs e){
  base.OnKeyDown(e);if(e.Handled||Items.Count==0||e.Control||e.Alt)return;int n=chosen;
  switch(e.KeyCode){case Keys.Up:n--;break;case Keys.Down:n++;break;case Keys.PageUp:n-=Shown;break;case Keys.PageDown:n+=Shown;break;case Keys.Home:n=0;break;case Keys.End:n=Items.Count-1;break;default:return;}
  e.Handled=true;SelectedIndex=Math.Max(0,Math.Min(Items.Count-1,n));
 }
 internal Action<int,Keys> PressRow;
 internal bool Dispatching;
 internal Func<object,int,bool> Disclose;
 internal static Keys ClickKeys(IntPtr flags){
  long f=flags.ToInt64();
  return ((f&8)!=0?Keys.Control:Keys.None)|((f&4)!=0?Keys.Shift:Keys.None);
 }
 protected override void WndProc(ref Message m){
  if(PressRow!=null&&(m.Msg==0x201||m.Msg==0x203)){
   int index=IndexFromPoint(new Point(m.LParam.ToInt32()));
   Keys keys=ClickKeys(m.WParam);
   if(index<0||Dispatching)return;
   Dispatching=true;
   try{
    Focus();
    if(keys==Keys.None&&index<Items.Count&&Disclose!=null&&Disclose(Items[index],new Point(m.LParam.ToInt32()).X))return;
    if(m.Msg==0x203&&keys==Keys.None&&SelectedIndex==index)OnDoubleClick(EventArgs.Empty);
    else PressRow(index,keys);
   }finally{Dispatching=false;}
   return;
  }
  base.WndProc(ref m);
 }
}
partial class Studio {
 Item hierarchyAnchor;
 void SelectRow(int index,Keys keys){
  if(index<0||index>=objects.Items.Count)return;
  object row=objects.Items[index];
  bool ctrl=(keys&Keys.Control)!=0;
  if(row is Asteria.Canvas2D||row is Asteria.Widget){
   SelectRect(ctrl&&layoutMode&&row==widget?null:row as Asteria.Widget);
   return;
  }
  Item target=row as Item;
  if(target==null){SelectItem(null);busy=true;objects.SelectedItem=row;busy=false;return;}
  var anchor=hierarchyAnchor;
  int start=anchor==null?-1:objects.Items.IndexOf(anchor);
  if((keys&Keys.Shift)!=0&&start>=0){
   var range=objects.Items.All.Skip(Math.Min(start,index)).Take(Math.Abs(start-index)+1).OfType<Item>();
   if(ctrl)range=groupItems.Concat(range);
   SetGroup(range.Where(x=>x!=target).Concat(new[]{target}));
   hierarchyAnchor=anchor;
  }else if(ctrl)GroupHit(target,Point.Empty,true);
  else{SelectItem(target);RememberSelection();}
 }
 void CancelSelectionGesture(){
  tree.CancelPress();pendingSingle=dragFile=null;
  if(groupOrigins!=null||drag||rotating||origin!=null||originalWidget!=null)EndDrag();
 }
}
