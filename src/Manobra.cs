using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

// Ensaio fechado. O lançador especial só é criado de Project.Route() ou Project.Gardens(), em pasta nova.
// O lançador de distribuição não possui opção para aceitar scripts automaticamente.
public static class RouteLab {
 public static int Play(int cases){
  Application.EnableVisualStyles();
  return Studio.TestStandalone(Assembly.GetEntryAssembly(),cases);
 }
}
partial class Studio {
 int ShipLab(string dir,int cases,bool garden=false){
  if(!testing||bundle!=null)throw new InvalidOperationException();
  SetProject(garden?Project.Gardens():Project.Route(),null);
  var path=Path.Combine(dir,garden?"Jardins-Laboratorio.exe":"Rota-Laboratorio.exe");
  Package(path,cases);
  using(var process=Process.Start(new ProcessStartInfo(path){WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardError=true})){
   Evidence("Jogador independente de laboratório • PID "+process.Id+" / "+cases+" travessias");
   string error=process.StandardError.ReadToEnd();process.WaitForExit();
   if(process.ExitCode!=0)throw new Exception(error);
  }
  return 0;
 }
 internal static int TestStandalone(Assembly game,int cases){
  if(game.GetType("RouteLabLauncher")==null||cases<1||cases>4096)return 13;
  testing=true;
  using(var f=new Studio(game)){
   f.SetProject(GameProject(game),null);
   return f.scene.Name=="Jardins do Céu"?f.GardenLab(cases):f.Voyages(cases);
  }
 }
 int Voyages(int cases){
  var dimensions=new[]{new Size(640,360),new Size(1280,720),new Size(960,540),new Size(1366,768),new Size(800,600),new Size(1920,1080),new Size(1080,710),new Size(1600,900)};
  var steps=new[]{1f/30,1f/60,1f/90,1f/120};
  var samples=new short[AudioMixer.Chunk*2];
  var process=Process.GetCurrentProcess();
  using(var file=new StreamWriter("travessias.csv")){
   file.AutoFlush=true;
   file.WriteLine("utc,semente,largura,altura,hz,quadros,milisegundos,memoria,handles,gdi,sons,coletas,frames_animados,assinado,logica_us,desenho_us");
   for(int seed=0;seed<cases;seed++){
    var elapsed=Stopwatch.StartNew();
    var random=new Random(310106+seed);
    Size size=dimensions[seed%dimensions.Length];view.Size=size;
    float dt=steps[(seed/dimensions.Length)%steps.Length];
    int frames=0,animated=0,received=0,original=mixer.Requests;
    long logic=0,draw=0;uint hash=2166136261;
    using(var canvas=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(canvas)){
     for(int stage=0;stage<2;stage++){
      var level=p.Scenes[stage];
      level.Camera.ZoomPercent=random.Next(100,186);
      level.Camera.LagMs=random.Next(0,250);level.Camera.DeadX=random.Next(110);level.Camera.DeadY=random.Next(85);
      level.Camera.OffsetX=random.Next(-50,55);level.Camera.OffsetY=random.Next(-40,40);
      level.Camera.LeftMargin=random.Next(20);level.Camera.TopMargin=random.Next(18);
      ClearControls();EnterScene(level);
      if(gameCamera.Target!=player||total!=3||completed!=0||score!=0)throw new Exception("Estado inicial inconsistente na fase "+stage);
      int jitter=random.Next(-8,9);
      var route=stage==0?new[]{new Point(237,348),new Point(465,348),new Point(465,134),new Point(790,134)}:
        new[]{new Point(237,230),new Point(275,135),new Point(466,135),new Point(466,193),new Point(466,377),new Point(790,377),new Point(790,236)};
      int index=0;
      for(int step=0;step<1800&&completed<3;step++){
       if(index>=route.Length)break;
       var waypoint=route[index];
       int dx=waypoint.X+jitter-player.X,dy=waypoint.Y+jitter-player.Y;
       bool alt=seed%2==1;int tolerance=(int)Math.Ceiling(122*dt);
       if(Math.Abs(dx)<=tolerance&&Math.Abs(dy)<=tolerance){index++;continue;}
       keys.Clear();
       if(Math.Abs(dx)>tolerance)PushKey(dx>0?(alt?Keys.Right:Keys.D):(alt?Keys.Left:Keys.A));
       if(Math.Abs(dy)>tolerance)PushKey(dy>0?(alt?Keys.Down:Keys.S):(alt?Keys.Up:Keys.W));
       if(step%51<5)PushKey(Keys.Space);
       long t0=Stopwatch.GetTimestamp();
       Motion(dt);mixer.Mix(samples);
       long t1=Stopwatch.GetTimestamp();
       g.ResetTransform();g.ResetClip();Draw(g);
       long t2=Stopwatch.GetTimestamp();
       logic+=t1-t0;draw+=t2-t1;
       frames++;
       if(run.Any(o=>o.FrameIndex>0))animated++;
       if(gameCamera.Bounds.Left<gameCamera.Limits.Left-.001f||gameCamera.Bounds.Top<gameCamera.Limits.Top-.001f||
        gameCamera.Bounds.Right>gameCamera.Limits.Right+.001f||gameCamera.Bounds.Bottom>gameCamera.Limits.Bottom+.001f)
        throw new Exception("Câmera fora dos limites");
       if(score!=completed||score+received!=mixer.Requests-original||run.Count(o=>o.Nome=="Cristal")+score!=3)
        throw new Exception("Evento incoerente em "+seed+" / "+step);
       unchecked{hash=(hash^(uint)(player.X+player.Y*960+samples[350]))*16777619;}
       if(step%30==0)unchecked{hash=(hash^(uint)canvas.GetPixel(size.Width/2,size.Height/2).ToArgb())*16777619;}
       if(seed<8&&step==42&&stage==0)canvas.Save("rota-"+size.Width+"x"+size.Height+".png",ImageFormat.Png);
      }
      if(score!=3||(stage==0?pending!=p.Scenes[1]:pending!=null))throw new Exception("Travessia incompleta em "+seed+" etapa "+stage+" ponto "+index+" posição "+player.X+","+player.Y+" coletas "+score);
      received+=score;
      if(stage==1){
       ClearControls();StepOnce(true);
       if(!result.Contains("venceu"))throw new Exception("Partida não terminou em vitória.");
      }
      StopScripts();ClearControls();StopAudio();running=pending=null;run=null;
     }
    }
    if(animated==0||received!=6||mixer.Requests-original!=6)throw new Exception("Falha no ensaio de coleta");
    process.Refresh();
    file.WriteLine(string.Join(",",DateTime.UtcNow.ToString("o"),seed,size.Width,size.Height,(int)Math.Round(1/dt),frames,elapsed.ElapsedMilliseconds,process.PrivateMemorySize64,process.HandleCount,GetGuiResources(process.Handle,0),mixer.Requests-original,received,animated,hash,logic*1000000/Stopwatch.Frequency/frames,draw*1000000/Stopwatch.Frequency/frames));
   }
  }
  return 0;
 }
}
partial class Studio {
 // Perfil de salto e colisão em partida exportada. Varia a entrada, o passo,
 // o uso de campo público, a grade de desenho e o arraste da câmera.
 int GardenLab(int cases){
  var resolutions=new[]{new Size(854,480),new Size(1280,720),new Size(962,539),new Size(1440,900),new Size(800,600),new Size(1920,1080),new Size(1080,720),new Size(1600,900)};
  var dtList=new[]{1f/30,1f/60,1f/90,1f/120};
  var samples=new short[AudioMixer.Chunk*2];
  var process=Process.GetCurrentProcess();
  var ship=scene.Items.First(o=>o.IsPlayer);
  using(var log=new StreamWriter("saltos.csv")){
   log.AutoFlush=true;
   log.WriteLine("utc,semente,largura,altura,hz,padrao,quadros,velocidade,impulso,altura_salto,solo,coletas,sons,animacao,ms,memoria,handles,gdi");
   for(int seed=0;seed<cases;seed++){
    var time=Stopwatch.StartNew();var rng=new Random(16837+seed);
    Size dim=resolutions[seed%8];view.Size=dim;
    float dt=dtList[(seed/8)%4];bool varied=seed%5==0;
    int before=mixer.Requests,ground=0,frames=0,steps=0,jumps=0,windup=rng.Next(6,24);
    int velocity=rng.Next(244,273),impulse=rng.Next(630,654);
    ship.Components[0].Fields.Clear();
    ship.Components[0].Fields.Add(new Setting{Name="Velocidade",Value=velocity.ToString()});
    ship.Components[0].Fields.Add(new Setting{Name="Salto",Value=impulse.ToString()});
    scene.Camera.LagMs=rng.Next(0,220);scene.Camera.ZoomPercent=rng.Next(100,146);
    scene.Camera.DeadX=rng.Next(0,90);scene.Camera.OffsetX=rng.Next(24,112);
    int[] stairs={266+rng.Next(-5,7),554+rng.Next(-5,7),1162+rng.Next(-5,7)};
    int[] floors={448,352,384};
    ClearControls();EnterScene(scene);
    int heightMax=0;float elapsed=0;
    using(var bmp=new Bitmap(dim.Width,dim.Height,PixelFormat.Format32bppPArgb))
    using(var g=Graphics.FromImage(bmp)){
     while(elapsed<12&&completed<6){
      keys.Clear();
      if(frames>=windup)PushKey(seed%2==0?Keys.D:Keys.Right);
      if(jumps<3&&player.X>=stairs[jumps]&&player.Body.Grounded){
       PushKey(seed%3==0?Keys.Z:Keys.Space);jumps++;
      }
      float step=varied?dt*(float)(.65+rng.NextDouble()*.7):dt;
      Motion(step);elapsed+=step;
      frames++;
      if(player.FrameIndex>0)steps++;
      if(player.Body.Grounded)ground++;
      if(jumps>0)heightMax=Math.Max(heightMax,floors[jumps-1]-player.Y-28);
      if(player.X<0||player.X>W||player.Y<0||player.Y>H||score!=completed||score!=mixer.Requests-before)
       throw new InvalidOperationException("Estado inválido na semente "+seed+" quadro "+frames);
      if(player.Y+28>448)throw new Exception("Objeto atravessou o solo: "+seed+" em "+player.X+","+player.Y);
      if(gameCamera.Bounds.Left<-.001f||gameCamera.Bounds.Right>W+.001f||gameCamera.Bounds.Top<-.001f||gameCamera.Bounds.Bottom>H+.001f)
       throw new Exception("Câmera excedeu a cena: "+seed);
      mixer.Mix(samples);g.ResetTransform();g.ResetClip();Draw(g);
      if(seed<8&&frames==windup+(int)Math.Round(.95/dt))bmp.Save("jardins-"+dim.Width+"x"+dim.Height+".png",ImageFormat.Png);
     }
     ClearControls();StepOnce(true);
     if(jumps!=3||score!=6||steps<2||ground<1||result!="Jardim iluminado!"||heightMax<97||heightMax>140)
      throw new Exception("Falha na semente "+seed+" em "+player.X+","+player.Y+" colhidas "+score+" saltos "+jumps+" altura "+heightMax);
    }
    ClearControls();StopAudio();StopScripts();run=null;running=null;process.Refresh();
    log.WriteLine(string.Join(",",DateTime.UtcNow.ToString("o"),seed,dim.Width,dim.Height,(int)Math.Round(1/dt),varied?"variavel":"fixo",frames,velocity,impulse,heightMax,ground,score,mixer.Requests-before,steps,time.ElapsedMilliseconds,process.PrivateMemorySize64,process.HandleCount,GetGuiResources(process.Handle,0)));
   }
  }
  return 0;
 }
}


