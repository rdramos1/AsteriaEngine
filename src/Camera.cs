using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;
using System.IO;

public sealed class Layer2D {
 public int Number;
 public string Name="";
 public bool Visible=true,Locked;
 public int Opacity=100,ParallaxX=100,ParallaxY=100;
 public override string ToString(){
  return Number+"   "+Name+(Visible?"":"   (oculta)")+(Locked?"   [bloqueada]":"");
 }
 public Layer2D Copy(){return (Layer2D)MemberwiseClone();}
}
public sealed class CameraSettings {
 public int Width,Height;
 public int ZoomPercent=100;
 public int StartX=-1,StartY=-1;
 public bool FollowPlayer=true;
 public int LagMs;
 public int OffsetX,OffsetY;
 public string TargetId="";
 public int DeadX,DeadY;
 public int LeftMargin,TopMargin,RightMargin,BottomMargin;
 public bool ShowGuide=false;
 public bool PixelArt;
 public int GuideArgb=Color.FromArgb(255,210,114).ToArgb(),GuideOpacity=88;
 public CameraSettings Copy(){return (CameraSettings)MemberwiseClone();}
 internal Item Resolve(IEnumerable<Item> objects){
  return !String.IsNullOrEmpty(TargetId)?objects.FirstOrDefault(o=>o.Id==TargetId):FollowPlayer?objects.FirstOrDefault(o=>o.IsPlayer):null;
 }
 internal void Fit(int w,int h){
  LeftMargin=Math.Max(0,Math.Min(w-1,LeftMargin));RightMargin=Math.Max(0,Math.Min(w-1-LeftMargin,RightMargin));
  TopMargin=Math.Max(0,Math.Min(h-1,TopMargin));BottomMargin=Math.Max(0,Math.Min(h-1-TopMargin,BottomMargin));
  Width=Math.Max(0,Math.Min(w,Width));Height=Math.Max(0,Math.Min(h,Height));
  StartX=Math.Max(-1,Math.Min(w,StartX));StartY=Math.Max(-1,Math.Min(h,StartY));
 }
}
public partial class Scene {
 public CameraSettings Camera=new CameraSettings();
 public List<Layer2D> Layers=new List<Layer2D>();
 internal Layer2D Layer(int index){
  for(int i=0;i<Layers.Count;i++)if(Layers[i].Number==index)return Layers[i];
  return null;
 }
}

