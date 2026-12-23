using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

static class EditorShape {
 internal static GraphicsPath Rounded(Rectangle r,int radius){
  int d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
  var p=new GraphicsPath();
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 internal static void Fill(Graphics g,Rectangle r,Color color,int radius){
  if(r.Width<2||r.Height<2)return;
  var mode=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var p=Rounded(r,radius))using(var brush=new SolidBrush(color))g.FillPath(brush,p);
  g.SmoothingMode=mode;
 }
}
partial class Studio {
 readonly Color fieldColor=Color.FromArgb(45,47,58);
 static Rectangle InitialFrame(Rectangle area){
  int w=Math.Min(Math.Max(960,area.Width-80),1180),h=Math.Min(Math.Max(620,area.Height-64),760);
  w=Math.Min(w,area.Width);h=Math.Min(h,area.Height);
  return new Rectangle(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h);
 }
 void StartFrame(){
  if(bundle!=null)return;
  Rectangle area=Screen.FromPoint(Cursor.Position).WorkingArea;
  MinimumSize=new Size(Math.Min(960,area.Width),Math.Min(620,area.Height));
  WindowState=FormWindowState.Normal;StartPosition=FormStartPosition.Manual;Bounds=InitialFrame(area);
 }
 void StyleField(TextBox box){
  var owner=box.Parent;
  box.BorderStyle=BorderStyle.None;box.BackColor=fieldColor;
  owner.Paint+=(s,e)=>{
   if(!box.Visible)return;
   Rectangle r=Rectangle.Inflate(box.Bounds,5,4);
   EditorShape.Fill(e.Graphics,r,fieldColor,7);
   if(box.Focused)using(var path=EditorShape.Rounded(r,7))using(var pen=new Pen(mint))e.Graphics.DrawPath(pen,path);
  };
  box.GotFocus+=delegate{owner.Invalidate();};box.LostFocus+=delegate{owner.Invalidate();};
  box.LocationChanged+=delegate{owner.Invalidate();};
 }
 readonly System.Collections.Generic.Dictionary<Control,Rectangle> inspectorBounds=new System.Collections.Generic.Dictionary<Control,Rectangle>();
 readonly System.Collections.Generic.Dictionary<Control,int> inspectorRows=new System.Collections.Generic.Dictionary<Control,int>();
 void FitInspector(int height){
  if(inspectorRows.Count==0)return;
  int shift=height<544?Math.Min(47,544-height):0;
  foreach(var pair in inspectorRows){
   var row=pair.Value;
   var box=inspectorBounds[pair.Key];int extra=Math.Max(0,right.Width-290);
   int x=box.Left,w=box.Width;
   if(row>=153&&row<259){if(x>=146)x+=extra/2;if(pair.Key is TextBox)w+=extra/2;}
   else if(row>=260&&row<335){if(x>=150)x+=extra/2;w+=extra/2;}
   else if(row>=335&&row<=465){if(x>150)x+=extra;else w+=extra;}
   else if(row>465&&pair.Key is Button){x+=extra*(x<80?0:x<160?1:2)/3;w+=extra/3;}
   else if(pair.Key==inputs[0]||pair.Key==inspector)w+=extra;
   if(pair.Key!=output&&pair.Key!=logTitle){pair.Key.Left=x;pair.Key.Width=w;}
   if(row>=110&&row<=465)pair.Key.Top=row-(row<260?Math.Min(29,shift):row<337?Math.Min(42,shift):shift);
  }
  attached.Height=height<536?34:heightForList(height);
  foreach(var pair in inspectorRows)if(pair.Value>465&&pair.Key is Button)pair.Key.Top=attached.Bottom+6;
  right.Invalidate();
 }
 void Polish(){
  foreach(Control c in right.Controls){inspectorBounds[c]=c.Bounds;inspectorRows[c]=c.Top;}
  paintButton.BackColor=panel;
  foreach(var t in inputs)StyleField(t);
  StyleField(sceneSearch);StyleField(assetFilter);
  foreach(Control c in top.Controls)if(c is Button&&c!=test)c.BackColor=panel;
  foreach(var holder in new Control[]{left,right,bar,filesUI.strip,galleryTools}){
   foreach(Control c in holder.Controls)if(c is Button&&c.BackColor==tile)c.BackColor=panel;
  }
  foreach(var button in new[]{code,filesUI.create,filesUI.action,boxButton})button.ForeColor=mint;
  foreach(var flow in new[]{cards,gallery})flow.BackColor=panel;
  foreach(var combo in new ComboBox[]{scenes,options}){
   Action round=()=>{using(var path=EditorShape.Rounded(combo.ClientRectangle,7))combo.Region=new Region(path);};
   combo.SizeChanged+=delegate{round();};round();
  }
  foreach(Control c in right.Controls)if(c is Button&&c.Text.Contains("…"))c.Font=Face(9.5f);
  thumb.BackColor=panel;
  FitInspector(ports['I'].Height);
  right.Paint+=(s,e)=>{
   using(var pen=new Pen(line)){e.Graphics.DrawLine(pen,14,82,right.Width-14,82);if(code.Top>320)e.Graphics.DrawLine(pen,14,code.Top-6,right.Width-14,code.Top-6);}
  };
 }
 void ArrangeTop(int w){
  bool tight=w<1050;
  int playWidth=tight?116:135,buildWidth=tight?151:172;
  top.SetBounds(0,0,w,50);
  test.SetBounds(w-playWidth-12,9,playWidth,32);publish.SetBounds(test.Left-buildWidth-6,9,buildWidth,32);
  projectTitle.SetBounds(643,9,Math.Max(1,publish.Left-652),32);projectTitle.Visible=projectTitle.Width>=100;
  backEdit.Visible=forwardEdit.Visible=publish.Left>642;
 }
}