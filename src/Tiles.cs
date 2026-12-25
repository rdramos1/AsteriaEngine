using System;
using System.Linq;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

partial class Studio {
 TilePlane paintMap;
 // The pointer in cells, with the fraction, so a ramp can tell a side from a corner.
 PointF pointerCell;
 PointF Within(Point at){var world=Viewport().World(at);return new PointF((float)world.X/paintMap.Size,(float)world.Y/paintMap.Size);}
 TileCell brush;
 string lastPlane;
 bool stroking,erase,rectangleStroke,mapTouched,circleStroke;
 int areaStrokeRadius;
 const int TileAreaStrokeLimit=65536;
 HashSet<Point> areaStrokeCells;

 int DiskSpan(int radius,int offset){
  return (int)Math.Sqrt(radius*radius-offset*offset);
 }
 void StampAreaTiles(Point center){
  int radius=areaStrokeRadius;
  for(int dy=-radius;dy<=radius;dy++){
   int span=DiskSpan(radius,dy);
   for(int dx=-span;dx<=span;dx++){
    var cell=new Point(center.X+dx,center.Y+dy);
    if(!Inside(cell)||!areaStrokeCells.Add(cell))continue;
    Stamp(cell.X,cell.Y);
    if(areaStrokeCells.Count==TileAreaStrokeLimit){
     EndStroke();
     Message(BF("Stroke limit reached. Start another stroke to continue.","Limite da pincelada atingido. Comece outra para continuar."));
     return;
    }
   }
  }
 }
 int CircleCells(){
  double dx=(double)lastCell.X-strokeOrigin.X,dy=(double)lastCell.Y-strokeOrigin.Y;
  return (int)Math.Min(1000000,Math.Round(Math.Sqrt(dx*dx+dy*dy)));
 }
 void FillConnected(Point start){
  var original=paintMap.Get(start.X,start.Y);
  if(original!=null&&original.Part==AutoTile.Between)original=null;if(original==null&&erase)return;
  // An infinite world has no walls. The bucket stops at what is on the screen.
  var limit=Rectangle.Empty;
  if(original==null&&scene.InfiniteWorld){
   var clip=Viewport().Clip;int s=paintMap.Size;limit=Rectangle.FromLTRB((int)Math.Floor(clip.Left/s),(int)Math.Floor(clip.Top/s),(int)Math.Ceiling(clip.Right/s),(int)Math.Ceiling(clip.Bottom/s));
   Message(BF("The bucket filled only what is on the screen.","O balde encheu só o que está na tela."));
  }
  var visited=new HashSet<Point>();var cells=new List<Point>();var queue=new Queue<Point>();queue.Enqueue(start);
  while(queue.Count!=0){
   var pt=queue.Dequeue();if(!Inside(pt)||!limit.IsEmpty&&!limit.Contains(pt)||!visited.Add(pt))continue;
   var t=paintMap.Get(pt.X,pt.Y);if(t!=null&&t.Part==AutoTile.Between)t=null;
   if(original==null?t!=null:t==null||!SameGround(original,t))continue;
   cells.Add(pt);
   if(cells.Count>65536){Message(Ui.T("Selection too large. Paint up to 65,536 tiles at a time."));return;}
   queue.Enqueue(new Point(pt.X-1,pt.Y));queue.Enqueue(new Point(pt.X+1,pt.Y));
   queue.Enqueue(new Point(pt.X,pt.Y-1));queue.Enqueue(new Point(pt.X,pt.Y+1));
  }
  if(original==null&&paintMap.Cells.Count+cells.Count>65536){Message(Ui.T("   This map holds up to 65,536 tiles."));return;}
  foreach(var pt in cells)Stamp(pt.X,pt.Y);
 }
 Point mouseCell,strokeOrigin,lastCell;
 bool Painting{get{return paintMap!=null&&run==null;}}
 Button paintButton;
 int cellsDrawn;
 void PrepareMaps(ContextMenuStrip world){
  Command(world,Ui.T("Stop painting"),ExitPaint,"Esc",()=>Painting);
  paintButton=Btn(bar,Ui.T("Tiles"),286,4,69,PaintDialog);
  hints.SetToolTip(paintButton,Ui.T("Choose a brush and map (B). Esc exits paint mode."));
 }
 void LayoutMaps(){
  paintButton.Visible=false;
  paintButton.Left=286;
  scaleInfo.Visible=bar.Width>600;
 }
 void ExitPaint(){
  PaintTools(false);
  regionActive=false;occupied=null;nature=null;FinishFree();freeMode=gridModeActive=false;ClearMarks();
  EndStroke();
  autoPaint=armedObject=null;if(objectsReady)objectTree.Invalidate();SyncPaintBar();
  paintMap=null;view.Cursor=Cursors.Default;
  if(paintButton!=null){paintButton.Text=Ui.T("Tiles");paintButton.BackColor=tile;paintButton.ForeColor=Color.WhiteSmoke;}
  view.Invalidate();
 }
 void StartPaint(TilePlane map,TileCell style){
  EndDrag();
  freeMode=gridModeActive=false;paintMap=map;brush=style.Copy();lastPlane=map.Id;
  paintButton.BackColor=mint;paintButton.ForeColor=ink;paintButton.Text=Ui.T("Brush");
  view.Cursor=Cursors.Cross;view.Focus();
  SyncGallery();PaintTools(true);
  Message(Ui.T("Brush • ")+map.Name+Ui.T(" • Layer ")+map.Number+Ui.T("  /  Left paints • Right erases • Shift rectangle • Ctrl samples • R rotates • Esc exits"));
  view.Invalidate();
 }
 Point Cell(Point pt){
  var world=Viewport().World(pt);
  return new Point((int)Math.Floor(world.X/paintMap.Size),(int)Math.Floor(world.Y/paintMap.Size));
 }
 bool Inside(Point pos){
  if(scene.InfiniteWorld)return Math.Abs((long)pos.X*paintMap.Size)<=8388608&&Math.Abs((long)pos.Y*paintMap.Size)<=8388608;
  return pos.X>=0&&pos.Y>=0&&pos.X*paintMap.Size<W&&pos.Y*paintMap.Size<H;
 }
 void Stamp(int x,int y){
  if(!Inside(new Point(x,y)))return;
  if(!erase&&paintMap.Cells.Count>=(scene.InfiniteWorld?4000000:65536)&&paintMap.Get(x,y)==null){note.Text=scene.InfiniteWorld?BF("Tile capacity reached.","Limite de blocos atingido."):Ui.T("   This map holds up to 65,536 tiles.");return;}
  if(autoPaint!=null){StampAuto(x,y);return;}
  var style=erase?null:RandomTile();if(!erase&&style==null)return;
  if(paintMap.Set(x,y,style)){mapTouched=true;p.RetileAround(scene,paintMap,x,y);}
 }
 void StrokeLine(Point a,Point b){
  int dx=Math.Abs(b.X-a.X),dy=-Math.Abs(b.Y-a.Y);
  int sx=a.X<b.X?1:-1,sy=a.Y<b.Y?1:-1,err=dx+dy;
  for(;;){
   if(areaStrokeCells==null)StampLine(a);else StampAreaTiles(a);
   if(!stroking||a==b)break;
   int e=2*err;
   if(e>=dy){err+=dy;a.X+=sx;}
   if(e<=dx){err+=dx;a.Y+=sy;}
  }
 }
 bool PaintStart(MouseEventArgs e){
  if(!Painting)return false;
  if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return true;
  var layer=scene.Layer(paintMap.Number);
  if(layer!=null&&(!layer.Visible||layer.Locked||layer.Opacity==0)){Message(Ui.T("Layer hidden or locked. Check Scene → Layers."));return true;}
  mouseCell=Cell(e.Location);pointerCell=Within(e.Location);
  if(!Inside(mouseCell))return true;
  if(((testing?Keys.None:ModifierKeys)&Keys.Control)!=0){
   var value=paintMap.Get(mouseCell.X,mouseCell.Y);
   if(autoPaint!=null){
    // Pick what is on top, on any storey.
    var seen=scene.Maps.Where(m=>m.Size==paintMap.Size).Reverse().Select(m=>m.Get(mouseCell.X,mouseCell.Y)).FirstOrDefault(AutoTile.IsAuto);if(seen!=null)value=seen;
    if(value!=null&&AutoTile.Owns(value,autoPaint.Id)&&autoPaint.AutoTile.Storeys().Any()){if(value.Part==0||!FollowStorey(mouseCell))SetAutoLevel(value.Part==0?0:value.Part<=HighGround.Cliff?1:2);return true;}
    var other=value==null?null:p.Prefabs.Find(m=>AutoTile.Uses(value,m.Id));if(other!=null&&other!=autoPaint)ArmObject(other);return true;
   }
   if(value!=null){gridModeActive=false;brush=value.Copy();Message(Ui.T("Sample copied • ")+mediaById[brush.Image].Name);}
   return true;
  }
  erase=e.Button==MouseButtons.Right;
  // Erasing takes what is seen, even when another storey is chosen.
  if(erase&&autoPaint!=null&&autoLevel>0&&!AutoTile.Owns(paintMap.Get(mouseCell.X,mouseCell.Y),autoPaint.Id))FollowStorey(mouseCell);
  if(autoPaint!=null&&autoLevel==2){if(StampRamp(mouseCell.X,mouseCell.Y))Track(erase?BF("Remove ramp","Tirar rampa"):BF("Ramp","Rampa"));view.Invalidate();return true;}
  var tool=((testing?Keys.None:ModifierKeys)&Keys.Shift)!=0?TileTool.Rectangle:(TileTool)tileTool.SelectedIndex;
  circleStroke=tool==TileTool.Circle;rectangleStroke=tool==TileTool.Rectangle||circleStroke;
  if(tool==TileTool.Bucket){stroking=true;mapTouched=false;try{FillConnected(mouseCell);}finally{EndStroke();}return true;}
  stroking=true;mapTouched=false;
  strokeOrigin=lastCell=mouseCell;trail.Clear();trailNew.Clear();
  if(!testing)view.Capture=true;
  if(tool==TileTool.AreaBrush){
   areaStrokeRadius=(int)tileRadius.Value;
   areaStrokeCells=new HashSet<Point>();
   StampAreaTiles(mouseCell);
  }else if(!rectangleStroke)StampLine(mouseCell);
  view.Invalidate();return true;
 }
 bool PaintMove(MouseEventArgs e){
  if(!Painting)return false;
  mouseCell=Cell(e.Location);pointerCell=Within(e.Location);
  if(stroking){
   var end=scene.InfiniteWorld?mouseCell:new Point(Math.Max(0,Math.Min((W-1)/paintMap.Size,mouseCell.X)),Math.Max(0,Math.Min((H-1)/paintMap.Size,mouseCell.Y)));
   if(!rectangleStroke)StrokeLine(lastCell,end);
   lastCell=end;
  }
  view.Cursor=Cursors.Cross;view.Invalidate();return true;
 }
 void EndStroke(){
  if(!stroking)return;
  stroking=false;
  if(rectangleStroke&&paintMap!=null){
   int x0=Math.Min(lastCell.X,strokeOrigin.X),x1=Math.Max(lastCell.X,strokeOrigin.X);
   int y0=Math.Min(lastCell.Y,strokeOrigin.Y),y1=Math.Max(lastCell.Y,strokeOrigin.Y);
   int radius=circleStroke?CircleCells():0;
   if(circleStroke){x0=strokeOrigin.X-radius;x1=strokeOrigin.X+radius;y0=strokeOrigin.Y-radius;y1=strokeOrigin.Y+radius;}
   if((long)(x1-x0+1)*(y1-y0+1)>65536)Message(Ui.T("Selection too large. Paint up to 65,536 tiles at a time."));
   else for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)if(!circleStroke||(x-strokeOrigin.X)*(x-strokeOrigin.X)+(y-strokeOrigin.Y)*(y-strokeOrigin.Y)<=radius*radius)Stamp(x,y);
  }
  circleStroke=rectangleStroke=false;areaStrokeCells=null;
  if(mapTouched){mapTouched=false;Track(erase?Ui.T("Erase tiles"):Ui.T("Paint tiles"));}
  view.Invalidate();
 }
 void PaintOverlay(Graphics g){
  if(!Painting)return;
  int s=paintMap.Size;DrawAutoGhost(g);
  var clip=Viewport().Clip;
  int minX=(int)Math.Floor(clip.Left/s),minY=(int)Math.Floor(clip.Top/s);
  if(s*Zoom>5)using(var pen=new Pen(Color.FromArgb(64,226,228,247),1/Zoom)){
   for(int x=minX*s;x<clip.Right;x+=s)g.DrawLine(pen,x,clip.Top,x,clip.Bottom);
   for(int y=minY*s;y<clip.Bottom;y+=s)g.DrawLine(pen,clip.Left,y,clip.Right,y);
  }
  if(autoPaint==null)using(var fill=new SolidBrush(Color.FromArgb(70,Color.OrangeRed))){
   foreach(var t in paintMap.Area(clip.Left,clip.Top,clip.Right,clip.Bottom))
    if(t.Solid)g.FillRectangle(fill,t.X*s,t.Y*s,s,s);
  }
  if(areaStrokeCells!=null||(!stroking&&!(autoPaint!=null&&autoLevel==2)&&tileTool.SelectedIndex==(int)TileTool.AreaBrush&&(ModifierKeys&Keys.Shift)==0)){
   int r=areaStrokeCells!=null?areaStrokeRadius:(int)tileRadius.Value;
   var center=stroking?lastCell:mouseCell;
   using(var fill=new SolidBrush(Color.FromArgb(75,stroking&&erase?Color.Red:mint))){
    for(int dy=-r;dy<=r;dy++){
     int span=DiskSpan(r,dy);
     var row=new Rectangle((center.X-span)*s,(center.Y+dy)*s,(2*span+1)*s,s);
     if(!scene.InfiniteWorld)row=Rectangle.Intersect(row,new Rectangle(0,0,((W-1)/s+1)*s,((H-1)/s+1)*s));
     if(!row.IsEmpty)g.FillRectangle(fill,row);
    }
   }
   return;
  }
  if(circleStroke){
   int r=CircleCells();if(r<=127){
    var bounds=new Rectangle((strokeOrigin.X-r)*s,(strokeOrigin.Y-r)*s,(2*r+1)*s,(2*r+1)*s);
    using(var fill=new SolidBrush(Color.FromArgb(62,erase?Color.Red:mint)))g.FillEllipse(fill,bounds);
    using(var outline=new Pen(mint,2/Zoom))g.DrawEllipse(outline,bounds);
   }
   return;
  }
  var a=rectangleStroke?strokeOrigin:mouseCell;var b=rectangleStroke?lastCell:mouseCell;
  int x0=Math.Min(a.X,b.X)*s,y0=Math.Min(a.Y,b.Y)*s;
  int width=(Math.Abs(a.X-b.X)+1)*s,height=(Math.Abs(a.Y-b.Y)+1)*s;
  using(var fill=new SolidBrush(Color.FromArgb(62,erase&&stroking?Color.Red:mint)))g.FillRectangle(fill,x0,y0,width,height);
  using(var outline=new Pen(mint,2/Zoom))g.DrawRectangle(outline,x0,y0,width,height);
 }
 void RenderMap(Graphics g,TilePlane m,Projection v){SyncRender();drawing.RenderMap(g,m,v);}
}
partial class Studio {
 int RunTileSweep(Item item,int target){
  run=new List<Item>{item};PhysicsReset();BeforeMotion();item.X=target;ResolveMotion(.016f);
  run=null;return item.X;
 }
void PaintDialog(){ShowPaintDialog(null);}
 void ShowPaintDialog(string capture){
  if(!p.Assets.Any(a=>!a.Audio))throw new InvalidOperationException(Ui.T("Import an image before painting."));
  using(var f=Config(Ui.T("Tilemap"),492)){
   f.ClientSize=new Size(960,492);
   Title(f,Ui.T("Map"),16,12,185).ForeColor=mint;
   var selector=Put(f,new GraphiteCombo(),16,42,318,28);InitList(selector);
   selector.Items.Add(Ui.T("+ New map"));
   foreach(var m in scene.Maps)selector.Items.Add(m);
   var mapName=Put(f,new TextBox(),16,82,318,28);mapName.BackColor=ink;
   var size=NumberBox(f,Ui.T("Cell size (px)"),122,32,4,1024);
   var layer=NumberBox(f,Ui.T("Active layer"),162,0,Int32.MinValue,Int32.MaxValue);
   Title(f,Ui.T("Brush image"),16,208,222).ForeColor=mint;
   var assets=Put(f,new GraphiteCombo(),16,240,272,28);InitList(assets);
   var choices=p.Assets.Where(a=>!a.Audio).ToArray();
   foreach(var a in choices)assets.Items.Add(a);
   BrowseImageButton(f,assets,choices,298,239);
   var chosen=Resource() as Asset;
   assets.SelectedItem=chosen!=null&&!chosen.Audio?chosen:assets.Items[0];
   var columns=NumberBox(f,Ui.T("Sheet columns"),280,1,1,1024);
   var rows=NumberBox(f,Ui.T("Sheet rows"),318,1,1,1024);
   var solid=Put(f,new CheckBox{Text=Ui.T("Solid tile")},16,361,170,28);
   var turns=Put(f,new GraphiteCombo(),192,362,150,28);InitList(turns);
   turns.Items.AddRange(new string[]{"0°","90°","180°","270°"});turns.SelectedIndex=0;
   Title(f,Ui.T("Select an image cell"),365,12,305).ForeColor=mint;
   var palette=Put(f,new Surface(),365,42,304,287);palette.BackColor=ink;
   var status=Title(f,"",365,339,305);status.ForeColor=dim;
   int cx=0,cy=0;
   Action changeImage=()=>{cx=cy=0;palette.Invalidate();};
   selector.SelectedIndexChanged+=(s,e)=>{
    var map=selector.SelectedItem as TilePlane;
    mapName.Text=map==null?"Terrain "+(scene.Maps.Count+1):map.Name;
    size.Value=map==null?scene.TileSize:map.Size;
    layer.Value=map==null?0:map.Number;
   };
   selector.SelectedIndex=Math.Max(0,scene.Maps.FindIndex(m=>m.Id==lastPlane)+1);
   assets.SelectedIndexChanged+=(s,e)=>changeImage();
   columns.ValueChanged+=(s,e)=>changeImage();rows.ValueChanged+=(s,e)=>changeImage();
   if(brush!=null&&mediaById.ContainsKey(brush.Image)&&!(chosen!=null&&!chosen.Audio&&chosen.ResourceId!=brush.Image)){
    assets.SelectedItem=mediaById[brush.Image];columns.Value=brush.Columns;rows.Value=brush.Rows;
    cx=brush.Column;cy=brush.Row;solid.Checked=brush.Solid;turns.SelectedIndex=brush.Turns;
   }
   Func<Rectangle> dest=()=>{
    var img=((Asset)assets.SelectedItem).Image;
    float z=Math.Min(288f/img.Width,271f/img.Height);
    int w=Math.Max(1,(int)(img.Width*z)),h=Math.Max(1,(int)(img.Height*z));
    return new Rectangle((304-w)/2,(287-h)/2,w,h);
   };
   palette.Paint+=(s,e)=>{
    var img=((Asset)assets.SelectedItem).Image;
    var rect=dest();e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
    e.Graphics.DrawImage(img,rect);
    float w=rect.Width/(float)columns.Value,h=rect.Height/(float)rows.Value;
    using(var pen=new Pen(Color.FromArgb(150,255,255,255))){
     if(w>4)for(int i=1;i<columns.Value;i++)e.Graphics.DrawLine(pen,rect.Left+i*w,rect.Top,rect.Left+i*w,rect.Bottom);
     if(h>4)for(int j=1;j<rows.Value;j++)e.Graphics.DrawLine(pen,rect.Left,rect.Top+j*h,rect.Right,rect.Top+j*h);
    }
    using(var border=new Pen(Color.Gold,2))e.Graphics.DrawRectangle(border,rect.Left+cx*w,rect.Top+cy*h,w,h);
    status.Text=String.Format(Ui.T("Column {0}   •   Row {1}"),cx+1,cy+1);
   };
   palette.MouseDown+=(s,e)=>{
    var rect=dest();if(!rect.Contains(e.Location))return;
    cx=(e.X-rect.Left)*(int)columns.Value/rect.Width;cy=(e.Y-rect.Top)*(int)rows.Value/rect.Height;palette.Invalidate();
   };
   Put(f,new Label{Text=Ui.T("Drag to paint or right-click to erase. Shift draws a rectangle. Ctrl samples a tile. Esc exits.")},365,370,308,60).ForeColor=dim;
   Title(f,Ui.T("Project palette"),695,12,242).ForeColor=mint;
   var list=Put(f,new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=46,IntegralHeight=false,BackColor=ink,ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.None},695,42,248,279);
   var title=Put(f,new TextBox{BackColor=ink,MaxLength=50},695,336,248,28);
   title.Text=Path.GetFileNameWithoutExtension(((Asset)assets.SelectedItem).Name);
   foreach(var preset in p.Palette)list.Items.Add(preset);
   list.DrawItem+=(s,e)=>{
    if(e.Index<0)return;
    var entry=(TilePreset)list.Items[e.Index];var c=entry.Brush;
    using(var bg=new SolidBrush(e.Index==list.SelectedIndex?Color.FromArgb(50,85,91):ink))e.Graphics.FillRectangle(bg,e.Bounds);
    var img=mediaById[c.Image].Image;var save=e.Graphics.Save();
    e.Graphics.TranslateTransform(23,e.Bounds.Y+23);e.Graphics.RotateTransform(90*c.Turns);
    e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
    e.Graphics.DrawImage(img,new Rectangle(-18,-18,36,36),c.Region(img),GraphicsUnit.Pixel);e.Graphics.Restore(save);
    TextRenderer.DrawText(e.Graphics,entry.Name,list.Font,new Rectangle(47,e.Bounds.Y+2,178,21),Color.WhiteSmoke,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    TextRenderer.DrawText(e.Graphics,c.Solid?Ui.T("Solid"):Ui.T("No collision"),list.Font,new Point(47,e.Bounds.Y+22),mint);
   };
   list.SelectedIndexChanged+=(s,e)=>{
    var entry=list.SelectedItem as TilePreset;if(entry==null)return;
    var c=entry.Brush;title.Text=entry.Name;assets.SelectedItem=mediaById[c.Image];
    columns.Value=c.Columns;rows.Value=c.Rows;cx=c.Column;cy=c.Row;
    solid.Checked=c.Solid;turns.SelectedIndex=c.Turns;palette.Invalidate();
   };
   Func<TileCell> readBrush=()=>{
    var image=(Asset)assets.SelectedItem;
    if(columns.Value>image.Image.Width||rows.Value>image.Image.Height)throw new Exception(Ui.T("Grid exceeds the image."));
    return new TileCell{Image=image.ResourceId,Column=cx,Row=cy,Columns=(int)columns.Value,Rows=(int)rows.Value,Solid=solid.Checked,Turns=turns.SelectedIndex};
   };
   Btn(f,Ui.T("Save brush"),695,375,147,()=>{
    string label=title.Text.Trim();if(label=="")throw new Exception(Ui.T("Enter a brush name."));
    var style=readBrush();
    var item=p.Palette.FirstOrDefault(v=>String.Equals(v.Name,label,StringComparison.OrdinalIgnoreCase));
    if(item!=null&&MessageBox.Show(f,Ui.T("Update brush ")+label+Ui.T("? Existing tiles will be preserved."),Ui.T("Palette"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    if(item==null){item=new TilePreset{Name=label,Brush=style};p.Palette.Add(item);list.Items.Add(item);}
    item.Brush=style;list.SelectedItem=item;list.Invalidate();Changed();
   });
   Btn(f,Ui.T("Remove"),849,375,94,()=>{
    var item=list.SelectedItem as TilePreset;if(item==null)return;
    if(MessageBox.Show(f,Ui.T("Remove ")+item.Name+Ui.T(" from the palette?"),Ui.T("Palette"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    list.Items.Remove(item);p.Palette.Remove(item);Changed();
   });
   Put(f,new Label{Text=Ui.T("Double-click to paint. Collision settings are copied to each tile.")},695,421,249,63).ForeColor=dim;
   Put(f,new Label{Text=Ui.T("Other layers keep their tiles.")},16,400,330,38).ForeColor=mint;
   Btn(f,Ui.T("Delete layer"),16,443,156,()=>{
    var map=selector.SelectedItem as TilePlane;if(map==null)return;
    var target=scene.Maps.FirstOrDefault(m=>m.GroupKey()==map.GroupKey()&&m.Number==(int)layer.Value);
    if(target==null)throw new Exception(Ui.T("This layer is empty."));
    if(MessageBox.Show(f,Ui.T("Delete ")+target.Name+Ui.T(" only on layer ")+target.Number+"?",Ui.T("Delete tile layer"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    ExitPaint();scene.Maps.Remove(target);Changed();f.Close();
   });
   Btn(f,Ui.T("Cancel"),388,443,120,()=>f.Close());
   var paintNow=Btn(f,Ui.T("Paint"),515,443,154,()=>{
    string name=mapName.Text.Trim();var selected=selector.SelectedItem as TilePlane;
    if(name==""||scene.Maps.Any(m=>(selected==null||m.GroupKey()!=selected.GroupKey())&&m.Name==name))throw new Exception(Ui.T("Use a unique map name."));
    var style=readBrush();
    if(selected==null){selected=new TilePlane{Number=(int)layer.Value};scene.Maps.Add(selected);}
    selected=scene.PlaneFor(selected,(int)layer.Value);
    foreach(var plane in scene.Maps.Where(m=>m.GroupKey()==selected.GroupKey())){plane.Size=(int)size.Value;plane.Name=name;}
    Changed();StartPaint(selected,style);f.Close();
   },true);
   f.AcceptButton=paintNow;
   list.DoubleClick+=(s,e)=>{if(list.SelectedIndex>=0)paintNow.PerformClick();};
   if(testing&&capture!=null){
    f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();
    selector.SelectedIndex=1;layer.Value=1;list.SelectedIndex=1;
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save(capture);}
    paintNow.PerformClick();
    Expect(paintMap==scene.Maps[1]&&brush.Same(p.Palette[1].Brush)&&scene.Maps.Count==2,"Visual palette applies crop and layer without duplication");
    ExitPaint();
   }else f.ShowDialog(this);
  }
 }
 void CheckWater(string dir,string kind){
  using(var bmp=new Bitmap(960,540))using(var g=Graphics.FromImage(bmp)){
   g.Clear(Color.Black);
   RenderLayers(g,new Projection(bmp.Size,new RectangleF(0,0,960,540),1,PointF.Empty,0,true));
   bmp.Save(Path.Combine(dir,kind+".png"),System.Drawing.Imaging.ImageFormat.Png);
   Expect(bmp.GetPixel(98,98).ToArgb()==Color.DodgerBlue.ToArgb()&&bmp.GetPixel(112,112).ToArgb()==Color.Gold.ToArgb(),"Pixel transparency and order • "+kind);
  }
 }
 void VerifyWater(string dir){
  var project=Project.ClassicFixture();var level=project.Scenes[0];level.Items.Clear();level.Maps.Clear();level.Layers.Clear();
  for(int i=0;i<2;i++){
   using(var img=new Bitmap(64,32))using(var g=Graphics.FromImage(img))using(var data=new MemoryStream()){
    g.Clear(i==0?Color.DodgerBlue:Color.Transparent);
    if(i==1){g.FillRectangle(Brushes.Red,0,0,32,32);g.FillEllipse(Brushes.Gold,39,7,18,18);}
    img.Save(data,System.Drawing.Imaging.ImageFormat.Png);
    var asset=project.Assets[i];asset.Data=data.ToArray();asset.Image=new Bitmap(img);asset.Name=i==0?"Sea.png":"Buoy.png";
   }
  }
  var low=new TilePlane{Size=32,Name="Ocean"};level.Maps.Add(low);
  var water=new TileCell{Image=project.Assets[0].ResourceId,Solid=true};
  var top=new TileCell{Image=project.Assets[1].ResourceId,Columns=2,Column=1};
  project.Palette.Add(new TilePreset{Name="Sea",Brush=water});
  project.Palette.Add(new TilePreset{Name="Buoy",Brush=top});
  SetProject(project,null);
  StartPaint(low,water);erase=false;strokeOrigin=new Point(3,3);lastCell=new Point(6,5);stroking=rectangleStroke=true;EndStroke();
  var high=scene.PlaneFor(low,1);Changed();StartPaint(high,top);
  strokeOrigin=new Point(3,3);lastCell=new Point(4,4);stroking=rectangleStroke=true;EndStroke();
  Expect(low.Cells.Count==12&&high.Cells.Count==4&&scene.PlaneFor(high,0)==low&&high.Get(3,3).Same(top)&&low.Get(3,3).Same(water),"Independent rectangles and samples in one cell");
  erase=true;stroking=true;Stamp(3,3);EndStroke();
  Expect(high.Get(3,3)==null&&low.Get(3,3).Solid,"Eraser affects active layer only");Jump(-1);
  Expect(scene.Maps[1].Cells.Count==4&&scene.Maps[0].Cells.Count==12,"Undo restores overlap");
  var file=Path.Combine(dir,"Layered-Sea.ely");p.Save(file);SetProject(Project.Load(file),file);
  low=scene.Maps[0];high=scene.Maps[1];
  Expect(p.Palette.Count==2&&p.Palette[1].Brush.Same(top)&&scene.PlaneFor(high,0)==low&&scene.Maps.Count==2,"Palette and linked planes restored");
  ShowPaintDialog(Path.Combine(dir,"palette.png"));
  CheckWater(dir,"sea-editor");
  Func<int> sweep=()=>RunTileSweep(new Item{X=16,Y=112,Width=16,Height=16,Collidable=true},150);
  Expect(sweep()==88,"Solid sea under decorative tile");
  low.Get(3,3).Solid=false;low.Get(4,3).Solid=false;Expect(sweep()==150,"Two non-solid tiles");
  high.Get(3,3).Solid=true;Expect(sweep()==88,"Solid tile over decorative sea");
  SetProject(Project.Load(file),file);
  var exe=Path.Combine(dir,"Layered-Sea.exe");Package(exe);CheckPlayer(exe);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);EnterScene(scene);CheckWater(dir,"sea-export");
  StopScripts();ClearControls();StopAudio();running=pending=null;run=null;bundle=null;built.Clear();
  SetProject(Project.ClassicFixture(),null);
 }
 void VerifyTiles(string dir){
  VerifyWater(dir);
  SetProject(Project.ClassicFixture(),null);
  var map=new TilePlane{Size=32,Number=4};scene.Maps.Add(map);Changed();
  var style=new TileCell{Image=p.Assets[1].ResourceId,Solid=true};
  StartPaint(map,style);
  int countBefore=history.Count;
  var from=ScreenPoint(new PointF(48,48));var to=ScreenPoint(new PointF(496,48));
  Down(view,new MouseEventArgs(MouseButtons.Left,1,from.X,from.Y,0));
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,to.X,to.Y,0));
  EndDrag();
  Evidence("Brush • cells "+map.Cells.Count+" history "+history.Count+" previous "+countBefore+" size "+view.ClientSize);
  Expect(map.Cells.Count==15&&map.SolidAt(160,50)&&history.Count==countBefore+1,"Continuous painting without gaps in one action");
  Jump(-1);Expect(scene.Maps.Single().Cells.Count==0,"Undo brush stroke");Jump(1);
  map=scene.Maps.Single();StartPaint(map,style);
  strokeOrigin=new Point(6,3);lastCell=new Point(7,5);stroking=rectangleStroke=true;erase=false;EndStroke();
  Expect(map.Cells.Count==21,"Rectangle fills six cells");
  erase=true;strokeOrigin=new Point(6,3);lastCell=new Point(6,4);stroking=rectangleStroke=true;EndStroke();
  Expect(map.Cells.Count==19&&map.Get(6,3)==null&&map.Get(7,5)!=null,"Erasing preserves remaining indices");
  var mover=new Item{X=10,Y=112,Width=16,Height=16,Collidable=true};
  Expect(RunTileSweep(mover,900)==216,"Solid tile blocks large displacements");
  mover.X=10;map.Set(7,3,new TileCell{Image=p.Assets[1].ResourceId,Solid=false});
  Expect(RunTileSweep(mover,900)==900,"Decorative tile allows movement");
  CaptureView(dir,"map");ExitPaint();
  string pathMap=Path.Combine(dir,"map.ely");
  p.Save(pathMap);SetProject(Project.Load(pathMap),pathMap);
  Expect(scene.Maps[0].Cells.Count==19&&p.Uses(p.Assets[1]).Any(u=>u.Contains(" / Tilemap / ")),"Map persistence and sheet protection");
  VerifyTileAreaBrush();
  SetProject(Project.ClassicFixture(),null);
 }
 void VerifyTileAreaBrush(){
  SetProject(Project.ClassicFixture(),null);
  var map=new TilePlane{Size=32,Number=1};
  scene.Maps.Add(map);Changed();
  var style=new TileCell{Image=p.Assets[1].ResourceId,Solid=true};
  StartPaint(map,style);
  tileTool.SelectedIndex=(int)TileTool.AreaBrush;
  tileRadius.Value=2;
  var from=ScreenPoint(new PointF(144,144));
  var to=ScreenPoint(new PointF(432,144));
  int before=history.Count;
  Down(view,new MouseEventArgs(MouseButtons.Left,1,from.X,from.Y,0));
  Expect(map.Cells.Count==13,"Area brush paints a disk on mouse down");
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,to.X,to.Y,0));
  EndDrag();
  Expect(map.Cells.Count==58&&map.Get(8,6).Same(style)&&history.Count==before+1,"Area brush interpolates a wide drag and records one undo");
  Jump(-1);
  Expect(scene.Maps.Single().Cells.Count==0,"Undo restores the full area stroke");
  Jump(1);
  map=scene.Maps.Single();StartPaint(map,style);
  Down(view,new MouseEventArgs(MouseButtons.Right,1,from.X,from.Y,0));
  EndDrag();
  Expect(map.Cells.Count==45&&map.Get(4,4)==null&&map.Get(13,4)!=null,"Area brush erases only its footprint");
  tileTool.SelectedIndex=(int)TileTool.Pen;
  ExitPaint();
 }
}





partial class Studio {
 void VerifyTileSeams(){
  var sample=Project.Gardens();sample.Scenes[0].Items.Clear();
  var map=sample.Scenes[0].Maps[0];map.Cells.Clear();map=new TilePlane{Size=32};
  sample.Scenes[0].Maps[0]=map;
  var image=sample.Assets[2];
  using(var art=Graphics.FromImage(image.Image)){
   art.Clear(Color.Fuchsia);art.FillRectangle(Brushes.Lime,32,0,32,32);
  }
  for(int y=0;y<18;y++)for(int x=0;x<64;x++)
   map.Set(x,y,new TileCell{Image=image.ResourceId,Columns=4,Column=1,Turns=(x+y)%4});
  SetProject(sample,null);
  foreach(int w in new[]{201,333,639,802,921}){
   using(var bmp=new Bitmap(w,251))using(var g=Graphics.FromImage(bmp)){
    var projection=new Projection(bmp.Size,new RectangleF(153.5f,130.1f,682f,281f),1,PointF.Empty,1,true);
    g.Clear(Color.Blue);RenderMap(g,map,projection);
    var tl=projection.Screen(new PointF(153.5f,130.1f));var br=projection.Screen(new PointF(835.5f,411.1f));
    for(int y=(int)tl.Y+2;y<br.Y-2;y+=3)for(int x=(int)tl.X+2;x<br.X-2;x+=2)
     if(bmp.GetPixel(x,y).ToArgb()!=Color.Lime.ToArgb())throw new Exception("Tile coverage failed in "+w+Ui.T(" in ")+x+","+y);
   }
  }
  Expect(true,"No gaps or sheet bleeding across four rotations and five fractional scales");
  SetProject(Project.ClassicFixture(),null);
 }
}
