using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;

partial class Studio {
 Scene running,pending;
 Scene current {get{return running??scene;}}
 int W{get{return current.Width;}}
 int H{get{return current.Height;}}
 bool rotating;
 double initial;
 int baseAngle;
 readonly CheckBox solidToggle=new CheckBox();
 Button boxButton;
 void SetupCollision(){
  Put(right,solidToggle,103,6,95,27);solidToggle.Text=Ui.T("Collidable");
  boxButton=Btn(right,Ui.T("Collider…"),198,4,82,EditBox);
  solidToggle.CheckedChanged+=(s,e)=>{
   if(editing||busy||pick==null)return;
   pick.Collidable=solidToggle.Checked;Changed();
  };
  hints.SetToolTip(solidToggle,Ui.T("Enables collisions. Triggers detect contact without blocking."));
 }
 NumericUpDown NumberBox(Form f,string label,int y,int value,int min,int max){
  Title(f,label,16,y,200);
  var input=Put(f,new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value))},225,y+2,125,28);
  input.BackColor=ink;return input;
 }
 Form Config(string title,int h){
  var dialog=new CaptureForm{Text="Astéria @VERSION@  /  "+title,Icon=Icon,ClientSize=new Size(370,h),StartPosition=FormStartPosition.CenterParent,BackColor=panel,ForeColor=Color.White,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false};
  if(!testing)dialog.Load+=delegate{DarkBars(dialog);};return dialog;
 }
 void EditBox(){EditBoxFor(pick);}
 bool EditBoxFor(Item pick){
  bool applied=false;if(pick==null)return false;
  using(var f=Config(Ui.T("Collider • ")+pick.Name,338)){
   var active=Put(f,new CheckBox{Text=Ui.T("Collidable"),Checked=pick.Collidable},16,10,135,30);
   var trigger=Put(f,new CheckBox{Text=Ui.T("Trigger (non-blocking)"),Checked=pick.IsTrigger},156,10,198,30);
   trigger.CheckedChanged+=(s,e)=>{if(trigger.Checked)active.Checked=true;};
   var w=NumberBox(f,Ui.T("Width"),54,pick.ColliderWidth,0,8192);
   var h=NumberBox(f,Ui.T("Height"),94,pick.ColliderHeight,0,8192);
   var x=NumberBox(f,Ui.T("Offset X"),134,pick.OffsetX,-8192,8192);
   var y=NumberBox(f,Ui.T("Offset Y"),174,pick.OffsetY,-8192,8192);
   Put(f,new Label{Text=Ui.T("Zero uses the sprite size on that axis. The box stays aligned with the scene axes.")},16,222,332,58).ForeColor=dim;
   f.AcceptButton=Btn(f,Ui.T("Apply"),225,287,125,()=>{
    pick.Collidable=active.Checked;pick.IsTrigger=trigger.Checked;
    pick.ColliderWidth=(int)w.Value;pick.ColliderHeight=(int)h.Value;pick.OffsetX=(int)x.Value;pick.OffsetY=(int)y.Value;
    if(pick==this.pick){Sync();Changed();}applied=true;f.Close();
   },true);
   f.ShowDialog(this);
  }
  return applied;
 }
 bool InWorld(Point pt){return scene.InfiniteWorld?Math.Abs((long)pt.X)<=8388608&&Math.Abs((long)pt.Y)<=8388608:pt.X>=0&&pt.Y>=0&&pt.X<W&&pt.Y<H;}
 Point InsertionPoint(){return scene.InfiniteWorld?Point.Round(Viewport().World(new Point(view.Width/2,view.Height/2))):new Point(W/2,H/2);}
 bool Configure(Scene target,bool fresh){
  using(var f=Config(Ui.T("Scene setup"),426)){
   Title(f,Ui.T("Name"),16,12,78);
   var name=Put(f,new TextBox{Text=target.Name},95,14,255,27);name.BackColor=ink;
   var width=NumberBox(f,Ui.T("Width in pixels"),58,target.Width,128,8192);
   var height=NumberBox(f,Ui.T("Height in pixels"),98,target.Height,128,8192);
   var mode=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},16,140,334,28);
   mode.Items.AddRange(new object[]{BF("Fixed Size","Tamanho fixo"),BF("Infinite World","Mundo infinito")});
   var tilePx=NumberBox(f,BF("Tile size (px)","Bloco (px)"),180,target.TileSize,4,1024);
   var count=NumberBox(f,BF("Chunk side (tiles)","Região (blocos)"),220,target.ChunkTiles,4,256);
   var active=NumberBox(f,BF("Active radius","Raio ativo"),260,target.ActiveRadius,1,8);
   var preload=NumberBox(f,BF("Preload radius","Pré-carregamento"),300,target.PreloadRadius,1,12);
   var hint=Title(f,"",16,340,334);
   mode.SelectedIndexChanged+=delegate{
    bool infinite=mode.SelectedIndex==1;
    tilePx.Enabled=count.Enabled=active.Enabled=preload.Enabled=infinite;
    hint.Text=infinite?BF("Camera defaults to 960 × 540.","Câmera padrão de 960 × 540."):Ui.T("128 to 8192 px per axis");
   };
   mode.SelectedIndex=target.InfiniteWorld?1:0;
   f.AcceptButton=Btn(f,Ui.T("Apply"),226,378,124,()=>{
    string text=name.Text.Trim();
    if(text==""||(!fresh&&p.Scenes.Any(sc=>sc!=target&&string.Equals(sc.Name,text,StringComparison.OrdinalIgnoreCase))))throw new Exception(Ui.T("Choose a unique scene name."));
    bool infinite=mode.SelectedIndex==1;
    if(infinite&&preload.Value<active.Value)throw new Exception(BF("Preload must cover the active radius.","O pré-carregamento deve cobrir o raio ativo."));
    if(target.InfiniteWorld&&!infinite&&(target.Items.Any(o=>o.X<0||o.Y<0||o.X>width.Value||o.Y>height.Value)||target.Maps.Any(m=>m.Cells.Any(c=>c.X<0||c.Y<0||c.X*m.Size>=width.Value||c.Y*m.Size>=height.Value))))throw new Exception(BF("Content outside fixed bounds.","Há conteúdo fora dos limites fixos."));
    target.InfiniteWorld=infinite;target.TileSize=(int)tilePx.Value;target.ChunkTiles=(int)count.Value;target.ActiveRadius=(int)active.Value;target.PreloadRadius=(int)preload.Value;
    target.Name=text;target.Width=(int)width.Value;target.Height=(int)height.Value;
    target.Camera.Fit(target.Width,target.Height,infinite);
    if(!infinite)foreach(var o in target.Items){o.X=Math.Max(0,Math.Min(o.X,target.Width));o.Y=Math.Max(0,Math.Min(o.Y,target.Height));}
    f.DialogResult=DialogResult.OK;
   },true);
   PrepareTestDialog(f);return f.ShowDialog(this)==DialogResult.OK;
  }
 }
 void Dimensions(){
  scaleInfo.Text=(current.InfiniteWorld?"∞":W+" × "+H)+"   "+Math.Round(Zoom*100)+"%";
  hints.SetToolTip(scenes,current.Name+" • "+W+" × "+H);
 }
 Point RotationPoint(){
  var q=Corner(pick,0,-1);double a=pick.Rotation*Math.PI/180;
  q.X+=(float)Math.Sin(a)*26/Zoom;q.Y-=(float)Math.Cos(a)*26/Zoom;
  return ScreenPoint(q);
 }
 bool RotateHit(Point pt){
  if(!CanMoveSelection()||run!=null)return false;
  var q=RotationPoint();return Math.Pow(pt.X-q.X,2)+Math.Pow(pt.Y-q.Y,2)<=100;
 }
 double Angle(Point pt){var mid=ScreenPoint(new PointF(pick.X,pick.Y));return Math.Atan2(pt.Y-mid.Y,pt.X-mid.X)*180/Math.PI;}
 void DrawHandles(Graphics g,float half){
  float r=6/Zoom,cy=-half-26/Zoom;
  using(var pen=new Pen(mint,2/Zoom)){
   g.DrawLine(pen,0,-half,0,cy);g.FillEllipse(Brushes.MidnightBlue,-r,cy-r,2*r,2*r);
   g.DrawEllipse(pen,-r,cy-r,2*r,2*r);
  }
 }
 void Outline(Graphics g){
  if(!pick.Collidable)return;
  using(var pen=new Pen(pick.IsTrigger?Color.Gold:Color.Aquamarine,1.6f/Zoom)){
   pen.DashStyle=System.Drawing.Drawing2D.DashStyle.Dash;
   if(pick.Body.Shape==Asteria.ColliderKind.Circle){
    float radius=Math.Min(pick.BoxWidth,pick.BoxHeight)*.5f;
    g.DrawEllipse(pen,pick.X+pick.OffsetX-radius,pick.Y+pick.OffsetY-radius,2*radius,2*radius);
   }else g.DrawRectangle(pen,pick.X+pick.OffsetX-pick.BoxWidth/2f,pick.Y+pick.OffsetY-pick.BoxHeight/2f,pick.BoxWidth,pick.BoxHeight);
  }
 }
 bool RequestScene(string name){
  if(pending!=null||run==null)return false;
  pending=p.Scenes.FirstOrDefault(s=>string.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase));
  return pending!=null;
 }
 WorldChunks chunks;
 void EnterScene(Scene target){
  if(gameCanvas!=null)gameCanvas.Dispose();gameCanvas=target.Canvas.Copy();drawing.Options=target.Graphics.Copy();
  running=target;pending=null;hud=new Asteria.Hud2D();
  run=new List<Item>();
  chunks=target.InfiniteWorld?new WorldChunks(target,run,i=>false):null;
  if(chunks==null)run.AddRange(target.Items.Select(o=>o.Copy()));else running=chunks.window;
  Item.BindHierarchy(run);
  player=run.FirstOrDefault(o=>o.IsPlayer);
  // Preserve the legacy controller's movement per tick.
  timer.Interval=run.Any(o=>o.KeyboardControl||o.Legacy("Player"))?16:8;
  goals.Clear();removed.Clear();score=completed=0;total=run.Count(o=>o.Legacy("Pickup"));result="";
  gameCamera=new Asteria.Camera2D(target,target.Camera.Resolve(run));
  if(chunks!=null)chunks.Update(gameCamera,simulation);
  foreach(var o in run)o.StartDefaultAnimation();
  PhysicsReset();Dimensions();StartScripts();PhysicsBind();gameCamera.Snap();
  foreach(var music in run.Where(o=>o.Sound>=0&&(o.PlayAtStart||o.Legacy("Scenery")||o.Legacy("Player"))))Safe(()=>PlayItem(music));
  WarnAboutEdges(target);Message(Ui.T("PLAY    •    ")+target.Name+"    •    "+(target.InfiniteWorld?"∞":W+" × "+H)+Ui.T("    •    Esc returns to the editor"));
 }
 void Transition(){
  var target=pending;pending=null;bool ticking=timer.Enabled;timer.Stop();
  if(!Trust(target)){Toggle();if(bundle!=null)Close();return;}
  StopScripts();StopAudio();ClearControls();EnterScene(target);
  if(ticking)timer.Start();view.Invalidate();
 }
 bool Touch(Item a,Item b){return Shape2.Of(a,a.X,a.Y).Overlaps(Shape2.Of(b,b.X,b.Y),-.00001);}
 void Motion(float dt){
  hud.Tick(dt);AcceptObjects();if(chunks!=null)chunks.Update(gameCamera,simulation);BeforeMotion();
  Frame(dt);TickAnimations(dt);
  foreach(var controlled in run){
   if(!(controlled.KeyboardControl||controlled==player&&controlled.Legacy("Player")&&controlled.Components.Count==0)||!controlled.ActiveInHierarchy)continue;
   controlled.X+=4*input.Axis("Left","Right");
   controlled.Y+=4*input.Axis("Up","Down");
  }
  ResolveMotion(dt);DispatchEvents();
  if(gameCamera!=null){gameCamera.Tick(dt);if(chunks!=null)chunks.Update(gameCamera,simulation);}
 }
}


