using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 readonly FlowLayoutPanel gallery=new FlowLayoutPanel{AutoScroll=true,WrapContents=false};
 readonly Panel galleryTools=new Panel();
 readonly NumericUpDown radiusControl=new NumericUpDown{Minimum=8,Maximum=512,Increment=4};
 readonly NumericUpDown amountControl=new NumericUpDown{Minimum=1,Maximum=32};
 Label radiusText,amountText;
 Button editBrush,stopBrush;
 bool syncingTools;
 void SetupGallery(){
  Put(dock,galleryTools,189,0,345,38);galleryTools.Visible=false;
  radiusText=Title(galleryTools,Ui.T("Radius"),2,6,49);
  Put(galleryTools,radiusControl,52,8,55,24);
  amountText=Title(galleryTools,Ui.T("Count"),114,6,48);
  Put(galleryTools,amountControl,162,8,48,24);
  radiusControl.BackColor=amountControl.BackColor=ink;
  editBrush=Btn(galleryTools,Ui.T("Edit"),218,4,56,()=>OpenBrushEditor(false));
  stopBrush=Btn(galleryTools,Ui.T("Stop"),284,4,56,ExitPaint);
  galleryTools.Resize+=(s,e)=>{editBrush.Left=galleryTools.Width-116;stopBrush.Left=galleryTools.Width-56;};
  radiusControl.ValueChanged+=(s,e)=>UpdateArea();
  amountControl.ValueChanged+=(s,e)=>UpdateArea();
  var add=Btn(brushDock,"+",3,4,52,()=>BrushDialog(false),true);
  add.Height=80;add.Font=Face(20);hints.SetToolTip(add,Ui.T("New brush"));
  Put(brushDock,gallery,61,1,470,105);
  brushDock.Resize+=(s,e)=>gallery.Width=Math.Max(80,brushDock.Width-62);
  view.MouseLeave+=(s,e)=>{if(!freeStroke)ClearMarks();};
  Put(brushInspector,variants,8,5,251,28);
  var plus=Btn(brushInspector,"+",264,2,38,()=>BrushDialog(true));
  hints.SetToolTip(plus,Ui.T("Add variant"));
 }
 void UpdateArea(){
  if(syncingTools||activeBrush==null)return;
  activeBrush.Amount=(int)amountControl.Value;activeBrush.Radius=(int)radiusControl.Value;
  ClearMarks();Changed();
 }
 void SyncGallery(){
  if(editBrush==null)return;
  syncingTools=true;
  bool area=activeBrush!=null&&activeBrush.Area&&!activeBrush.Grid;
  radiusText.Visible=radiusControl.Visible=amountText.Visible=amountControl.Visible=area;
  editBrush.Enabled=activeVariant!=null;
  if(area){radiusControl.Value=activeBrush.Radius;amountControl.Value=activeBrush.Amount;}
  syncingTools=false;gallery.Invalidate(true);ClearMarks();
 }
 string BrushKind(SceneBrush b){return b.Grid?Ui.T("Grid"):b.Area?Ui.T("Area"):Ui.T("Free");}
 string BrushGlyph(SceneBrush b){return b.Grid?"▦":b.Area?"◌":"✎";}
 void OpenBrushEditor(bool variant){
  if(activeVariant==null)return;
  brushSettings.SelectedObject=variant?(object)activeVariant:activeBrush;
  brushInspector.Visible=true;brushInspector.BringToFront();
 }
 void SelectBrush(int index){
  if(index<0||index>=p.SceneBrushes.Count||run!=null)return;
  brushInspector.Visible=false;
  if(presets.SelectedIndex!=index){ExitPaint();presets.SelectedIndex=index;}
  ArmBrush();SyncGallery();
 }
 void RebuildGallery(){
  gallery.SuspendLayout();
  int scroll=-gallery.AutoScrollPosition.X;
  while(gallery.Controls.Count>0)gallery.Controls[0].Dispose();
  foreach(var brushItem in p.SceneBrushes){
   var b=brushItem;
   var card=new Surface{Width=106,Height=80,Margin=new Padding(3,3,3,0),Cursor=Cursors.Hand,Tag=b};
   card.Paint+=(s,e)=>DrawBrushCard(e.Graphics,b,card);
   card.MouseEnter+=(s,e)=>card.Invalidate();card.MouseLeave+=(s,e)=>card.Invalidate();
   card.MouseClick+=(s,e)=>Safe(()=>{SelectBrush(p.SceneBrushes.IndexOf(b));if(e.Button==MouseButtons.Right)OpenBrushEditor(false);});
   card.DoubleClick+=(s,e)=>OpenBrushEditor(true);
   hints.SetToolTip(card,b.Name+"  •  "+BrushKind(b)+"  •  "+Ui.T("Layer")+" "+b.Layer+"  •  "+Ui.T("Right-click to edit"));
   gallery.Controls.Add(card);
  }
  gallery.ResumeLayout();gallery.AutoScrollPosition=new Point(scroll,0);
 }
 void DrawBrushCard(Graphics g,SceneBrush b,Control card){
  bool selected=b==activeBrush;
  bool hover=card.ClientRectangle.Contains(card.PointToClient(Cursor.Position));
  g.Clear(panel);g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var path=new GraphicsPath()){
   path.AddArc(1,1,14,14,180,90);path.AddArc(90,1,14,14,270,90);
   path.AddArc(90,64,14,14,0,90);path.AddArc(1,64,14,14,90,90);path.CloseFigure();
   using(var bg=new SolidBrush(selected?active:hover?line:tile))g.FillPath(bg,path);
   using(var border=new Pen(selected?mint:line,selected?2:1))g.DrawPath(border,path);
  }
  var v=selected?activeVariant:b.Variants.FirstOrDefault();var asset=v==null?null:p.Assets.Find(a=>a.ResourceId==v.ImageId);
  if(asset!=null&&asset.Image!=null){
   var image=asset.Image;
   var region=b.Grid?v.Cell().Region(image):new Rectangle(Point.Empty,image.Size);
   float k=Math.Min(64f/Math.Max(1,region.Width),47f/Math.Max(1,region.Height));
   float w=region.Width*k,h=region.Height*k;
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.DrawImage(image,new RectangleF((106-w)/2,30-h/2,w,h),region,GraphicsUnit.Pixel);
  }
  var color=selected?Color.FromArgb(138,255,218):mint;
  using(var f=Face(12,true))TextRenderer.DrawText(g,BrushGlyph(b),f,new Rectangle(4,3,22,23),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  using(var f=Face(9,true))TextRenderer.DrawText(g,String.IsNullOrWhiteSpace(b.Symbol)?b.Variants.Count.ToString():b.Symbol,f,new Rectangle(79,6,23,22),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  TextRenderer.DrawText(g,b.Name,Font,new Rectangle(4,54,98,22),Color.WhiteSmoke,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 void BrushDialog(bool variant){
  if(variant&&activeBrush==null)return;
  var media=p.Library().Where(o=>o is Prefab||o is Asset&&!((Asset)o).Audio).ToArray();
  if(media.Length==0){Message(Ui.T("Import a sprite first."));return;}
  using(var d=Config(variant?Ui.T("Add variant"):Ui.T("New brush"),392)){
   var previewBox=Put(d,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},14,12,338,113);previewBox.BackColor=ink;
   var picker=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,135,338,26);
   var name=Put(d,new TextBox(),14,174,242,26);
   var badge=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},263,174,89,26);
   badge.Items.AddRange(new object[]{"","★","◆","●","▲","✿","♥"});badge.SelectedIndex=0;
   var mode=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,214,160,26);
   mode.Items.AddRange(new object[]{Ui.T("Free"),Ui.T("Area"),Ui.T("Grid")});mode.SelectedIndex=1;
   var layer=Put(d,new NumericUpDown{Minimum=-999,Maximum=999,Value=1},260,214,92,26);
   var label=Title(d,Ui.T("Layer"),193,214,63);
   label.Visible=layer.Visible=mode.Visible=badge.Visible=!variant;
   picker.SelectedIndexChanged+=(s,e)=>{
    var model=picker.SelectedItem as Prefab;
    var a=model==null?(Asset)picker.SelectedItem:p.Assets[model.Blueprint.Art];
    previewBox.Image=a.Image;name.Text=model==null?System.IO.Path.GetFileNameWithoutExtension(a.Name):model.Name;
   };
   picker.Items.AddRange(media);picker.SelectedIndex=0;
   Put(d,new Label{Text=Ui.T("Choose a sprite or prefab. Edit the selected brush to tune spacing, weights and collision.")},14,263,338,55).ForeColor=dim;
   Btn(d,Ui.T("Cancel"),14,332,128,d.Close);
   Btn(d,Ui.T("Apply"),192,332,160,()=>{
    if(String.IsNullOrWhiteSpace(name.Text))return;
    bool gridMode=variant?activeBrush.Grid:mode.SelectedIndex==2;
    if(gridMode&&picker.SelectedItem is Prefab)throw new InvalidOperationException(Ui.T("Choose an image for tiles."));
    ExitPaint();var selected=picker.SelectedItem;
    if(!variant)p.SceneBrushes.Add(new SceneBrush{Name=name.Text.Trim(),Symbol=badge.Text,Grid=gridMode,Area=mode.SelectedIndex==1,Layer=(int)layer.Value});
    int index=variant?p.SceneBrushes.IndexOf(activeBrush):p.SceneBrushes.Count-1;
    BeginBatch(Ui.T("New brush"));
    try{
     FillBrushes(index,0);resources.SelectedItem=selected;AddVariant();
     activeVariant.Name=name.Text.Trim();FillBrushes(index,variants.SelectedIndex);Changed();
    }finally{EndBatch();}
    d.Close();SelectBrush(index);OpenBrushEditor(variant);
    gallery.ScrollControlIntoView(gallery.Controls[index]);
   },true);
   d.ShowDialog(this);
  }
 }
}
