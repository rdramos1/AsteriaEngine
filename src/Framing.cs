using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Studio {
 bool cameraMiniature;
 sealed class CameraChoice {
  internal Item Item;
  internal string Text;
  public override string ToString(){return Text;}
 }
 void DrawCameraGuide(Graphics g,Asteria.Camera2D camera,CameraSettings settings,float scale){
  var color=Color.FromArgb((int)(settings.GuideOpacity*2.55+0.5),Color.FromArgb(settings.GuideArgb));
  var rect=camera.Bounds;var dead=camera.DeadZone;
  using(var pen=new Pen(color,1.8f/scale)){
   pen.DashStyle=DashStyle.Dash;
   g.DrawRectangle(pen,rect.X,rect.Y,rect.Width,rect.Height);
   pen.Width=1f/scale;pen.DashStyle=DashStyle.Dot;
   if(dead.Width>0||dead.Height>0)g.DrawRectangle(pen,dead.X,dead.Y,Math.Max(1/scale,dead.Width),Math.Max(1/scale,dead.Height));
  }
 }
 void PaintMiniature(Graphics g,Size area,Asteria.Camera2D camera,CameraSettings settings,bool full){
  var before=g.Save();int d=drawnCount,c=culledCount,t=cellsDrawn;
  try{
   cameraMiniature=!full;
   var world=scene.InfiniteWorld?(full?Viewport().Clip:camera.Bounds):new RectangleF(0,0,W,H);
   var projection=new Projection(area,full?world:camera.Bounds,1,PointF.Empty,6,true);
   g.Clear(ink);g.SmoothingMode=SmoothingMode.AntiAlias;
   g.TranslateTransform(projection.HalfX,projection.HalfY);
   g.ScaleTransform(projection.K,projection.K);
   g.TranslateTransform(-projection.Cx,-projection.Cy);
   g.SetClip(projection.Clip);g.FillRectangle(Brushes.DarkSlateGray,world);
   if(!full&&settings.PixelArt){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;}
   RenderLayers(g,projection);
   if(full){
    var limits=camera.Limits;
    if(!scene.InfiniteWorld)using(var shadow=new SolidBrush(Color.FromArgb(143,7,9,13))){
     g.FillRectangle(shadow,0,0,W,limits.Top);
     g.FillRectangle(shadow,0,limits.Bottom,W,H-limits.Bottom);
     g.FillRectangle(shadow,0,limits.Top,limits.Left,limits.Height);
     g.FillRectangle(shadow,limits.Right,limits.Top,W-limits.Right,limits.Height);
    }
    g.ResetClip();
    DrawCameraGuide(g,camera,settings,projection.K);
    if(camera.Target!=null){
     float r=4f/projection.K;
     g.FillEllipse(Brushes.White,camera.Target.X-r,camera.Target.Y-r,2*r,2*r);
    }
   }
  }finally{cameraMiniature=false;g.Restore(before);drawnCount=d;culledCount=c;cellsDrawn=t;}
 }
 Form ConfigureCamera(){
  var d=Config(Ui.T("Game camera"),596);
  d.ClientSize=new Size(892,596);
  var draft=scene.Camera.Copy();draft.Fit(W,H,scene.InfiniteWorld);
  Title(d,Ui.T("Follow"),15,9,240).ForeColor=mint;
  var subject=Put(d,new GraphiteCombo(),16,44,409,28);InitList(subject);
  subject.Items.Add(new CameraChoice{Text=Ui.T("Fixed camera")});
  subject.Items.Add(new CameraChoice{Text=Ui.T("Auto • primary target")});
  int selected=draft.FollowPlayer?1:0;
  for(int i=0;i<scene.Items.Count;i++){
   var o=scene.Items[i];
   subject.Items.Add(new CameraChoice{Item=o,Text=String.Format("{0}   •   {1}    ({2}, {3})",i+1,o.Name,o.X,o.Y)});
   if(o.Id==draft.TargetId)selected=i+2;
  }
  subject.SelectedIndex=selected;
  var allFields=new List<NumericUpDown>();
  Func<string,int,int,int,int,int,NumericUpDown> field=(text,x,y,initial,min,max)=>{
   var label=Title(d,text,x,y,107);label.Font=Face(9);label.ForeColor=Color.Gainsboro;
   var box=Put(d,new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,initial)),BorderStyle=BorderStyle.FixedSingle},x+109,y+2,88,25);
   box.BackColor=ink;allFields.Add(box);return box;
  };
  var cx=field(Ui.T("Center X"),16,82,draft.StartX,scene.InfiniteWorld?-8388608:-1,scene.InfiniteWorld?8388608:W);
  var cy=field(Ui.T("Center Y"),228,82,draft.StartY,scene.InfiniteWorld?-8388608:-1,scene.InfiniteWorld?8388608:H);
  var ox=field(Ui.T("Offset X"),16,118,draft.OffsetX,-W,W);
  var oy=field(Ui.T("Offset Y"),228,118,draft.OffsetY,-H,H);
  var dx=field(Ui.T("Dead zone X"),16,154,draft.DeadX,0,W);
  var dy=field(Ui.T("Dead zone Y"),228,154,draft.DeadY,0,H);
  var lag=field(Ui.T("Smoothing ms"),16,190,draft.LagMs,0,10000);
  var zoom=field("Zoom %",228,190,draft.ZoomPercent,100,1600);
  Title(d,scene.InfiniteWorld?BF("Game viewport (px)   /   0 = 960 × 540","Janela do jogo (px)   /   0 = 960 × 540"):Ui.T("Game viewport   /   0 uses scene size"),16,231,413).ForeColor=mint;
  var width=field(Ui.T("Width"),16,265,draft.Width,0,scene.InfiniteWorld?8192:W);
  var height=field(Ui.T("Height"),228,265,draft.Height,0,scene.InfiniteWorld?8192:H);
  Title(d,Ui.T("Bounds   /   inset from each edge"),16,304,406).ForeColor=mint;
  var leftLimit=field(Ui.T("Left"),16,339,draft.LeftMargin,0,W-1);
  var rightLimit=field(Ui.T("Right"),228,339,draft.RightMargin,0,W-1);
  var topLimit=field(Ui.T("Top"),16,375,draft.TopMargin,0,H-1);
  var bottomLimit=field(Ui.T("Bottom"),228,375,draft.BottomMargin,0,H-1);
  Title(d,Ui.T("Editor guide"),16,417,330).ForeColor=mint;
  var visible=Put(d,new CheckBox{Text=Ui.T("Show frame in scene"),Checked=draft.ShowGuide},16,451,209,30);
  var opacity=field(Ui.T("Opacity %"),228,450,draft.GuideOpacity,0,100);
  var color=Btn(d,Ui.T("Frame color…"),16,492,190,()=>{});
  color.BackColor=Color.FromArgb(draft.GuideArgb);
  Action colorText=()=>color.ForeColor=color.BackColor.GetBrightness()>.55?ink:Color.White;
  colorText();
  var overview=Put(d,new Surface(),451,42,423,198);overview.BackColor=ink;
  var image=Put(d,new Surface(),451,278,423,202);image.BackColor=ink;
  Title(d,Ui.T("Scene   /   click to set center"),451,9,420).ForeColor=mint;
  Title(d,Ui.T("Game preview"),451,246,174).ForeColor=mint;
  var pixels=Put(d,new CheckBox{Text=Ui.T("Pixel perfect • fast"),Checked=draft.PixelArt},675,246,197,27);
  var info=Put(d,new Label{TextAlign=ContentAlignment.MiddleLeft},451,483,421,53);info.ForeColor=dim;
  var reset=Btn(d,Ui.T("Default gold"),228,492,197,()=>{color.BackColor=Color.FromArgb(255,210,114);opacity.Value=88;colorText();overview.Invalidate();});
  Asteria.Camera2D camera=null;
  bool updating=false;
  Action preview=()=>{
   if(updating)return;
   bool fixedCam=subject.SelectedIndex==0;
   cx.Enabled=cy.Enabled=fixedCam;dx.Enabled=dy.Enabled=ox.Enabled=oy.Enabled=lag.Enabled=!fixedCam;
   draft.Width=(int)width.Value;draft.Height=(int)height.Value;draft.StartX=(int)cx.Value;draft.StartY=(int)cy.Value;
   draft.LagMs=(int)lag.Value;draft.ZoomPercent=(int)zoom.Value;draft.DeadX=(int)dx.Value;draft.DeadY=(int)dy.Value;
   draft.OffsetX=(int)ox.Value;draft.OffsetY=(int)oy.Value;
   draft.LeftMargin=(int)leftLimit.Value;draft.RightMargin=(int)rightLimit.Value;
   draft.TopMargin=(int)topLimit.Value;draft.BottomMargin=(int)bottomLimit.Value;
   draft.PixelArt=pixels.Checked;draft.ShowGuide=visible.Checked;draft.GuideArgb=color.BackColor.ToArgb();draft.GuideOpacity=(int)opacity.Value;
   draft.FollowPlayer=subject.SelectedIndex==1;
   var choice=subject.SelectedItem as CameraChoice;
   draft.TargetId=choice==null||choice.Item==null?"":choice.Item.Id;
   camera=new Asteria.Camera2D(scene,draft.Resolve(scene.Items),draft);
   bool invalid=draft.LeftMargin+draft.RightMargin>=W||draft.TopMargin+draft.BottomMargin>=H;
   info.ForeColor=invalid?Color.Salmon:dim;
   info.Text=invalid?Ui.T("No space for the camera within these bounds."):String.Format(Ui.T("Viewport   {0:0.#} × {1:0.#} px    •    Center   {2:0}, {3:0}\r\nThe frame shows the game view. It is excluded from exports."),camera.Width,camera.Height,camera.X,camera.Y);
   image.Invalidate();overview.Invalidate();
  };
  pixels.CheckedChanged+=(s,e)=>preview();reset.Click+=(s,e)=>preview();
  color.Click+=(s,e)=>{
   using(var selector=new ColorDialog{FullOpen=true,Color=color.BackColor}){
    if(selector.ShowDialog(d)!=DialogResult.OK)return;
    color.BackColor=selector.Color;colorText();preview();
   }
  };
  overview.Paint+=(s,e)=>{if(camera!=null)PaintMiniature(e.Graphics,overview.ClientSize,camera,draft,true);};
  image.Paint+=(s,e)=>{if(camera!=null)PaintMiniature(e.Graphics,image.ClientSize,camera,draft,false);};
  overview.MouseDown+=(s,e)=>{
   var proj=new Projection(overview.ClientSize,scene.InfiniteWorld?Viewport().Clip:new RectangleF(0,0,W,H),1,PointF.Empty,6,true);
   var pt=proj.World(e.Location);
   if(!scene.InfiniteWorld&&(pt.X<0||pt.X>W||pt.Y<0||pt.Y>H))return;
   updating=true;subject.SelectedIndex=0;cx.Value=(int)pt.X;cy.Value=(int)pt.Y;updating=false;preview();
  };
  foreach(var fieldControl in allFields)fieldControl.ValueChanged+=(s,e)=>preview();
  subject.SelectedIndexChanged+=(s,e)=>preview();visible.CheckedChanged+=(s,e)=>preview();
  Btn(d,Ui.T("Use selection"),16,546,145,()=>{if(pick!=null)subject.SelectedIndex=scene.Items.IndexOf(pick)+2;}).Enabled=pick!=null;
  Btn(d,Ui.T("Full scene"),170,546,147,()=>{
   updating=true;subject.SelectedIndex=0;cx.Value=cy.Value=-1;zoom.Value=100;
   width.Value=height.Value=leftLimit.Value=rightLimit.Value=topLimit.Value=bottomLimit.Value=0;
   updating=false;preview();
  });
  Btn(d,Ui.T("Cancel"),591,546,128,()=>d.Close());
  d.AcceptButton=Btn(d,Ui.T("Apply"),729,546,145,()=>{
   preview();
   if(draft.LeftMargin+draft.RightMargin>=W||draft.TopMargin+draft.BottomMargin>=H)
    throw new InvalidOperationException(Ui.T("Reduce margins to keep an area visible."));
   scene.Camera=draft;Changed();d.Close();
  },true);
  preview();return d;
 }
 void CameraDialog(){using(var d=ConfigureCamera())d.ShowDialog(this);}

 void VerifyCameraPanel(string dir){
  SetProject(Project.Example(),null);SelectCrystal();
  var c=scene.Camera;
  c.TargetId=pick.Id;c.Width=360;c.Height=230;c.ZoomPercent=130;c.DeadX=80;c.DeadY=50;
  c.LagMs=180;c.LeftMargin=30;c.BottomMargin=40;c.GuideArgb=Color.DeepSkyBlue.ToArgb();c.GuideOpacity=69;c.ShowGuide=true;
  var fp=Path.Combine(dir,"custom-camera.ely");p.Save(fp);SetProject(Project.Load(fp),fp);SelectCrystal();
  c=scene.Camera;
  Expect(c.PixelArt,"Fast filter saved in example");
  Expect(c.ShowGuide&&previewCamera&&c.GuideOpacity==69&&c.GuideArgb==Color.DeepSkyBlue.ToArgb(),"Color, opacity and visibility saved per scene");
  var sim=scene.Items.Select(i=>i.Copy()).ToList();var target=c.Resolve(sim);
  Expect(target.Id==pick.Id&&!target.IsPlayer&&target!=pick,"Target bound by ID independent of role, name and instance");
  var cam=new Asteria.Camera2D(scene,target);
  target.X=430;target.Y=238;cam.Snap();float x=cam.X,y=cam.Y;
  target.X+=38;target.Y+=22;cam.Tick(.25f);
  Expect(Math.Abs(cam.X-x)<.01&&Math.Abs(cam.Y-y)<.01,"Two-axis dead zone");
  target.X+=42;cam.Tick(.1f);
  Expect(cam.X>x&&cam.X<x+40&&Math.Abs(cam.Y-y)<.01,"Smooth movement only on the axis outside the dead zone");
  cam.Center(-300,2000);
  Expect(Math.Abs(cam.Bounds.Left-30)<.02&&Math.Abs(cam.Bounds.Bottom-H+40)<.02,"Custom edge limits");
  CaptureView(dir,"custom-guide");
  using(var panelForm=ConfigureCamera()){
   panelForm.Opacity=0;panelForm.ShowInTaskbar=false;
   panelForm.StartPosition=FormStartPosition.Manual;panelForm.Location=new Point(-30000,-30000);
   panelForm.Show();
   using(var shot=new Bitmap(panelForm.Width,panelForm.Height)){
    panelForm.DrawToBitmap(shot,new Rectangle(Point.Empty,panelForm.Size));
    shot.Save(Path.Combine(dir,"camera-panel.png"));
   }
   var fast=panelForm.Controls.OfType<CheckBox>().First(z=>z.Text.StartsWith("Pixel"));
   fast.Checked=false;Expect(scene.Camera.PixelArt,"Preview leaves scene unchanged until confirmed");
   ((Button)panelForm.AcceptButton).PerformClick();
   Expect(!scene.Camera.PixelArt,"Apply changes image filtering");
   panelForm.Close();
  }
  SetProject(Project.Example(),null);
  Expect(!previewCamera,"Reopened example starts without frame");
 }
}



