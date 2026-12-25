using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Media;
using System.ComponentModel;

class Surface:Panel {
 public Surface(){DoubleBuffered=true;ResizeRedraw=true;SetStyle(ControlStyles.Selectable,true);TabStop=false;}
 protected override bool IsInputKey(Keys data){
  if(Focused&&CaptureNavigation&&(data&Keys.Alt)==Keys.None){
   switch(data&Keys.KeyCode){
    case Keys.Tab:case Keys.Enter:case Keys.Up:case Keys.Down:case Keys.Left:case Keys.Right:case Keys.Space:return true;
   }
  }
  return base.IsInputKey(data);
 }
 internal bool CaptureNavigation;
}
partial class Studio:Form {
 static bool testing;
 static string evidenceDir;
 protected override bool ShowWithoutActivation { get { return testing; } }
 static void Evidence(string text){
  if(!testing||evidenceDir==null)return;
  File.AppendAllText(Path.Combine(evidenceDir,"tests.log"),DateTime.UtcNow.ToString("o")+" "+text+Environment.NewLine);
 }
 static void Expect(bool ok,string expectation){
  if(!ok)throw new InvalidOperationException("Test failed • "+expectation);
  Evidence("OK • "+expectation);
 }
 readonly Color ink=Color.FromArgb(19,20,25),panel=Color.FromArgb(30,32,40),tile=Color.FromArgb(45,47,58),mint=Color.FromArgb(191,176,255);
 Project p;
 Scene scene{get{return p.Scenes[p.Active];}}
 Item pick,player;
 List<Item> run;
 string path;
 bool dirty,busy,drag;
 Point offset;
 int score,total,completed;
 string result="";
 readonly Panel left=new Panel(),right=new Panel(),top=new Panel(),bottom=new Panel();
 readonly Surface view=new Surface();
 readonly HierarchyList objects=new HierarchyList();
 readonly ComboBox scenes=new GraphiteCombo(),sound=new GraphiteCombo();
 
 readonly PictureBox preview=new PictureBox();
 readonly Label note=new Label(),heading=new Label();
 readonly Timer timer=new Timer{Interval=16};
 readonly HashSet<Keys> keys=new HashSet<Keys>();

 Button test,grid;
 bool snap;

