using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Asteria {
 public sealed partial class Game2D {
  readonly SceneRenderer renderer=new SceneRenderer();
  public Color Background=Color.FromArgb(16,28,47);
  public Action<Graphics,Size> Overlay;
  public void Draw(Graphics g,Size size){
   if(disposed||current==null)throw new InvalidOperationException("Start the game before drawing.");
   if(size.Width<1||size.Height<1)return;
   var projection=new Projection(size,Camera.Bounds,1,PointF.Empty,0,true);
   var saved=g.Save();
   try{
    g.Clear(Color.Black);g.TranslateTransform(projection.HalfX,projection.HalfY);
    g.ScaleTransform(projection.K,projection.K);g.TranslateTransform(-projection.Cx,-projection.Cy);
    g.SetClip(projection.Clip);
    using(var fill=new SolidBrush(Background))g.FillRectangle(fill,projection.Clip);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    if(current.Camera.PixelArt){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;}
    renderer.current=current;renderer.run=items;renderer.p=project;
    if(renderer.mediaById==null)renderer.mediaById=project.Assets.Where(a=>!a.Audio).ToDictionary(a=>a.ResourceId);
    renderer.drawnCount=renderer.culledCount=0;renderer.RenderLayers(g,projection);
   }finally{g.Restore(saved);}
   Canvas.Draw(g,size,project);
   if(Overlay!=null)Overlay(g,size);
  }
  sealed class Surface:Form{
   internal Surface(){DoubleBuffered=true;KeyPreview=true;StartPosition=FormStartPosition.CenterScreen;}
   protected override bool IsInputKey(Keys key){return true;}
  }
  // Fixed step with bounded catch-up after a long pause.
  public void Run(string title,int width=960,int height=540){
   if(current==null)Start();
   using(var f=new Surface{Text=title,ClientSize=new Size(width,height)})
   using(var timer=new Timer{Interval=8}){
    var watch=new Stopwatch();double time=0;
    f.Paint+=(s,e)=>Draw(e.Graphics,f.ClientSize);
    f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)f.Close();else SetKey(e.KeyCode,true);};
    f.KeyUp+=(s,e)=>SetKey(e.KeyCode,false);
    f.MouseDown+=(s,e)=>SetKey((Keys)(e.Button==MouseButtons.Left?Keys.LButton:e.Button==MouseButtons.Right?Keys.RButton:Keys.MButton),true);
    f.MouseUp+=(s,e)=>SetKey(e.Button==MouseButtons.Left?Keys.LButton:e.Button==MouseButtons.Right?Keys.RButton:Keys.MButton,false);
    f.MouseMove+=(s,e)=>Canvas.Hover(e.Location,f.ClientSize);
    f.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)Canvas.Pointer(e.Location,f.ClientSize,true);};
    f.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)Canvas.Pointer(e.Location,f.ClientSize,false);};
    f.MouseWheel+=(s,e)=>Input.PendingWheel+=e.Delta/120f;
    f.Deactivate+=(s,e)=>{keys.Clear();Input.Reset();};
    f.Shown+=(s,e)=>{watch.Start();timer.Start();};
    timer.Tick+=(s,e)=>{
     time+=Math.Min(.1,watch.Elapsed.TotalSeconds);watch.Restart();
     if(f.WindowState==FormWindowState.Minimized){time=0;return;}
     while(time>=1.0/60){
      var projection=new Projection(f.ClientSize,Camera.Bounds,1,PointF.Empty,0,true);
      Input.Pointer=projection.World(f.PointToClient(Cursor.Position));Input.PointerInside=Camera.Bounds.Contains(Input.Pointer);
      Step(1f/60);time-=1.0/60;
     }
     f.Invalidate();
    };
    Application.Run(f);timer.Stop();
   }
  }
 }
}
