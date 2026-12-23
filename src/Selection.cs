using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// Handle the initial row hit before native drag tracking can change the caret.
sealed class HierarchyList:ListBox {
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
   var range=objects.Items.Cast<object>().Skip(Math.Min(start,index)).Take(Math.Abs(start-index)+1).OfType<Item>();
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
