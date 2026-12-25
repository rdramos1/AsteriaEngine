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
  if((m.Msg!=15&&m.Msg!=0x317&&m.Msg!=0x318)||!IsHandleCreated)return;
  using(var g=m.Msg==15||m.WParam==IntPtr.Zero?Graphics.FromHwnd(Handle):Graphics.FromHdc(m.WParam))using(var b=new SolidBrush(BackColor))using(var pen=new Pen(BackColor,3))using(var arrow=new Pen(Color.Silver,1.5f)){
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
  bool hover=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
  var color=hover?ControlPaint.Light(BackColor,.12f):BackColor;
  if(Tag is char&&Parent is Studio){
   if(BackColor!=Parent.BackColor)EditorShape.Fill(g,new Rectangle(12,Height-3,Width-24,3),Color.FromArgb(186,165,255),2);
   if(!hover)color=Parent.BackColor;
  }
  if(color!=Parent.BackColor)EditorShape.Fill(g,new Rectangle(1,1,Width-2,Height-2),color,9);
  if(Focused&&ShowFocusCues)using(var path=EditorShape.Rounded(new Rectangle(2,2,Width-5,Height-5),8))using(var pen=new Pen(Color.FromArgb(155,ForeColor)))g.DrawPath(pen,path);
  TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.Gray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
 }
}
partial class Studio {
 readonly Label logTitle=new Label();
 readonly TextBox output=new TextBox{Multiline=true,ReadOnly=true,BorderStyle=BorderStyle.None};
 readonly Color dim=Color.FromArgb(178,182,198),line=Color.FromArgb(52,54,65),active=Color.FromArgb(64,57,89);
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
  Put(top,new PictureBox{Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.Zoom},14,9,32,32);
  var logo=Title(top,"Astéria",52,2,105);logo.Font=Face(15,true);
  var sub=Title(top,"ENGINE   @VERSION@",54,28,104);sub.Font=Face(7.5f,true);sub.Height=17;sub.ForeColor=mint;
  SetupCommands();
  Put(top,projectTitle,664,12,220,32);projectTitle.TextAlign=ContentAlignment.MiddleRight;projectTitle.ForeColor=dim;projectTitle.AutoEllipsis=true;
  publish=Btn(top,Ui.T("Build and run"),710,11,158,ExportRun);
  test=Btn(top,Ui.T("▶   Play    F5"),910,11,142,Toggle,true);test.Font=Face(9.5f,true);
  Put(this,bar,240,62,610,45);PrepareMaps(menus[2]);
  
