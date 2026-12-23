using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.ComponentModel;
using System.Collections.Generic;
using Asteria;

partial class Studio {
 DataGridView AnimationTable<T>(TabControl tabs,string name,List<T> rows){
  var page=new TabPage(name);tabs.TabPages.Add(page);
  var grid=new DataGridView{Dock=DockStyle.Fill,AutoGenerateColumns=true,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=panel,ForeColor=Color.Black,DataSource=new BindingList<T>(rows)};
  page.Controls.Add(grid);
  grid.DataError+=(s,e)=>Message(e.Exception.Message);
  return grid;
 }
 void EditAnimator(){EditAnimatorFor(pick);}
 bool EditAnimatorFor(Item pick){
  bool applied=false;if(pick==null)return false;
  var draft=pick.Copy();var machine=draft.Animator;
  using(var d=Config(Ui.T("Animator"),520))
  using(var timer=new Timer{Interval=25}){
   d.ClientSize=new Size(848,538);
   var tabs=Put(d,new TabControl(),12,12,824,210);
   var states=AnimationTable(tabs,Ui.T("States"),machine.States);
   var rules=AnimationTable(tabs,Ui.T("Transitions"),machine.Transitions);
   var keys=AnimationTable(tabs,Ui.T("Keyframes"),machine.Keys);
   var canvas=Put(d,new Panel{BackColor=Color.FromArgb(22,24,36)},12,235,824,170);
   var seek=Put(d,new TrackBar{Minimum=0,Maximum=1000,TickFrequency=50},12,414,824,48);
   Func<State2D> selected=()=>states.CurrentRow==null?null:states.CurrentRow.DataBoundItem as State2D;
   Action sample=()=>{
    var state=selected();if(state==null)return;
    draft=pick.Copy();draft.Animator=machine;
    machine.Play(draft,state.Name);double ms=state.DurationMs*seek.Value/1000.0;
    machine.Sample(draft,ms);draft.AnimationSpeed=1;
    for(var t=0.0;t<Math.Min(60000,ms);t+=1000)draft.AdvanceAnimation(Math.Min(1000,ms-t)/1000);
    canvas.Invalidate();
   };
   canvas.Paint+=(s,e)=>{
    var g=e.Graphics;var state=selected();if(state==null)return;
    var frame=draft.CurrentFrame;var asset=frame==null?p.Assets[draft.Art]:p.Assets.FirstOrDefault(a=>a.ResourceId==frame.AssetId);
    if(asset==null||asset.Image==null)return;
    var rect=frame==null?new Rectangle(Point.Empty,asset.Image.Size):frame.Region(asset.Image);
    var saved=g.Save();g.TranslateTransform(410+(draft.X-pick.X)*.35f,75+(draft.Y-pick.Y)*.35f);g.RotateTransform(draft.Rotation);
    g.DrawImage(asset.Image,new RectangleF(-draft.Width*.25f,-draft.Height*.25f,draft.Width*.5f,draft.Height*.5f),rect,GraphicsUnit.Pixel);g.Restore(saved);
    g.DrawString(state.Name+"    "+(int)(state.DurationMs*seek.Value/1000.0)+" ms",Font,Brushes.White,8,8);
    foreach(var key in machine.Keys.Where(k=>k.State==state.Name))g.FillRectangle(Brushes.Gold,8+800f*key.Ms/Math.Max(1,state.DurationMs),154,6,10);
   };
   seek.Scroll+=(s,e)=>Safe(sample);
   timer.Tick+=(s,e)=>{var state=selected();if(state==null){timer.Stop();return;}
    seek.Value=(seek.Value+Math.Max(1,(int)(25000*Math.Min(16,state.Speed)/Math.Max(8,state.DurationMs))))%1001;Safe(sample);};
   Btn(d,Ui.T("Preview"),12,482,135,()=>{timer.Enabled=!timer.Enabled;sample();});
   Btn(d,Ui.T("Apply"),680,482,155,()=>{
    states.EndEdit();rules.EndEdit();keys.EndEdit();machine.Validate(pick);
    pick.Animator=machine.Copy();if(pick==this.pick)Changed();applied=true;d.Close();
   },true);
   d.Shown+=(s,e)=>Safe(sample);d.ShowDialog(this);
  }
  return applied;
 }
 void CheckAnimator(){
  var obj=new Item();var a=obj.Animator;
  a.States.Add(new State2D{Name="Idle"});a.States.Add(new State2D{Name="Move",Speed=2,Loop=false});
  a.Transitions.Add(new Transition2D{From="Idle",To="Move",Parameter="speed",Threshold=1});
  a.Keys.Add(new Key2D{State="Move",Property=Asteria.Track.LocalX,Ms=0});
  a.Keys.Add(new Key2D{State="Move",Property=Asteria.Track.LocalX,Ms=1000,Value=200});
  a.Keys.Add(new Key2D{State="Move",Property=Asteria.Track.Event,Ms=500,Signal="step"});
  int count=0;a.Signal+=name=>{if(name=="step")count++;};a.Validate(obj);a.Set("speed",2);a.Tick(obj,.1);a.Tick(obj,.25);
  Expect(a.Current=="Move"&&obj.X==100&&count==1,"Animator conditional transition, double speed, interpolation and signal");
  a.Tick(obj,.25);a.Tick(obj,.5);Expect(obj.X==200&&count==1&&obj.Copy().Animator.Current==null,"Animator holds final value without repeating events or copying live state");
 }
}