namespace Asteria {
 // O estado de câmera só pertence à execução atual. Não escreve nas configurações do editor.
 public sealed class Camera2D {
  readonly int worldWidth,worldHeight;
  readonly float referenceWidth,referenceHeight;
  public RectangleF Limits{get;private set;}
  public float DeadZoneX{get;set;}
  public float DeadZoneY{get;set;}
  public RectangleF DeadZone{
   get{
    float w=Clamp(DeadZoneX,0,Width),h=Clamp(DeadZoneY,0,Height);
    return new RectangleF(X-w/2,Y-h/2,w,h);
   }
  }
  float magnification=1,desiredX,desiredY,lag;
  public float X{get;private set;}
  public float Y{get;private set;}
  public float OffsetX{get;set;}
  public float OffsetY{get;set;}
  public Item Target{get;private set;}
  public float Zoom{
   get{return magnification;}
   set{magnification=Clamp(value,1,16);Limit();}
  }
  public float Lag{
   get{return lag;}
   set{lag=Clamp(value,0,10);}
  }
  public float Width{get{return referenceWidth/Zoom;}}
  public float Height{get{return referenceHeight/Zoom;}}
  public RectangleF Bounds{get{return new RectangleF(X-Width/2,Y-Height/2,Width,Height);}}
  static float Clamp(float x,float lo,float hi){
   if(float.IsNaN(x)||float.IsInfinity(x))throw new ArgumentOutOfRangeException("x","Valor de câmera inválido.");
   return Math.Max(lo,Math.Min(hi,x));
  }
  internal Camera2D(Scene scene,Item player,CameraSettings custom=null){
   var settings=(custom??scene.Camera).Copy();settings.Fit(scene.Width,scene.Height);
   worldWidth=scene.Width;worldHeight=scene.Height;
   referenceWidth=settings.Width>0?Math.Min(worldWidth,settings.Width):worldWidth;
   referenceHeight=settings.Height>0?Math.Min(worldHeight,settings.Height):worldHeight;
   Limits=RectangleF.FromLTRB(settings.LeftMargin,settings.TopMargin,worldWidth-settings.RightMargin,worldHeight-settings.BottomMargin);
   float fit=Math.Min(1f,Math.Min(Limits.Width/referenceWidth,Limits.Height/referenceHeight));
   referenceWidth*=fit;referenceHeight*=fit;
   DeadZoneX=settings.DeadX;DeadZoneY=settings.DeadY;
   Zoom=settings.ZoomPercent/100f;
   Lag=settings.LagMs/1000f;
   OffsetX=settings.OffsetX;OffsetY=settings.OffsetY;
   desiredX=settings.StartX<0?worldWidth/2f:settings.StartX;
   desiredY=settings.StartY<0?worldHeight/2f:settings.StartY;
   if(settings.FollowPlayer||!String.IsNullOrEmpty(settings.TargetId))Target=player;
   Snap();
  }
  void Limit(){
   X=Clamp(X,Limits.Left+Width/2,Limits.Right-Width/2);
   Y=Clamp(Y,Limits.Top+Height/2,Limits.Bottom-Height/2);
  }
  public void Center(float x,float y){
   Target=null;desiredX=x;desiredY=y;Snap();
  }
  public void Follow(Item item){
   Target=item;
   if(item==null){desiredX=X;desiredY=Y;}
  }
  public void Snap(){
   X=Target==null?desiredX:Target.X+OffsetX;
   Y=Target==null?desiredY:Target.Y+OffsetY;
   Limit();
  }
  internal void Tick(float dt){
   float tx=Target==null?desiredX:Target.X+OffsetX;
   float ty=Target==null?desiredY:Target.Y+OffsetY;
   if(Target!=null){
    var dead=DeadZone;
    tx=X+tx-Clamp(tx,dead.Left,dead.Right);
    ty=Y+ty-Clamp(ty,dead.Top,dead.Bottom);
   }
   tx=Clamp(tx,Limits.Left+Width/2,Limits.Right-Width/2);ty=Clamp(ty,Limits.Top+Height/2,Limits.Bottom-Height/2);
   float t=Lag<=0?1:1-(float)Math.Exp(-Math.Max(0,dt)/Lag);
   X+=(tx-X)*t;Y+=(ty-Y)*t;
   Limit();
  }
 }
}

// Transformação reversível única para pintar, selecionar, mover alças e mapear o cursor.
struct Projection {
 internal float K,Cx,Cy,HalfX,HalfY;
 internal RectangleF Clip;
 internal Projection(Size space,RectangleF window,float zoom,PointF pan,int border,bool game){
  HalfX=space.Width*.5f;HalfY=space.Height*.5f;
  K=Math.Max(.001f,Math.Min(Math.Max(1,space.Width-border*2)/window.Width,Math.Max(1,space.Height-border*2)/window.Height)*zoom);
  Cx=window.Left+window.Width*.5f+pan.X;Cy=window.Top+window.Height*.5f+pan.Y;
  Clip=game?window:new RectangleF(Cx-HalfX/K,Cy-HalfY/K,2*HalfX/K,2*HalfY/K);
 }
 internal PointF World(PointF pt){return new PointF(Cx+(pt.X-HalfX)/K,Cy+(pt.Y-HalfY)/K);}
 internal PointF Screen(PointF pt){return new PointF(HalfX+(pt.X-Cx)*K,HalfY+(pt.Y-Cy)*K);}
}

