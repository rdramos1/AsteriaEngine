using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

public class ControlAction {
 public string Name;
 public int Primary,Alternate;
 public ControlAction(){}
 public ControlAction(string name,Keys a,Keys b=Keys.None){Name=name;Primary=(int)a;Alternate=(int)b;}
 public ControlAction Copy(){return (ControlAction)MemberwiseClone();}
 public static ControlAction[] Defaults(){
  return new[]{
   new ControlAction("Esquerda",Keys.A,Keys.Left),new ControlAction("Direita",Keys.D,Keys.Right),
   new ControlAction("Cima",Keys.W,Keys.Up),new ControlAction("Baixo",Keys.S,Keys.Down),
   new ControlAction("Girar",Keys.Space),new ControlAction("Pular",Keys.Space,Keys.Z),
   new ControlAction("Interagir",Keys.E,Keys.Enter),new ControlAction("Principal",Keys.LButton,Keys.X),
   new ControlAction("Secundária",Keys.RButton,Keys.C)
  };
 }
 public static string Label(int key){
  switch((Keys)key){
   case Keys.None:return "—";
   case Keys.LButton:return "Mouse esquerdo";
   case Keys.RButton:return "Mouse direito";
   case Keys.MButton:return "Mouse central";
   case Keys.XButton1:return "Mouse 4";
   case Keys.XButton2:return "Mouse 5";
   case Keys.Left:return "←";
   case Keys.Right:return "→";
   case Keys.Up:return "↑";
   case Keys.Down:return "↓";
   case Keys.Space:return "Espaço";
   case Keys.ShiftKey:return "Shift";
   case Keys.ControlKey:return "Ctrl";
   case Keys.Return:return "Enter";
   default:return ((Keys)key).ToString();
  }
 }
 public override string ToString(){return Name+"    •    "+Label(Primary)+(Alternate!=0?"    /    "+Label(Alternate):"");}
 internal static bool Allowed(int code){
  if(code<0||code>255||!Enum.IsDefined(typeof(Keys),code))return false;
  return !new[]{Keys.Escape,Keys.F5,Keys.F6,Keys.F7,Keys.F8,Keys.LWin,Keys.RWin,Keys.Menu}.Contains((Keys)code);
 }
}
public partial class Project {
 public ControlAction[] Actions=ControlAction.Defaults();
 partial void ValidateGameSettings(){
  if(Actions==null||Actions.Length>256)throw new InvalidDataException("Mapa de controles inválido.");
  var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var a in Actions)if(a==null||String.IsNullOrWhiteSpace(a.Name)||!used.Add(a.Name)||!ControlAction.Allowed(a.Primary)||!ControlAction.Allowed(a.Alternate))
   throw new InvalidDataException("Ação repetida, vazia ou com tecla reservada.");
  ValidatePhysics();
 }
 partial void ValidatePhysics();
}

