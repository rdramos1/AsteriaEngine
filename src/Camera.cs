using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.IO;

partial class Studio {
 Asteria.Camera2D gameCamera;
 float editorZoom=1;
 PointF pan;
 bool panning;
 Point panOrigin;
 PointF oldPan;
 bool previewCamera{get{return scene.Camera.ShowGuide;}set{scene.Camera.ShowGuide=value;}}
 int drawnCount,culledCount;

 Projection Viewport(){
  bool game=run!=null;
  RectangleF window=game&&gameCamera!=null?gameCamera.Bounds:new RectangleF(0,0,W,H);
  return new Projection(view.ClientSize,window,game?1:editorZoom,game?PointF.Empty:pan,game?4:36,game,!game&&scene.InfiniteWorld);
 }
 void ResetView(){
  editorZoom=1;pan=PointF.Empty;panning=false;
  if(p!=null){
   if(scene.InfiniteWorld){
    var camera=new Asteria.Camera2D(scene,scene.Camera.Resolve(scene.Items));
    pan=new PointF(camera.X-W/2f,camera.Y-H/2f);
   }
   Dimensions();ScheduleRows();view.Invalidate();
  }
 }
 void ZoomAt(Point cursor,float steps){
  if(run!=null||p==null||drag||rotating||origin!=null||ContinuousEdit)return;
  var before=Viewport().World(cursor);
  editorZoom=EditorScale(editorZoom*(float)Math.Pow(1.2,steps));
  var after=Viewport().World(cursor);
  pan.X+=before.X-after.X;pan.Y+=before.Y-after.Y;
  LimitPan();Dimensions();ScheduleRows();view.Invalidate();
 }
 void LimitPan(){if(scene.InfiniteWorld){const int edge=Asteria.Camera2D.PrecisionLimit;pan.X=Math.Max(-edge-W*.5f,Math.Min(edge-W*.5f,pan.X));pan.Y=Math.Max(-edge-H*.5f,Math.Min(edge-H*.5f,pan.Y));return;}pan.X=Math.Max(-W*.5f,Math.Min(W*.5f,pan.X));pan.Y=Math.Max(-H*.5f,Math.Min(H*.5f,pan.Y));}
 float EditorScale(float factor){return scene.InfiniteWorld?Math.Max(1f/32,Math.Min(128,factor)):Math.Max(.25f,Math.Min(96,factor));}
 void ConfigurePlayer(){
  if(pick==null||run!=null)return;
  FlushEdit();BeginBatch(Ui.T("Keyboard and follow selection"));
  try{
   pick.KeyboardControl=true;pick.CameraTarget=true;
   scene.Camera.FollowPlayer=true;scene.Camera.TargetId=pick.Id;
   Changed();FrameSelection();
   Message(BF("F5 • Move with WASD or arrows (default actions)","F5 • Mova com WASD ou setas (ações padrão)"));
  }finally{EndBatch();}
 }
 void FrameSelection(){
  if(pick==null||run!=null){ResetView();return;}
  pan=new PointF(pick.X-W/2f,pick.Y-H/2f);
  editorZoom=1;
  float fit=Zoom;
  float desired=Math.Min(view.Width*.52f/Math.Max(1,pick.Width),view.Height*.52f/Math.Max(1,pick.Height));
  editorZoom=EditorScale(desired/fit);LimitPan();Dimensions();ScheduleRows();view.Invalidate();
 }
 void SetupCamera(){
  view.MouseWheel+=(s,e)=>Timed("wheel",()=>BrushWheel(e.Location,e.Delta,ModifierKeys));
  view.MouseEnter+=(s,e)=>{
   if(run==null&&ContainsFocus&&!inputs.Any(t=>t.Focused)&&!assetFilter.Focused&&!sceneSearch.Focused&&
    !scenes.DroppedDown&&!options.DroppedDown&&!sound.DroppedDown)
    view.Focus();
  };
  FormClosed+=(s,e)=>{drawing.Dispose();};
 }
 bool Locked(Item item){
  var layer=scene.Layer(item.Layer);
  return layer!=null&&layer.Locked;
 }
 bool Selectable(Item item){
  var layer=scene.Layer(item.Layer);
  return layer==null||layer.Visible&&!layer.Locked&&layer.Opacity>0;
 }
 bool CanMoveSelection(){return pick!=null&&Selectable(pick);}
 bool PanStart(MouseEventArgs e){
  if(e.Button!=MouseButtons.Middle)return false;
  panning=true;panOrigin=e.Location;oldPan=pan;if(!testing)view.Capture=true;view.Cursor=Cursors.Hand;
  return true;
 }
 bool PanMove(MouseEventArgs e){
  if(!panning)return false;
  if(e.Button!=MouseButtons.Middle){panning=false;return false;}
  pan.X=oldPan.X-(e.X-panOrigin.X)/Zoom;
  pan.Y=oldPan.Y-(e.Y-panOrigin.Y)/Zoom;
  LimitPan();ScheduleRows();view.Invalidate();return true;
 }

