using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Globalization;
partial class Studio {
 static double Percentile(double[] values,double p){
  var sorted=(double[])values.Clone();Array.Sort(sorted);
  return sorted[(int)Math.Ceiling(sorted.Length*p)-1];
 }
 int MeasureScenes(string dir){
  var inv=CultureInfo.InvariantCulture;
  string csv=Path.Combine(dir,"desempenho.csv");
  using(var output=new StreamWriter(csv,false,System.Text.Encoding.UTF8)){
   output.WriteLine("objetos,quadros,visiveis,descartados,pares,logica_mediana_ms,logica_p95_ms,desenho_mediana_ms,desenho_p95_ms,gc0,gc1,gc2,memoria_gerenciada_bytes");
   foreach(int count in new[]{100,1000,5000}){
    var test=Project.ClassicFixture();var level=test.Scenes[0];level.Items.Clear();
    level.Width=level.Height=8192;level.Camera.Width=960;level.Camera.Height=540;
    SetProject(test,null);
    for(int i=0;i<count;i++){
     int x=(i*1543)%8100+30,y=(i*937)%8100+30;
     var sprite=test.Place(1,x,y,24,24,i%9,null);
     sprite.Collidable=i%3==0;
     if(i%15==0){sprite.Body.Mode=Asteria.BodyMode.Kinematic;sprite.Body.InitialX=24;}
    }
    EnterScene(level);
    const int n=360;
    double[] update=new double[n],paint=new double[n];
    using(var bmp=new Bitmap(960,540))using(var graphics=Graphics.FromImage(bmp)){
     view.Size=bmp.Size;
     int g0=0,g1=0,g2=0;
     for(int i=-30;i<n;i++){
      if(i==0){g0=GC.CollectionCount(0);g1=GC.CollectionCount(1);g2=GC.CollectionCount(2);}
      long t0=Stopwatch.GetTimestamp();Motion(1f/60);
      long t1=Stopwatch.GetTimestamp();graphics.ResetTransform();graphics.ResetClip();DrawWorld(graphics);
      long t2=Stopwatch.GetTimestamp();
      if(i>=0){update[i]=(t1-t0)*1000.0/Stopwatch.Frequency;paint[i]=(t2-t1)*1000.0/Stopwatch.Frequency;}
     }
     var row=string.Format(inv,"{0},{1},{2},{3},{4},{5:F4},{6:F4},{7:F4},{8:F4},{9},{10},{11},{12}",count,n,drawnCount,culledCount,physicsChecks,Percentile(update,.5),Percentile(update,.95),Percentile(paint,.5),Percentile(paint,.95),GC.CollectionCount(0)-g0,GC.CollectionCount(1)-g1,GC.CollectionCount(2)-g2,GC.GetTotalMemory(false));
     output.WriteLine(row);output.Flush();Evidence(row);
     Expect(drawnCount+culledCount==count&&culledCount>0&&drawnCount>0,"Número de objetos renderizados e fora da câmera • "+count);
    }
    StopScripts();run=null;running=null;
   }
  }
  return 0;
 }
}
partial class Studio {
 // Ensaio de estabilidade. Os únicos scripts vêm do exemplo compilado nesta mesma versão.
 int Endurance(string dir,int rounds){
  var sample=Project.Example();SetProject(sample,null);
  string game=Path.Combine(dir,"laboratorio.exe");
  Package(game);CheckPlayer(game);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(game));built.Clear();
  SetProject(GameProject(bundle),null);
  var output=new short[AudioMixer.Chunk*2];
  var keysToTry=new[]{System.Windows.Forms.Keys.Left,System.Windows.Forms.Keys.Right,System.Windows.Forms.Keys.Up,System.Windows.Forms.Keys.Down};
  var sizes=new[]{new Size(640,360),new Size(960,540),new Size(1280,720),new Size(900,600)};
  var process=Process.GetCurrentProcess();
  using(var log=new StreamWriter(Path.Combine(dir,"estabilidade.csv"))){
   log.AutoFlush=true;log.WriteLine("utc,seed,largura,altura,quadros,ms,memoria_privada,handles,gdi,gc2,impactos,coletas,assinatura");
   for(int seed=0;seed<rounds;seed++){
    var size=sizes[seed%sizes.Length];
    var clockRun=Stopwatch.StartNew();
    uint previous=0;
    using(var bmp=new Bitmap(size.Width,size.Height))using(var g=Graphics.FromImage(bmp)){
     view.Size=size;
     for(int attempt=0;attempt<2;attempt++){
      var rng=new Random(seed+733);int hits=0;uint hash=2166136261;
      var settings=scene.Camera;
      settings.ZoomPercent=rng.Next(100,375);settings.LagMs=rng.Next(0,600);
      settings.OffsetX=rng.Next(-100,101);settings.OffsetY=rng.Next(-100,101);
      settings.DeadX=rng.Next(0,120);settings.DeadY=rng.Next(0,95);
      settings.LeftMargin=rng.Next(50);settings.RightMargin=rng.Next(50);
      settings.TopMargin=rng.Next(40);settings.BottomMargin=rng.Next(40);
      ClearControls();StopAudio();EnterScene(scene);
      int original=mixer.Requests;
      for(int i=0;i<600;i++){
       if(i%25==0){
        ClearControls();PushKey(keysToTry[rng.Next(4)]);
        if(rng.Next(2)==0)PushKey(keysToTry[rng.Next(4)]);
        if(rng.Next(4)==0)PushKey(System.Windows.Forms.Keys.Space);
       }
       if(i==0){var gem=run.First(o=>o.Nome=="Cristal");player.X=gem.X;player.Y=gem.Y;}
       Motion((float)(.002+.045*rng.NextDouble()));hits+=physicsContacts;
       var rect=gameCamera.Bounds;var limits=gameCamera.Limits;
       if(rect.Left<limits.Left-.001||rect.Top<limits.Top-.001||rect.Right>limits.Right+.001||rect.Bottom>limits.Bottom+.001)
        throw new Exception("Câmera fora dos limites "+seed+"/"+i);
       if(score!=completed||score!=mixer.Requests-original||score>5||score==0||run.Count(o=>o.Nome=="Cristal")+score!=5)
        throw new Exception("Coleta inconsistente "+seed+"/"+i);
       mixer.Mix(output);
       g.ResetClip();g.ResetTransform();DrawWorld(g);
       unchecked{
        hash=(hash^(uint)(player.X+player.Y*960))*16777619;
        hash=(hash^(uint)(score+output[100]+(int)(gameCamera.X*100)))*16777619;
        if(i%20==0)hash=(hash^(uint)bmp.GetPixel(size.Width/2,size.Height/2).ToArgb())*16777619;
       }
      }
      if(attempt==1&&previous!=hash)throw new Exception("Repetição divergente no cenário "+seed);
      previous=hash;
      if(attempt==1){
       process.Refresh();
       log.WriteLine(string.Join(",",DateTime.UtcNow.ToString("o"),seed,size.Width,size.Height,1200,clockRun.ElapsedMilliseconds,process.PrivateMemorySize64,process.HandleCount,GetGuiResources(process.Handle,0),GC.CollectionCount(2),hits,score,hash));
      }
      StopScripts();run=null;running=null;
     }
    }
   }
  }
  return 0;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern int GetGuiResources(IntPtr process,int flags);
}
partial class Studio {
 int MeasureScale(string dir){
  SetProject(Project.Example(),null);
  using(var log=new StreamWriter(Path.Combine(dir,"filtros.csv"))){
   log.AutoFlush=true;
   log.WriteLine("largura,altura,zoom,filtro,objetos,mediana,p95");
   foreach(var size in new[]{new Size(640,360),new Size(960,540),new Size(1280,720)}){
    view.Size=size;
    using(var bitmap=new Bitmap(size.Width,size.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(bitmap)){
     foreach(int zoom in new[]{100,250,600}){
      scene.Camera.PixelArt=false;scene.Camera.ZoomPercent=zoom;
      if(run==null)EnterScene(scene);
      gameCamera.Zoom=zoom*.01f;gameCamera.Snap();
      foreach(var mode in new[]{System.Drawing.Drawing2D.InterpolationMode.Bilinear,System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor}){
       g.InterpolationMode=mode;
       var times=new double[32];
       for(int i=-3;i<times.Length;i++){
        long start=Stopwatch.GetTimestamp();
        g.ResetTransform();g.ResetClip();DrawWorld(g);
        if(i>=0)times[i]=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
       }
       log.WriteLine(string.Format(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5:F3},{6:F3}",size.Width,size.Height,zoom,mode,drawnCount,Percentile(times,.5),Percentile(times,.95)));
       if(size.Width==960)bitmap.Save(Path.Combine(dir,mode+"-"+zoom+".png"),System.Drawing.Imaging.ImageFormat.Png);
      }
     }
    }
   }
  }
  StopScripts();run=null;running=null;return 0;
 }
}