partial class Studio {
 Asteria.Camera2D gameCamera;
 float editorZoom=1;
 PointF pan;
 bool panning;
 Point panOrigin;
 PointF oldPan;
 bool previewCamera{get{return scene.Camera.ShowGuide;}set{scene.Camera.ShowGuide=value;}}
 int drawnCount,culledCount;
 readonly Dictionary<int,ImageAttributes> alphaCache=new Dictionary<int,ImageAttributes>();
 Projection Viewport(){
  bool game=run!=null;
  RectangleF window=game&&gameCamera!=null?gameCamera.Bounds:new RectangleF(0,0,W,H);
  return new Projection(view.ClientSize,window,game?1:editorZoom,game?PointF.Empty:pan,game?4:36,game);
 }
 void ResetView(){
  editorZoom=1;pan=PointF.Empty;panning=false;
  if(p!=null){Dimensions();view.Invalidate();}
 }
 void ZoomAt(Point cursor,float steps){
  if(run!=null||p==null||drag||rotating||origin!=null||ContinuousEdit)return;
  var before=Viewport().World(cursor);
  editorZoom=Math.Max(.25f,Math.Min(96,editorZoom*(float)Math.Pow(1.2,steps)));
  var after=Viewport().World(cursor);
  pan.X+=before.X-after.X;pan.Y+=before.Y-after.Y;
  LimitPan();Dimensions();view.Invalidate();
 }
 void LimitPan(){pan.X=Math.Max(-W*.5f,Math.Min(W*.5f,pan.X));pan.Y=Math.Max(-H*.5f,Math.Min(H*.5f,pan.Y));}
 void FrameSelection(){
  if(pick==null||run!=null){ResetView();return;}
  pan=new PointF(pick.X-W/2f,pick.Y-H/2f);
  editorZoom=1;
  float fit=Zoom;
  float desired=Math.Min(view.Width*.52f/Math.Max(1,pick.Largura),view.Height*.52f/Math.Max(1,pick.Altura));
  editorZoom=Math.Min(96,Math.Max(.25f,desired/fit));LimitPan();Dimensions();view.Invalidate();
 }
 void SetupCamera(){
  view.MouseWheel+=(s,e)=>ZoomAt(e.Location,e.Delta/120f);
  view.MouseEnter+=(s,e)=>{
   if(run==null&&ContainsFocus&&!inputs.Any(t=>t.Focused)&&!assetFilter.Focused&&
    !scenes.DroppedDown&&!options.DroppedDown&&!sound.DroppedDown)
    view.Focus();
  };
  FormClosed+=(s,e)=>{foreach(var item in alphaCache.Values)item.Dispose();};
 }
 bool Locked(Item item){
  var layer=scene.Layer(item.Camada);
  return layer!=null&&layer.Locked;
 }
 bool Selectable(Item item){
  var layer=scene.Layer(item.Camada);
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
  LimitPan();view.Invalidate();return true;
 }

