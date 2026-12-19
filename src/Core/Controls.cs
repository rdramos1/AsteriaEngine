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
   new ControlAction("Left",Keys.A,Keys.Left),new ControlAction("Right",Keys.D,Keys.Right),
   new ControlAction("Up",Keys.W,Keys.Up),new ControlAction("Down",Keys.S,Keys.Down),
   new ControlAction("Turn",Keys.Space),new ControlAction("Jump",Keys.Space,Keys.Z),
   new ControlAction("Interact",Keys.E,Keys.Enter),new ControlAction("Primary",Keys.LButton,Keys.X),
   new ControlAction("Secondary",Keys.RButton,Keys.C)
  };
 }
 public static string Label(int key){
  switch((Keys)key){
   case Keys.None:return "—";
   case Keys.LButton:return "Left mouse";
   case Keys.RButton:return "Right mouse";
   case Keys.MButton:return "Middle mouse";
   case Keys.XButton1:return "Mouse 4";
   case Keys.XButton2:return "Mouse 5";
   case Keys.Left:return "←";
   case Keys.Right:return "→";
   case Keys.Up:return "↑";
   case Keys.Down:return "↓";
   case Keys.Space:return "Space";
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
  if(Actions==null||Actions.Length>256)throw new InvalidDataException("Invalid control map.");
  var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var a in Actions)if(a==null||String.IsNullOrWhiteSpace(a.Name)||!used.Add(a.Name)||!ControlAction.Allowed(a.Primary)||!ControlAction.Allowed(a.Alternate))
   throw new InvalidDataException("Duplicate, empty or reserved action binding.");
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
  static readonly string[] aliases={"Esquerda","Direita","Cima","Baixo","Girar","Pular","Interagir","Principal","Secundária"};
  static readonly string[] canonical={"Left","Right","Up","Down","Turn","Jump","Interact","Primary","Secondary"};
  string Resolve(string action){
   if(actions.ContainsKey(action))return action;
   for(int i=0;i<aliases.Length;i++){
    if(String.Equals(action,aliases[i],StringComparison.OrdinalIgnoreCase))return canonical[i];
    if(String.Equals(action,canonical[i],StringComparison.OrdinalIgnoreCase))return aliases[i];
   }
   return action;
  }
  public bool Has(string action){return action!=null&&actions.ContainsKey(Resolve(action));}
  public bool Key(Keys key){return raw.Contains(key);}
  public bool Held(string action){State s;return action!=null&&actions.TryGetValue(Resolve(action),out s)&&s.Down;}
  public bool Pressed(string action){State s;return action!=null&&actions.TryGetValue(Resolve(action),out s)&&s.Pressed;}
  public bool Released(string action){State s;return action!=null&&actions.TryGetValue(Resolve(action),out s)&&s.Released;}
  public float HeldSeconds(string action){State s;return action!=null&&actions.TryGetValue(Resolve(action),out s)?s.HoldTime:0;}
  public int Axis(string negative,string positive){return (Held(positive)?1:0)-(Held(negative)?1:0);}
 }
}
