using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Collections.Generic;
using System.Windows.Forms;

public partial class Project {
 // Rota das Estrelas • uma oficina editável com dois níveis.
 static Asset Artwork(Project p,string name,int w,int h,Action<Graphics> paint){
  using(var image=new Bitmap(w,h))
  using(var g=Graphics.FromImage(image))
  using(var bytes=new MemoryStream()){
   g.SmoothingMode=SmoothingMode.AntiAlias;paint(g);
   image.Save(bytes,ImageFormat.Png);
   var a=p.Add(name+".png",bytes.ToArray(),false);
   a.Folder="Sprites/Rota";return a;
  }
 }
 static Asset AnimatedGem(Project p){
  return Artwork(p,"Prisma",64*12,64,g=>{
   for(int i=0;i<12;i++){
    var state=g.Save();
    double angle=i*Math.PI/6;
    float dy=(float)Math.Sin(angle)*3;
    g.TranslateTransform(32,33+dy);
    using(var halo=new SolidBrush(Color.FromArgb(35,255,222,100))){
     for(int radius=29;radius>18;radius-=4)g.FillEllipse(halo,-radius,-radius,2*radius,2*radius);
    }
    int side=(int)(Math.Cos(angle)*8);
    g.FillPolygon(Brushes.LightGoldenrodYellow,new[]{new Point(0,-22),new Point(15,0),new Point(0,22),new Point(-15,0)});
    g.FillPolygon(Brushes.Gold,new[]{new Point(0,-22),new Point(15,0),new Point(side,4)});
    g.FillPolygon(Brushes.Orange,new[]{new Point(0,22),new Point(15,0),new Point(side,4)});
    g.FillPolygon(Brushes.DarkOrange,new[]{new Point(0,22),new Point(-15,0),new Point(side,4)});
    float r=3+(float)Math.Sin(angle)*2;
    g.FillPolygon(Brushes.White,new[]{new PointF(10,-13-r*1.6f),new PointF(11,-14),new PointF(10+r,-13),new PointF(11,-12),new PointF(10,-13+r*1.6f),new PointF(9,-12),new PointF(10-r,-13),new PointF(9,-14)});
    g.Restore(state);g.TranslateTransform(64,0);
   }
  });
 }
 static Asset Reef(Project p){
  return Artwork(p,"Recifes",128,64,g=>{
   using(var sea=new SolidBrush(Color.FromArgb(145,40,181,183)))
   using(var shade=new SolidBrush(Color.FromArgb(19,52,81)))
   using(var rock=new SolidBrush(Color.FromArgb(43,82,111)))
   using(var top=new SolidBrush(Color.FromArgb(84,133,152)))
   using(var foam=new Pen(Color.FromArgb(189,175,248,228),2)){
    g.FillEllipse(sea,0,0,64,64);
    g.DrawArc(foam,2,2,60,60,187,132);
    g.DrawArc(foam,2,2,60,60,33,62);
    foreach(var b in new Brush[]{shade,rock,top}){
     g.FillPolygon(b,new[]{new Point(5,34),new Point(15,17),new Point(35,11),new Point(56,26),new Point(53,45),new Point(40,55),new Point(19,53)});
     g.TranslateTransform(0,-4);
    }
    g.ResetTransform();g.DrawArc(foam,77,12,24,9,5,152);g.DrawArc(foam,92,38,17,8,21,127);
   }
  });
 }
 const string RouteScript=@"using Asteria;
public class Travessia : Behaviour
{
    public int Necessarios = 3;
    public string Proxima = ""Farol de Íris"";

    public override void Start()
    {
        Hud.Caption = SceneName;
        Hud.GoalLabel = ""Prismas"";
        Hud.Notify(SceneName == Proxima ? ""Procure a passagem ao norte"" : ""Use WASD ou as setas para navegar"", 4);
    }

