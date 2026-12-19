using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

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
  using(var f=Config(Ui.T("Input actions"),511)){
   f.ClientSize=new Size(744,511);f.KeyPreview=true;
   Title(f,Ui.T("Project actions"),16,10,260).ForeColor=mint;
   var list=Put(f,new ListBox{IntegralHeight=false,BorderStyle=BorderStyle.None,HorizontalScrollbar=true},16,48,332,340);list.BackColor=ink;
   Title(f,Ui.T("Name used by Input"),370,10,345).ForeColor=mint;
   var name=Put(f,new TextBox(),370,48,353,30);name.BackColor=ink;
   var primary=Btn(f,"",369,113,272,()=>{});
   var alt=Btn(f,"",369,170,272,()=>{});
   Title(f,Ui.T("Primary"),369,83,270);
   Title(f,Ui.T("Alternate"),369,142,270);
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
    prompt.Text=Ui.T("Click a binding and press a key.\nClick here for a mouse button. Esc cancels.");
    conflicts.Text="";
    if(action!=null){
     var others=draft.Where(a=>a!=action&&new[]{a.Primary,a.Alternate}.Any(k=>k!=0&&(k==action.Primary||k==action.Alternate)));
     conflicts.Text=others.Any()?Ui.T("Shared with ")+String.Join(", ",others.Select(a=>a.Name)):Ui.T("Two optional bindings per action. F5 to F8 and Esc are reserved for the editor.");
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
    capture=which;prompt.Text=Ui.T("Waiting for input…\nEsc cancels.");f.ActiveControl=null;
   };
   Action<int> set=value=>{
    if(capture==0||currentAction()==null)return;
    if(!ControlAction.Allowed(value)){prompt.Text=Ui.T("Reserved key. Choose another.");return;}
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
   Btn(f,Ui.T("Clear"),647,113,76,()=>{capture=1;set(0);});
   Btn(f,Ui.T("Clear"),647,170,76,()=>{capture=2;set(0);});
   Btn(f,Ui.T("+ New action"),16,402,152,()=>{
    int n=draft.Count+1;while(draft.Any(a=>a.Name=="Action "+n))n++;
    draft.Add(new ControlAction("Action "+n,Keys.None));refresh(draft.Count-1);name.Focus();name.SelectAll();
   });
   Btn(f,Ui.T("Remove"),176,402,172,()=>{int i=list.SelectedIndex;if(i>=0){draft.RemoveAt(i);refresh(i);}});
   Btn(f,Ui.T("Restore defaults"),369,402,172,()=>{draft=ControlAction.Defaults().ToList();refresh(0);});
   Btn(f,Ui.T("Cancel"),431,460,136,()=>f.Close());
   Btn(f,Ui.T("Apply"),576,460,147,()=>{
    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if(draft.Count>256||draft.Any(a=>String.IsNullOrWhiteSpace(a.Name)||!names.Add(a.Name.Trim())))
     throw new InvalidOperationException(Ui.T("Use up to 256 unique nonempty names."));
    foreach(var a in draft)a.Name=a.Name.Trim();
    p.Actions=draft.ToArray();Changed();f.Close();
   },true);
   refresh(0);f.ShowDialog(this);
  }
 }
 void VerifyActions(string dir){
  using(var nav=new CaptureForm()){
   Keys observed=Keys.None;nav.Navigation=k=>{observed=k;return true;};
   Expect(nav.Probe(Keys.Tab)&&observed==Keys.Tab&&nav.Probe(Keys.Down)&&observed==Keys.Down&&!nav.Probe(Keys.F4|Keys.Alt),"Tab and arrow capture allows Alt+F4");
  }
  var frame=new Asteria.InputFrame();frame.Bind(ControlAction.Defaults());
  var state=new HashSet<Keys>{Keys.D};
  frame.Capture(state,.1f);
  Expect(frame.Held("right")&&frame.Pressed("Right")&&frame.Axis("Left","Right")==1,"Named actions and axis with primary binding");
  state.Add(Keys.Right);state.Remove(Keys.D);frame.Capture(state,.1f);
  Expect(frame.Held("Right")&&!frame.Pressed("Right")&&frame.HeldSeconds("Right")>.19f,"Alternate binding does not repeat press");
  state.Add(Keys.Left);frame.Capture(state,.04f);
  Expect(frame.Axis("Left","Right")==0,"Opposite directions cancel out");
  state.Clear();frame.Capture(state,.01f);
  Expect(frame.Released("Right")&&frame.Released("Left"),"Release event");
  frame.NewPress(Keys.LButton);frame.PendingWheel=2;frame.Capture(state,.016f);
  Expect(frame.Pressed("Primary")&&frame.Released("Primary")&&!frame.Held("Primary")&&frame.Wheel==2,"Short click captured between frames");
  frame.Capture(state,.016f);
  Expect(!frame.Pressed("Primary")&&frame.Wheel==0,"Transient events do not repeat");
  var sample=Project.Example();sample.Actions.First(a=>a.Name=="Right").Primary=(int)Keys.K;
  var temp=Path.Combine(dir,"actions.ely");sample.Save(temp);
  var copy=Project.Load(temp);sample.Release();
  Expect(copy.Actions.Count(a=>a.Name=="Right")==1&&copy.Actions.First(a=>a.Name=="Right").Primary==(int)Keys.K,"XML remapping without duplicate defaults");
  // This test uses only locally generated and reviewed code.
  if(copy.Sources.Any(s=>s.Text.Replace("\r","")!=Project.ExampleSourceForTest(s.Name).Replace("\r","")))throw new Exception("Test example changed.");
  SetProject(copy,null);
  EnterScene(scene);int x=player.X;
  PushKey(Keys.D);Motion(.02f);Expect(player.X==x,"Previous key no longer drives script");
  ClearControls();PushKey(Keys.K);Motion(.02f);
  Expect(player.X>x&&input.Held("Right"),"Remapped action moves boat via C#");
  ClearControls();Expect(!input.Held("Right"),"Focus loss clears input");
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
