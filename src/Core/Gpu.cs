using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public partial class Scene {
 public Asteria.RenderOptions Graphics=new Asteria.RenderOptions();
}
public partial class Item {
 public string Material="";
}
namespace Asteria {
 public sealed class RenderOptions {
  public bool OpenGL{get;set;}
  public bool Shadows{get;set;}
  public float LightX{get;set;}public float LightY{get;set;}
  public float Radius{get;set;}public float Ambient{get;set;}
  public float Exposure{get;set;}public float Vignette{get;set;}
  public int Particles{get;set;}
  public string Follow{get;set;}
  public string Shader{get;set;}
  public RenderOptions(){Ambient=1;Exposure=1;LightX=480;LightY=270;Shader="return color;";}
  public RenderOptions Copy(){return (RenderOptions)MemberwiseClone();}
 }
 public sealed partial class Game2D {
  public string Backend{get{return renderer.Backend;}}
  public int DrawCalls{get{return renderer.Batches;}}
  public RenderOptions GraphicsOptions{get{return renderer.Options;}}
 }
 public abstract partial class Behaviour { public RenderOptions GraphicsOptions{get;internal set;} }
}

internal sealed class Gpu2D:IDisposable {
 const int Tex=3553,Frame=36160;
 IntPtr window,dc,context;
 int width,height,program,post,front,back,framebuffer,active;
 Bitmap surface;
 IntPtr pixelBuffer;
 // Front buffer comparisons use exact command values. Only read pixels that can have changed.
 struct Stamp {
  public int Texture;
  public float X,Y,W,H,Angle,U,V,R,B,Red,Green,Blue,Alpha;
  public bool Same(Stamp a){
   return Texture==a.Texture&&X==a.X&&Y==a.Y&&W==a.W&&H==a.H&&Angle==a.Angle&&U==a.U&&V==a.V&&R==a.R&&B==a.B&&Red==a.Red&&Green==a.Green&&Blue==a.Blue&&Alpha==a.Alpha;
  }
 }
 readonly List<Stamp> previousFrame=new List<Stamp>();
 Stamp color,lighting;
 int position,minX,minY,maxX,maxY;
 bool invalidate=true,recording;
 [DllImport("opengl32.dll")]static extern void glPixelStorei(int key,int value);
 void PaintColor(float r,float g,float b,float a){
  color.Red=r;color.Green=g;color.Blue=b;color.Alpha=a;glColor4f(r,g,b,a);
 }
 void Damage(Stamp s){
  float dx=Math.Abs(s.W)*.5f+2,dy=Math.Abs(s.H)*.5f+2;
  if(s.Angle!=0)dx=dy=dx+dy;
  minX=Math.Min(minX,(int)Math.Floor(s.X-dx));minY=Math.Min(minY,(int)Math.Floor(s.Y-dy));
  maxX=Math.Max(maxX,(int)Math.Ceiling(s.X+dx));maxY=Math.Max(maxY,(int)Math.Ceiling(s.Y+dy));
 }
 void Record(float x,float y,float w,float h,float angle,float u,float v,float r,float b){
  if(position>=65536){invalidate=true;return;}
  var stamp=color;stamp.Texture=active;stamp.X=x;stamp.Y=y;stamp.W=w;stamp.H=h;stamp.Angle=angle;
  stamp.U=u;stamp.V=v;stamp.R=r;stamp.B=b;
  if(position==previousFrame.Count){previousFrame.Add(stamp);Damage(stamp);}
  else if(!previousFrame[position].Same(stamp)){
   Damage(previousFrame[position]);Damage(stamp);previousFrame[position]=stamp;
  }
  position++;
 }
 void Transfer(){
  for(int i=position;i<previousFrame.Count;i++)Damage(previousFrame[i]);
  previousFrame.RemoveRange(position,previousFrame.Count-position);
  if(invalidate||Shader!="return color;"){
   glReadPixels(0,0,width,height,32993,33639,pixelBuffer);
  }else{
   int x=Math.Max(0,minX),y=Math.Max(0,minY),w=Math.Min(width,maxX)-x,h=Math.Min(height,maxY)-y;
   if(w>0&&h>0){
    glPixelStorei(3330,width);
    try{glReadPixels(x,y,w,h,32993,33639,IntPtr.Add(pixelBuffer,(y*width+x)*4));}
    finally{glPixelStorei(3330,0);}
   }
  }
  invalidate=position>=65536;
 }
 void ReleaseSurface(){
  if(surface!=null){surface.Dispose();surface=null;}
  if(pixelBuffer!=IntPtr.Zero){Marshal.FreeHGlobal(pixelBuffer);pixelBuffer=IntPtr.Zero;}
 }
 readonly Dictionary<Bitmap,long> sizes=new Dictionary<Bitmap,long>();
 readonly Queue<Bitmap> order=new Queue<Bitmap>();
 long allocated;
 readonly Dictionary<Bitmap,int> textures=new Dictionary<Bitmap,int>();
 readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
 internal string Device,Shader;
 internal int Calls;
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowEx(int ex,string type,string name,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr data);
 [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr window);
 [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr window);
 [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr window,IntPtr dc);
 [DllImport("gdi32.dll")]static extern int ChoosePixelFormat(IntPtr dc,byte[] format);
 [DllImport("gdi32.dll")]static extern bool SetPixelFormat(IntPtr dc,int index,byte[] format);
 [DllImport("opengl32.dll")]static extern IntPtr wglCreateContext(IntPtr dc);
 [DllImport("opengl32.dll")]static extern bool wglMakeCurrent(IntPtr dc,IntPtr ctx);
 [DllImport("opengl32.dll")]static extern bool wglDeleteContext(IntPtr ctx);
 [DllImport("opengl32.dll")]static extern IntPtr wglGetProcAddress(string name);
 [DllImport("opengl32.dll")]static extern IntPtr glGetString(int name);
 [DllImport("opengl32.dll")]static extern void glViewport(int x,int y,int w,int h);
 [DllImport("opengl32.dll")]static extern void glLoadIdentity();
 [DllImport("opengl32.dll")]static extern void glOrtho(double l,double r,double b,double t,double n,double f);
 [DllImport("opengl32.dll")]static extern void glClear(int flags);
 [DllImport("opengl32.dll")]static extern void glEnable(int token);
 [DllImport("opengl32.dll")]static extern void glDisable(int token);
 [DllImport("opengl32.dll")]static extern void glBlendFunc(int a,int b);
 [DllImport("opengl32.dll")]static extern void glGenTextures(int n,out int id);
 [DllImport("opengl32.dll")]static extern void glDeleteTextures(int n,ref int id);
 [DllImport("opengl32.dll")]static extern void glBindTexture(int token,int id);
 [DllImport("opengl32.dll")]static extern void glTexParameteri(int target,int pname,int value);
 [DllImport("opengl32.dll")]static extern void glTexImage2D(int target,int level,int internalFormat,int w,int h,int border,int format,int type,IntPtr bytes);
 [DllImport("opengl32.dll")]static extern void glBegin(int primitive);
 [DllImport("opengl32.dll")]static extern void glEnd();
 [DllImport("opengl32.dll")]static extern void glTexCoord2f(float u,float v);
 [DllImport("opengl32.dll")]static extern void glVertex2f(float x,float y);
 [DllImport("opengl32.dll")]static extern void glColor4f(float r,float g,float b,float a);
 [DllImport("opengl32.dll")]static extern void glReadPixels(int x,int y,int w,int h,int format,int type,IntPtr bytes);
 [DllImport("opengl32.dll")]static extern int glGetError();
 delegate int CreateShader(int type);
 delegate void Source(int shader,int count,ref IntPtr text,IntPtr length);
 delegate void Single(int id);
 delegate void Pair(int a,int b);
 delegate int Create();
 delegate void Check(int id,int param,out int value);
 delegate void Log(int id,int max,IntPtr length,StringBuilder result);
 delegate void Generate(int count,out int id);
 delegate void Attach(int target,int attachment,int type,int tex,int level);
 delegate int Status(int target);
 delegate int Location(int id,string name);
 delegate void Vector(int id,float a,float b,float c,float d);
 Single use;Attach attach;Location location;Vector vector;
 static T Proc<T>(string name) where T:class{
  var address=wglGetProcAddress("gl"+name);
  if(address.ToInt64()>=-1&&address.ToInt64()<=3)throw new NotSupportedException(name);
  return (T)(object)Marshal.GetDelegateForFunctionPointer(address,typeof(T));
 }
 int Compile(string body){
  int s=Proc<CreateShader>("CreateShader")(35632);
  var str=Marshal.StringToHGlobalAnsi("#version 120\n"+body);
  try{Proc<Source>("ShaderSource")(s,1,ref str,IntPtr.Zero);}finally{Marshal.FreeHGlobal(str);}
  Proc<Single>("CompileShader")(s);int ok;Proc<Check>("GetShaderiv")(s,35713,out ok);
  if(ok==0){var message=new StringBuilder(1024);Proc<Log>("GetShaderInfoLog")(s,1024,IntPtr.Zero,message);throw new InvalidOperationException(message.ToString());}
  int id=Proc<Create>("CreateProgram")();Proc<Pair>("AttachShader")(id,s);Proc<Single>("LinkProgram")(id);
  Proc<Check>("GetProgramiv")(id,35714,out ok);if(ok==0)throw new InvalidOperationException("GLSL link failed");
  return id;
 }
 internal Gpu2D(string shader){
  try{
   Shader=shader;window=CreateWindowEx(0,"STATIC","",unchecked((int)0x80000000),0,0,1,1,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
   if(window==IntPtr.Zero)throw new InvalidOperationException("Hidden surface failed");
   dc=GetDC(window);var format=new byte[40];format[0]=40;format[2]=1;format[4]=37;format[9]=32;format[16]=8;
   int index=ChoosePixelFormat(dc,format);
   if(index==0||!SetPixelFormat(dc,index,format))throw new InvalidOperationException("Pixel format");
   context=wglCreateContext(dc);Bind();
   Device=Marshal.PtrToStringAnsi(glGetString(7937))+" / "+Marshal.PtrToStringAnsi(glGetString(7938));
   use=Proc<Single>("UseProgram");attach=Proc<Attach>("FramebufferTexture2D");location=Proc<Location>("GetUniformLocation");vector=Proc<Vector>("Uniform4f");
   Proc<Generate>("GenFramebuffers")(1,out framebuffer);Proc<Pair>("BindFramebuffer")(Frame,framebuffer);
   program=Compile(@"uniform sampler2D sprite;
uniform vec4 light;
uniform vec4 info;
#define TIME info.x
#define SCREEN info.yz
vec4 material(vec4 color,vec2 uv){
#line 1
"+shader+@"
}
void main(){
 vec4 c=texture2D(sprite,gl_TexCoord[0].xy)*gl_Color;
 float f=light.z>0.0 ? light.w+max(0.0,1.0-distance(gl_FragCoord.xy,light.xy)/light.z) : 1.0;
 c.rgb*=f;
 gl_FragColor=material(c,gl_TexCoord[0].xy);
}");
   post=Compile(@"uniform sampler2D scene;
uniform vec4 grade;
void main(){
 vec2 uv=gl_TexCoord[0].xy;
 vec4 c=texture2D(scene,uv);
 c.rgb*=grade.x*max(0.0,1.0-grade.y*dot(uv-0.5,uv-0.5)*2.0);
 gl_FragColor=c;
}");
   Unbind();
  }catch{Dispose();throw;}
 }
 void Bind(){if(context==IntPtr.Zero||!wglMakeCurrent(dc,context))throw new InvalidOperationException("OpenGL context");}
 void Unbind(){wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);}
 public void Dispose(){
  ReleaseSurface();
  if(context!=IntPtr.Zero){Unbind();wglDeleteContext(context);context=IntPtr.Zero;}
  if(dc!=IntPtr.Zero){ReleaseDC(window,dc);dc=IntPtr.Zero;}
  if(window!=IntPtr.Zero){DestroyWindow(window);window=IntPtr.Zero;}
 }
 int Texture(int w,int h,IntPtr pixels){
  int id;glGenTextures(1,out id);glBindTexture(Tex,id);
  glTexParameteri(Tex,10241,9728);glTexParameteri(Tex,10240,9728);
  glTexParameteri(Tex,10242,33071);glTexParameteri(Tex,10243,33071);
  glTexImage2D(Tex,0,32856,w,h,0,32993,5121,pixels);
  return id;
 }
 void End(){if(active!=0){glEnd();active=0;}}
 void Batch(Bitmap bmp){
  int id;
  if(!textures.TryGetValue(bmp,out id)){
   invalidate=true;
   End();var data=bmp.LockBits(new Rectangle(Point.Empty,bmp.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
   try{id=Texture(bmp.Width,bmp.Height,data.Scan0);}finally{bmp.UnlockBits(data);}
   long cost=4L*bmp.Width*bmp.Height;
   while(allocated+cost>64L*1024*1024&&order.Count>0){
    var previous=order.Dequeue();int old=textures[previous];glDeleteTextures(1,ref old);
    allocated-=sizes[previous];textures.Remove(previous);sizes.Remove(previous);
   }
   textures.Add(bmp,id);sizes.Add(bmp,cost);order.Enqueue(bmp);allocated+=cost;
  }
  if(id!=active){End();active=id;glBindTexture(Tex,id);glBegin(7);Calls++;}
 }
 void Vertex(float x,float y,float a,float b,float cos,float sin,float u,float v){
  glTexCoord2f(u,v);glVertex2f(x+a*cos-b*sin,y+a*sin+b*cos);
 }
 void Quad(float x,float y,float w,float h,float angle,float u,float v,float r,float b){
  if(recording)Record(x,y,w,h,angle,u,v,r,b);
  float c=(float)Math.Cos(angle*Math.PI/180),s=(float)Math.Sin(angle*Math.PI/180);
  Vertex(x,y,-w/2,-h/2,c,s,u,v);Vertex(x,y,w/2,-h/2,c,s,r,v);
  Vertex(x,y,w/2,h/2,c,s,r,b);Vertex(x,y,-w/2,h/2,c,s,u,b);
 }
 void Target(int texture){
  attach(Frame,36064,Tex,texture,0);
  if(Proc<Status>("CheckFramebufferStatus")(Frame)!=36053)throw new InvalidOperationException("Incomplete framebuffer");
  glClear(16384);
 }
 internal Bitmap Draw(SceneRenderer scene,Projection v,Asteria.RenderOptions opt){
  Bind();
  try{
   int w=(int)(2*v.HalfX),h=(int)(2*v.HalfY);
   if(w<=0||h<=0||w>8192||h>8192)throw new InvalidOperationException("Unsupported surface size");
   if(width!=w||height!=h){
    invalidate=true;
    if(surface!=null){ReleaseSurface();glDeleteTextures(1,ref front);glDeleteTextures(1,ref back);}
    width=w;height=h;pixelBuffer=Marshal.AllocHGlobal(checked(w*h*4));
    surface=new Bitmap(w,h,w*4,PixelFormat.Format32bppPArgb,pixelBuffer);
    front=Texture(w,h,IntPtr.Zero);back=Texture(w,h,IntPtr.Zero);
   }
   Calls=0;glViewport(0,0,w,h);glLoadIdentity();glOrtho(0,w,0,h,-1,1);
   Target(front);use(program);glEnable(3042);glBlendFunc(1,771);
   var objects=scene.OrderForDisplay(scene.run??scene.current.Items);
   var follow=String.IsNullOrEmpty(opt.Follow)?null:objects.FirstOrDefault(o=>o.Name==opt.Follow);
   var light=v.Screen(follow==null?new PointF(opt.LightX,opt.LightY):new PointF(follow.X,follow.Y));
   position=0;minX=w;minY=h;maxX=maxY=0;recording=true;
   var settings=new Stamp{X=light.X,Y=light.Y,W=opt.Radius*v.K,H=opt.Ambient,U=opt.Exposure,V=opt.Vignette};
   if(!lighting.Same(settings))invalidate=true;
   lighting=settings;
   vector(location(program,"light"),light.X,light.Y,opt.Radius*v.K,opt.Ambient);
   vector(location(program,"info"),(float)(clock.Elapsed.TotalSeconds%3600),w,h,0);
   var maps=scene.current.Maps.OrderBy(m=>m.Number).ToArray();int index=0;
   scene.cellsDrawn=0;
   foreach(var o in scene.Visible(v)){
    while(index<maps.Length&&maps[index].Number<=o.Layer)Map(scene,v,maps[index++]);
    var layer=scene.current.Layer(o.Layer);
    if(!o.ActiveInHierarchy||layer!=null&&!layer.Visible)continue;
    var shift=scene.LayerShift(layer,v);var pos=v.Screen(new PointF(o.X+shift.X,o.Y+shift.Y));
    float sizeX=o.Width*v.K,sizeY=o.Height*v.K,rad=(sizeX+sizeY)/2;
    float margin=opt.Shadows?12*v.K+1:1;
    float rx=(o.Rotation==0?sizeX*.5f:rad)+margin,ry=(o.Rotation==0?sizeY*.5f:rad)+margin;
    if(pos.X+rx<0||pos.Y+ry<0||pos.X-rx>w||pos.Y-ry>h){scene.culledCount++;continue;}
    var frame=o.CurrentFrame;Asset asset;
    if(frame==null||!scene.mediaById.TryGetValue(frame.AssetId,out asset))asset=scene.p.Assets[o.Art];
    var img=asset.Image;var src=frame==null?new Rectangle(Point.Empty,img.Size):frame.Region(img);
    float u=src.Left/(float)img.Width,t=src.Top/(float)img.Height,r=src.Right/(float)img.Width,b=src.Bottom/(float)img.Height;
    float alpha=(layer==null?1:layer.Opacity*.01f)*Math.Max(0,Math.Min(100,o.Opacity))*.01f;
    if(o.FlipX)sizeX=-sizeX;if(o.FlipY)sizeY=-sizeY;
    Batch(img);
    if(opt.Shadows&&o.Material!="Unlit"){
     float dx=pos.X-light.X,dy=pos.Y-light.Y,scale=12*v.K/Math.Max(1,(float)Math.Sqrt(dx*dx+dy*dy));
     PaintColor(0,0,0,alpha*.5f);Quad(pos.X+dx*scale,pos.Y+dy*scale,sizeX,sizeY,o.Rotation,u,t,r,b);
    }
    var tint=Color.White;if(!String.IsNullOrEmpty(o.Material)&&o.Material.StartsWith("#"))tint=ColorTranslator.FromHtml(o.Material);
    PaintColor(tint.R/255f*alpha,tint.G/255f*alpha,tint.B/255f*alpha,alpha);
    Quad(pos.X,pos.Y,sizeX,sizeY,o.Rotation,u,t,r,b);scene.drawnCount++;
   }
   while(index<maps.Length)Map(scene,v,maps[index++]);
   End();
   if(opt.Particles>0){
    use(0);glBegin(7);active=-1;Calls++;
    for(int i=0;i<Math.Min(2048,opt.Particles);i++){
     float age=(float)((clock.Elapsed.TotalSeconds*.7+i*.618)%1),a=(1-age)*.9f;
     PaintColor(a,a*.69f,a*.25f,a);
     Quad(light.X+(float)Math.Sin(i*5.3)*age*80*v.K,light.Y-age*130*v.K,5*v.K,5*v.K,age*90,0,0,1,1);
    }
    End();
   }
   recording=false;glDisable(3042);
   if(opt.Exposure!=1f||opt.Vignette!=0f){
   Target(back);use(post);vector(location(post,"grade"),opt.Exposure,opt.Vignette,0,0);
   glBindTexture(Tex,front);glBegin(7);active=front;Calls++;Quad(w*.5f,h*.5f,w,h,0,0,0,1,1);End();
   }
   Transfer();

   int error=glGetError();if(error!=0)throw new InvalidOperationException("GL error "+error);
   return surface;
  }finally{End();Unbind();}
 }
 void Map(SceneRenderer scene,Projection v,TilePlane map){
  var layer=scene.current.Layer(map.Number);if(layer!=null&&!layer.Visible)return;
  var shift=scene.LayerShift(layer,v);var rect=v.Clip;int n=map.Size;
  float alpha=layer==null?1:layer.Opacity*.01f;
  foreach(var cell in map.Area(rect.Left-shift.X,rect.Top-shift.Y,rect.Right-shift.X,rect.Bottom-shift.Y)){
   var image=scene.mediaById[cell.Image].Image;var src=cell.Region(image);
   var pos=v.Screen(new PointF((cell.X+.5f)*n+shift.X,(cell.Y+.5f)*n+shift.Y));
   Batch(image);PaintColor(alpha,alpha,alpha,alpha);
   Quad(pos.X,pos.Y,n*v.K,n*v.K,cell.Turns*90,src.X/(float)image.Width,src.Y/(float)image.Height,src.Right/(float)image.Width,src.Bottom/(float)image.Height);scene.cellsDrawn++;
  }
 }
}
