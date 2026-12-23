using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using Asteria;

partial class Studio{
 readonly Panel rectDock=new Panel{AutoScroll=true,Visible=false};
 Widget widget,originalWidget;
 Point uiStart;
 int uiHandle;
 bool layoutMode;
 Size LayoutSize{get{return view.ClientSize;}}
 void SetupLayout(){
  rectDock.BackColor=panel;Controls.Add(rectDock);rectDock.Bounds=right.Bounds;
  var menu=objects.ContextMenuStrip;
  foreach(WidgetKind type in Enum.GetValues(typeof(WidgetKind))){
   var kind=type;Command(menu,"+ UI   "+Ui.T(kind.ToString()),()=>NewWidget(kind),"",()=>run==null);
  }
  view.MouseCaptureChanged+=(s,e)=>{if(!view.Capture)EndRect();};
 }
 void ExitLayout(){
  if(!layoutMode)return;
  EndRect();layoutMode=false;rectDock.Visible=false;right.Visible=true;widget=null;if(layoutRoot!=null&&GroupOf('I')==GroupOf('A'))ActivatePanel('I');view.Invalidate();
 }
 void EditCanvas(){
  if(run!=null)return;
  if(!scene.Canvas.Created){scene.Canvas.Created=true;RefreshScene(null);Changed();}
  SelectRect(objects.SelectedItem as Widget);
 }
 void NewWidget(WidgetKind kind){
  if(run!=null)return;
  var c=scene.Canvas;c.Created=true;
  int i=1;while(c.Find(kind.ToString()+i)!=null)i++;
  var w=new Widget{Kind=kind,Name=kind.ToString()+i,Menu=c.Menu,Anchor=Anchor2D.Center,
   Text=kind==WidgetKind.Text?"Text":kind==WidgetKind.Button?"Button":"",
   Width=kind==WidgetKind.Panel?360:160,Height=kind==WidgetKind.Panel?200:46};
  if(kind==WidgetKind.Text)w.Tint="#ffffff";
  var parent=objects.SelectedItem as Widget;
  if(parent!=null&&c.Depth(parent)>=64)return;
  c.Widgets.Add(w);c.SetParent(w,parent);RefreshScene(null);SelectRect(w);Changed();
 }
 void SelectRect(Widget w){
  EndRect();ExitPaint();SelectItem(null);
  busy=true;objects.SelectedItem=(object)w??scene.Canvas;busy=false;
  if(objects.SelectedIndex<objects.Height/26)objects.TopIndex=0;
  if(hideRight){hideRight=false;Arrange();}widget=w;layoutMode=true;ActivatePanel('A');rectDock.Visible=true;rectDock.BringToFront();RectFields();view.Invalidate();
 }
 void RectFields(){
  var c=scene.Canvas;var w=widget;
  rectDock.SuspendLayout();rectDock.AutoScrollPosition=Point.Empty;
  foreach(Control child in rectDock.Controls.Cast<Control>().ToArray())child.Dispose();
  int y=8;
  Title(rectDock,w==null?"CANVAS   /   "+Ui.T("Scaler"):"UI   /   RectTransform",10,y,190).ForeColor=mint;
  Btn(rectDock,"×",234,y,32,()=>{ExitLayout();SelectItem(null);});
  y+=40;
  Action<string,object[],object,Action<object>> combo=(title,list,value,update)=>{
   Title(rectDock,Ui.T(title),10,y,99);
   var box=Put(rectDock,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},112,y,151,26);
   box.FormattingEnabled=true;box.Format+=(sender,args)=>{if(args.ListItem is Enum)args.Value=Ui.T(args.ListItem.ToString());};
   box.Items.AddRange(list);box.SelectedItem=value;
   box.SelectionChangeCommitted+=delegate{Safe(()=>{update(box.SelectedItem);Changed();view.Invalidate();});};
   y+=32;
  };
  Action<string,string,Action<string>> line=(title,value,update)=>{
   Title(rectDock,Ui.T(title),10,y,99);
   var t=Put(rectDock,new TextBox{Text=value??""},112,y,151,26);
   t.TextChanged+=delegate{update(t.Text);objects.Invalidate();Changed();};y+=32;
  };
  object target=(object)w??c;
  Action<string,string> pair=(a,b)=>{
   int x=10;
   foreach(var key in new[]{a,b}){
    if(key=="")continue;
    var prop=target.GetType().GetProperty(key);
    bool fraction=prop.PropertyType==typeof(float);
    Title(rectDock,Ui.T(key.Replace("Reference","")),x,y,122);
    var n=Put(rectDock,new NumericUpDown{Minimum=fraction?(key.StartsWith("Pivot")?-1:0):key=="X"||key=="Y"||key=="Left"||key=="Top"||key=="Bottom"||key=="Right"?-65536:1,Maximum=fraction?1:65536,DecimalPlaces=fraction?2:0,Increment=fraction?.05m:1},x,y+23,121,26);
    n.Value=Math.Max(n.Minimum,Math.Min(n.Maximum,Convert.ToDecimal(prop.GetValue(target,null))));
    n.ValueChanged+=delegate{prop.SetValue(target,Convert.ChangeType(n.Value,prop.PropertyType),null);Changed();};
    x+=132;
   }
   y+=57;
  };
  if(w==null){
   line("Name",c.Name,v=>c.Name=v);line("Menu",c.Menu,v=>c.Menu=v);
   combo("Scale",Enum.GetValues(typeof(CanvasScale)).Cast<object>().ToArray(),c.ScaleMode,v=>c.ScaleMode=(CanvasScale)v);
   pair("ReferenceWidth","ReferenceHeight");pair("Match","");
   Btn(rectDock,Ui.T("Font and preview"),10,y,253,()=>{LegacyCanvas();if(layoutMode)RectFields();});y+=40;
  }else{
   line("Name",w.Name,v=>w.Name=v);
   combo("Parent",new object[]{c}.Concat(c.Widgets.Where(a=>a!=w)).ToArray(),(object)c.ParentOf(w)??c,v=>{
    c.SetParent(w,v as Widget);RefreshScene(null);SelectRect(w);
   });
   combo("Anchor",Enum.GetValues(typeof(Anchor2D)).Cast<object>().ToArray(),w.Anchor,v=>{w.Anchor=(Anchor2D)v;RectFields();});
   pair("PivotX","PivotY");
   Title(rectDock,Ui.T("−1 follows anchor"),10,y,250).ForeColor=dim;y+=26;
   pair(w.StretchX?"Left":"X",w.StretchY?"Top":"Y");
   pair(w.StretchX?"Right":"Width",w.StretchY?"Bottom":"Height");
   line("Text",w.Text,v=>w.Text=v);line("Tint",w.Tint,v=>w.Tint=v);
   if(w.Kind==WidgetKind.Image)combo("Image",p.Assets.Where(a=>!a.Audio).Cast<object>().ToArray(),p.Assets.Find(a=>a.ResourceId==w.ImageId),v=>w.ImageId=((Asset)v).ResourceId);
   pair("FontSize",w.Kind==WidgetKind.Bar?"Value":"");
   line("Menu",w.Menu,v=>w.Menu=v);line("OpenMenu",w.OpenMenu,v=>w.OpenMenu=v);
   var visible=Put(rectDock,new CheckBox{Checked=w.Visible,Text=Ui.T("Visible"),ForeColor=Color.White},10,y,115,30);
   visible.CheckedChanged+=delegate{w.Visible=visible.Checked;Changed();};
   Btn(rectDock,Ui.T("Remove"),142,y,121,()=>{
    foreach(var child in c.Widgets.Where(a=>a.ParentId==w.Id))child.ParentId=w.ParentId;
    c.Widgets.Remove(w);RefreshScene(null);SelectRect(null);Changed();
   });y+=42;
  }
  foreach(WidgetKind kind in Enum.GetValues(typeof(WidgetKind))){
   var choice=kind;Btn(rectDock,"+  "+Ui.T(kind.ToString()),10,y,253,()=>NewWidget(choice));y+=36;
  }
  rectDock.ResumeLayout(true);
 }
 PointF[] Corners(RectangleF b){return new[]{new PointF(b.Left,b.Top),new PointF(b.Right,b.Top),new PointF(b.Right,b.Bottom),new PointF(b.Left,b.Bottom)};}
 void DrawLayout(Graphics g){
  g.ResetTransform();g.ResetClip();var c=scene.Canvas;
  using(var shade=new SolidBrush(Color.FromArgb(76,0,0,0)))g.FillRectangle(shade,view.ClientRectangle);
  c.Draw(g,LayoutSize,p);
  var b=c.Bounds(widget,LayoutSize);
  using(var pen=new Pen(mint,2))g.DrawRectangle(pen,b.X,b.Y,b.Width-1,b.Height-1);
  if(widget==null)return;
  foreach(var q in Corners(b))g.FillRectangle(Brushes.White,q.X-5,q.Y-5,10,10);
  g.FillEllipse(Brushes.Gold,b.Left+widget.PX*b.Width-4,b.Top+widget.PY*b.Height-4,8,8);
 }
 void RectDown(Point pt){
  var c=scene.Canvas;uiHandle=-1;
  if((ModifierKeys&(Keys.Control|Keys.Shift))!=0){
   var target=c.Widgets.LastOrDefault(a=>c.IsVisible(a)&&c.Bounds(a,LayoutSize).Contains(pt));
   SelectRect((ModifierKeys&Keys.Control)!=0&&target==widget?null:target);return;
  }
  if(widget!=null)uiHandle=Array.FindIndex(Corners(c.Bounds(widget,LayoutSize)),q=>Math.Abs(q.X-pt.X)<=8&&Math.Abs(q.Y-pt.Y)<=8);
  if(uiHandle<0)SelectRect(c.Widgets.LastOrDefault(a=>c.IsVisible(a)&&c.Bounds(a,LayoutSize).Contains(pt)));
  if(widget==null)return;
  uiStart=pt;originalWidget=widget.Copy();BeginBatch("RectTransform");if(!testing)view.Capture=true;
 }
 void RectMove(Point pt){
  if(originalWidget==null||widget==null)return;
  var w=widget;var a=originalWidget;float k=scene.Canvas.Scale(LayoutSize);
  int dx=(int)Math.Round((pt.X-uiStart.X)/k),dy=(int)Math.Round((pt.Y-uiStart.Y)/k);
  bool move=uiHandle<0;
  int l=move||uiHandle==0||uiHandle==3?dx:0,r=move||uiHandle==1||uiHandle==2?dx:0;
  int t=move||uiHandle<2?dy:0,b=move||uiHandle>=2?dy:0;
  var box=scene.Canvas.Bounds(a,LayoutSize);
  int mx=(int)(box.Width/k)-1,my=(int)(box.Height/k)-1;
  if(l-r>mx){if(l!=0)l=mx;else r=-mx;}if(t-b>my){if(t!=0)t=my;else b=-my;}
  if(w.StretchX){w.Left=a.Left+l;w.Right=a.Right-r;}else{w.Width=Math.Max(1,a.Width+r-l);w.X=a.X+l+(int)Math.Round(w.PX*(r-l));}
  if(w.StretchY){w.Top=a.Top+t;w.Bottom=a.Bottom-b;}else{w.Height=Math.Max(1,a.Height+b-t);w.Y=a.Y+t+(int)Math.Round(w.PY*(b-t));}
  Changed();
 }
 void EndRect(){if(originalWidget==null)return;originalWidget=null;EndBatch();if(layoutMode)RectFields();}
}
