using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 FlowLayoutPanel gallery{get{return cards;}}
 readonly Panel galleryTools=new Panel();
 readonly NumericUpDown radiusControl=new NumericUpDown{Minimum=8,Maximum=RadiusLimit,Increment=4};
 readonly NumericUpDown amountControl=new NumericUpDown{Minimum=1,Maximum=32};
 Label radiusText,amountText;
 Button editBrush,stopBrush;
 enum TileTool { Pen, Rectangle, Circle, Bucket, AreaBrush }
 readonly Label tileRadiusLabel=new Label();
 readonly NumericUpDown tileRadius=new NumericUpDown{Minimum=1,Maximum=16,Value=2};
 readonly ComboBox tileTool=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 void TileChoices(){
  int k=Math.Max(0,tileTool.SelectedIndex);
  tileTool.Items.Clear();tileTool.Items.AddRange(new object[]{BF("Tile • Pen","Blocos • Lápis"),BF("Rectangle","Retângulo"),BF("Circle","Círculo"),BF("Bucket","Balde"),BF("Area brush","Pincel de área")});
  tileTool.SelectedIndex=k;
 }
 bool syncingTools;
 void SetupGallery(){
  Put(dock,galleryTools,189,0,345,38);galleryTools.Visible=false;
  Put(galleryTools,tileTool,2,5,198,26);TileChoices();InitList(tileTool);tileTool.Visible=false;
  Put(galleryTools,tileRadiusLabel,152,8,55,22);
  Put(galleryTools,tileRadius,209,6,53,24);
  tileRadius.BackColor=ink;tileRadius.ForeColor=Color.WhiteSmoke;
  hints.SetToolTip(tileRadius,BF("Radius in tiles. Scroll over the scene to resize.","Raio em células. Use a rolagem sobre a cena para ajustar."));
  tileRadius.ValueChanged+=(s,e)=>view.Invalidate();
  tileTool.SelectedIndexChanged+=(s,e)=>{SyncTileTools();view.Invalidate();};
  SyncTileTools();
  radiusText=Title(galleryTools,Ui.T("Radius"),2,6,49);
  Put(galleryTools,radiusControl,52,8,55,24);
  amountText=Title(galleryTools,Ui.T("Count"),114,6,48);
  Put(galleryTools,amountControl,162,8,48,24);
  radiusControl.BackColor=amountControl.BackColor=ink;
  editBrush=Btn(galleryTools,Ui.T("Edit"),218,4,56,()=>{if(armedObject!=null)ObjectBrushDialog(armedObject);else OpenBrushEditor(false);});
  stopBrush=Btn(galleryTools,Ui.T("Stop"),284,4,56,ExitPaint);
  galleryTools.Resize+=(s,e)=>{editBrush.Left=galleryTools.Width-116;stopBrush.Left=galleryTools.Width-56;};
  radiusControl.ValueChanged+=(s,e)=>UpdateArea();
  amountControl.ValueChanged+=(s,e)=>UpdateArea();
  InitCardMenu();InitBrushFolders();
  var add=Btn(brushDock,BF("+ Brush","+ Pincel"),42,68,101,()=>BrushDialog(false),true);
  addBrushCard=add;add.Height=30;hints.SetToolTip(add,Ui.T("New brush"));

  gallery.WrapContents=true;
  view.MouseLeave+=(s,e)=>{if(!freeStroke)ClearMarks();};
  Put(brushInspector,variants,8,5,211,28);
  var minus=Btn(brushInspector,"−",222,2,38,RemoveVariant);
  hints.SetToolTip(minus,Ui.T("Remove variant"));
  var plus=Btn(brushInspector,"+",264,2,38,()=>BrushDialog(true));
  hints.SetToolTip(plus,Ui.T("Add variant"));
 }
 void SyncTileTools(){
  bool area=Painting&&tileTool.SelectedIndex==(int)TileTool.AreaBrush;
  tileRadiusLabel.Text=Ui.T("Radius");tileRadiusLabel.ForeColor=Color.WhiteSmoke;
  tileTool.Width=area?143:198;
  tileRadiusLabel.Visible=tileRadius.Visible=area;
  if(editBrush!=null)editBrush.Visible=!area;
 }
 void UpdateArea(){
  if(syncingTools||activeBrush==null)return;
  activeBrush.Amount=(int)amountControl.Value;activeBrush.Radius=(int)radiusControl.Value;
  ClearMarks();TrackLater();
 }
 void SyncGallery(){
  if(editBrush==null)return;
  syncingTools=true;
  tileTool.Visible=Painting;SyncTileTools();
  bool owned=activeBrush!=null&&activeBrush.OwnerId!="";
  bool area=!Painting&&activeBrush!=null&&(owned||activeBrush.Folder==brushPath||assetFilter.TextLength>0)&&activeBrush.Area&&!activeBrush.Grid;
  radiusText.Visible=radiusControl.Visible=amountText.Visible=amountControl.Visible=area;
  editBrush.Enabled=activeBrush!=null&&(owned||activeBrush.Folder==brushPath||assetFilter.TextLength>0);
  if(area){radiusControl.Value=activeBrush.Radius;amountControl.Value=activeBrush.Amount;}
  galleryTools.Width=area||Painting?345:126;
  syncingTools=false;gallery.Invalidate(true);ClearMarks();
 }
 string BrushKind(SceneBrush b){return b.Grid?Ui.T("Grid"):b.Area?Ui.T("Area"):Ui.T("Free");}
 string BrushGlyph(SceneBrush b){return b.Grid?"▦":b.Area?"◌":"✎";}
 void OpenBrushEditor(bool variant){
  if(activeBrush==null)return;
  ActivatePanel('S');
  brushSettings.SelectedObject=variant&&activeVariant!=null?(object)activeVariant:activeBrush;
  brushInspector.Visible=true;brushInspector.BringToFront();
 }
 void SelectBrush(int index){
  if(index<0||index>=p.SceneBrushes.Count||run!=null)return;
  brushInspector.Visible=false;
  if(presets.SelectedIndex!=index){ExitPaint();presets.SelectedIndex=index;}
  ArmBrush();SyncGallery();PaintTools(true);
 }
 void RebuildGallery(){
  if(p!=null&&browserReady)Populate();
 }
 void AppendBrushCards(){
  string term=assetFilter.Text.Trim();
  foreach(var brushItem in p.SceneBrushes){
   var b=brushItem;if(b.OwnerId!="")continue;if(term==""?b.Folder!=browsePath:!term.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(t=>(b.Folder+"/"+b.Name).IndexOf(t,StringComparison.CurrentCultureIgnoreCase)>=0))continue;
   var card=new Surface{Width=106,Height=80,Margin=new Padding(3,3,3,0),Cursor=Cursors.Hand,Tag=b};
   card.Paint+=(s,e)=>DrawBrushCard(e.Graphics,b,card);
   card.MouseEnter+=(s,e)=>card.Invalidate();card.MouseLeave+=(s,e)=>card.Invalidate();
   MoveCardGesture(card,b);HookWindows(card,()=>browsePath);card.ContextMenuStrip=cardMenu;
   card.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Safe(()=>ActivateCard(card));};
   card.GotFocus+=delegate{card.Invalidate();};card.LostFocus+=delegate{card.Invalidate();};
   card.DoubleClick+=(s,e)=>OpenBrushEditor(true);
   hints.SetToolTip(card,b.Name+"  •  "+BrushKind(b)+"  •  "+Ui.T("Layer")+" "+b.Layer+"  •  "+Ui.T("Right-click for brush actions"));
   gallery.Controls.Add(card);
  }

 }
 void DrawBrushCard(Graphics g,SceneBrush b,Control card){
  g.ScaleTransform(card.Width/106f,card.Height/80f);bool selected=b==activeBrush;
  bool hover=card.ClientRectangle.Contains(card.PointToClient(Cursor.Position));
  g.Clear(panel);g.SmoothingMode=SmoothingMode.AntiAlias;
  if(selected||hover)EditorShape.Fill(g,new Rectangle(1,1,103,77),selected?active:tile,11);
  if(card.Focused&&selected)g.FillEllipse(Brushes.White,9,40,6,6);
  var v=selected?activeVariant:b.Variants.FirstOrDefault();var asset=v==null?null:p.Assets.Find(a=>a.ResourceId==v.ImageId);
  if(asset!=null&&asset.Image!=null){
   var image=asset.Image;
   var region=v.Cell().Region(image);
   float k=Math.Min(64f/Math.Max(1,region.Width),47f/Math.Max(1,region.Height));
   float w=region.Width*k,h=region.Height*k;
   g.InterpolationMode=InterpolationMode.HighQualityBicubic;
   g.DrawImage(image,new RectangleF((106-w)/2,30-h/2,w,h),region,GraphicsUnit.Pixel);
  }
  g.ResetTransform();var color=selected?Color.FromArgb(138,255,218):mint;
  using(var f=Face(12,true))TextRenderer.DrawText(g,BrushGlyph(b),f,new Rectangle(4,3,22,23),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  using(var f=Face(9,true))TextRenderer.DrawText(g,String.IsNullOrWhiteSpace(b.Symbol)?b.Variants.Count.ToString():b.Symbol,f,new Rectangle(card.Width-26,4,23,22),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.NoPadding);
  TextRenderer.DrawText(g,b.Name,Font,new Rectangle(3,card.Height-24,card.Width-6,22),Color.WhiteSmoke,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
 }
 void BrushDialog(bool variant,object initial=null,SceneBrush destination=null){
  var target=destination??activeBrush;
  initial=(object)AnimatedModel(initial as Asset)??initial;
  if(run!=null||variant&&(target==null||!p.SceneBrushes.Contains(target)))return;
  var media=p.Library().Where(o=>o is Prefab||o is Asset&&!((Asset)o).Audio).ToArray();
  if(media.Length==0){Message(Ui.T("Import a sprite first."));return;}
  using(var d=Config(variant?Ui.T("Add variant"):Ui.T("New brush"),392)){
   var previewBox=Put(d,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},14,12,338,113);previewBox.BackColor=ink;
   var picker=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,135,292,26);
   var browseArt=Btn(d,"…",312,134,40,()=>{
    var asset=BrowseImage(picker.SelectedItem as Asset,d);
    if(asset!=null)picker.SelectedItem=asset;
   });
   hints.SetToolTip(browseArt,BF("Browse image folders","Navegar pelas pastas de imagens"));
   var name=Put(d,new TextBox(),14,174,242,26);
   var badge=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},263,174,89,26);
   badge.Items.AddRange(new object[]{"","★","◆","●","▲","✿","♥"});badge.SelectedIndex=0;
   var mode=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,214,160,26);
   mode.Items.AddRange(new object[]{Ui.T("Free"),Ui.T("Area"),Ui.T("Grid")});mode.SelectedIndex=1;
   var layer=Put(d,new NumericUpDown{Minimum=-999,Maximum=999,Value=1},260,214,92,26);
   var label=Title(d,Ui.T("Layer"),193,214,63);
   label.Visible=layer.Visible=mode.Visible=badge.Visible=!variant;
   Title(d,Ui.T("Columns"),14,263,85);Title(d,Ui.T("Rows"),192,263,75);
   var cols=Put(d,new NumericUpDown{Minimum=1,Maximum=256},100,263,74,26);
   var rows=Put(d,new NumericUpDown{Minimum=1,Maximum=256},270,263,82,26);
   cols.ValueChanged+=delegate{previewBox.Invalidate();};rows.ValueChanged+=delegate{previewBox.Invalidate();};
   previewBox.Paint+=(s,e)=>{
    var img=previewBox.Image;if(img==null)return;
    int nx=(int)cols.Value,ny=(int)rows.Value;
    float k=Math.Min((float)previewBox.Width/img.Width,(float)previewBox.Height/img.Height);
    float w=k*img.Width,h=k*img.Height,x=(previewBox.Width-w)/2,y=(previewBox.Height-h)/2;
    using(var pen=new Pen(mint)){
     for(int i=1;i<nx;i++)e.Graphics.DrawLine(pen,x+w*i/nx,y,x+w*i/nx,y+h);
     for(int j=1;j<ny;j++)e.Graphics.DrawLine(pen,x,y+h*j/ny,x+w,y+h*j/ny);
    }
   };
   picker.SelectedIndexChanged+=(s,e)=>{
    var model=picker.SelectedItem as Prefab;
    var a=model==null?(Asset)picker.SelectedItem:p.Assets[model.Blueprint.Art];
    cols.Enabled=rows.Enabled=model==null;
    if(model!=null)cols.Value=rows.Value=1;
    previewBox.Image=a.Image;name.Text=model==null?System.IO.Path.GetFileNameWithoutExtension(a.Name):model.Name;
   };
   picker.Items.AddRange(media);picker.SelectedIndex=initial==null?0:Array.IndexOf(media,initial);
   if(picker.SelectedIndex<0)return;
   Put(d,new Label{Text=Ui.T("One variant per cell (max 256).")},14,296,338,26).ForeColor=dim;
   Btn(d,Ui.T("Cancel"),14,332,128,d.Close);
   Btn(d,Ui.T("Apply"),192,332,160,()=>{
    if(String.IsNullOrWhiteSpace(name.Text))return;
    bool gridMode=variant?target.Grid:mode.SelectedIndex==2;
    if(gridMode&&picker.SelectedItem is Prefab)throw new InvalidOperationException(Ui.T("Choose an image for tiles."));
    var sheet=new SceneBrush();
    if(cols.Value*rows.Value>1){
     if(cols.Value*rows.Value>256||cols.Value>previewBox.Image.Width||rows.Value>previewBox.Image.Height){
      Message(Ui.T("Use at most 256 cells with at least one pixel each."));return;
     }
     sheet.AddSheet((Asset)picker.SelectedItem,(int)cols.Value,(int)rows.Value);
    }
    ExitPaint();var selected=picker.SelectedItem;
    assetFilter.Clear();if(initial!=null)ActivatePanel('L');
    if(variant&&target!=null&&browsePath!=target.Folder)Browse(false,target.Folder,true);
    if(!variant)p.SceneBrushes.Add(new SceneBrush{Folder=brushPath,CellSize=scene.TileSize,Name=name.Text.Trim(),Symbol=badge.Text,Grid=gridMode,Area=mode.SelectedIndex==1,Layer=(int)layer.Value});
    int index=variant?p.SceneBrushes.IndexOf(target):p.SceneBrushes.Count-1;
    BeginBatch(Ui.T("New brush"));
    try{
     if(sheet.Variants.Count>0){
      var list=p.SceneBrushes[index].Variants;int first=list.Count;
      list.AddRange(sheet.Variants);FillBrushes(index,first);Changed();
     }else{
     FillBrushes(index,0);resources.SelectedItem=selected;AddVariant();
     activeVariant.Name=name.Text.Trim();FillBrushes(index,variants.SelectedIndex);Changed();}
    SelectBrush(index);
    }finally{EndBatch();}
    d.Close();OpenBrushEditor(variant);
    if(activeBrush!=null&&brushPath!=activeBrush.Folder){Browse(false,activeBrush.Folder,true);}FocusBrushCard();
   },true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