 void LayersDialog(){
  using(var d=Config("Camadas",492)){
   var chooser=Put(d,new GraphiteCombo(),16,14,337,28);InitList(chooser);
   var ids=scene.Items.Select(i=>i.Camada).Concat(scene.Layers.Select(l=>l.Number)).Concat(scene.Maps.Select(m=>m.Number)).Concat(new[]{0}).Distinct().OrderByDescending(i=>i);
   foreach(var id in ids)chooser.Items.Add((scene.Layer(id)??new Layer2D{Number=id,Name="Camada "+id}).Copy());
   var index=NumberBox(d,"Número da camada",57,0,Int32.MinValue,Int32.MaxValue);
   var name=Put(d,new TextBox(),16,101,337,25);name.BackColor=ink;
   var show=Put(d,new CheckBox{Text="Visível"},16,140,130,26);
   var locked=Put(d,new CheckBox{Text="Travar na cena"},166,140,180,26);
   var alpha=NumberBox(d,"Opacidade (%)",186,100,0,100);
   var px=NumberBox(d,"Paralaxe X (%)",227,100,-400,400);
   var py=NumberBox(d,"Paralaxe Y (%)",268,100,-400,400);
   var assign=Put(d,new CheckBox{Text="Mover seleção para esta camada",Enabled=pick!=null},16,313,327,25);
   Put(d,new Label{Text="Selecione um número ou use outro para criar uma camada. 100% acompanha o mundo. 0% mantém a posição na tela. A paralaxe atua durante o jogo."},16,350,338,75).ForeColor=dim;
   chooser.SelectedIndexChanged+=(s,e)=>{
    var l=(Layer2D)chooser.SelectedItem;
    index.Value=l.Number;name.Text=l.Name;show.Checked=l.Visible;locked.Checked=l.Locked;
    alpha.Value=l.Opacity;px.Value=l.ParallaxX;py.Value=l.ParallaxY;
   };
   chooser.SelectedIndex=Math.Max(0,chooser.Items.Cast<Layer2D>().ToList().FindIndex(a=>a.Number==(pick==null?0:pick.Camada)));
   Btn(d,"Restaurar",16,440,129,()=>{
    scene.Layers.RemoveAll(l=>l.Number==(int)index.Value);RefreshScene(pick);Changed();d.Close();
   });
   d.AcceptButton=Btn(d,"Aplicar",225,440,128,()=>{
    var layer=scene.Layer((int)index.Value);
    if(layer==null){layer=new Layer2D{Number=(int)index.Value};scene.Layers.Add(layer);}
    layer.Name=name.Text.Trim();layer.Opacity=(int)alpha.Value;layer.ParallaxX=(int)px.Value;layer.ParallaxY=(int)py.Value;
    layer.Visible=show.Checked;layer.Locked=locked.Checked;
    if(assign.Checked&&pick!=null)pick.Camada=layer.Number;
    RefreshScene(pick);Changed();d.Close();
   },true);
   d.ShowDialog(this);
  }
 }
 void SetupWorldCommands(ContextMenuStrip world){
  Command(world,"Câmera do jogo…",CameraDialog);
  Command(world,"Gravidade…",EditGravity);
  Command(world,"Corpo físico da seleção…",EditBody);
  var preview=Command(world,"Mostrar enquadramento",()=>{previewCamera=!previewCamera;Changed();});
  world.Opening+=(s,e)=>preview.Checked=previewCamera;
  Command(world,"Camadas e paralaxe…",LayersDialog);
  Command(world,"Enquadrar seleção",FrameSelection,"F");
  Command(world,"Mostrar cena inteira",ResetView,"Home");
 }
 void PreviewCamera(Graphics g){
  if(!previewCamera||run!=null)return;
  var camera=new Asteria.Camera2D(scene,scene.Camera.Resolve(scene.Items));
  DrawCameraGuide(g,camera,scene.Camera,Zoom);
 }
 ImageAttributes Alpha(int pct){
  ImageAttributes attr;
  if(!alphaCache.TryGetValue(pct,out attr)){
   attr=new ImageAttributes();
   var matrix=new ColorMatrix();matrix.Matrix33=pct*.01f;
   attr.SetColorMatrix(matrix);alphaCache[pct]=attr;
  }
  return attr;
 }
 PointF LayerShift(Layer2D layer,Projection projection){
  if(layer==null||run==null&&!cameraMiniature)return PointF.Empty;
  return new PointF((projection.Cx-W*.5f)*(1-layer.ParallaxX*.01f),(projection.Cy-H*.5f)*(1-layer.ParallaxY*.01f));
 }
 void DrawSprite(Graphics g,Item obj,Layer2D layer,Projection projection){
  if(layer!=null&&(!layer.Visible||layer.Opacity==0)){culledCount++;return;}
  var shift=LayerShift(layer,projection);
  float x=obj.X+shift.X,y=obj.Y+shift.Y;
  float radius=(obj.Largura+obj.Altura)*.5f;
  if(x+radius<projection.Clip.Left||x-radius>projection.Clip.Right||y+radius<projection.Clip.Top||y-radius>projection.Clip.Bottom){
   culledCount++;return;
  }
  var state=g.Save();
  g.TranslateTransform(x,y);g.RotateTransform(obj.Grau);
  DrawFrame(g,obj,layer==null?100:layer.Opacity,projection.Clip,x,y);
  g.Restore(state);drawnCount++;
 }
 void DrawWorld(Graphics g){
  var projection=Viewport();
  g.Clear(ink);
  g.TranslateTransform(projection.HalfX,projection.HalfY);
  g.ScaleTransform(projection.K,projection.K);
  g.TranslateTransform(-projection.Cx,-projection.Cy);
  var clipped=RectangleF.Intersect(new RectangleF(0,0,W,H),projection.Clip);
  g.SetClip(clipped);g.FillRectangle(Brushes.DarkSlateGray,0,0,W,H);
  g.SmoothingMode=SmoothingMode.AntiAlias;
  if(run!=null&&current.Camera.PixelArt){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;}
  drawnCount=culledCount=0;
  RenderLayers(g,projection);

 }
}
public partial class Project {
 partial void ValidateWorld(){
  foreach(var s in Scenes){
   var camera=s.Camera;
   if(camera==null||camera.GuideOpacity<0||camera.GuideOpacity>100||camera.Width<0||camera.Width>8192||camera.Height<0||camera.Height>8192||
     camera.ZoomPercent<100||camera.ZoomPercent>1600||camera.LagMs<0||camera.LagMs>10000)
    throw new InvalidDataException("Câmera inválida na cena "+s.Name);
   if(s.Layers.Any(l=>l==null||l.Opacity<0||l.Opacity>100||Math.Abs((long)l.ParallaxX)>400||Math.Abs((long)l.ParallaxY)>400)||
      s.Layers.Select(l=>l.Number).Distinct().Count()!=s.Layers.Count)
    throw new InvalidDataException("Configuração de camadas inválida em "+s.Name);
  }
  ValidateMedia();
 }
 partial void ValidateMedia();
}
partial class Studio {
 void CaptureView(string dir,string file){
  using(var bmp=new Bitmap(view.Width,view.Height)){
   using(var g=Graphics.FromImage(bmp))Draw(g);
   bmp.Save(Path.Combine(dir,file+".png"),ImageFormat.Png);
  }
 }
 void VerifyCamera(string dir){
  var items=new System.Collections.Generic.List<Item>{new Item{Camada=4},new Item{Camada=-2},new Item{Camada=4}};
  var sorted=OrderForDisplay(items);
  Expect(sorted[0]==items[1]&&sorted[1]==items[0]&&sorted[2]==items[2]&&OrderForDisplay(items)==sorted,"Cache de camadas mantém ordem estável");
  items[2].Camada=-3;Expect(OrderForDisplay(items)[0]==items[2],"Troca de camada por script invalida ordem");
  items[2]=new Item{Camada=-3};Expect(OrderForDisplay(items)[0]==items[2],"Substituição na mesma camada invalida ordem");
  SetProject(Project.ClassicFixture(),null);
  foreach(var size in new[]{new Size(365,340),new Size(1920,1080),new Size(900,257)}){
   foreach(float scale in new[]{.4f,1f,3.25f,90f}){
    var v=new Projection(size,new RectangleF(0,0,1471,821),scale,new PointF(35.4f,-140.5f),36,false);
    var world=new PointF(1046.25f,712.75f);var again=v.World(v.Screen(world));
    if(Math.Abs(world.X-again.X)>.002||Math.Abs(world.Y-again.Y)>.002)throw new Exception("Projeção inconsistente");
   }
  }
  Expect(true,"Projeção reversível em três proporções e quatro ampliações");
  Point anchor=new Point(view.Width/2+73,view.Height/2-43);
  var a=Viewport().World(anchor);
  ZoomAt(anchor,4);
  var b=Viewport().World(anchor);
  Expect(Math.Abs(a.X-b.X)<.01&&Math.Abs(a.Y-b.Y)<.01,"Roda amplia em torno do cursor");
  FrameSelection();
  var c=ScreenPoint(new PointF(pick.X,pick.Y));
  Expect(Math.Abs(c.X-view.Width/2)<=1&&Math.Abs(c.Y-view.Height/2)<=1,"Atalho F centraliza objeto");
  ResetView();
  var foreground=new Layer2D{Name="Barcos",Number=2,Locked=true};
  var background=new Layer2D{Name="Mar",Number=-1,Opacity=78,ParallaxX=45,ParallaxY=30};
  scene.Layers.AddRange(new[]{foreground,background});
  Expect(!Selectable(pick)&&!HandleAt(ScreenPoint(Corner(pick,1,1)))&&!RotateHit(RotationPoint()),"Bloqueio de camada protege arraste e alças");
  foreground.Locked=false;foreground.Visible=false;
  CaptureView(dir,"camada-oculta");
  Expect(drawnCount==scene.Items.Count-1&&culledCount==1,"Camada oculta não é desenhada");
  foreground.Visible=true;
  scene.Camera.Width=420;scene.Camera.Height=260;scene.Camera.ZoomPercent=150;
  scene.Camera.LagMs=240;
  var configPath=Path.Combine(dir,"camera.ely");p.Save(configPath);
  var serialized=Project.Load(configPath);
  Expect(serialized.Scenes[0].Layers.Count==2&&serialized.Scenes[0].Camera.Width==420,"Camadas e câmera persistem no XML");
  serialized.Release();
  // Usa as instâncias do exemplo criado pelo teste.
  EnterScene(scene);
  Expect(Math.Abs(gameCamera.Width-280)<.01&&gameCamera.Target==player,"Câmera segue o jogador com zoom configurado");
  float startX=gameCamera.X;
  player.X=800;gameCamera.Tick(.04f);
  Expect(gameCamera.X>startX&&gameCamera.X<player.X,"Seguimento amortecido");
  gameCamera.Center(10000,-20);
  Expect(Math.Abs(gameCamera.Bounds.Right-W)<.01&&Math.Abs(gameCamera.Bounds.Top)<.01,"Enquadramento fica dentro do mundo");
  var delta=LayerShift(background,Viewport());
  Expect(Math.Abs(delta.X-(gameCamera.X-W*.5f)*.55f)<.01,"Paralaxe por eixo ajusta o deslocamento visual");
  gameCamera.Follow(player);gameCamera.Snap();CaptureView(dir,"camera-teste");
  Expect(culledCount>0&&drawnCount>0,"Recorte evita desenho de sprites distantes");
  Toggle();SetProject(Project.ClassicFixture(),null);
  Expect(editorZoom==1&&pan==PointF.Empty,"Reinício de projeto repõe enquadramento");
 }
}










