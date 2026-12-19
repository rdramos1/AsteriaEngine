using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;

public partial class Item {
 public Asteria.Animator2D Animator=new Asteria.Animator2D();
}
namespace Asteria {
 public enum Comparison { Greater,Less,Equal,AfterEnd }
 public enum Track { LocalX,LocalY,LocalRotation,Width,Height,Event }
 public sealed class State2D {
  public string Name{get;set;}
  public string Clip{get;set;}
  public float Speed{get;set;}
  public int DurationMs{get;set;}
  public bool Loop{get;set;}
  public State2D(){Speed=1;DurationMs=1000;Loop=true;}
  internal State2D Copy(){return (State2D)MemberwiseClone();}
 }
 public sealed class Transition2D {
  public string From{get;set;}public string To{get;set;}
  public string Parameter{get;set;}public Comparison Test{get;set;}
  public float Threshold{get;set;}
  internal Transition2D Copy(){return (Transition2D)MemberwiseClone();}
 }
 public sealed class Key2D {
  public string State{get;set;}public int Ms{get;set;}public Track Property{get;set;}
  public int Value{get;set;}public string Signal{get;set;}
  internal Key2D Copy(){return (Key2D)MemberwiseClone();}
 }
 public sealed class Animator2D {
  public List<State2D> States=new List<State2D>();
  public List<Transition2D> Transitions=new List<Transition2D>();
  public List<Key2D> Keys=new List<Key2D>();
  readonly Dictionary<string,float> inputs=new Dictionary<string,float>();
  [XmlIgnore]public string Current{get;private set;}
  [XmlIgnore]public double TimeMs{get;private set;}
  public event Action<string> Signal;
  bool started;
  public void Set(string parameter,float value){inputs[parameter]=value;}
  public Animator2D Copy(){return new Animator2D{States=States.Select(s=>s.Copy()).ToList(),Transitions=Transitions.Select(t=>t.Copy()).ToList(),Keys=Keys.Select(k=>k.Copy()).ToList()};}
  public void Validate(Item item){
   var names=new HashSet<string>();
   foreach(var state in States){
    if(string.IsNullOrWhiteSpace(state.Name)||!names.Add(state.Name)||!(state.Speed>=0&&state.Speed<=16)||state.DurationMs<8||state.DurationMs>3600000)throw new InvalidOperationException("Check state names, speed and duration.");
    if(!string.IsNullOrEmpty(state.Clip)&&!item.Clips.Any(c=>c.Name==state.Clip))throw new InvalidOperationException("Unknown clip: "+state.Clip);
   }
   foreach(var t in Transitions)if(!names.Contains(t.From)||!names.Contains(t.To))throw new InvalidOperationException("Unknown transition state.");
   foreach(var k in Keys)if(!names.Contains(k.State)||k.Ms<0||k.Ms>States.First(s=>s.Name==k.State).DurationMs)throw new InvalidOperationException("Key outside state duration.");
  }
  public void Play(Item item,string state){
   var s=States.First(t=>t.Name==state);Current=s.Name;TimeMs=0;started=false;
   item.AnimationSpeed=s.Speed;if(!string.IsNullOrEmpty(s.Clip))item.PlayAnimation(s.Clip,true);
   Sample(item,0);
  }
  public void Sample(Item item,double ms){
   foreach(var group in Keys.Where(k=>k.State==Current&&k.Property!=Track.Event).GroupBy(k=>k.Property)){
    var sorted=group.OrderBy(k=>k.Ms).ToArray();
    var a=sorted.LastOrDefault(k=>k.Ms<=ms)??sorted.First();
    var b=sorted.FirstOrDefault(k=>k.Ms>ms)??a;
    int v=a==b?a.Value:(int)Math.Round(a.Value+((double)b.Value-a.Value)*(ms-a.Ms)/(b.Ms-a.Ms));
    switch(group.Key){
     case Track.LocalX:item.LocalX=v;break;case Track.LocalY:item.LocalY=v;break;
     case Track.LocalRotation:item.LocalRotation=v;break;
     case Track.Width:item.Width=Math.Max(1,Math.Min(8192,v));break;
     case Track.Height:item.Height=Math.Max(1,Math.Min(8192,v));break;
    }
   }
  }
  public void Tick(Item item,double seconds){
   if(States.Count==0||seconds<=0)return;
   if(Current==null)Play(item,States[0].Name);
   var s=States.First(t=>t.Name==Current);
   double end=TimeMs+Math.Min(1,seconds)*1000*Math.Max(0,Math.Min(16,s.Speed));
   int duration=Math.Max(8,s.DurationMs);
   bool finished=end>=duration;
   if(Signal!=null){
    foreach(var k in Keys.Where(k=>k.State==Current&&k.Property==Track.Event).OrderBy(k=>k.Ms)){
     for(double ms=k.Ms;ms<=end;ms+=duration){
      if(ms>TimeMs||!started&&ms==0)Signal(k.Signal);
      if(!s.Loop)break;
     }
    }
   }
   started=true;TimeMs=s.Loop?end%duration:Math.Min(duration,end);
   Sample(item,TimeMs);
   foreach(var t in Transitions.Where(t=>t.From==Current)){
    float v;inputs.TryGetValue(t.Parameter??"",out v);
    if(t.Test==Comparison.AfterEnd?finished:t.Test==Comparison.Greater?v>t.Threshold:t.Test==Comparison.Less?v<t.Threshold:v==t.Threshold){Play(item,t.To);break;}
   }
  }
 }
}
