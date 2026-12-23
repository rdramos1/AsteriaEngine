using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
partial class Studio {
 string VariantCaption(BrushVariant v){
  if(activeBrush==null)return v.Name;
  double probability=activeBrush.Randomize?activeBrush.Probability(v):v==activeVariant?1:0;
  return (probability*100).ToString("0.#")+"%    "+v.Name;
 }
 void RemoveVariant(){
  if(activeBrush==null||activeVariant==null||run!=null)return;
  int i=p.SceneBrushes.IndexOf(activeBrush),j=activeBrush.Variants.IndexOf(activeVariant);
  if(i<0||j<0)return;
  ExitPaint();FlushEdit();BeginBatch(Ui.T("Remove variant"));
  try{
   activeBrush.Variants.RemoveAt(j);FillBrushes(i,j);Changed();
   OpenBrushEditor(true);
   if(activeVariant==null)Message(Ui.T("Empty brush • use + to add a variant."));
  }finally{EndBatch();}
 }
 static PointF MarkerAt(RectangleF r,BrushVariant v,Bitmap image){
  var point=v.NormalizedPivot(image);
  return new PointF(r.X+r.Width*point.X,r.Y+r.Height*point.Y);
 }
 static void SetPivotAt(Point q,RectangleF r,BrushVariant v,Bitmap img){
  var bounds=v.PivotRegion(img);
  v.Pivot=BrushPivot.Custom;
  v.PivotX=((q.X-r.X)/r.Width-bounds.X)/bounds.Width;
  v.PivotY=((q.Y-r.Y)/r.Height-bounds.Y)/bounds.Height;
 }
 static void DrawMarkers(Graphics g,RectangleF r,BrushVariant v,Bitmap image){
  var pt=MarkerAt(r,v,image);var k=r.Width/Math.Max(1,v.Width);
  float radius=v.OccupancyRadius*k;
  using(var edge=new Pen(Color.DeepSkyBlue,2)){
   if(radius>0)g.DrawEllipse(edge,pt.X-radius,pt.Y-radius,2*radius,2*radius);
   if(v.IgnoreTransparentMargins){
    edge.DashStyle=DashStyle.Dash;edge.Color=Color.FromArgb(170,Color.White);
    var region=v.PivotRegion(image);
    g.DrawRectangle(edge,r.X+r.Width*region.X,r.Y+r.Height*region.Y,r.Width*region.Width,r.Height*region.Height);
   }
  }
  g.FillEllipse(Brushes.Black,pt.X-7,pt.Y-7,14,14);g.FillEllipse(Brushes.Gold,pt.X-5,pt.Y-5,10,10);
 }
 string placementCapture;
 void PlacementDialog(){
  if(run!=null||activeVariant==null){Message(Ui.T("Empty brush • use + to add a variant."));return;}
  int i=p.SceneBrushes.IndexOf(activeBrush),j=activeBrush.Variants.IndexOf(activeVariant);
  if(i<0||j<0)return;
  var draft=activeBrush.Duplicate();var v=draft.Variants[j];
  var art=p.Assets.Find(a=>a.ResourceId==v.ImageId);if(art==null)return;
  var img=art.Image;
  using(var d=Config(Ui.T("Placement…"),540)){
   d.ClientSize=new Size(798,540);
   var label=Title(d,activeBrush.Name+"    /    "+v.Name,17,11,420);label.ForeColor=mint;label.AutoEllipsis=true;
   var pad=Put(d,new Surface{BackColor=ink,Cursor=Cursors.Cross},16,49,422,366);
   int w=Math.Max(1,v.Width),h=Math.Max(1,v.Height);
   float margin=Math.Min(Math.Max(w,h)*.5f,v.OccupancyRadius);
   float k=Math.Min(395f/(w+2*margin),340f/(h+2*margin));
   var r=new RectangleF(211-w*k/2,183-h*k/2,w*k,h*k);
   int tool=0;bool down=false;Point start=Point.Empty;
   var tools=new Button[3];var colors=new[]{Color.Gold,Color.SpringGreen,Color.DeepSkyBlue};
   var labels=new[]{"Pivot","Hitbox","Occupancy"};
   for(int t=0;t<3;t++){
    int index=t;
    tools[t]=Btn(d,Ui.T(labels[t]),16+143*t,425,136,()=>{
     tool=index;for(int a=0;a<3;a++)tools[a].BackColor=a==tool?active:tile;
    });
    tools[t].ForeColor=colors[t];tools[t].Enabled=!draft.Grid;
   }
   tools[0].BackColor=active;
   Put(d,new Label{Text=Ui.T("Choose a tool, then drag over the sprite. Gold marks the pivot, green the solid box and blue the spacing radius."),ForeColor=dim},18,475,416,54);
   Title(d,Ui.T("Variant"),459,10,308).ForeColor=mint;
   Title(d,Ui.T("Pivot"),459,49,112);
   var presetsBox=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},575,49,204,28);
   foreach(var title in new[]{"Legacy","Center","Bottom center","Top center","Custom"})presetsBox.Items.Add(Ui.T(title));
   presetsBox.SelectedIndex=(int)v.Pivot;
   presetsBox.SelectedIndexChanged+=delegate{v.Pivot=(BrushPivot)presetsBox.SelectedIndex;pad.Invalidate();};
   var trim=Put(d,new CheckBox{Text=Ui.T("Ignore transparent margins"),Checked=v.IgnoreTransparentMargins},459,81,320,26);
   trim.CheckedChanged+=delegate{
    v.IgnoreTransparentMargins=trim.Checked;
    if(trim.Checked&&v.Pivot==BrushPivot.Legacy)presetsBox.SelectedIndex=2;pad.Invalidate();
   };
   var solid=Put(d,new CheckBox{Text=Ui.T("Solid hitbox"),Checked=v.Solid},459,111,320,25);
   solid.CheckedChanged+=delegate{v.OverrideCollider=true;v.Solid=solid.Checked;pad.Invalidate();};
   Func<string,int,int,int,NumericUpDown> number=(name,y,value,max)=>{
    Title(d,Ui.T(name),459,y,196);
    return Put(d,new NumericUpDown{Minimum=0,Maximum=max,Value=Math.Max(0,Math.Min(max,value))},660,y,119,27);
   };
   var occupancy=number("Occupancy radius",146,v.OccupancyRadius,2048);
   occupancy.ValueChanged+=delegate{v.OccupancyRadius=(int)occupancy.Value;pad.Invalidate();};
   var weight=number("Weight",181,v.Weight,Int32.MaxValue);
   var chance=Title(d,"",459,214,322);chance.ForeColor=Color.Gold;
   Title(d,Ui.T("Brush"),459,250,321).ForeColor=mint;
   var prevent=Put(d,new CheckBox{Text=Ui.T("Prevent overlap"),Checked=draft.PreventOverlap},459,280,320,26);
   var distance=number("Minimum distance",313,draft.MinimumDistance,4096);
   var density=number("Density (%)",349,draft.Density,100);
   var randomize=Put(d,new CheckBox{Text=Ui.T("Randomize"),Checked=draft.Randomize},459,387,320,26);
   var ysort=Put(d,new CheckBox{Text=Ui.T("Y sorting • base or pivot")+"   ("+draft.Layer+")",Checked=scene.Layer(draft.Layer)!=null&&scene.Layer(draft.Layer).YSorting},459,420,323,32);
   var initialSort=ysort.Checked;
   Action probability=()=>{
    v.Weight=(int)weight.Value;
    chance.Text=Ui.T("Chance")+"   "+(randomize.Checked?(100*draft.Probability(v)).ToString("0.##")+"%":"100%   •   "+Ui.T("Manual"));
   };
   weight.ValueChanged+=delegate{probability();};randomize.CheckedChanged+=delegate{probability();};probability();
   if(draft.Grid)foreach(var ctl in new Control[]{presetsBox,trim,occupancy,prevent,distance,density,ysort})ctl.Enabled=false;
   pad.Paint+=(sender,e)=>{
    var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var pen=new Pen(Color.FromArgb(28,255,255,255))){
     for(int x=11;x<pad.Width;x+=20)g.DrawLine(pen,x,0,x,pad.Height);
     for(int y=3;y<pad.Height;y+=20)g.DrawLine(pen,0,y,pad.Width,y);
    }
    g.DrawImage(img,r,v.Cell().Region(img),GraphicsUnit.Pixel);
    if(draft.Grid)return;
    if(v.Solid){
     float bw=(v.BoxWidth>0?v.BoxWidth:w)*k,bh=(v.BoxHeight>0?v.BoxHeight:h)*k;
     var box=new RectangleF(211+v.OffsetX*k-bw/2,183+v.OffsetY*k-bh/2,bw,bh);
     using(var fill=new SolidBrush(Color.FromArgb(75,Color.SpringGreen)))g.FillRectangle(fill,box);
     using(var pen=new Pen(Color.SpringGreen,2))g.DrawRectangle(pen,box.X,box.Y,bw,bh);
    }
    DrawMarkers(g,r,v,img);
   };
   Action<Point> dragTool=q=>{
    if(tool==0){SetPivotAt(q,r,v,img);presetsBox.SelectedIndex=(int)BrushPivot.Custom;}
    if(tool==1){
     solid.Checked=true;v.OverrideCollider=true;v.Solid=true;
     v.OffsetX=(int)Math.Round(((q.X+start.X)*.5-211)/k);v.OffsetY=(int)Math.Round(((q.Y+start.Y)*.5-183)/k);
     v.BoxWidth=Math.Max(1,(int)Math.Round(Math.Abs(q.X-start.X)/k));v.BoxHeight=Math.Max(1,(int)Math.Round(Math.Abs(q.Y-start.Y)/k));
    }
    if(tool==2){
     var pivot=MarkerAt(r,v,img);double x=q.X-pivot.X,y=q.Y-pivot.Y;
     occupancy.Value=(decimal)Math.Min(2048,Math.Round(Math.Sqrt(x*x+y*y)/k));
    }
    pad.Invalidate();
   };
   pad.MouseDown+=(s,e)=>{if(e.Button!=MouseButtons.Left||draft.Grid)return;start=e.Location;down=true;pad.Capture=true;dragTool(start);};
   pad.MouseMove+=(s,e)=>{if(down)dragTool(e.Location);};
   pad.MouseUp+=(s,e)=>{if(down){dragTool(e.Location);down=false;pad.Capture=false;}};
   pad.MouseCaptureChanged+=delegate{if(!pad.Capture)down=false;};
   d.CancelButton=Btn(d,Ui.T("Cancel"),459,482,144,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),616,482,163,()=>{
    ExitPaint();BeginBatch(Ui.T("Placement…"));
    try{
     activeBrush.Variants[j]=v;activeBrush.PreventOverlap=prevent.Checked;activeBrush.Randomize=randomize.Checked;
     activeBrush.MinimumDistance=(int)distance.Value;activeBrush.Density=(int)density.Value;
     if(ysort.Checked!=initialSort)scene.SetYSorting(activeBrush.Layer,ysort.Checked);
     FillBrushes(i,j);Changed();
    }finally{EndBatch();}
    d.Close();if(!activeBrush.Grid)SelectBrush(i);OpenBrushEditor(true);
   },true);
   if(testing&&placementCapture!=null){
    d.Opacity=0;d.ShowInTaskbar=false;d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-30000,-30000);
    d.Shown+=delegate{d.BeginInvoke(new Action(()=>{Shot(d,placementCapture);d.Close();}));};
   }
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
