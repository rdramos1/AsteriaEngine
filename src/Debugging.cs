using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.IO;
using System.Linq;
partial class Studio {
 readonly Queue<Asteria.SceneEvent> signals=new Queue<Asteria.SceneEvent>();
 readonly Queue<string> consoleLines=new Queue<string>();
 bool paused,showStats;
 int frameNumber,eventCount;
 double lastLogic,lastPaint,avgDt;
 void TraceGame(string text){
  if(text.Length>240)text=text.Substring(0,240)+"…";
  if(consoleLines.Count==200)consoleLines.Dequeue();
  consoleLines.Enqueue("["+frameNumber+"] "+text);Message(text);
 }
 void ResetDebugger(){
  NewProfile();paused=mixer.Paused=false;signals.Clear();consoleLines.Clear();
  frameNumber=eventCount=0;avgDt=lastPaint=lastLogic=0;
 }
 void ConfigureDebug(Asteria.Behaviour b){
  b.Log=msg=>TraceGame(b.Self.Name+" / "+b.GetType().Name+"  •  "+msg);
  b.send=m=>{
   if(signals.Count>=1024)throw new InvalidOperationException(Ui.T("Event queue full in ")+m.Name);
   signals.Enqueue(m);
  };
  b.PauseEditor=reason=>{if(bundle==null){showStats=true;SetPause(true);b.Log(reason);}};
 }
 void DispatchEvents(){
  eventCount=0;
  while(signals.Count!=0){
   var message=signals.Dequeue();
   if(++eventCount>1024)throw new InvalidOperationException(Ui.T("Over 1024 events per frame. Check for loops in ")+message.Name);
   foreach(var component in live.Events){
    if(!physics.ContainsKey(component.Self)||removed.Contains(component.Self))continue;
    try{component.OnEvent(message);}
    catch(Exception ex){throw new Exception(component.Self.Name+" / "+component.GetType().Name+".OnEvent("+message.Name+") — "+ex.Message);}
   }
  }
 }
 void SetPause(bool value){
  paused=mixer.Paused=value;clock.Restart();
  Message(value?Ui.T("Paused    •    F6 resume    •    F7 step    •    F8 metrics    •    F9 console    •    F10 objects"):Ui.T("Playing    •    F6 pause"));
  view.Invalidate();
 }
 bool DebugKey(Keys key){
  if(run==null||bundle!=null)return false;
  if(key==Keys.F6){SetPause(!paused);return true;}
  if(key==Keys.F7){SetPause(true);StepOnce(true);return true;}
  if(key==Keys.F8){showStats=!showStats;view.Invalidate();return true;}
  if(DebugBinding(key,Keys.F10)){InspectRuntime();return true;}
  if(DebugBinding(key,Keys.F9)){
   bool old=paused;SetPause(true);
   using(var f=Config(Ui.T("Runtime console"),410)){
    f.Width=700;f.MaximizeBox=true;f.FormBorderStyle=FormBorderStyle.Sizable;
    var output=new TextBox{Multiline=true,ReadOnly=true,Dock=DockStyle.Fill,ScrollBars=ScrollBars.Both,WordWrap=false,BackColor=ink,ForeColor=Color.White,
     Text=string.Join(Environment.NewLine,consoleLines)};
    f.Controls.Add(output);f.Shown+=(s,e)=>{output.SelectionStart=output.TextLength;output.ScrollToCaret();};
    f.ShowDialog(this);
   }
   ClearControls();SetPause(old);return true;
  }
  return false;
 }
 // Anything that makes the editor wait is written to a small local file, so a slow computer can be understood later.
 static readonly object slowGate=new object();readonly List<string> slowParts=new List<string>();int slowDepth;
 void Timed(string what,Action work){
  if(testing){work();return;}
  long start=Stopwatch.GetTimestamp();slowDepth++;
  try{work();}finally{
   slowDepth--;double ms=1000.0*(Stopwatch.GetTimestamp()-start)/Stopwatch.Frequency;
   if(slowDepth>0){if(ms>=15)slowParts.Add(what+" "+ms.ToString("0"));}
   else{
    if(ms>=120){
     string line=DateTime.Now.ToString("MM-dd HH:mm:ss")+"  "+what+" "+ms.ToString("0")+" ms  ("+String.Join(", ",slowParts)+")  build "+EditorBuild+"  zoom "+Zoom.ToString("0.###")+"  view "+view.Width+"x"+view.Height+"  objects "+scene.Items.Count+"  tiles "+scene.Maps.Sum(m=>m.Cells.Count)+"  selected "+groupItems.Count+"  cores "+Environment.ProcessorCount+"\r\n";
     System.Threading.ThreadPool.QueueUserWorkItem(delegate{try{lock(slowGate){string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","slow.txt");if(File.Exists(file)&&new FileInfo(file).Length>60000)File.Delete(file);File.AppendAllText(file,line);}}catch(IOException){}catch(UnauthorizedAccessException){}});
    }
    slowParts.Clear();
   }
  }
 }
 void PaintMeasured(Graphics g){
  if(run==null){drawing.Busy=drag||rotating||origin!=null||freeStroke||stroking||panning||groupOrigins!=null;Timed("draw",()=>Draw(g));return;}
  long start=Stopwatch.GetTimestamp();Draw(g);
  lastPaint=1000.0*(Stopwatch.GetTimestamp()-start)/Stopwatch.Frequency;
  ProfileFrame();if(!paused&&!showStats)return;
  var state=g.Save();g.ResetTransform();g.ResetClip();
  string info=(paused?Ui.T("PAUSED    F6 resume    F7 step"):Ui.T("PLAY    F6 pause    F9 console"))+"     #"+frameNumber;
  if(showStats)info+=string.Format(Ui.T("\n{0:0.0} fps   •   logic {1:0.00} ms   •   draw {2:0.00} ms\n{3} objects   •   {4} scripts   •   {5} events\n{6} pairs tested   •   {7} contacts"),avgDt>0?1/avgDt:0,lastLogic,lastPaint,run.Count,live.Count,eventCount,physicsChecks,physicsContacts);
  if(showStats){
   info+="\n"+drawing.Backend.Split('/')[0]+"  •  "+drawing.Candidates+BF(" candidates"," candidatos")+"  •  "+drawnCount+BF(" drawn"," desenhados");
   var target=gameCamera==null?null:gameCamera.Target;
   if(target!=null){
    info+="\n"+target.Name+"  X "+target.X+"  Y "+target.Y;
    foreach(var hit in priorHits.Keys){
     if(hit.Trigger||hit.A!=target&&hit.B!=target)continue;
     var other=hit.A==target?hit.B:hit.A;
     info+="\n"+BF("Contact: ","Contato: ")+(other!=null?other.Name+" @ "+other.X+", "+other.Y+"   L"+other.Layer:
      hit.Plane!=null?hit.Plane.Name+" ["+hit.X+", "+hit.Y+"]   L"+hit.Plane.Number:BF("Scene boundary","Limite da cena"));
     break;
    }
   }
  }
  if(showStats&&consoleLines.Count!=0)info+="\n"+consoleLines.Last();
  int width=Math.Min(view.ClientSize.Width-20,400);
  if(width>0){
   var box=new Rectangle(10,59,width,(int)Math.Ceiling(g.MeasureString(info,Font,width-16>0?width-16:1).Height)+16);
   using(var fill=new SolidBrush(Color.FromArgb(228,18,23,32)))g.FillRectangle(fill,box);
   box.Inflate(-8,-8);g.DrawString(info,Font,Brushes.White,box);
   if(showStats&&view.ClientSize.Height>=box.Bottom+111)DrawGraph(g,new Rectangle(10,box.Bottom+8,width,92));
  }
  g.Restore(state);
 }
}
partial class Studio {
 void VerifyDebug(){
  var project=Project.ClassicFixture();project.Scenes[0].Items.Clear();project.Sources.Clear();
  var sender=project.Place(0,60,60,26,26,0,null);
  var listener=project.Place(0,120,60,26,26,0,null);
  var a=new Source{Name="Signal.cs",Text=@"using Asteria;
public class Signal:Behaviour {
 public override void Start(){Emit(""start"",7,""blue"");}
 public override void Update(float dt){Move(1,0);}
 public override void OnEvent(SceneEvent e){if(e.Name==""ok"")PauseEditor(""received"");}
}"};
  var b=new Source{Name="Receiver.cs",Text=@"using Asteria;
public class Receiver:Behaviour {
 public override void OnEvent(SceneEvent e){
  if(e.Name==""start"" && e.Text==""blue"" && e.Sender!=Self){AddScore(e.Value); Emit(""ok"");}
  if(e.Name==""loop"")Emit(""loop"");
 }
}"};
  sender.Components.Add(new Link{Id=a.Id});listener.Components.Add(new Link{Id=b.Id});
  project.Sources.Add(a);project.Sources.Add(b);SetProject(project,null);
  EnterScene(scene);StepOnce(true);
  Expect(score==7&&paused&&mixer.Paused&&eventCount==2&&consoleLines.Last().Contains("received"),"Queued C# events and scripted pause");
  Step();Expect(run[0].X==61&&frameNumber==1,"Pause freezes simulation");
  DebugKey(Keys.F7);Expect(run[0].X==62&&paused&&frameNumber==2&&score==7,"F7 advances exactly one frame");
  using(var bmp=new Bitmap(640,360))using(var g=Graphics.FromImage(bmp))PaintMeasured(g);
  Expect(lastPaint>0&&avgDt>0&&lastLogic>0,"Real draw, logic and interval samples");
  DebugKey(Keys.F6);Expect(!paused&&!mixer.Paused,"F6 resumes simulation and mixer");
  live[0].Emit("loop");bool blocked=false;
  try{DispatchEvents();}catch(InvalidOperationException e){blocked=e.Message.Contains("1024")&&e.Message.Contains("loop");}
  Expect(blocked,"Event loop interrupted with event name");
  showStats=false;Toggle();SetProject(Project.ClassicFixture(),null);
 }
}
