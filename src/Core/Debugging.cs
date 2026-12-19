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
   if(string.IsNullOrWhiteSpace(name))throw new ArgumentException("Event name required.");
   send(new SceneEvent{Name=name,Sender=Self,Value=value,Text=text});
  }
  public virtual void OnEvent(SceneEvent message){}
  public Action<string> PauseEditor{get;internal set;}
 }
}
