using System;
using System.Windows.Forms;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.IO;

partial class Studio {
 readonly Panel brushDock=new Panel(),brushInspector=new Panel();
 readonly ComboBox presets=new ComboBox(),variants=new ComboBox(),resources=new ComboBox(),variantScripts=new ComboBox();
 readonly PropertyGrid brushSettings=new PropertyGrid{ToolbarVisible=false,HelpVisible=false};
 readonly Panel artwork=new Surface();
 readonly Random randomBrush=new Random();
 bool updatingBrush,freeStroke,freeErase,strokeModified;
 SceneBrush activeBrush;
 BrushVariant activeVariant;
 Point lastFree,boxOrigin;
 bool sizingBox;
 Button libraryTab,brushTab;
 void SetupBrushes(){
  libraryTab=Btn(dock,Ui.T("Library"),6,4,88,()=>ShowBrushes(false));
  brushTab=Btn(dock,Ui.T("Brushes"),98,4,86,()=>ShowBrushes(true));
  Put(dock,brushDock,6,40,540,108);brushDock.Visible=false;
  Put(view,brushInspector,0,0,310,430);
  brushSettings.ViewBackColor=ink;brushSettings.ViewForeColor=Color.WhiteSmoke;brushSettings.LineColor=tile;
  brushSettings.PropertySort=PropertySort.Alphabetical;brushInspector.BackColor=panel;brushInspector.Visible=false;
  foreach(var box in new[]{presets,variants,resources,variantScripts}){box.DropDownStyle=ComboBoxStyle.DropDownList;StyleCombo(box);}
  SetupGallery();
  Put(brushInspector,artwork,8,36,294,149);artwork.BackColor=ink;
  Btn(brushInspector,Ui.T("Brush"),8,190,68,()=>brushSettings.SelectedObject=presets.SelectedItem);
  Btn(brushInspector,Ui.T("Variant"),79,190,74,()=>brushSettings.SelectedObject=variants.SelectedItem);
  Btn(brushInspector,Ui.T("Placement…"),156,190,108,PlacementDialog);
  Btn(brushInspector,"×",267,190,35,()=>brushInspector.Visible=false);
  Put(brushInspector,variantScripts,8,228,294,27);
  Put(brushInspector,brushSettings,8,260,294,160);
  brushSettings.PropertyValueChanged+=(s,e)=>{var i=presets.SelectedIndex;var j=variants.SelectedIndex;bool group=brushSettings.SelectedObject is SceneBrush;FillBrushes(i,j);if(group)brushSettings.SelectedObject=presets.SelectedItem;Changed();};
  presets.SelectedIndexChanged+=(s,e)=>{if(!updatingBrush)FillBrushes(presets.SelectedIndex,0,false);};
  variants.SelectedIndexChanged+=(s,e)=>{if(!updatingBrush)ChooseVariant();};
  variantScripts.SelectedIndexChanged+=(s,e)=>{
   if(updatingBrush||activeVariant==null)return;
   var script=variantScripts.SelectedItem as Source;activeVariant.ScriptId=script==null?"":script.Id;Changed();
  };
  artwork.Paint+=(s,e)=>DrawVariant(e.Graphics);
  artwork.MouseDown+=(s,e)=>{if(activeVariant==null||activeBrush.Grid)return;boxOrigin=e.Location;sizingBox=true;artwork.Capture=true;};
  artwork.MouseMove+=(s,e)=>{if(sizingBox){SetBox(boxOrigin,e.Location);artwork.Invalidate();}};
  artwork.MouseUp+=(s,e)=>{if(!sizingBox)return;sizingBox=false;artwork.Capture=false;SetBox(boxOrigin,e.Location);brushSettings.Refresh();artwork.Invalidate();Changed();};
  hints.SetToolTip(artwork,Ui.T("Drag a rectangle over the image to set the solid box."));
 }
 void ShowBrushes(bool show){
  if(show)ExitLayout();
  if(browserReady){ActivatePanel('L');SetBrushFilter(show);}
  cards.Visible=true;
  brushInspector.Visible=false;
  if(show)FillBrushes(Math.Max(0,presets.SelectedIndex),0);else ExitPaint();
 }
 void FillBrushes(int index,int variant,bool rebuild=true){
  updatingBrush=true;var media=resources.SelectedItem;
  presets.Items.Clear();variants.Items.Clear();resources.Items.Clear();variantScripts.Items.Clear();
  foreach(var b in p.SceneBrushes)presets.Items.Add(b);
  foreach(var a in p.Assets.Where(a=>!a.Audio))resources.Items.Add(a);
  foreach(var f in p.Prefabs)resources.Items.Add(f);
  if(resources.Items.Count>0)resources.SelectedIndex=Math.Max(0,resources.Items.IndexOf(media??resources.Items[0]));
  variantScripts.Items.Add(Ui.T("No script"));
  foreach(var script in p.Sources)variantScripts.Items.Add(script);
  if(presets.Items.Count>0){
   presets.SelectedIndex=Math.Min(index,presets.Items.Count-1);
   foreach(var v in ((SceneBrush)presets.SelectedItem).Variants)variants.Items.Add(v);
   if(variants.Items.Count>0)variants.SelectedIndex=Math.Min(Math.Max(0,variant),variants.Items.Count-1);
  }
  updatingBrush=false;ChooseVariant();if(rebuild)RebuildGallery();
 }
 void NewBrush(bool gridMode){
  if(resources.SelectedItem==null)return;
  if(gridMode&&resources.SelectedItem is Prefab)throw new InvalidOperationException(Ui.T("Choose an image for tiles."));
  p.SceneBrushes.Add(new SceneBrush{Folder=brushPath,CellSize=scene.TileSize,Name=(gridMode?"Grid ":"Free ")+(p.SceneBrushes.Count+1),Grid=gridMode});
  FillBrushes(p.SceneBrushes.Count-1,0);AddVariant();
 }
 void AddVariant(){
  var group=presets.SelectedItem as SceneBrush;if(group==null||resources.SelectedItem==null)return;
  var prefab=resources.SelectedItem as Prefab;
  if(group.Grid&&prefab!=null)throw new InvalidOperationException(Ui.T("Choose an image for tiles."));
  var asset=prefab==null?(Asset)resources.SelectedItem:p.Assets[prefab.Blueprint.Art];
  var variant=new BrushVariant{ImageId=asset.ResourceId,Name=Path.GetFileNameWithoutExtension(asset.Name)};
  if(prefab!=null){
   var o=prefab.Blueprint;variant.PrefabId=prefab.Id;variant.Name=prefab.Name;variant.Width=o.Width;variant.Height=o.Height;
   variant.Solid=o.Collidable;variant.OffsetX=o.OffsetX;variant.OffsetY=o.OffsetY;variant.BoxWidth=o.BoxWidth;variant.BoxHeight=o.BoxHeight;
  }else{variant.Width=Math.Min(256,asset.Image.Width);variant.Height=Math.Max(1,(int)((double)variant.Width*asset.Image.Height/asset.Image.Width));}
  group.Variants.Add(variant);FillBrushes(presets.SelectedIndex,group.Variants.Count-1);Changed();
 }
 void ChooseVariant(){
  bool resume=activeBrush!=null&&(freeMode||Painting);
  ExitPaint();activeBrush=presets.SelectedItem as SceneBrush;activeVariant=variants.SelectedItem as BrushVariant;
  updatingBrush=true;brushSettings.SelectedObject=activeVariant;
  variantScripts.SelectedIndex=0;
  if(activeVariant!=null){
   var src=Lookup(activeVariant.ScriptId);if(src!=null)variantScripts.SelectedItem=src;
  }
  updatingBrush=false;artwork.Invalidate();SyncGallery();
  if(resume&&activeVariant!=null){ArmBrush();PaintTools(true);}
 }
 RectangleF VariantRect(){
  var v=activeVariant;float w=Math.Max(1,v.Width),h=Math.Max(1,v.Height);
  float margin=activeBrush.Grid?0:Math.Min(Math.Max(w,h)*.35f,v.OccupancyRadius);
  float k=Math.Min((artwork.Width-10)/(w+margin*2),(artwork.Height-10)/(h+margin*2));
  return new RectangleF((artwork.Width-w*k)/2,(artwork.Height-h*k)/2,w*k,h*k);
 }
 void DrawVariant(Graphics g){
  var v=activeVariant;if(v==null)return;
  var asset=p.Assets.Find(a=>a.ResourceId==v.ImageId);if(asset==null)return;
  var rect=VariantRect();g.DrawImage(asset.Image,rect,v.Cell().Region(asset.Image),GraphicsUnit.Pixel);
  if(activeBrush.Grid)return;
  if(!v.Solid){DrawMarkers(g,rect,v,asset.Image);return;}
  float k=rect.Width/Math.Max(1,v.Width);
  float width=(v.BoxWidth>0?v.BoxWidth:v.Width)*k,height=(v.BoxHeight>0?v.BoxHeight:v.Height)*k;
  var box=new RectangleF(artwork.Width*.5f+v.OffsetX*k-width/2,artwork.Height*.5f+v.OffsetY*k-height/2,width,height);
  using(var fill=new SolidBrush(Color.FromArgb(75,70,255,168)))g.FillRectangle(fill,box);
  using(var pen=new Pen(Color.SpringGreen,2))g.DrawRectangle(pen,box.X,box.Y,box.Width,box.Height);
  DrawMarkers(g,rect,v,asset.Image);
 }
 void SetBox(Point a,Point b){
  var v=activeVariant;var rect=VariantRect();float k=rect.Width/Math.Max(1,v.Width);
  v.Solid=v.OverrideCollider=true;
  v.OffsetX=(int)Math.Round((a.X+b.X-artwork.Width)/2f/k);v.OffsetY=(int)Math.Round((a.Y+b.Y-artwork.Height)/2f/k);
  v.BoxWidth=Math.Max(1,(int)Math.Round(Math.Abs(a.X-b.X)/k));v.BoxHeight=Math.Max(1,(int)Math.Round(Math.Abs(a.Y-b.Y)/k));
 }
 bool freeMode,gridModeActive;
 void ArmBrush(){
  if(activeVariant==null||run!=null)return;
  EndDrag();ExitPaint();
  if(activeBrush.Grid){
   int size=Math.Max(4,Math.Min(1024,activeBrush.CellSize));
   var map=scene.Maps.FirstOrDefault(m=>m.Number==activeBrush.Layer&&m.Size==size);
   if(map==null){map=new TilePlane{Number=activeBrush.Layer,Size=size,Name=activeBrush.Name};scene.Maps.Add(map);Changed();}
   StartPaint(map,activeVariant.Cell());gridModeActive=true;
  }else{
   freeMode=true;view.Cursor=Cursors.Cross;view.Focus();
   Message(AreaMode?Ui.T("Area • X marks show the next placements. Right-click erases."):Ui.T("Free brush • Left paints, right erases, Esc stops"));
  }
 }
 BrushVariant PickVariant(Random source=null){
  if(!activeBrush.Randomize)return activeVariant;
  double total=activeBrush.Variants.Sum(v=>(double)Math.Max(0,v.Weight));
  if(total<=0)return null;
  var threshold=(source??randomBrush).NextDouble()*total;
  foreach(var v in activeBrush.Variants){threshold-=Math.Max(0,v.Weight);if(threshold<0)return v;}
  return activeVariant;
 }
 TileCell RandomTile(){
  if(!gridModeActive)return brush;
  var v=PickVariant();if(v==null)return null;
  var tile=v.Cell();tile.Turns=brush.Turns;return tile;
 }
 bool FreeStart(MouseEventArgs e){
  if(!freeMode)return false;
  if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return true;
  if(!BrushAllowed())return true;
  freeStroke=true;freeErase=e.Button==MouseButtons.Right;
  if(RegionTool){regionActive=true;regionFrom=regionTo=Point.Round(Viewport().World(e.Location));if(!testing)view.Capture=true;view.Invalidate();return true;}
  if(!testing)view.Capture=true;
  lastFree=Point.Round(Viewport().World(e.Location));PlaceFree(lastFree);return true;
 }
 // What is under the brush was just painted, so there is nothing to announce.
 void Painted(Point at){marks.Clear();areaCenter=at;previewValid=true;view.Invalidate();}
 void PlaceFree(Point pt){
  if(AreaMode){if(NaturalMode){NatureSweep(pt,pt);Painted(pt);}else StampArea(pt);return;}
  if(!InWorld(pt))return;
  if(freeErase){
   var o=scene.Items.LastOrDefault(i=>i.PaintedBy==activeBrush.Id&&i.Layer==activeBrush.Layer&&Hit(i,pt));
   if(o==null)return;
   foreach(var child in scene.Items.Where(i=>i.Parent==o))child.SetParent(null);
   scene.Items.Remove(o);
  }else{
   PlanArea(pt);
   if(previewValid&&marks.Count>0)CommitMark(marks[0]);
   sequence++;previewValid=false;PlanArea(pt);view.Invalidate();return;
  }
  occupied=null;ClearMarks();
  strokeModified=true;view.Invalidate();
 }
 bool FreeMove(MouseEventArgs e){
  if(!freeMode)return false;
  Point point=Point.Round(Viewport().World(e.Location));
  if(RegionTool){if(regionActive)regionTo=point;view.Invalidate();return true;}
  if(!freeStroke){PlanArea(point);view.Invalidate();return true;}
  if(NaturalMode&&AreaMode){NatureSweep(lastFree,point);lastFree=point;Painted(point);return true;}
  double spacing=activeBrush.Snap?Math.Max(3,activeBrush.CellSize/2):Math.Max(3,activeBrush.Spacing)*(AreaMode?1:100.0/Math.Max(1,activeBrush.Density));
  for(int i=0;i<256;i++){
   double x=point.X-lastFree.X,y=point.Y-lastFree.Y,d=Math.Sqrt(x*x+y*y);if(d<spacing)break;
   lastFree=new Point(lastFree.X+(int)Math.Round(x*spacing/d),lastFree.Y+(int)Math.Round(y*spacing/d));PlaceFree(lastFree);
  }
  PlanArea(point);view.Invalidate();
  return true;
 }
 void FinishFree(){
  FinishRegion();freeStroke=false;if(strokeModified)PaintDone(Ui.T("Free brush"));
 }
 void PaintDone(string title){
  strokeModified=false;if(NaturalMode&&activeBrush.RandomSeed&&!freeErase)RollSeed();
  Timed("list",AfterPaint);changeName=title;settled=true;Track(title);FlushEdit();settled=false;ClearMarks();
 }
 // Painting never links objects, so only the list has to follow.
 void AfterPaint(){Dimensions();busy=true;UpdateHierarchy();busy=false;SelectItem(pick!=null&&scene.Items.Contains(pick)?pick:null);}
 void CheckBrushes(string dir){
  SetProject(Project.ClassicFixture(),null);
  ShowBrushes(true);resources.SelectedItem=p.Assets[1];NewBrush(false);
  var projectBrush=activeBrush;
  SetBox(new Point(132,128),new Point(162,162));
  var v=activeVariant;v.Weight=0;
  var model=p.Define(pick,"Boat template","");FillBrushes(0,0);resources.SelectedItem=model;AddVariant();
  Expect(PickVariant()==activeVariant&&!activeVariant.OverrideCollider&&v.OffsetY>0&&v.BoxWidth<v.Width,"Weighted prefab and independent visual collision rectangle");
  activeBrush.Randomize=false;variants.SelectedIndex=0;ArmBrush();int count=scene.Items.Count;
  PlaceFree(new Point(213,137));FinishFree();
  var placed=scene.Items.Last();
  Expect(placed.X==213&&placed.Y==137&&placed.Collidable&&placed.BoxWidth==v.BoxWidth&&placed.OffsetY==v.OffsetY,"Unsnap placement and variant hitbox");
  var file=Path.Combine(dir,"Brushes.ely");p.Save(file);
  var copy=Project.Load(file);Expect(copy.SceneBrushes.Single().Variants.Count==2&&copy.Scenes[0].Items.Last().PaintedBy==projectBrush.Id,"Brush references and hitboxes persist");copy.Release();
  Jump(-1);Expect(scene.Items.Count==count,"Free stroke undo");Jump(1);Expect(scene.Items.Count==count+1,"Free stroke redo");
  ShowBrushes(true);resources.SelectedItem=p.Assets[1];NewBrush(true);
  var first=activeVariant;first.Weight=0;resources.SelectedItem=p.Assets[3];AddVariant();ArmBrush();Stamp(3,3);
  Expect(paintMap.Get(3,3).Image==p.Assets[3].ResourceId,"Random tile variants respect zero weight");
  ShowBrushes(false);SetProject(Project.ClassicFixture(),null);
 }
}