 T Put<T>(Control parent,T c,int x,int y,int w,int h) where T:Control{
  c.SetBounds(x,y,w,h);c.BackColor=panel;c.ForeColor=Color.WhiteSmoke;
  parent.Controls.Add(c);return c;
 }
 Label Title(Control parent,string text,int x,int y,int w){
  return Put(parent,new Label{Text=text,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",9,FontStyle.Bold)},x,y,w,27);
 }
 Button Btn(Control parent,string text,int x,int y,int width,Action action,bool accent=false){
  var b=Put(parent,new SoftButton{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand},x,y,width,32);
  b.FlatAppearance.BorderSize=0;b.BackColor=accent?mint:tile;if(accent)b.ForeColor=ink;
  b.Click+=(s,e)=>Safe(action);return b;
 }
 void Safe(Action a){try{a();}catch(Exception e){if(testing)throw;MessageBox.Show(this,Ui.T(e.GetBaseException().Message),"Astéria Engine @VERSION@");}}
 void Message(string text){
  note.Text="    "+text;
  if(drag||origin!=null)return;
  if(output.TextLength>6000)output.Clear();
  output.AppendText("› "+text+Environment.NewLine);output.SelectionStart=output.TextLength;output.ScrollToCaret();
 }
 void Changed(){if(!drag&&!rotating&&origin==null&&!ContinuousEdit&&groupOrigins==null&&!freeStroke)drawing.Doubt=true;occupied=null;nature=null;previewValid=false;Track();Caption();view.Invalidate();}
 void Caption(){projectTitle.Text=(path==null?Ui.T("Untitled"):Path.GetFileName(path))+(dirty?"   ●":"");Text="Astéria Engine @VERSION@";}
 void InitList(ListControl c){
  c.BackColor=ink;
  var l=c as ListBox;
  if(l!=null){l.IntegralHeight=false;l.BorderStyle=BorderStyle.None;l.ItemHeight=24;StyleList(l);}
  else {((ComboBox)c).DropDownStyle=ComboBoxStyle.DropDownList;StyleCombo((ComboBox)c);}
 }
 Studio(System.Reflection.Assembly playerBundle=null){
  bundle=playerBundle;
  AutoScaleMode=AutoScaleMode.None;Font=Face(9.5f);BackColor=ink;
  StartFrame();KeyPreview=true;
  Put(this,top,0,0,1200,58);Put(this,left,0,64,226,610);Put(this,right,950,64,258,610);
  Put(this,bottom,0,680,1200,30);Put(bottom,note,0,0,1180,30);note.TextAlign=ContentAlignment.MiddleLeft;
  Put(this,view,234,116,700,540);view.BackColor=ink;
  SetupChrome();SetupLibrary();ExplorerActions();InitHistory();InitFolders();InitShare();CanvasEvents();
  scenes.SelectedIndexChanged+=(s,e)=>{if(!busy&&scenes.SelectedIndex>=0){ExitPaint();p.Active=scenes.SelectedIndex;ResetView();RefreshScene(scene.Items.LastOrDefault());Changed();}};
  SetupInspector();
  SetupFields();SetupCollision();SetupCamera();SetupActions();SetupLayout();InitDock();InitSceneTools();if(bundle==null)Polish();

  sound.SelectedIndexChanged+=(s,e)=>{if(!busy&&pick!=null){pick.Sound=p.Assets.IndexOf(sound.SelectedItem as Asset);Changed();}};
  view.Paint+=(s,e)=>PaintMeasured(e.Graphics);
  view.MouseDown+=(s,e)=>Timed("press",()=>Down(s,e));view.MouseMove+=(s,e)=>Timed("move",()=>MoveObject(s,e));view.MouseUp+=(s,e)=>Timed("release",EndDrag);
  view.MouseCaptureChanged+=(s,e)=>{if(!view.Capture){FinishGroup();EndStroke();drag=false;panning=false;rotating=false;origin=null;FlushEdit();}};
  view.DoubleClick+=(s,e)=>{if(!layoutMode&&sceneTool==SceneTool.Move&&(ModifierKeys&(Keys.Control|Keys.Shift))==0&&!freeMode&&!Painting&&!rotating&&origin==null&&run==null&&!RotateHit(view.PointToClient(Cursor.Position))){EndDrag();Safe(ProgramObject);}};
  Resize+=(s,e)=>Arrange();Shown+=(s,e)=>Arrange();
  timer.Tick+=(s,e)=>Step();
  Deactivate+=(s,e)=>{ClearControls();CancelSelectionGesture();};
  KeyUp+=(s,e)=>keys.Remove(e.KeyCode);
  KeyDown+=(s,e)=>{
   if(bundle==null&&run!=null&&e.Control&&e.Shift&&e.KeyCode==Keys.R){e.SuppressKeyPress=true;Safe(ReloadExternal);return;}
   if(DebugKey(e.KeyData)){e.SuppressKeyPress=true;return;}
   if(Shortcut(e)){e.SuppressKeyPress=true;return;}
   if(bundle!=null&&(e.KeyCode==Keys.Escape||e.KeyCode==Keys.F5)){
    e.Handled=true;if(e.KeyCode==Keys.Escape)Close();else if(run!=null){Toggle();Toggle();if(run==null)Close();}return;
   }
   if(e.KeyCode==Keys.F5||e.KeyCode==Keys.Escape&&run!=null){Toggle();e.Handled=true;return;}
   if(run!=null){PushKey(e.KeyCode);e.Handled=true;}
   else if(e.Control&&e.KeyCode==Keys.S){Safe(()=>Save(false));e.SuppressKeyPress=true;}
  };
  Disposed+=(s,e)=>{gameText.Dispose();gameHeadline.Dispose();mixer.Dispose();};
  FormClosing+=(s,e)=>{if(run!=null)Toggle();e.Cancel=!Confirm();};
  SetProject(testing?Project.ClassicFixture():Project.Example(),null);if(!testing)SelectCrystal();
 }
 void Arrange(){
  if(bundle!=null)return;
  int w=ClientSize.Width,h=ClientSize.Height;
  if(w<600||h<400)return;
  ArrangeTop(w);
  bottom.SetBounds(0,h-28,w,28);note.Width=w-206;heading.Left=w-195;
  ArrangeDock(w,h);
 }
 void SetProject(Project project,string file){
  StopAudio();busy=true;preview.Image=null;
  if(p!=null){ExitPaint();p.Release();}
  if(layoutRoot==null)ShowBrushes(false);activeVariant=null;activeBrush=null;
  if(!historyJump){filesUI.back.Clear();brushUI.back.Clear();folded.Clear();sceneSearch.Clear();inView.Checked=false;brushPath="";folder=null;copiedItems=null;}
  p=project;path=file;dirty=false;mixer.Levels=p.Mixer.Copy();
  ExitPaint();
  if(!historyJump)ResetView();
  sound.Items.Clear();sound.Items.Add(Ui.T("No audio"));
  foreach(var a in p.Assets)if(a.Audio)sound.Items.Add(a);
  RefreshTree("");
  RefreshScenes();if(browserReady)FillBrushes(0,0);NewDocument();if(!historyJump)ShowGit();Caption();if(!historyJump)RememberProject(file);
  if(p.Scenes.Any(sc=>sc.Items.Any(o=>!string.IsNullOrWhiteSpace(o.Script))))Message(Ui.T("Legacy project • simplified scripts preserved as inactive text. Attach C# and save a copy."));
  else Message(Ui.T("Drag the circle to rotate and corners to resize. Double-click to code.    •    F5  Play    •    Ctrl+S  Save"));
 }
 void RefreshScenes(){
  busy=true;scenes.Items.Clear();foreach(var s in p.Scenes)scenes.Items.Add(s);
  scenes.SelectedIndex=p.Active;busy=false;
  RefreshScene(scene.Items.LastOrDefault());
 }
 void RefreshScene(Item item){
  Item.BindHierarchy(scene.Items);
  Dimensions();busy=true;UpdateHierarchy();
  busy=false;SelectItem(item);
 }
 void SelectItem(Item o){
  ExitLayout();FinishGroup();groupItems.Clear();groupSet.Clear();if(o!=null){groupItems.Add(o);groupSet.Add(o);}
  busy=true;pick=hierarchyAnchor=o;objects.SelectedItem=o;objects.Invalidate();Sync();
  code.Enabled=sound.Enabled=o!=null;
  Bindings();
  sound.SelectedIndex=o==null||o.Sound<0?0:sound.Items.IndexOf(p.Assets[o.Sound]);
  busy=false;view.Invalidate();
 }
 bool Confirm(){
  if(!dirty)return true;
  var answer=MessageBox.Show(this,Ui.T("Save changes before continuing?"),Ui.T("Unsaved changes"),MessageBoxButtons.YesNoCancel);
  if(answer==DialogResult.No)return true;
  if(answer==DialogResult.Yes)Safe(()=>Save(false));
  return !dirty;
 }
 void Replace(bool example){
  if(!Confirm())return;
  var project=example?Project.Example():new Project();
  if(!example){var first=new Scene{Name="Scene 1"};if(!Configure(first,true))return;project.Scenes.Add(first);}
  SetProject(project,null);
 }
 string filter{get{return Ui.T("Astéria project (*.ely)|*.ely");}}
 void Open(){
  if(!Confirm())return;
  using(var d=new OpenFileDialog{Filter=filter})
   if(d.ShowDialog()==DialogResult.OK)OpenDocument(d.FileName);
 }
 void Save(bool ask){
  if(inputs.Any(t=>t.Focused))Commit(Array.FindIndex(inputs,t=>t.Focused));
  if(!ask&&folder!=null)ManualSave(path);else SaveFolderCopy();
 }
 void NewScene(){
  var target=new Scene{Name=Ui.T("Scene ")+(p.Scenes.Count+1)};
  if(!Configure(target,false))return;
  ExitPaint();p.Active=p.Scenes.Count;p.Scenes.Add(target);ResetView();RefreshScenes();Changed();
 }
 void Rename(){if(Configure(scene,false)){ResetView();RefreshScenes();Changed();}}
 void ImportFile(string file){
  if(Path.GetExtension(file).ToLowerInvariant()==".cs"){AddSource(Path.GetFileName(file),File.ReadAllText(file),Folder());return;}
  string filename=Path.GetFileName(file);
  if(p.Library().Any(r=>Project.DirOf(r)==Folder()&&String.Equals(Project.FileNameOf(r),filename,StringComparison.OrdinalIgnoreCase))){
   int n=2;string stem=Path.GetFileNameWithoutExtension(filename),ext=Path.GetExtension(filename);
   while(p.Library().Any(r=>Project.DirOf(r)==Folder()&&String.Equals(Project.FileNameOf(r),filename,StringComparison.OrdinalIgnoreCase)))
    filename=stem+" ("+(n++)+")"+ext;
  }
  var a=p.Add(filename,File.ReadAllBytes(file),Path.GetExtension(file).ToLowerInvariant()==".wav");
  a.Folder=Folder();if(a.Audio)sound.Items.Add(a);RefreshTree(a);Changed();
 }
 void Import(){
  using(var d=new OpenFileDialog{Multiselect=true,Filter=BF("Assets and C#","Recursos e C#")+"|*.cs;*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.wav;*.ase;*.aseprite"}){
   if(d.ShowDialog(this)==DialogResult.OK)ImportBatch(d.FileNames,browsePath);
  }
 }
 void Insert(){
  if(Resource() is Source){Edit((Source)Resource());return;}
  if(Resource() is Prefab){InsertAt(Resource(),InsertionPoint());return;}
  int i=p.Assets.IndexOf(Resource() as Asset);if(i<0)return;
  var a=p.Assets[i];if(a.Audio){Play(i);return;}
  var artModel=AnimatedModel(a);if(artModel!=null){InsertAt(artModel,InsertionPoint());return;}
  float k=Math.Min(1,Math.Min((float)W/a.Image.Width,(float)H/a.Image.Height));
  RefreshScene(p.Place(i,InsertionPoint().X,InsertionPoint().Y,Math.Max(1,(int)(a.Image.Width*k)),Math.Max(1,(int)(a.Image.Height*k)),1,null));Changed();
 }
 void Duplicate(){
  if(pick==null)return;var o=pick.NewInstance();o.X=scene.InfiniteWorld?o.X+20:Math.Min(W,o.X+20);o.Y=scene.InfiniteWorld?o.Y+20:Math.Min(H,o.Y+20);scene.Items.Add(o);RefreshScene(o);Changed();
 }
 void Remove(){if(pick!=null){foreach(var child in scene.Items.Where(o=>o.Parent==pick))child.SetParent(null);scene.Items.Remove(pick);RefreshScene(null);Changed();}}
 void StopAudio(){mixer.Stop();}
 void Play(int id){
  if(id<0||id>=p.Assets.Count||!p.Assets[id].Audio){Message(Ui.T("Select a WAV file."));return;}
  mixer.Play(p.Assets[id],Asteria.AudioChannel.Effects,1,false,0,testing);
 }
 float Zoom{get{return Viewport().K;}}
 Point Local(Point pt){return Point.Round(Viewport().World(pt));}
 void Draw(Graphics g){
  if(p==null)return;
  DrawWorld(g);
  if(run==null){
   if(layoutMode){DrawLayout(g);return;}
   PreviewCamera(g);if(freeMode){AreaOverlay(g);RegionOverlay(g);return;}if(Painting){PaintOverlay(g);return;}
   if(snap&&20*Zoom>=4)using(var pen=new Pen(Color.FromArgb(50,255,255,255))){
    var r=Viewport().Clip;for(int i=(int)Math.Floor(r.Left/20)*20;i<r.Right;i+=20)g.DrawLine(pen,i,r.Top,i,r.Bottom);
    for(int i=(int)Math.Floor(r.Top/20)*20;i<r.Bottom;i+=20)g.DrawLine(pen,r.Left,i,r.Right,i);
   }
   DrawGroup(g);SelectOverlay(g);
   if(CanMoveSelection()){
    Outline(g);g.TranslateTransform(pick.X,pick.Y);g.RotateTransform(pick.Rotation);
    float x=pick.Width/2f,y=pick.Height/2f;
    using(var pen=new Pen(mint,2/Zoom))g.DrawRectangle(pen,-x,-y,2*x,2*y);
    g.ResetClip();DrawHandles(g,y);float r=5/Zoom;
    foreach(int i in new[]{-1,1})foreach(int j in new[]{-1,1}){
     g.FillRectangle(Brushes.MidnightBlue,x*i-r-1,y*j-r-1,2*r+2,2*r+2);
     g.FillRectangle(Brushes.White,x*i-r,y*j-r,2*r,2*r);
    }
   }
  }else{
   g.ResetTransform();g.ResetClip();
   DrawHud(g);if(gameCanvas!=null)gameCanvas.Draw(g,view.ClientSize,p);
  }
 }
 Item TopAt(Point q){return scene.SortByLayer(scene.Items.Where(a=>Hit(a,q)&&Selectable(a))).LastOrDefault();}
 bool Hit(Item o,Point q){
  if(o.Rotation==0&&o.Parent==null)return Math.Abs(q.X-o.X)<=o.Width/2.0&&Math.Abs(q.Y-o.Y)<=o.Height/2.0;
  double a=-o.Rotation*Math.PI/180,x=q.X-o.X,y=q.Y-o.Y;
  return Math.Abs(x*Math.Cos(a)-y*Math.Sin(a))<=o.Width/2.0&&Math.Abs(x*Math.Sin(a)+y*Math.Cos(a))<=o.Height/2.0;
 }
 void Down(object sender,MouseEventArgs e){
  if(bundle!=null||run!=null)return;
  if(layoutMode){if(e.Button==MouseButtons.Left)RectDown(e.Location);return;}
  if(PanStart(e)||FreeStart(e)||PaintStart(e)||sceneTool!=SceneTool.Move&&SelectStart(e))return;
  if(e.Button==MouseButtons.Left&&(ModifierKeys&(Keys.Control|Keys.Shift))!=0){
   var pos=Local(e.Location);
   var target=TopAt(pos);
   if((ModifierKeys&Keys.Control)!=0)GroupHit(target,pos,true);
   else{SelectItem(target);RememberSelection();}
   return;
  }
  if(e.Button==MouseButtons.Left&&RotateHit(e.Location)){
   initial=Angle(e.Location);baseAngle=pick.Rotation;rotating=true;drag=false;if(!testing)view.Capture=true;return;
  }
  if(e.Button==MouseButtons.Left&&HandleAt(e.Location)){
   startMouse=e.Location;origin=pick.Copy();if(!testing)view.Capture=true;drag=false;return;
  }
  var q=Local(e.Location);
  var o=TopAt(q);
  if(e.Button==MouseButtons.Left&&GroupHit(o,q,false))return;
  SelectItem(o);RememberSelection();if(o==null&&SelectStart(e,true))return;drag=o!=null&&e.Button==MouseButtons.Left;
  if(drag)offset=new Point(q.X-o.X,q.Y-o.Y);
 }
 void MoveObject(object sender,MouseEventArgs e){
  if(layoutMode&&run==null){if(e.Button==MouseButtons.Left)RectMove(e.Location);return;}
  if(groupOrigins!=null&&e.Button==MouseButtons.Left){DragGroup(Local(e.Location));return;}
  if(PanMove(e)||FreeMove(e)||PaintMove(e)||SelectMove(e))return;
  if(rotating&&pick!=null&&e.Button==MouseButtons.Left){
   pick.Rotation=((baseAngle+(int)Math.Round(Angle(e.Location)-initial))%360+360)%360;
   Sync();Changed();note.Text=Ui.T("    Rotation    ")+pick.Rotation+"°";return;
  }
  if(RotateHit(e.Location)){view.Cursor=Cursors.Hand;return;}
  if(origin!=null&&e.Button==MouseButtons.Left){ResizeObject(e.Location);return;}
  view.Cursor=HandleAt(e.Location)?(sx==sy?Cursors.SizeNWSE:Cursors.SizeNESW):Cursors.Default;
  if(!drag||pick==null||e.Button!=MouseButtons.Left||run!=null)return;
  var pt=Local(e.Location);int step=snap?20:1;
  pick.X=Math.Max(scene.InfiniteWorld?-8388608:0,Math.Min(scene.InfiniteWorld?8388608:W,(int)Math.Round((pt.X-offset.X)/(double)step)*step));
  pick.Y=Math.Max(scene.InfiniteWorld?-8388608:0,Math.Min(scene.InfiniteWorld?8388608:H,(int)Math.Round((pt.Y-offset.Y)/(double)step)*step));
  Sync();Message(pick.Name+"    •    X "+pick.X+"    Y "+pick.Y+Ui.T("    •    Layer ")+pick.Layer);Changed();
 }
 void Toggle(){
  ExitLayout();
  ActivatePanel('S');
  if(run==null&&inputs.Any(t=>t.Focused))Commit(Array.FindIndex(inputs,t=>t.Focused));
  brushInspector.Visible=false;ExitPaint();bool start=run==null;ClearControls();StopAudio();EndDrag();
  if(start){
   if(!Trust(scene))return;
   if(!testing){Message(BF("Starting the game…","Abrindo o jogo…"));bottom.Refresh();}
   try{EnterScene(scene);}catch(Exception e){if(testing)throw;StopScripts();chunks=null;run=null;pending=running=null;Dimensions();MessageBox.Show(this,Ui.T(e.GetBaseException().Message),Ui.T("C# • Startup error"));return;}
  }
  foreach(Control c in Controls)if(c!=top&&c!=bottom&&c!=view&&(!ports.ContainsKey('S')||c!=ports['S']))c.Enabled=!start;
  bar.Enabled=!start;foreach(var tool in detached.Values)tool.Enabled=!start;
  foreach(Control c in top.Controls)if(c!=test)c.Enabled=!start;
  ShowHistory();
  test.Text=start?Ui.T("■   Stop    Esc"):Ui.T("▶   Play    F5");
  view.CaptureNavigation=start;
  if(start){
   view.Focus();timer.Start();
  }else{timer.Stop();StopScripts();chunks=null;run=null;running=pending=null;ShowHistory();Dimensions();Message(Ui.T("Edit mode. The original scene was preserved."));}
  view.Invalidate();
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys key){
  if(run!=null&&(key&Keys.Alt)==0){
   var code=key&Keys.KeyCode;
   if(code==Keys.Space||code==Keys.Left||code==Keys.Right||code==Keys.Up||code==Keys.Down||code==Keys.Tab||code==Keys.Enter){
    PushKey(code);return true;
   }
  }
  return base.ProcessCmdKey(ref msg,key);
 }

 int Held(Keys a,Keys b){return keys.Contains(a)||keys.Contains(b)?1:0;}
 void Step(){if(!paused)StepOnce(false);}
 void StepOnce(bool single){
  if(result!=""||run==null)return;
  double elapsed=single?1.0/60:clock.Elapsed.TotalSeconds;
  lastElapsed=elapsed*1000;
  avgDt=avgDt==0?elapsed:.9*avgDt+.1*elapsed;frameNumber++;
  float dt=Math.Min(.05f,(float)elapsed);clock.Restart();
  long tickStart=System.Diagnostics.Stopwatch.GetTimestamp();
  try{
   if(pending==null)Motion(dt);
   lastLogic=1000.0*(System.Diagnostics.Stopwatch.GetTimestamp()-tickStart)/System.Diagnostics.Stopwatch.Frequency;
   if(pending!=null){Transition();return;}
  }catch(Exception e){if(testing)throw;Toggle();MessageBox.Show(this,Ui.T(e.Message),Ui.T("C# error"));if(bundle!=null)Close();return;}
  if(player!=null)foreach(var o in run.ToArray()){
   if(String.IsNullOrEmpty(o.LegacyRole))continue;
   if((o.Legacy("Pickup")||o.Legacy("Hazard"))&&Touch(player,o)){
    if(o.Sound>=0)Safe(()=>Play(o.Sound));
    if(o.Legacy("Hazard")){result="Game over   •   Esc to exit";break;}
    run.Remove(o);score++;completed++;
   }
  }
  if(result==""&&hud.AutomaticVictory&&total>0&&completed==total)result=hud.WinText??"You win!";
  view.Invalidate();
 }
 void HelpEditor(){FirstGame();}
 // The self check goes on after a failure, so one report shows everything.
 bool keepChecking;int checkFailures;
 void Check(Action step){
  if(!keepChecking){step();return;}
  try{step();}
  catch(Exception e){
   checkFailures++;Evidence("FAILED • "+e.GetBaseException().GetType().Name+" • "+e.GetBaseException().Message.Replace("\n"," ")+" • "+String.Join(" < ",(e.GetBaseException().StackTrace??"").Split('\n').Take(4).Select(l=>l.Trim())));
   try{run=null;pending=running=null;bundle=null;applyAnswer=null;built.Clear();ExitPaint();SetProject(Project.ClassicFixture(),null);}catch(Exception){}
  }
 }
 int Verify(string dir){
  Evidence("Graphics regression started");
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
  foreach(var size in new[]{new Size(1080,710),new Size(1620,980),new Size(1366,768)}){
   Size=size;Arrange();using(var shot=new Bitmap(Width,Height)){DrawToBitmap(shot,new Rectangle(Point.Empty,Size));shot.Save(Path.Combine(dir,"ui"+size.Width+".png"));}
  }
  Evidence("Completed rendering at 1080×710, 1620×980 and 1366×768");
  CheckLanguage(dir);
  CheckFolders(dir);CheckHierarchy();CheckCanvas(dir);CheckAnimator();CheckExtensions(dir);CheckExplorer(dir);CheckBrushes(dir);VerifyArea(dir);VerifyBrowser(dir);CheckDense(dir);
  var compiled=Build(p.Sources[0].Name,p.Sources[0].Text);
  Expect(compiled.GetField("Speed")!=null&&compiled.GetField("Turn")!=null,"Compile and inspect sailboat fields");
  pick.Components[0].Fields.Add(new Setting{Name="Speed",Value="321"});
  pick.Components[0].Fields.Clear();
  this.inputs[3].Text="123";Commit(3);if(pick.Width!=123)return 40;
  focus.PerformClick();if(dock.Visible)return 41;focus.PerformClick();if(!dock.Visible)return 42;
  foreach(var step in new Action[]{()=>VerifyCompiler(dir),VerifyWorldEdges,()=>VerifyBigWorld(dir),()=>VerifyNature(dir),()=>{if(OnWindows)VerifyReference(dir);else Evidence("SKIP • VerifyReference needs Windows");},()=>VerifyMeasurements(dir),()=>{if(OnWindows)VerifyTileSeams();else Evidence("SKIP • VerifyTileSeams needs Windows");},()=>VerifyGardens(dir),()=>VerifySpawning(dir),()=>VerifyRuntimeView(dir),()=>VerifyCompatibility(dir),()=>VerifyLevelTools(dir),()=>{if(OnWindows)VerifyCodeTools();else Evidence("SKIP • VerifyCodeTools needs Windows");},()=>VerifyTimeline(),()=>VerifyRoute(dir),()=>VerifyLinks(dir),()=>VerifyDebug(),()=>VerifyPhysics(dir),()=>VerifyActions(dir),()=>VerifyCameraPanel(dir),()=>VerifyAudio(),()=>VerifyCrystal(dir),()=>VerifyHistory(dir),()=>VerifyResources(dir),()=>VerifyCamera(dir),()=>VerifyAnimation(dir),()=>VerifyTiles(dir),()=>VerifyObjectContents(dir),()=>VerifyObjectTree(dir)})Check(step);
  if(checkFailures>0)return 77;
  int check5=VerifyFive(dir);if(check5!=0)return check5;
  Evidence("OK • @VERSION@ rotation, blocking, triggers, dimensions, transitions and two packaged games");
  SetProject(Project.ClassicFixture(),null);
  var oldFile=Path.Combine(Application.StartupPath,"legado.ely");
  if(File.Exists(oldFile)){
   var old=Project.Load(oldFile);
   if(old.Scenes.Count!=2||old.Scenes[0].Items.Any(o=>!string.IsNullOrEmpty(o.Script)))return 8;
  }
  foreach(int angle in new[]{0,37,90})foreach(int u in new[]{-1,1})foreach(int v in new[]{-1,1}){
   pick.X=340;pick.Y=250;pick.Rotation=angle;pick.Width=88;pick.Height=88;
   var fixedPoint=Corner(pick,-u,-v);var handle=ScreenPoint(Corner(pick,u,v));
   Down(view,new MouseEventArgs(MouseButtons.Left,1,handle.X,handle.Y,0));
   if(origin==null)return 9;
   double a=angle*Math.PI/180;
   int dx=(int)Math.Round(Zoom*(u*44*Math.Cos(a)-v*24*Math.Sin(a)));
   int dy=(int)Math.Round(Zoom*(u*44*Math.Sin(a)+v*24*Math.Cos(a)));
   MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,handle.X+dx,handle.Y+dy,0));
   EndDrag();
   var after=Corner(pick,-u,-v);
   if(Math.Abs(after.X-fixedPoint.X)>1||Math.Abs(after.Y-fixedPoint.Y)>1||Math.Abs(pick.Width-132)>1||Math.Abs(pick.Height-112)>1)return 10;
  }
  var shrink=ScreenPoint(Corner(pick,1,1));
  Down(view,new MouseEventArgs(MouseButtons.Left,1,shrink.X,shrink.Y,0));
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,shrink.X+15,shrink.Y-20,0));
  EndDrag();
  if(pick.Width>=120||pick.Height>=105)return 16;
  int width=pick.Width,height=pick.Height;
  int cs=VerifyScripts(dir,width,height);if(cs!=0)return cs;
  Evidence("OK • handles, folders, diagnostics and legacy C#");
  SetProject(Project.ClassicFixture(),null);
  string png=Path.Combine(dir,"test.png"),wav=Path.Combine(dir,"test.wav"),file=Path.Combine(dir,"test.ely");
  File.WriteAllBytes(png,p.Assets[2].Data);File.WriteAllBytes(wav,p.Assets[5].Data);
  ImportFile(png);Insert();pick.Layer=9;
  Down(view,new MouseEventArgs(MouseButtons.Left,1,view.Width/2,view.Height/2,0));
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,view.Width/2+45,view.Height/2,0));
  if(pick.X<=480)return 7;
  drag=false;pick.X=333;pick.Layer=7;ImportFile(wav);sound.SelectedIndex=2;
  if(pick.Sound!=7)return 1;
  p.Scenes.Add(new Scene{Name="Another scene"});p.Active=1;p.Place(6,30,50,60,60,1,"Player");
  p.Save(file);p.Save(file);File.Delete(png);File.Delete(wav);
  SetProject(Project.Load(file),file);
  if(p.Active!=1||p.Assets[6].Image.Width!=128||!p.Assets[7].Audio)return 2;
  using(var check=new SoundPlayer(new MemoryStream(p.Assets[7].Data)))check.Load();
  scenes.SelectedIndex=0;
  if(pick.X!=333||pick.Layer!=7||pick.Sound!=7)return 3;
  using(var bmp=new Bitmap(view.Width,view.Height))using(var g=Graphics.FromImage(bmp)){
   Draw(g);if(bmp.GetPixel(view.Width/2,view.Height/2).ToArgb()==ink.ToArgb())return 4;
  }
  scenes.SelectedIndex=1;Toggle();keys.Add(Keys.D);Step();if(player.X!=34)return 5;
  Toggle();if(scene.Items[0].X!=30)return 6;
  Evidence("OK • image and audio import, reopening without original files and simulation isolation");
  return 0;
 }
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();KeepAnswering();
  try{
   testing=args.Length>0&&(args[0]=="--check"||args[0]=="--orchard"||args[0]=="--layout"||args[0]=="--browser-test"||args[0]=="--object-contents-test"||args[0]=="--objects-test"||args[0]=="--brush-lab"||args[0]=="--grove"||args[0]=="--gpu"||args[0]=="--test"||args[0]=="--measure"||args[0]=="--stability"||args[0]=="--filters"||args[0]=="--workshop"||args[0]=="--crossings"||args[0]=="--jumps");
   if(testing)evidenceDir=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,Guid.NewGuid().ToString("N"))).FullName;
   if(!testing)Ui.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","editor-language.txt"));
   using(var s=new Studio()){
    if(testing){
     if(args[0]=="--check")s.keepChecking=true;
     if(args[0]=="--orchard")return s.GroveSample(evidenceDir,true,false,true);
     if(args[0]=="--layout")return s.GroveSample(evidenceDir,false,true);
     if(args[0]=="--browser-test")return s.BrowserProbe(evidenceDir);
     if(args[0]=="--objects-test"){int code=s.ObjectTreeProbe(evidenceDir);Evidence("End • code "+code);return code;}
     if(args[0]=="--object-contents-test")return s.ObjectContentsProbe(evidenceDir);
     if(args[0]=="--brush-lab")return s.GroveSample(evidenceDir,true);
     if(args[0]=="--grove")return s.GroveSample(evidenceDir);
     if(args[0]=="--gpu")return s.CheckGpu(evidenceDir);
     int status=(args[0]=="--crossings"||args[0]=="--jumps")?s.ShipLab(evidenceDir,args.Length==2?Math.Max(1,Math.Min(4096,int.Parse(args[1]))):1,args[0]=="--jumps"):args[0]=="--workshop"?s.WorkshopTest(evidenceDir,args.Length==2?Math.Max(1,Math.Min(1000,int.Parse(args[1]))):1):args[0]=="--filters"?s.MeasureScale(evidenceDir):args[0]=="--stability"?s.Endurance(evidenceDir,args.Length==2?Math.Max(1,Math.Min(10000,int.Parse(args[1]))):1):args[0]=="--measure"?s.MeasureScenes(evidenceDir):s.Verify(evidenceDir);
     Evidence("End • code "+status);
     return status;
    }
    if(args.Length==1&&args[0]=="--capture")s.Shown+=(sender,ev)=>s.BeginInvoke(new Action(()=>{
     using(var shot=new Bitmap(s.Width,s.Height)){s.DrawToBitmap(shot,new Rectangle(Point.Empty,s.Size));shot.Save(Path.Combine(Environment.CurrentDirectory,"Asteria-@VERSION@-Crystal.png"));}
    }));
    if(args.Length==1&&String.Equals(Path.GetExtension(args[0]),".ely",StringComparison.OrdinalIgnoreCase))
     s.OpenArgument(args[0]);
    SweepOld();if(args.Length==0&&!s.StartHub())return 0;
    Application.Run(s);
   }
   return 0;
  }catch(Exception e){if(testing){Evidence("ERROR • "+e);File.WriteAllText("error.txt",e.ToString());}else MessageBox.Show(e.Message);return 99;}
 }
}







