partial class Studio {
 int VerifyFive(string dir){
  SetProject(Project.ClassicFixture(),null);
  Point q=RotationPoint();var center=ScreenPoint(new PointF(pick.X,pick.Y));
  Down(view,new MouseEventArgs(MouseButtons.Left,1,q.X,q.Y,0));
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,center.X+65,center.Y,0));
  EndDrag();if(pick.Rotation!=90||inputs[5].Text!="90")return 51;
  pick.Rotation=0;
  string outputPath=System.IO.Path.Combine(dir,"Moonlit-Cove.exe");
  Package(outputPath);CheckPlayer(outputPath);
  bundle=System.Reflection.Assembly.Load(System.IO.File.ReadAllBytes(outputPath));
  SetProject(GameProject(bundle),null);
  EnterScene(scene);keys.Add(Keys.W);
  for(int i=0;i<30;i++)Motion(.05f);
  if(player.Y<205||player.Y>=250||Touch(player,run[1]))return 52;
  run[1].Collidable=false;
  for(int i=0;i<8;i++)Motion(.05f);
  if(player.Y>170)return 53;
  StopScripts();bundle=null;built.Clear();keys.Clear();run=null;running=null;
  SetProject(Project.ClassicFixture(),null);
  var target=new Scene{Name="Harbor",Width=1471,Height=821};
  p.Scenes.Add(target);p.Active=1;p.Place(2,1410,790,50,50,1,"Player");p.Active=0;
  var portal=p.Place(3,330,273,40,40,1,"Scenery");
  portal.Name="Portal";portal.IsTrigger=portal.Collidable=true;portal.OffsetX=8;
  string source=@"using Asteria;