 void LayersDialog(){
  using(var d=Config(Ui.T("Layers"),492)){
   var chooser=Put(d,new GraphiteCombo(),16,14,337,28);InitList(chooser);
   var ids=scene.Items.Select(i=>i.Layer).Concat(scene.Layers.Select(l=>l.Number)).Concat(scene.Maps.Select(m=>m.Number)).Concat(new[]{0}).Distinct().OrderByDescending(i=>i);
   foreach(var id in ids)chooser.Items.Add((scene.Layer(id)??new Layer2D{Number=id,Name=Ui.T("Layer ")+id}).Copy());
   var index=NumberBox(d,Ui.T("Layer number"),57,0,Int32.MinValue,Int32.MaxValue);
   var name=Put(d,new TextBox(),16,101,337,25);name.BackColor=ink;
   var show=Put(d,new CheckBox{Text=Ui.T("Visible")},16,140,130,26);
   var locked=Put(d,new CheckBox{Text=Ui.T("Lock in scene")},166,140,180,26);
   var alpha=NumberBox(d,Ui.T("Opacity (%)"),186,100,0,100);
   var px=NumberBox(d,Ui.T("Parallax X (%)"),227,100,-400,400);
   var py=NumberBox(d,Ui.T("Parallax Y (%)"),268,100,-400,400);
   var sorting=Put(d,new CheckBox{Text=Ui.T("Y sorting • base or pivot")},16,342,327,25);
   var assign=Put(d,new CheckBox{Text=Ui.T("Move selection to this layer"),Enabled=pick!=null},16,313,327,25);
   Put(d,new Label{Text=Ui.T("Choose an existing number or enter a new one to create a layer. 100% follows the world. 0% stays on screen. Parallax applies in play mode.")},16,371,338,64).ForeColor=dim;
   chooser.SelectedIndexChanged+=(s,e)=>{
    var l=(Layer2D)chooser.SelectedItem;
    index.Value=l.Number;name.Text=l.Name;show.Checked=l.Visible;locked.Checked=l.Locked;sorting.Checked=l.YSorting;
    alpha.Value=l.Opacity;px.Value=l.ParallaxX;py.Value=l.ParallaxY;
   };
   chooser.SelectedIndex=Math.Max(0,chooser.Items.Cast<Layer2D>().ToList().FindIndex(a=>a.Number==(pick==null?0:pick.Layer)));
   Btn(d,Ui.T("Reset"),16,440,129,()=>{
    scene.Layers.RemoveAll(l=>l.Number==(int)index.Value);RefreshScene(pick);Changed();d.Close();
   });
   d.AcceptButton=Btn(d,Ui.T("Apply"),225,440,128,()=>{
    var layer=scene.Layer((int)index.Value);
    if(layer==null){layer=new Layer2D{Number=(int)index.Value};scene.Layers.Add(layer);}
    layer.Name=name.Text.Trim();layer.Opacity=(int)alpha.Value;layer.ParallaxX=(int)px.Value;layer.ParallaxY=(int)py.Value;
    layer.Visible=show.Checked;layer.Locked=locked.Checked;layer.YSorting=sorting.Checked;
    if(assign.Checked&&pick!=null)pick.Layer=layer.Number;
    RefreshScene(pick);Changed();d.Close();
   },true);
   d.ShowDialog(this);
  }
 }
 void SetupWorldCommands(ContextMenuStrip world){
  Command(world,Ui.T("Game camera…"),CameraDialog);
  Command(world,Ui.T("Keyboard and follow selection"),ConfigurePlayer,"",()=>pick!=null&&run==null);
  Command(world,Ui.T("Gravity…"),EditGravity);
  Command(world,Ui.T("Selected rigid body…"),EditBody);
  var preview=Command(world,Ui.T("Show camera frame"),()=>{previewCamera=!previewCamera;Changed();});
  world.Opening+=(s,e)=>preview.Checked=previewCamera;
  Command(world,Ui.T("Layers and parallax…"),LayersDialog);
  Command(world,Ui.T("Frame selection"),FrameSelection,"F");
  Command(world,Ui.T("Fit scene"),ResetView,"Home");
 }
 void PreviewCamera(Graphics g){
  if(!previewCamera||run!=null)return;
  var camera=new Asteria.Camera2D(scene,scene.Camera.Resolve(scene.Items));
  DrawCameraGuide(g,camera,scene.Camera,Zoom);
 }
 readonly SceneRenderer drawing=new SceneRenderer();
 void SyncRender(){
  if(drawing.p!=p) drawing.ClearPreviews();
  drawing.current=current;drawing.run=run;drawing.p=p;drawing.mediaById=mediaById;
  drawing.cameraMiniature=cameraMiniature;
 }
 void RenderLayers(Graphics g,Projection v){
  SyncRender();drawing.drawnCount=drawing.culledCount=0;drawing.RenderLayers(g,v);
  drawnCount=drawing.drawnCount;culledCount=drawing.culledCount;cellsDrawn=drawing.cellsDrawn;
 }
 PointF LayerShift(Layer2D layer,Projection v){SyncRender();return drawing.LayerShift(layer,v);}
 Item[] OrderForDisplay(List<Item> list){return drawing.OrderForDisplay(list);}
 void DrawWorld(Graphics g){
  var projection=Viewport();
  g.Clear(ink);
  g.TranslateTransform(projection.HalfX,projection.HalfY);
  g.ScaleTransform(projection.K,projection.K);
  g.TranslateTransform(-projection.Cx,-projection.Cy);
  var clipped=current.InfiniteWorld?projection.Clip:RectangleF.Intersect(new RectangleF(0,0,W,H),projection.Clip);
  g.SetClip(clipped);g.FillRectangle(Brushes.DarkSlateGray,clipped);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(run!=null&&current.Camera.PixelArt){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;}
  drawnCount=culledCount=0;
  RenderLayers(g,projection);
  if(run==null&&scene.InfiniteWorld)DrawPrecisionEdge(g,projection);
 }
 void DrawPrecisionEdge(Graphics g,Projection v){
  const int edge=Asteria.Camera2D.PrecisionLimit;
  float margin=60/v.K;
  if(v.Clip.Left> -edge+margin&&v.Clip.Right<edge-margin&&v.Clip.Top> -edge+margin&&v.Clip.Bottom<edge-margin)return;
  var state=g.Save();
  try{
   g.ResetTransform();g.ResetClip();
   using(var line=new Pen(Color.Coral,2){DashStyle=DashStyle.Dash})
   using(var bg=new SolidBrush(Color.FromArgb(235,30,23,30))){
    int row=0;
    foreach(int sign in new[]{-1,1})foreach(bool axisX in new[]{true,false}){
     var screen=v.Screen(new PointF(sign*edge,sign*edge));float at=axisX?screen.X:screen.Y;
     if(at< -60||at>(axisX?view.Width:view.Height)+60)continue;
     if(axisX)g.DrawLine(line,at,0,at,view.Height);else g.DrawLine(line,0,at,view.Width,at);
     string text=BF("Precision limit","Limite de precisão")+"  "+(axisX?"X":"Y")+" = "+(sign*edge)+BF("  •  Edit inside this line","  •  Edite dentro desta linha");
     var box=new Rectangle(8,8+row++*30,Math.Max(1,Math.Min(445,view.Width-16)),28);
     g.FillRectangle(bg,box);g.DrawString(text,Font,Brushes.Coral,box.X+5,box.Y+5);
    }
   }
  }finally{g.Restore(state);}
 }
}
partial class Studio {
 void CaptureView(string dir,string file){
  using(var bmp=new Bitmap(view.Width,view.Height)){
   using(var g=Graphics.FromImage(bmp))Draw(g);
   bmp.Save(Path.Combine(dir,file+".png"),ImageFormat.Png);
  }
 }
 void VerifyCamera(string dir){
  var items=new System.Collections.Generic.List<Item>{new Item{Layer=4},new Item{Layer=-2},new Item{Layer=4}};
  var sorted=OrderForDisplay(items);
  Expect(sorted[0]==items[1]&&sorted[1]==items[0]&&sorted[2]==items[2]&&OrderForDisplay(items)==sorted,"Stable layer cache");
  items[2].Layer=-3;Expect(OrderForDisplay(items)[0]==items[2],"Script changes invalidate layer order");
  items[2]=new Item{Layer=-3};Expect(OrderForDisplay(items)[0]==items[2],"Replacement invalidates order within layer");
  SetProject(Project.ClassicFixture(),null);
  foreach(var size in new[]{new Size(365,340),new Size(1920,1080),new Size(900,257)}){
   foreach(float scale in new[]{.4f,1f,3.25f,90f}){
    var v=new Projection(size,new RectangleF(0,0,1471,821),scale,new PointF(35.4f,-140.5f),36,false);
    var world=new PointF(1046.25f,712.75f);var again=v.World(v.Screen(world));
    if(Math.Abs(world.X-again.X)>.002||Math.Abs(world.Y-again.Y)>.002)throw new Exception("Inconsistent projection");
   }
  }
  Expect(true,"Reversible projection at three aspect ratios and four zoom levels");
  Point anchor=new Point(view.Width/2+73,view.Height/2-43);
  var a=Viewport().World(anchor);
  ZoomAt(anchor,4);
  var b=Viewport().World(anchor);
  Expect(Math.Abs(a.X-b.X)<.01&&Math.Abs(a.Y-b.Y)<.01,"Wheel zoom around cursor");
  FrameSelection();
  var c=ScreenPoint(new PointF(pick.X,pick.Y));
  Expect(Math.Abs(c.X-view.Width/2)<=1&&Math.Abs(c.Y-view.Height/2)<=1,"F centers object");
  ResetView();
  var foreground=new Layer2D{Name="Boats",Number=2,Locked=true};
  var background=new Layer2D{Name="Sea",Number=-1,Opacity=78,ParallaxX=45,ParallaxY=30};
  scene.Layers.AddRange(new[]{foreground,background});
  Expect(!Selectable(pick)&&!HandleAt(ScreenPoint(Corner(pick,1,1)))&&!RotateHit(RotationPoint()),"Layer lock protects drag and handles");
  foreground.Locked=false;foreground.Visible=false;
  CaptureView(dir,"hidden-layer");
  Expect(drawnCount==scene.Items.Count-1&&culledCount==1,"Hidden layer skipped");
  foreground.Visible=true;
  scene.Camera.Width=420;scene.Camera.Height=260;scene.Camera.ZoomPercent=150;
  scene.Camera.LagMs=240;
  var configPath=Path.Combine(dir,"camera.ely");p.Save(configPath);
  var serialized=Project.Load(configPath);
  Expect(serialized.Scenes[0].Layers.Count==2&&serialized.Scenes[0].Camera.Width==420,"Layers and camera persist in XML");
  serialized.Release();
  // Use only the example created by this test.
  EnterScene(scene);
  Expect(Math.Abs(gameCamera.Width-280)<.01&&gameCamera.Target==player,"Camera follows player at configured zoom");
  float startX=gameCamera.X;
  player.X=800;gameCamera.Tick(.04f);
  Expect(gameCamera.X>startX&&gameCamera.X<player.X,"Damped following");
  gameCamera.Center(10000,-20);
  Expect(Math.Abs(gameCamera.Bounds.Right-W)<.01&&Math.Abs(gameCamera.Bounds.Top)<.01,"Frame stays inside world");
  var delta=LayerShift(background,Viewport());
  Expect(Math.Abs(delta.X-(gameCamera.X-W*.5f)*.55f)<.01,"Per-axis parallax shifts rendering");
  gameCamera.Follow(player);gameCamera.Snap();CaptureView(dir,"camera-test");
  Expect(culledCount>0&&drawnCount>0,"Culling skips distant sprites");
  Toggle();SetProject(Project.ClassicFixture(),null);
  Expect(editorZoom==1&&pan==PointF.Empty,"New project resets camera");
 }
}