  Put(bar,scenes,9,8,166,26);InitList(scenes);
  Btn(bar,"+",178,4,32,NewScene);Btn(bar,Ui.T("Scene…"),212,4,74,Rename);
  grid=Btn(bar,Ui.T("Grid"),388,4,72,()=>{snap=!snap;grid.Text=snap?"20 px":Ui.T("Grid");grid.BackColor=snap?active:tile;view.Invalidate();});
  focus=Btn(bar,"⛶",482,4,36,()=>{large=!large;focus.Text=large?"−":"⛶";Arrange();});
  hints.SetToolTip(focus,Ui.T("Maximize or restore scene"));hints.SetToolTip(grid,Ui.T("Snap to 20 pixels"));
  Put(bar,scaleInfo,388,5,130,28);scaleInfo.ForeColor=dim;scaleInfo.TextAlign=ContentAlignment.MiddleRight;
  Put(this,dock,240,565,620,146);
  SetupBrushes();
  Put(dock,selection,190,6,270,27);selection.ForeColor=dim;selection.AutoEllipsis=true;selection.TextAlign=ContentAlignment.MiddleLeft;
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
  RefreshBrushPaths();AddFolders(false);AppendBrushCards();
  var term=assetFilter.Text.Trim();
  if(!brushOnly)foreach(object obj in p.Library()){
   if(obj is Prefab||obj is Asset&&((Asset)obj).Name==PlaceholderName)continue;
   var full=Project.DirOf(obj)+"/"+Project.FileNameOf(obj);
   if(term==""?Project.DirOf(obj)!=browsePath:!term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(t=>full.IndexOf(t,StringComparison.CurrentCultureIgnoreCase)>=0))continue;
   var a=obj as Asset;var model=obj as Prefab;if(model!=null)a=p.Assets[model.Blueprint.Art];
   var card=new Surface{Tag=obj,Width=86,Height=84,Margin=new Padding(3,1,3,0),Cursor=Cursors.Hand,BackColor=panel};
   string name=Project.FileNameOf(obj);
   card.Paint+=(s,e)=>{
    var g=e.Graphics;g.Clear(panel);if(selectedFiles.Contains(obj)||card.ClientRectangle.Contains(card.PointToClient(Cursor.Position)))EditorShape.Fill(g,Rectangle.Inflate(card.ClientRectangle,-1,-1),selectedFiles.Contains(obj)?active:tile,10);g.ScaleTransform(card.Width/86f,card.Height/84f);g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    if(a!=null&&a.Image!=null){
     float z=Math.Min(70f/a.Image.Width,47f/a.Image.Height);
     float w=z*a.Image.Width,h=z*a.Image.Height;
     g.DrawImage(a.Image,(86-w)/2,31-h/2,w,h);
    }else if(a!=null){
     using(var pen=new Pen(Color.FromArgb(103,211,203),2.5f))
     for(int i=0;i<16;i++){int h=3+(int)(16*Math.Abs(Math.Cos(i*1.3)*Math.Sin(i*.23)));g.DrawLine(pen,13+i*4,31-h,13+i*4,31+h);}
    }else using(var f=Face(16,true))TextRenderer.DrawText(g,"C#",f,new Rectangle(0,0,card.Width,card.Height-22),mint,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    g.ResetTransform();TextRenderer.DrawText(g,name,Font,new Rectangle(2,card.Height-24,card.Width-4,24),Color.WhiteSmoke,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    if(model!=null){EditorShape.Fill(g,new Rectangle(1,1,23,20),active,6);TextRenderer.DrawText(g,"▣",Font,new Point(1,1),Color.Aquamarine);}
    
   };
   card.MouseEnter+=delegate{card.Invalidate();};card.MouseLeave+=delegate{card.Invalidate();};hints.SetToolTip(card,(model!=null?Ui.T("Object")+"  •  ":"")+Project.DirOf(obj)+"/"+name);HookCard(card,obj);
   card.DoubleClick+=(s,e)=>Safe(()=>{if(model!=null)ObjectEditor(model);else Insert();});cards.Controls.Add(card);
  }
  ResizeCards(false);cards.ResumeLayout();
 }
 IEnumerable<TreeNode> Nodes(TreeNode n){
  yield return n;
  foreach(TreeNode child in n.Nodes)foreach(var node in Nodes(child))yield return node;
 }
 void StyleList(ListBox l){
  l.DrawMode=DrawMode.OwnerDrawFixed;l.ItemHeight=32;l.HorizontalScrollbar=false;l.BackColor=panel;
  l.DrawItem+=(s,e)=>{
   if(e.Index<0||e.Index>=l.Items.Count)return;
   DrawRow(e,l.Items[e.Index],(e.State&DrawItemState.Selected)!=0,false);
  };
 }
 void StyleRows(){
  objects.BackColor=panel;
  objects.DrawItem+=(s,e)=>{var row=objects.Items[e.Index];DrawRow(e,row,(e.State&DrawItemState.Selected)!=0||row is Item&&groupSet.Contains((Item)row),true);};
 }
 void DrawRow(DrawItemEventArgs e,object row,bool chosen,bool branches){
   var rect=e.Bounds;
   using(var b=new SolidBrush(panel))e.Graphics.FillRectangle(b,rect);
   if(chosen)EditorShape.Fill(e.Graphics,Rectangle.Inflate(rect,-1,-1),active,7);
   var item=row as Item;
   if(branches&&!filtering&&parentsInTree.Contains(row))
    TextRenderer.DrawText(e.Graphics,folded.Contains(BranchId(row))?"▸":"▾",Font,new Rectangle(4,rect.Top,19,rect.Height),mint,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
   string text=row.ToString();
   if(row is Asteria.Widget)text=new string(' ',6+4*scene.Canvas.Depth((Asteria.Widget)row))+"↳  "+text;
   if(item!=null){
    var layer=scene.Layer(item.Layer);
    text=(layer==null?"":!layer.Visible?"[–] ":layer.Locked?"[L] ":"")+(String.IsNullOrEmpty(item.PrefabId)?"":"◇ ")+item.Name;
    for(var parent=item.Parent;parent!=null;parent=parent.Parent)text="  ↳ "+text;
    var bmp=p.Assets[item.Art].Image;
    e.Graphics.DrawImage(bmp,22,rect.Top+4,18,18);
    TextRenderer.DrawText(e.Graphics,item.Layer.ToString(),Font,new Rectangle(rect.Width-40,rect.Top,34,rect.Height),dim,TextFormatFlags.VerticalCenter|TextFormatFlags.Right);
   }
   TextRenderer.DrawText(e.Graphics,text,Font,new Rectangle(item==null?23:44,rect.Top,rect.Width-(item==null?31:84),rect.Height),chosen?Color.White:Color.Gainsboro,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 void StyleCombo(ComboBox c){
  c.FlatStyle=FlatStyle.Flat;c.BackColor=tile;c.DrawMode=DrawMode.OwnerDrawFixed;c.ItemHeight=20;
  c.DrawItem+=(s,e)=>{
   using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?active:tile))e.Graphics.FillRectangle(b,e.Bounds);
   if(e.Index>=0)TextRenderer.DrawText(e.Graphics,c==variants?VariantCaption((BrushVariant)c.Items[e.Index]):c.Items[e.Index].ToString(),Font,e.Bounds,Color.WhiteSmoke,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
  };
 }
 void SetupFields(){
  Put(right,thumb,12,43,38,38);thumb.BackColor=ink;
  string[] labels={Ui.T("Name"),"X","Y",Ui.T("Width"),Ui.T("Height"),Ui.T("Rotation"),Ui.T("Layer")};
  for(int i=0;i<7;i++){
   int j=i,x=i==0?12:12+(i-1)%2*140,y=i==0?121:154+(i-1)/2*33;
   var title=Title(right,labels[i],x,y,60);title.Font=Face(9);title.ForeColor=dim;
   var t=Put(right,new TextBox{BorderStyle=BorderStyle.None,Font=Face(10)},x+66,y+4,i==0?198:58,24);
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
   case 1:o.X=scene.InfiniteWorld?Math.Max(-8388608,Math.Min(8388608,n)):Math.Max(0,Math.Min(W,n));break;
   case 2:o.Y=scene.InfiniteWorld?Math.Max(-8388608,Math.Min(8388608,n)):Math.Max(0,Math.Min(H,n));break;
   case 3:o.Width=Math.Max(1,Math.Min(8192,n));break;
   case 4:o.Height=Math.Max(1,Math.Min(8192,n));break;
   case 5:o.Rotation=n%360;break;
   case 6:o.Layer=n;break;
  }
  if(before!=string.Join("|",o.Name,o.X,o.Y,o.Width,o.Height,o.Rotation,o.Layer)){Changed();RefreshScene(o);}else Sync();
 }
}






