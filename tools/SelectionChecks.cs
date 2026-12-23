using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;

class SelectionChecks {
 [STAThread] static void Main(){Studio.SelectionChecksMain();}
}
partial class Studio{
 // Local fixture only. Do not modify system keyboard state.
 new static Keys ModifierKeys{get;set;}
 static void SendPointer(Control ctl,int msg,int flags,Point point){
  var message=System.Windows.Forms.Message.Create(ctl.Handle,msg,new IntPtr(flags),new IntPtr((point.Y<<16)|(point.X&65535)));
  ctl.GetType().GetMethod("WndProc",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ctl,new object[]{message});
 }
 Point RowPoint(int index){
  var r=objects.GetItemRectangle(index);return new Point(30,r.Top+10);
 }
 static Keys Flags(int flags){return ((flags&8)!=0?Keys.Control:Keys.None)|((flags&4)!=0?Keys.Shift:Keys.None);}
 void ListPress(int index,int flags,int end){
  ModifierKeys=Flags(flags);
  SendPointer(objects,0x201,1|flags,RowPoint(index));
  for(int i=index+1;i<=end;i++)SendPointer(objects,0x200,1|flags,RowPoint(i));
  SendPointer(objects,0x202,flags,RowPoint(end));ModifierKeys=Keys.None;
 }
 internal static void SelectionChecksMain(){
  Application.EnableVisualStyles();testing=true;
  evidenceDir=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"))).FullName;
  using(var form=new Studio()){
   form.WindowState=FormWindowState.Normal;form.Opacity=0;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;
   form.Location=new Point(-30000,-30000);form.Size=new Size(1400,900);form.Show();form.Arrange();
   form.CheckSelection();
  }
 }
 void Verify(bool ok,string label){
  if(!ok){Console.WriteLine("FAILED "+label);Environment.Exit(1);}
  Console.WriteLine("OK "+label);
 }
 void CheckSelection(){
  var data=Project.ClassicFixture();var stage=data.Scenes[0];stage.Items.Clear();
  for(int i=0;i<8;i++)data.Place(1,100+i*80,250,48,48,1,null).Name="Object "+i;
  SetProject(data,null);var list=scene.Items;objects.TopIndex=0;
  SelectItem(list[0]);ListPress(1,8,5);
  Console.WriteLine("Ctrl down on row 1, move over rows 2..5, up: "+String.Join(",",groupItems.Select(t=>t.Name)));
  Verify(groupItems.SequenceEqual(list.Take(2)),"row locked on down");
  ListPress(1,8,1);Verify(groupItems.Count==1&&pick==list[0],"toggle primary off");
  ListPress(5,0,5);ListPress(1,4,1);Verify(groupItems.Count==5&&pick==list[1],"reverse range");
  ListPress(4,4,4);Verify(groupItems.Count==2&&groupItems.Contains(list[5]),"range shrinks");
  SelectItem(list[0]);ModifierKeys=Keys.Control;
  for(int i=1;i<=5;i++)objects.SelectedIndex=i;
  Console.WriteLine("Five selection notifications, no clicks: "+groupItems.Count);
  Verify(groupItems.Count==1,"notifications are not clicks");
  ModifierKeys=Keys.Shift;SelectItem(list[0]);
  var point=Point.Round(Viewport().Screen(new PointF(list[1].X,list[1].Y)));
  Down(view,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));EndDrag();
  Console.WriteLine("Shift click on one sprite: "+groupItems.Count);ModifierKeys=Keys.None;
  Verify(groupItems.Count==1&&pick==list[1],"single Shift scene hit");
  list[2].X=list[1].X;list[2].Y=list[1].Y;
  SelectItem(list[0]);ModifierKeys=Keys.Control;
  Down(view,new MouseEventArgs(MouseButtons.Left,1,point.X,point.Y,0));ModifierKeys=Keys.None;
  Verify(groupItems.Count==2&&pick==list[2]&&objects.SelectedItem==pick,"topmost only and list sync");
  GroupHit(pick,Local(point),false);OnDeactivate(EventArgs.Empty);
  Verify(groupOrigins==null&&groupItems.Count==2,"deactivation stops drag");
  bindings=defaults.ToArray();view.Focus();HandleBinding(new KeyEventArgs(Keys.Control|Keys.A));
  Verify(groupItems.Count==8,"explicit scene Ctrl+A");
  NewWidget(Asteria.WidgetKind.Button);var button=widget;
  var bounds=scene.Canvas.Bounds(widget,LayoutSize);
  var center=new Point((int)(bounds.Left+bounds.Width/2),(int)(bounds.Top+bounds.Height/2));
  ModifierKeys=Keys.Control;RectDown(center);Verify(widget==null&&layoutMode,"Canvas deselect");
  RectDown(center);ModifierKeys=Keys.None;view.Focus();HandleBinding(new KeyEventArgs(Keys.Control|Keys.A));
  Verify(widget==button&&groupItems.Count==0&&originalWidget==null,"Canvas isolated");
  root.ExpandAll();var file=Nodes(root).First(n=>n.Tag is Asset);file.EnsureVisible();
  PressFile(file.Tag,Keys.None,false,false);
  var pt=new Point(file.Bounds.Left+5,file.Bounds.Top+5);
  SendPointer(tree,0x201,9,pt);SendPointer(tree,0x200,9,new Point(pt.X+18,pt.Y));SendPointer(tree,0x202,8,pt);
  Verify(!selectedFiles.Contains(file.Tag)&&moving==null,"asset Ctrl removal survives pointer motion");
 }
}