    public override void OnEvent(SceneEvent sinal)
    {
        if (sinal.Name != ""prisma"") return;
        Hud.Notify(""+1 ponto   ·   Prisma de luz"", 1.3f);
        Log(""Prismas recolhidos: "" + GoalsCompleted());
        if (GoalsCompleted() >= Necessarios && SceneName != Proxima)
            LoadScene(Proxima);
    }
}";
 public static Project Route(){
  var p=Example();p.StartScene=0;p.Folders.AddRange(new[]{"Sprites/Rota","Modelos"});
  var sheet=AnimatedGem(p);var reef=Reef(p);
  var first=p.Scenes[0];first.Name="Canal do Norte";
  var gem=first.Items.First(o=>o.Nome=="Cristal");
  var clip=new SpriteClip{Name="Brilho"};
  for(int i=0;i<12;i++)clip.Frames.Add(new SpriteFrame{AssetId=sheet.ResourceId,Columns=12,Column=i,Duration=78});
  gem.Clips.Add(clip);gem.DefaultClip=clip.Name;gem.Largura=gem.Altura=60;
  gem.ColliderWidth=gem.ColliderHeight=34;gem.Body.Shape=Asteria.ColliderKind.Circle;
  var model=new Prefab{Name="Prisma de luz",Folder="Modelos"};model.Update(gem);p.Prefabs.Add(model);
  var crystal=p.Sources.First(s=>s.Name=="Cristal.cs");
  crystal.Text=crystal.Text.Replace("CompleteGoal();","CompleteGoal();\n        Emit(\"prisma\", 1);");
  var route=new Source{Name="Travessia.cs",Folder="Scripts",Text=RouteScript};p.Sources.Add(route);
  first.Items.RemoveAll(o=>o.Nome=="Cristal"||o.Nome=="Mina");
  var boat=first.Items.First(o=>o.IsPlayer);
  boat.Components.Add(new Link{Id=route.Id});boat.Body.ClampCollider=true;
  boat.Body.Shape=Asteria.ColliderKind.Circle;boat.X=95;boat.Y=283;
  var next=new Scene{Name="Farol de Íris"};p.Scenes.Add(next);
  foreach(var o in first.Items)next.Items.Add(o.NewInstance());
  foreach(var level in p.Scenes){
   bool last=level==next;
   var target=level.Items.First(o=>o.IsPlayer);
   level.Camera=new CameraSettings{Width=760,Height=430,FollowPlayer=true,TargetId=target.Id,PixelArt=true,
    LagMs=130,DeadX=65,DeadY=46,OffsetX=55};
   level.Layers.Add(new Layer2D{Number=-1,Name="Oceano",Locked=true});
   level.Layers.Add(new Layer2D{Number=0,Name="Recifes e ilhas"});
   level.Layers.Add(new Layer2D{Number=1,Name="Prismas"});
   level.Layers.Add(new Layer2D{Number=2,Name="Veleiro"});
   var plane=new TilePlane{Size=40,Number=0,Name="Recifes"};level.Maps.Add(plane);
   var rock=new TileCell{Image=reef.ResourceId,Columns=2,Solid=true};
   var waves=new TileCell{Image=reef.ResourceId,Columns=2,Column=1};
   for(int y=0;y<13;y++){
    if(last?y>=5:y<=6)plane.Set(8,y,rock);
    if(last?y<=7:y>=5)plane.Set(15,y,rock);
   }
   for(int x=1;x<23;x+=3)for(int y=2;y<13;y+=4)if(plane.Get(x,y)==null)plane.Set(x,y,waves);
   level.Items.Add(model.Spawn(237,last?230:348));
   level.Items.Add(model.Spawn(465,last?193:270));
   level.Items.Add(model.Spawn(790,last?236:134));
   if(last){
    var islands=level.Items.Where(o=>o.Nome=="Ilha").ToArray();
    islands[1].Y=75;islands[1].X=875;
    islands[2].X=204;islands[2].Y=451;
   }
  }
  return p;
 }
}
partial class Studio {
 void VerifyRoute(string dir){
  var project=Project.Route();
  SetProject(project,null);SelectCrystal();
  var file=Path.Combine(dir,"Rota-das-Estrelas.ely");p.Save(file);
  var copy=Project.Load(file);
  Expect(copy.Prefabs.Count==1&&copy.Scenes.Count==2&&copy.Scenes.All(level=>level.Items.Count(o=>o.PrefabId==copy.Prefabs[0].Id)==3),"Rota com seis instâncias em duas cenas");
  copy.Release();
  var exe=Path.Combine(dir,"Rota-das-Estrelas.exe");
  p.Active=1;Package(exe);CheckPlayer(exe);
  Expect(p.Active==1,"Exportação preserva cena editada");
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);
  Expect(p.Active==0,"Jogo empacotado inicia na cena definida");
  int sounds=mixer.Requests;
  EnterScene(scene);
  Expect(hud.Caption==scene.Name&&hud.GoalLabel=="Prismas"&&hud.Remaining>0,"Placar configurado no Start do script de fase");
  Sail(237,348);Sail(465,348);Sail(465,134);Sail(790,134);
  Expect(hud.Hint.Contains("+1")&&hud.Remaining>0,"Aviso emitido pelo C# ao coletar");
  Expect(completed==3&&score==3&&pending==p.Scenes[1],"Travessia via mensagens C# após três coletas navegando com as teclas");
  var next=pending;StopScripts();ClearControls();StopAudio();EnterScene(next);
  Expect(score==0&&gameCamera.Target==player,"Segunda câmera segue o novo barco após a troca");
  Sail(237,230);Sail(275,135);Sail(466,135);Sail(466,193);Sail(466,377);Sail(790,377);Sail(790,236);
  hud.AutomaticVictory=false;StepOnce(true);
  Expect(result=="","Script pode assumir controle da vitória");
  hud.AutomaticVictory=true;StepOnce(true);
  Expect(score==3&&completed==3&&mixer.Requests==sounds+6&&result.Contains("venceu"),"Rota concluída por ações do teclado com seis sons e vitória");
  Toggle();bundle=null;built.Clear();
  SetProject(Project.Route(),null);SelectCrystal();
  CaptureView(dir,"rota");
  using(var shot=new Bitmap(Width,Height)){
   DrawToBitmap(shot,new Rectangle(Point.Empty,Size));shot.Save(Path.Combine(dir,"rota-editor.png"));
  }
  SetProject(Project.ClassicFixture(),null);
 }
 void Sail(int x,int y){
  for(int step=0;step<240;step++){
   ClearControls();
   if(Math.Abs(player.X-x)>2)PushKey(player.X<x?Keys.D:Keys.A);
   if(Math.Abs(player.Y-y)>2)PushKey(player.Y<y?Keys.S:Keys.W);
   if(keys.Count==0){Motion(1f/60);return;}
   Motion(1f/60);
  }
  throw new InvalidOperationException("Rota bloqueada em "+player.X+","+player.Y+" até "+x+","+y);
 }
}




