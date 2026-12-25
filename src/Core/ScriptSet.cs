using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;

// The scripts of a running scene. A scene can have thousands of scripts that only work in Start,
// so each kind of call walks only the scripts that really write that method.
internal sealed class ScriptSet:Collection<Asteria.Behaviour> {
 [Flags] enum Calls { None=0,Update=1,Fixed=2,Event=4,End=8,Contact=16 }
 static readonly Dictionary<Type,Calls> known=new Dictionary<Type,Calls>();
 static readonly object gate=new object();
 static readonly Type[] one={typeof(Item)},hit={typeof(Asteria.Contact2D)},time={typeof(float)},text={typeof(string)},message={typeof(Asteria.SceneEvent)};
 static bool Writes(Type type,string name,Type[] arguments){
  var method=type.GetMethod(name,BindingFlags.Instance|BindingFlags.Public,null,arguments,null);
  // A method hidden with "new" says nothing about the inherited one, so it is treated as written.
  return method==null||method.DeclaringType!=typeof(Asteria.Behaviour);
 }
 static Calls Of(Type type){
  lock(gate){
   Calls found;if(known.TryGetValue(type,out found))return found;
   if(Writes(type,"Update",time))found|=Calls.Update;
   if(Writes(type,"FixedUpdate",time))found|=Calls.Fixed;
   if(Writes(type,"OnEvent",message))found|=Calls.Event;
   if(Writes(type,"OnAnimationEnd",text))found|=Calls.End;
   foreach(var name in new[]{"OnTriggerEnter","OnTriggerStay","OnTriggerExit"})if(Writes(type,name,one))found|=Calls.Contact;
   foreach(var name in new[]{"OnCollisionEnter","OnCollisionStay","OnCollisionExit"})if(Writes(type,name,hit))found|=Calls.Contact;
   if(known.Count>512)known.Clear();
   known[type]=found;return found;
  }
 }
 bool stale=true;
 List<Asteria.Behaviour> updates,steps,events,ends,contacts;
 // The lists are replaced, never changed, so a loop that is running is not affected by new scripts.
 void Sort(){
  if(!stale)return;
  updates=new List<Asteria.Behaviour>();steps=new List<Asteria.Behaviour>();events=new List<Asteria.Behaviour>();ends=new List<Asteria.Behaviour>();contacts=new List<Asteria.Behaviour>();
  Type last=null;var calls=Calls.None;
  foreach(var script in Items){
   var type=script.GetType();if(type!=last){last=type;calls=Of(type);}
   if(calls==Calls.None)continue;
   if((calls&Calls.Update)!=0)updates.Add(script);
   if((calls&Calls.Fixed)!=0)steps.Add(script);
   if((calls&Calls.Event)!=0)events.Add(script);
   if((calls&Calls.End)!=0)ends.Add(script);
   if((calls&Calls.Contact)!=0)contacts.Add(script);
  }
  stale=false;
 }
 internal List<Asteria.Behaviour> Updates{get{Sort();return updates;}}
 internal List<Asteria.Behaviour> Steps{get{Sort();return steps;}}
 internal List<Asteria.Behaviour> Events{get{Sort();return events;}}
 internal List<Asteria.Behaviour> Ends{get{Sort();return ends;}}
 internal List<Asteria.Behaviour> Contacts{get{Sort();return contacts;}}
 protected override void InsertItem(int index,Asteria.Behaviour script){base.InsertItem(index,script);stale=true;}
 protected override void SetItem(int index,Asteria.Behaviour script){base.SetItem(index,script);stale=true;}
 protected override void RemoveItem(int index){base.RemoveItem(index);stale=true;}
 protected override void ClearItems(){base.ClearItems();stale=true;}
 internal int RemoveAll(Predicate<Asteria.Behaviour> match){
  int count=((List<Asteria.Behaviour>)Items).RemoveAll(match);if(count>0)stale=true;return count;
 }
}