public class Portal : Behaviour {
 public override void Update(float dt) { Move(100,0); }
 public override void OnTriggerEnter(Item other) {
  if (other.Name == ""Portal"") LoadScene(""Harbor"");
 }
}";
  p.Sources[0].Text=source;
  var path5=System.IO.Path.Combine(dir,"portal.ely");p.Save(path5);
  SetProject(Project.Load(path5),path5);
  if(p.Sources[0].Text.Replace("\r","")!=source.Replace("\r","")||!pick.IsTrigger||pick.OffsetX!=8)return 54;
  string portalGame=System.IO.Path.Combine(dir,"Portal.exe");
  Package(portalGame);CheckPlayer(portalGame);
  bundle=System.Reflection.Assembly.Load(System.IO.File.ReadAllBytes(portalGame));
  SetProject(GameProject(bundle),null);
  EnterScene(scene);
  if(RequestScene("Invalid"))return 55;
  Step();
  if(W!=1471||H!=821||player.X!=1410||p.Active!=0||current.Name!="Harbor")return 56;
  keys.Add(Keys.D);Step();if(player.X!=1414)return 57;
  Toggle();bundle=null;built.Clear();if(W!=960||running!=null)return 58;
  scenes.SelectedIndex=1;
  Point pt=Local(ScreenPoint(new PointF(1300,721)));
  if(Math.Abs(pt.X-1300)>3||Math.Abs(pt.Y-721)>3)return 59;
  return 0;
 }
}