namespace Asteria {
 public sealed class InputFrame {
  sealed class State {
   internal ControlAction Binding;
   internal bool Was,Down,Pressed,Released;
   internal float HoldTime;
  }
  readonly Dictionary<string,State> actions=new Dictionary<string,State>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<Keys> taps=new HashSet<Keys>();
  readonly HashSet<Keys> raw=new HashSet<Keys>();
  public PointF Pointer{get;internal set;}
  public bool PointerInside{get;internal set;}
  public float Wheel{get;private set;}
  internal float PendingWheel;
  internal void Bind(IEnumerable<ControlAction> definitions){
   actions.Clear();
   foreach(var a in definitions)actions.Add(a.Name,new State{Binding=a.Copy()});
   Reset();
  }
  internal void Reset(){
   taps.Clear();raw.Clear();Wheel=PendingWheel=0;
   foreach(var value in actions.Values){
    value.Down=value.Pressed=value.Released=value.Was=false;
    value.HoldTime=0;
   }
  }
  internal void NewPress(Keys key){if(key!=Keys.None)taps.Add(key);}
  internal void Capture(HashSet<Keys> keys,float dt){
   raw.Clear();raw.UnionWith(keys);
   foreach(var state in actions.Values){
    var a=(Keys)state.Binding.Primary;var b=(Keys)state.Binding.Alternate;
    state.Was=state.Down;
    state.Down=(a!=Keys.None&&keys.Contains(a))||(b!=Keys.None&&keys.Contains(b));
    bool tapped=taps.Contains(a)||taps.Contains(b);
    state.Pressed=!state.Was&&(state.Down||tapped);
    state.Released=(state.Was||tapped)&&!state.Down;
    state.HoldTime=state.Down?state.HoldTime+Math.Max(0,dt):0;
   }
   taps.Clear();Wheel=PendingWheel;PendingWheel=0;
  }
  public bool Has(string action){return action!=null&&actions.ContainsKey(action);}
  public bool Key(Keys key){return raw.Contains(key);}
  public bool Held(string action){State s;return action!=null&&actions.TryGetValue(action,out s)&&s.Down;}
  public bool Pressed(string action){State s;return action!=null&&actions.TryGetValue(action,out s)&&s.Pressed;}
  public bool Released(string action){State s;return action!=null&&actions.TryGetValue(action,out s)&&s.Released;}
  public float HeldSeconds(string action){State s;return action!=null&&actions.TryGetValue(action,out s)?s.HoldTime:0;}
  public int Axis(string negative,string positive){return (Held(positive)?1:0)-(Held(negative)?1:0);}
 }
}
partial class Studio {
 readonly Asteria.InputFrame input=new Asteria.InputFrame();
 Point pointer;
 static Keys MouseKey(MouseButtons b){
  switch(b){
   case MouseButtons.Left:return Keys.LButton;
   case MouseButtons.Right:return Keys.RButton;
   case MouseButtons.Middle:return Keys.MButton;
   case MouseButtons.XButton1:return Keys.XButton1;
   case MouseButtons.XButton2:return Keys.XButton2;
   default:return Keys.None;
  }
 }
 void ClearControls(){keys.Clear();input.Reset();}
 void PushKey(Keys key){
  if(key!=Keys.None&&keys.Add(key))input.NewPress(key);
 }
 void SetupActions(){
  view.MouseDown+=(s,e)=>{
   if(run==null)return;
   pointer=e.Location;view.Focus();if(!testing)view.Capture=true;PushKey(MouseKey(e.Button));
  };
  view.MouseUp+=(s,e)=>{
   if(run==null)return;
   pointer=e.Location;keys.Remove(MouseKey(e.Button));view.Capture=false;
  };
  view.MouseMove+=(s,e)=>pointer=e.Location;
  view.MouseWheel+=(s,e)=>{if(run!=null)input.PendingWheel+=e.Delta/120f;};
 }
 void SampleControls(float dt){
  var projection=Viewport();
  input.Pointer=projection.World(pointer);
  input.PointerInside=view.ClientRectangle.Contains(pointer)&&projection.Clip.Contains(input.Pointer);
  input.Capture(keys,dt);
 }
 void ActionDialog(){
  var draft=p.Actions.Select(a=>a.Copy()).ToList();
  using(var f=Config("Controles por ação",511)){
   f.ClientSize=new Size(744,511);f.KeyPreview=true;
   Title(f,"Ações do projeto",16,10,260).ForeColor=mint;
   var list=Put(f,new ListBox{IntegralHeight=false,BorderStyle=BorderStyle.None,HorizontalScrollbar=true},16,48,332,340);list.BackColor=ink;
   Title(f,"Nome usado em Input",370,10,345).ForeColor=mint;
   var name=Put(f,new TextBox(),370,48,353,30);name.BackColor=ink;
   var primary=Btn(f,"",369,113,272,()=>{});
   var alt=Btn(f,"",369,170,272,()=>{});
   Title(f,"Principal",369,83,270);
   Title(f,"Alternativa",369,142,270);
   var prompt=Put(f,new Label{TextAlign=ContentAlignment.MiddleCenter},370,218,353,76);prompt.BackColor=ink;prompt.ForeColor=mint;
   var conflicts=Put(f,new Label(),370,305,353,88);conflicts.ForeColor=dim;
   int capture=0;
   bool busyList=false;
   Func<ControlAction> currentAction=()=>list.SelectedItem as ControlAction;
   Action update=()=>{
    var action=currentAction();
    name.Enabled=primary.Enabled=alt.Enabled=action!=null;
    name.Text=action==null?"":action.Name;
    primary.Text=action==null?"—":ControlAction.Label(action.Primary);
    alt.Text=action==null?"—":ControlAction.Label(action.Alternate);
    prompt.Text="Clique numa ligação e pressione uma tecla.\nPara o mouse, clique nesta área. Esc cancela.";
    conflicts.Text="";
    if(action!=null){
     var others=draft.Where(a=>a!=action&&new[]{a.Primary,a.Alternate}.Any(k=>k!=0&&(k==action.Primary||k==action.Alternate)));
     conflicts.Text=others.Any()?"Compartilhada com "+String.Join(", ",others.Select(a=>a.Name)):"Duas ligações opcionais por ação. F5 a F8 e Esc ficam reservadas ao editor.";
    }
   };
   Action<int> refresh=i=>{
    capture=0;busyList=true;list.Items.Clear();foreach(var a in draft)list.Items.Add(a);
    if(draft.Count>0)list.SelectedIndex=Math.Min(draft.Count-1,Math.Max(0,i));busyList=false;update();
   };
   list.SelectedIndexChanged+=(s,e)=>{if(!busyList){capture=0;update();}};
   name.TextChanged+=(s,e)=>{if(currentAction()!=null)currentAction().Name=name.Text;};
   name.Leave+=(s,e)=>{if(list.SelectedIndex>=0)refresh(list.SelectedIndex);};
   Action<int> start=which=>{
    capture=which;prompt.Text="Aguardando entrada…\nEsc cancela.";f.ActiveControl=null;
   };
   Action<int> set=value=>{
    if(capture==0||currentAction()==null)return;
    if(!ControlAction.Allowed(value)){prompt.Text="Tecla reservada. Escolha outra.";return;}
    if(capture==1)currentAction().Primary=value;else currentAction().Alternate=value;
    refresh(list.SelectedIndex);
   };
   ((CaptureForm)f).Navigation=key=>{
    if(capture==0)return false;
    set((int)(key&Keys.KeyCode));return true;
   };
   primary.Click+=(s,e)=>start(1);alt.Click+=(s,e)=>start(2);
   f.KeyDown+=(s,e)=>{
    if(capture==0)return;
    e.SuppressKeyPress=true;
    if(e.KeyCode==Keys.Escape){refresh(list.SelectedIndex);return;}
    set((int)e.KeyCode);
   };
   prompt.MouseDown+=(s,e)=>set((int)MouseKey(e.Button));
   Btn(f,"Limpar",647,113,76,()=>{capture=1;set(0);});
   Btn(f,"Limpar",647,170,76,()=>{capture=2;set(0);});
   Btn(f,"+ Nova ação",16,402,152,()=>{
    int n=draft.Count+1;while(draft.Any(a=>a.Name=="Ação "+n))n++;
    draft.Add(new ControlAction("Ação "+n,Keys.None));refresh(draft.Count-1);name.Focus();name.SelectAll();
   });
   Btn(f,"Remover",176,402,172,()=>{int i=list.SelectedIndex;if(i>=0){draft.RemoveAt(i);refresh(i);}});
   Btn(f,"Restaurar padrão",369,402,172,()=>{draft=ControlAction.Defaults().ToList();refresh(0);});
   Btn(f,"Cancelar",431,460,136,()=>f.Close());
   Btn(f,"Aplicar",576,460,147,()=>{
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(draft.Count>256||draft.Any(a=>String.IsNullOrWhiteSpace(a.Name)||!names.Add(a.Name.Trim())))
     throw new InvalidOperationException("Use até 256 nomes distintos e não vazios.");
    foreach(var a in draft)a.Name=a.Name.Trim();
    p.Actions=draft.ToArray();Changed();f.Close();
   },true);
   refresh(0);f.ShowDialog(this);
  }
 }
 void VerifyActions(string dir){
  using(var nav=new CaptureForm()){
   Keys observed=Keys.None;nav.Navigation=k=>{observed=k;return true;};
   Expect(nav.Probe(Keys.Tab)&&observed==Keys.Tab&&nav.Probe(Keys.Down)&&observed==Keys.Down&&!nav.Probe(Keys.F4|Keys.Alt),"Captura de Tab e setas não consome Alt+F4");
  }
  var frame=new Asteria.InputFrame();frame.Bind(ControlAction.Defaults());
  var state=new HashSet<Keys>{Keys.D};
  frame.Capture(state,.1f);
  Expect(frame.Held("direita")&&frame.Pressed("Direita")&&frame.Axis("Esquerda","Direita")==1,"Ações por nome e eixo com ligação principal");
  state.Add(Keys.Right);state.Remove(Keys.D);frame.Capture(state,.1f);
  Expect(frame.Held("Direita")&&!frame.Pressed("Direita")&&frame.HeldSeconds("Direita")>.19f,"Alternativa não duplica evento de pressionamento");
  state.Add(Keys.Left);frame.Capture(state,.04f);
  Expect(frame.Axis("Esquerda","Direita")==0,"Direções opostas anulam deslocamento");
  state.Clear();frame.Capture(state,.01f);
  Expect(frame.Released("Direita")&&frame.Released("Esquerda"),"Evento de soltura");
  frame.NewPress(Keys.LButton);frame.PendingWheel=2;frame.Capture(state,.016f);
  Expect(frame.Pressed("Principal")&&frame.Released("Principal")&&!frame.Held("Principal")&&frame.Wheel==2,"Clique curto no intervalo de dois quadros não é perdido");
  frame.Capture(state,.016f);
  Expect(!frame.Pressed("Principal")&&frame.Wheel==0,"Eventos transitórios não se repetem");
  var sample=Project.Example();sample.Actions.First(a=>a.Name=="Direita").Primary=(int)Keys.K;
  var temp=Path.Combine(dir,"acoes.ely");sample.Save(temp);
  var copy=Project.Load(temp);sample.Release();
  Expect(copy.Actions.Count(a=>a.Name=="Direita")==1&&copy.Actions.First(a=>a.Name=="Direita").Primary==(int)Keys.K,"Remapeamento no XML sem duplicação de padrões");
  // O código deste teste foi criado localmente e conferido antes da execução.
  if(copy.Sources.Any(s=>s.Text.Replace("\r","")!=Project.ExampleSourceForTest(s.Name).Replace("\r","")))throw new Exception("O exemplo do teste foi alterado.");
  SetProject(copy,null);
  EnterScene(scene);int x=player.X;
  PushKey(Keys.D);Motion(.02f);Expect(player.X==x,"Tecla anterior deixa de comandar o script");
  ClearControls();PushKey(Keys.K);Motion(.02f);
  Expect(player.X>x&&input.Held("Direita"),"Controle remapeado move barco pelo C#");
  ClearControls();Expect(!input.Held("Direita"),"Perda de foco limpa entrada");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}


internal sealed class CaptureForm:Form{
 internal Func<Keys,bool> Navigation;
 internal bool Probe(Keys data){
  if(Navigation==null||(data&Keys.Alt)!=0)return false;
  switch(data&Keys.KeyCode){
   case Keys.Tab:case Keys.Enter:case Keys.Up:case Keys.Down:case Keys.Left:case Keys.Right:case Keys.Space:
    return Navigation(data);
  }
  return false;
 }
 protected override bool ProcessCmdKey(ref Message m,Keys data){
  return Probe(data)||base.ProcessCmdKey(ref m,data);
 }
}

