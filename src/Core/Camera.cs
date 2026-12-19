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
