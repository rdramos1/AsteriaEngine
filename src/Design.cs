using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.IO;
[assembly: AssemblyTitle("Astéria Engine @VERSION@")]
[assembly: AssemblyProduct("Astéria Engine")]
[assembly: AssemblyDescription("2D Editor • Astéria Engine @VERSION@")]
[assembly: AssemblyVersion("@VERSION@.0")]
[assembly: AssemblyFileVersion("@VERSION@.0")]
[assembly: AssemblyInformationalVersion("@VERSION@")]

class GraphiteCombo:ComboBox {
 protected override void WndProc(ref Message m){
  base.WndProc(ref m);
  if(m.Msg!=15||!IsHandleCreated)return;
  using(var g=Graphics.FromHwnd(Handle))using(var b=new SolidBrush(BackColor))using(var pen=new Pen(BackColor,3))using(var arrow=new Pen(Color.Silver,1.5f)){
   g.DrawRectangle(pen,0,0,Width-1,Height-1);g.FillRectangle(b,Width-18,0,18,Height);
   g.SmoothingMode=SmoothingMode.AntiAlias;
   g.DrawLines(arrow,new[]{new Point(Width-15,Height/2-2),new Point(Width-11,Height/2+2),new Point(Width-7,Height/2-2)});
  }
 }
}
class SoftButton:Button {
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  g.Clear(Parent.BackColor);
  var color=BackColor;
  if(Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position)))color=ControlPaint.Light(color,.16f);
  using(var path=new GraphicsPath())using(var b=new SolidBrush(color)){
   int r=9;path.AddArc(0,0,r,r,180,90);path.AddArc(Width-r-1,0,r,r,270,90);
   path.AddArc(Width-r-1,Height-r-1,r,r,0,90);path.AddArc(0,Height-r-1,r,r,90,90);path.CloseFigure();
   g.FillPath(b,path);
  }
  TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.Gray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
 }
}
partial class Studio {
 readonly Label logTitle=new Label();
 readonly TextBox output=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None};
 readonly Color dim=Color.FromArgb(165,169,185),line=Color.FromArgb(52,54,65),active=Color.FromArgb(63,55,91);
 readonly Panel bar=new Panel(),dock=new Panel();
 readonly FlowLayoutPanel cards=new FlowLayoutPanel{AutoScroll=true,WrapContents=false};
 readonly Label count=new Label(),projectTitle=new Label(),scaleInfo=new Label(),selection=new Label();
 readonly PictureBox thumb=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};
 readonly TextBox[] inputs=new TextBox[7];
 readonly ToolTip hints=new ToolTip();
 Button focus,prev,next;
 bool large,editing;
 static Font Face(float size,bool bold=false){return new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);}
 void SetupChrome(){
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  top.BackColor=panel;
  Put(top,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},14,12,32,32);
  var logo=Title(top,"Astéria",52,5,105);logo.Font=Face(15,true);
  var sub=Title(top,"ENGINE   @VERSION@",54,31,104);sub.Font=Face(7.5f,true);sub.Height=17;sub.ForeColor=mint;
  SetupCommands();
  Put(top,projectTitle,664,12,220,32);projectTitle.TextAlign=ContentAlignment.MiddleRight;projectTitle.ForeColor=dim;projectTitle.AutoEllipsis=true;
  publish=Btn(top,Ui.T("Build and run"),710,11,158,ExportRun);
  test=Btn(top,Ui.T("▶   Play    F5"),910,11,142,Toggle,true);test.Font=Face(9.5f,true);
  Put(this,bar,240,62,610,45);PrepareMaps(menus[2]);
  Title(bar,Ui.T("Scene"),12,9,53).ForeColor=mint;
  Put(bar,scenes,65,11,182,26);InitList(scenes);
  Btn(bar,"+",254,7,34,NewScene);Btn(bar,Ui.T("Scene…"),294,7,86,Rename);
  grid=Btn(bar,Ui.T("Grid"),388,7,83,()=>{snap=!snap;grid.Text=snap?"20 px":Ui.T("Grid");grid.BackColor=snap?active:tile;view.Invalidate();});
  focus=Btn(bar,"⛶",482,7,40,()=>{large=!large;focus.Text=large?"−":"⛶";Arrange();});
  hints.SetToolTip(focus,Ui.T("Maximize or restore scene"));hints.SetToolTip(grid,Ui.T("Snap to 20 pixels"));
  Put(bar,scaleInfo,388,9,130,28);scaleInfo.ForeColor=dim;scaleInfo.TextAlign=ContentAlignment.MiddleRight;
  Put(this,dock,240,565,620,146);
  Title(dock,Ui.T("Library"),14,6,105).ForeColor=mint;
  Put(dock,selection,113,6,270,27);selection.ForeColor=dim;selection.AutoEllipsis=true;selection.TextAlign=ContentAlignment.MiddleLeft;
  prev=Btn(dock,"‹",510,4,34,()=>ScrollCards(-1));next=Btn(dock,"›",550,4,34,()=>ScrollCards(1));
  prev.Font=next.Font=Face(13);
  Put(dock,cards,8,40,560,105);
  Put(bottom,heading,900,0,195,28);heading.Text="ASTÉRIA   /   @VERSION@      •      2D";heading.TextAlign=ContentAlignment.MiddleCenter;heading.ForeColor=mint;heading.Font=Face(8,true);
  note.ForeColor=dim;note.AutoEllipsis=true;
  Put(right,logTitle,12,550,260,24);logTitle.ForeColor=mint;logTitle.Text="Console";logTitle.Font=Face(9,true);
  Put(right,output,12,582,266,50);output.BackColor=ink;output.ForeColor=dim;output.Font=new Font("Consolas",9);output.TabStop=false;
  tree.DrawMode=TreeViewDrawMode.OwnerDrawText;
  tree.DrawNode+=(s,e)=>{
   bool sel=e.Node==tree.SelectedNode;
   var rect=new Rectangle(e.Bounds.X,e.Bounds.Y,Math.Max(1,tree.Width-e.Bounds.X),e.Bounds.Height);
   using(var brush=new SolidBrush(sel?active:ink))e.Graphics.FillRectangle(brush,rect);
   TextRenderer.DrawText(e.Graphics,e.Node.Text,Font,rect,sel?Color.White:e.Node.ForeColor.IsEmpty?Color.Gainsboro:e.Node.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  };
 }
 void ScrollCards(int dir){cards.AutoScrollPosition=new Point(Math.Max(0,-cards.AutoScrollPosition.X+dir*270),0);}
 void Populate(){
  cards.SuspendLayout();
  while(cards.Controls.Count>0)cards.Controls[0].Dispose();
  foreach(object obj in p.Library()){
   var a=obj as Asset;var model=obj as Prefab;if(model!=null)a=p.Assets[model.Blueprint.Art];
   var card=new Surface{Tag=obj,Width=86,Height=84,Margin=new Padding(3,1,3,0),Cursor=Cursors.Hand,BackColor=tile};
   string name=Project.FileNameOf(obj);
   card.Paint+=(s,e)=>{
    var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    if(a!=null&&a.Image!=null){
     float z=Math.Min(70f/a.Image.Width,47f/a.Image.Height);
     float w=z*a.Image.Width,h=z*a.Image.Height;
     g.DrawImage(a.Image,(86-w)/2,31-h/2,w,h);
    }else if(a!=null){
     using(var pen=new Pen(Color.FromArgb(103,211,203),2.5f))
     for(int i=0;i<16;i++){int h=3+(int)(16*Math.Abs(Math.Cos(i*1.3)*Math.Sin(i*.23)));g.DrawLine(pen,13+i*4,31-h,13+i*4,31+h);}
    }else using(var f=Face(16,true))TextRenderer.DrawText(g,"C#",f,new Rectangle(0,0,86,61),mint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    TextRenderer.DrawText(g,name,Font,new Rectangle(2,58,82,24),Color.WhiteSmoke,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    if(model!=null)TextRenderer.DrawText(g,"◆",Font,new Point(1,1),Color.Aquamarine);
    if(Resource()==obj)using(var pen=new Pen(mint,2))g.DrawRectangle(pen,1,1,83,81);
   };
   hints.SetToolTip(card,Project.DirOf(obj)+"/"+name);CardDrag(card,obj);card.Click+=(s,e)=>SelectResource(obj);
   card.DoubleClick+=(s,e)=>Safe(Insert);cards.Controls.Add(card);
  }
  cards.ResumeLayout();FilterCards();
 }
 IEnumerable<TreeNode> Nodes(TreeNode n){
  yield return n;
  foreach(TreeNode child in n.Nodes)foreach(var node in Nodes(child))yield return node;
 }
 void StyleList(ListBox l){
  l.DrawMode=DrawMode.OwnerDrawFixed;l.ItemHeight=l==objects?26:32;l.HorizontalScrollbar=false;l.BackColor=panel;
  l.DrawItem+=(s,e)=>{
   if(e.Index<0||e.Index>=l.Items.Count)return;
   bool chosen=(e.State&DrawItemState.Selected)!=0;var rect=e.Bounds;
   using(var b=new SolidBrush(chosen?active:panel))e.Graphics.FillRectangle(b,rect);
   if(chosen)using(var b=new SolidBrush(mint))e.Graphics.FillRectangle(b,rect.X,rect.Y,3,rect.Height);
   var item=l.Items[e.Index] as Item;
   string text=l.Items[e.Index].ToString();
   if(l.Items[e.Index] is Asteria.Widget)text="      ↳  "+text;
   if(item!=null){
    var layer=scene.Layer(item.Layer);
    text=(layer==null?"":!layer.Visible?"[–] ":layer.Locked?"[L] ":"")+(String.IsNullOrEmpty(item.PrefabId)?"":"◇ ")+item.Name;
    for(var parent=item.Parent;parent!=null;parent=parent.Parent)text="  ↳ "+text;
    var bmp=p.Assets[item.Art].Image;
    e.Graphics.DrawImage(bmp,10,rect.Top+4,18,18);
    TextRenderer.DrawText(e.Graphics,item.Layer.ToString(),Font,new Rectangle(rect.Width-40,rect.Top,34,rect.Height),dim,TextFormatFlags.VerticalCenter|TextFormatFlags.Right);
   }
   TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(item==null?10:35,rect.Top,rect.Width-(item==null?18:78),rect.Height),chosen?Color.White:Color.Gainsboro,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
  };
 }
 void StyleCombo(ComboBox c){
  c.FlatStyle=FlatStyle.Flat;c.BackColor=tile;c.DrawMode=DrawMode.OwnerDrawFixed;c.ItemHeight=20;
  c.DrawItem+=(s,e)=>{
   using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?active:tile))e.Graphics.FillRectangle(b,e.Bounds);
   if(e.Index>=0)TextRenderer.DrawText(e.Graphics,c.Items[e.Index].ToString(),Font,e.Bounds,Color.WhiteSmoke,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  };
 }
 void SetupFields(){
  Put(right,thumb,12,43,38,38);thumb.BackColor=ink;
  string[] labels={Ui.T("Name"),"X","Y",Ui.T("Width"),Ui.T("Height"),Ui.T("Rotation"),Ui.T("Layer")};
  for(int i=0;i<7;i++){
   int j=i,x=i==0?12:12+(i-1)%2*136,y=i==0?121:154+(i-1)/2*33;
   var title=Title(right,labels[i],x,y,62);title.Font=Face(9);title.ForeColor=dim;
   var t=Put(right,new TextBox{BorderStyle=BorderStyle.None,Font=Face(10)},x+66,y+4,i==0?200:64,24);
   t.BackColor=ink;t.TextAlign=i==0?HorizontalAlignment.Left:HorizontalAlignment.Center;
   inputs[i]=t;t.Leave+=(s,e)=>Commit(j);
   t.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Commit(j);}else if(e.KeyCode==Keys.Escape){Sync();e.SuppressKeyPress=true;}};
  }
 }
 void Sync(){
  editing=true;
  solidToggle.Enabled=boxButton.Enabled=pick!=null;
  solidToggle.Checked=pick!=null&&pick.Collidable;
  boxButton.Text=pick!=null&&pick.IsTrigger?Ui.T("Trigger…"):Ui.T("Collider…");
  var o=pick;
  thumb.Image=o==null?null:p.Assets[o.Art].Image;
  string[] values=o==null?new string[7]:new[]{o.Name,""+o.X,""+o.Y,""+o.Width,""+o.Height,""+o.Rotation,""+o.Layer};
  for(int i=0;i<7;i++){inputs[i].Enabled=o!=null;inputs[i].Text=values[i];inputs[i].Modified=false;inputs[i].ClearUndo();}
  editing=false;
 }
 void Commit(int i){
  if(editing||busy||pick==null||run!=null)return;
  var o=pick;string text=inputs[i].Text.Trim();int n=0;
  if(i!=0&&!int.TryParse(text,out n)){Sync();return;}
  string before=string.Join("|",o.Name,o.X,o.Y,o.Width,o.Height,o.Rotation,o.Layer);
  switch(i){
   case 0:if(text.Length>0)o.Name=text;break;
   case 1:o.X=Math.Max(0,Math.Min(W,n));break;
   case 2:o.Y=Math.Max(0,Math.Min(H,n));break;
   case 3:o.Width=Math.Max(1,Math.Min(8192,n));break;
   case 4:o.Height=Math.Max(1,Math.Min(8192,n));break;
   case 5:o.Rotation=n%360;break;
   case 6:o.Layer=n;break;
  }
  if(before!=string.Join("|",o.Name,o.X,o.Y,o.Width,o.Height,o.Rotation,o.Layer)){Changed();RefreshScene(o);}else Sync();
 }
}






