using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
namespace Asteria {
 public sealed class SceneEvent {
  public string Name{get;internal set;}
  public Item Sender{get;internal set;}
  public int Value{get;internal set;}
  public string Text{get;internal set;}
 }
 public abstract partial class Behaviour {
  internal Action<SceneEvent> send;
  public void Emit(string name,int value=0,string text=""){
   if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Evento sem nome.");
   send(new SceneEvent{Name=name,Sender=Self,Value=value,Text=text});
  }
  public virtual void OnEvent(SceneEvent message){}
  public Action<string> PauseEditor{get;internal set;}
 }
}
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
  b.Log=msg=>TraceGame(b.Self.Nome+" / "+b.GetType().Name+"  •  "+msg);
  b.send=m=>{
   if(signals.Count>=1024)throw new InvalidOperationException("Fila de eventos cheia em "+m.Name);
   signals.Enqueue(m);
  };
  b.PauseEditor=reason=>{if(bundle==null){showStats=true;SetPause(true);b.Log(reason);}};
 }
 void DispatchEvents(){
  eventCount=0;
  while(signals.Count!=0){
   var message=signals.Dequeue();
   if(++eventCount>1024)throw new InvalidOperationException("Mais de 1024 eventos no quadro. Verifique ciclos em "+message.Name);
   foreach(var component in live){
    if(!physics.ContainsKey(component.Self)||removed.Contains(component.Self))continue;
    try{component.OnEvent(message);}
    catch(Exception ex){throw new Exception(component.Self.Nome+" / "+component.GetType().Name+".OnEvent("+message.Name+") — "+ex.Message);}
   }
  }
 }
 void SetPause(bool value){
  paused=mixer.Paused=value;clock.Restart();
  Message(value?"Pausa    •    F6 continuar    •    F7 avançar quadro    •    F8 métricas    •    F9 console    •    F10 objetos":"Simulação em andamento    •    F6 pausa");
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
   using(var f=Config("Console de execução",410)){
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
 void PaintMeasured(Graphics g){
  if(run==null){Draw(g);return;}
  long start=Stopwatch.GetTimestamp();Draw(g);
  lastPaint=1000.0*(Stopwatch.GetTimestamp()-start)/Stopwatch.Frequency;
  ProfileFrame();if(!paused&&!showStats)return;
  var state=g.Save();g.ResetTransform();g.ResetClip();
  string info=(paused?"PAUSA    F6 continuar    F7 passo":"TESTE    F6 pausa    F9 console")+"     #"+frameNumber;
  if(showStats)info+=string.Format("\n{0:0.0} fps   •   lógica {1:0.00} ms   •   desenho {2:0.00} ms\n{3} objetos   •   {4} scripts   •   {5} eventos\n{6} pares testados   •   {7} contatos",avgDt>0?1/avgDt:0,lastLogic,lastPaint,run.Count,live.Count,eventCount,physicsChecks,physicsContacts);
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
  var a=new Source{Name="Sinal.cs",Text=@"using Asteria;
public class Sinal:Behaviour {
 public override void Start(){Emit(""inicio"",7,""azul"");}
 public override void Update(float dt){Move(1,0);}
 public override void OnEvent(SceneEvent e){if(e.Name==""ok"")PauseEditor(""recebido"");}
}"};
  var b=new Source{Name="Receptor.cs",Text=@"using Asteria;
public class Receptor:Behaviour {
 public override void OnEvent(SceneEvent e){
  if(e.Name==""inicio"" && e.Text==""azul"" && e.Sender!=Self){AddScore(e.Value); Emit(""ok"");}
  if(e.Name==""loop"")Emit(""loop"");
 }
}"};
  sender.Components.Add(new Link{Id=a.Id});listener.Components.Add(new Link{Id=b.Id});
  project.Sources.Add(a);project.Sources.Add(b);SetProject(project,null);
  EnterScene(scene);StepOnce(true);
  Expect(score==7&&paused&&mixer.Paused&&eventCount==2&&consoleLines.Last().Contains("recebido"),"C# entre objetos, resposta em fila e pausa pelo script");
  Step();Expect(run[0].X==61&&frameNumber==1,"Pausa congela simulação");
  DebugKey(Keys.F7);Expect(run[0].X==62&&paused&&frameNumber==2&&score==7,"F7 avança exatamente um quadro");
  using(var bmp=new Bitmap(640,360))using(var g=Graphics.FromImage(bmp))PaintMeasured(g);
  Expect(lastPaint>0&&avgDt>0&&lastLogic>0,"Medições reais de desenho, lógica e intervalo");
  DebugKey(Keys.F6);Expect(!paused&&!mixer.Paused,"F6 retoma simulação e mixer");
  live[0].Emit("loop");bool blocked=false;
  try{DispatchEvents();}catch(InvalidOperationException e){blocked=e.Message.Contains("1024")&&e.Message.Contains("loop");}
  Expect(blocked,"Ciclo de eventos interrompido com nome do evento");
  showStats=false;Toggle();SetProject(Project.ClassicFixture(),null);
 }
}



