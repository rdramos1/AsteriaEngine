using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.IO;

partial class Studio{
 Asteria.Hud2D hud=new Asteria.Hud2D();
 readonly Font gameText=new Font("Segoe UI",10f,FontStyle.Bold);
 readonly Font gameHeadline=new Font("Segoe UI",15f,FontStyle.Bold);
 readonly Dictionary<string,int> sizesText=new Dictionary<string,int>();
 int LabelWidth(Graphics g,string text){
  int width;
  if(!sizesText.TryGetValue(text,out width)){
   if(sizesText.Count>=64)sizesText.Clear();
   width=(int)Math.Ceiling(g.MeasureString(text,gameText).Width);sizesText.Add(text,width);
  }
  return width;
 }
 static void LabelGame(Graphics g,string text,Font f,Rectangle area,Color color,TextFormatFlags flags){
  if(area.Width<=0||area.Height<=0)return;
  using(var brush=new SolidBrush(color))
  using(var format=new StringFormat(StringFormatFlags.NoWrap)){
   format.Alignment=(flags&TextFormatFlags.HorizontalCenter)!=0?StringAlignment.Center:StringAlignment.Near;
   format.LineAlignment=StringAlignment.Center;
   format.Trimming=StringTrimming.EllipsisCharacter;
   g.DrawString(text,f,brush,area,format);
  }
 }
 const TextFormatFlags hudFlags=TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix;
 static void Glass(Graphics g,Rectangle box,int radius=9){
  if(box.Width<2*radius||box.Height<2*radius)return;
  using(var path=new GraphicsPath())
  using(var fill=new SolidBrush(Color.FromArgb(227,10,22,44)))
  using(var outline=new Pen(Color.FromArgb(60,167,205,255))){
   int d=2*radius;
   path.AddArc(box.Left,box.Top,d,d,180,90);
   path.AddArc(box.Right-d,box.Top,d,d,270,90);
   path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);
   path.AddArc(box.Left,box.Bottom-d,d,d,90,90);path.CloseFigure();
   g.FillPath(fill,path);g.DrawPath(outline,path);
  }
 }
 void DrawHud(Graphics g){
  int width=view.ClientSize.Width,height=view.ClientSize.Height;
  if(width<100||height<80)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;
  g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
  int left=14,top=14;
  bool points=hud.ShowScore&&(score!=0||total!=0);
  bool goals=hud.ShowGoals&&total!=0;
  string label=(points?hud.ScoreLabel+"  "+score:"")+(points&&goals?"     ·     ":"")+(goals?hud.GoalLabel+"  "+completed+" / "+total:"");
  if(label.Length>0){
   int w=Math.Min(width-28,LabelWidth(g,label)+45);
   Glass(g,new Rectangle(left,top,w,36));
   using(var b=new SolidBrush(hud.Accent))g.FillPolygon(b,new Point[]{new Point(33,23),new Point(40,32),new Point(33,41),new Point(26,32)});
   LabelGame(g,label,gameText,new Rectangle(49,14,w-42,36),Color.White,hudFlags);
   left+=w+10;
  }
  if(!string.IsNullOrWhiteSpace(hud.Caption)&&width-left>=160){
   int w=Math.Min(width-left-14,LabelWidth(g,hud.Caption)+26);
   Glass(g,new Rectangle(width-w-14,14,w,36));
   LabelGame(g,hud.Caption,gameText,new Rectangle(width-w-3,14,w-22,36),hud.Accent,hudFlags|TextFormatFlags.HorizontalCenter);
  }
  if(result!=""){
   int w=Math.Min(460,width-36),x=(width-w)/2,y=(height-100)/2;
   Glass(g,new Rectangle(x,y,w,100),15);
   LabelGame(g,result,gameHeadline,new Rectangle(x+10,y+9,w-20,50),hud.Accent,hudFlags|TextFormatFlags.HorizontalCenter);
   LabelGame(g,bundle==null?Ui.T("Esc   Return to editor"):"F5   Restart      ·      Esc   Exit",gameText,new Rectangle(x+8,y+56,w-16,32),Color.White,hudFlags|TextFormatFlags.HorizontalCenter);
  }else if(hud.Remaining>0&&!string.IsNullOrWhiteSpace(hud.Hint)){
   int w=Math.Min(width-30,LabelWidth(g,hud.Hint)+30);
   int x=(width-w)/2;
   Glass(g,new Rectangle(x,height-54,w,36));
   LabelGame(g,hud.Hint,gameText,new Rectangle(x+8,height-54,w-16,36),Color.White,hudFlags|TextFormatFlags.HorizontalCenter);
  }
 }
}
