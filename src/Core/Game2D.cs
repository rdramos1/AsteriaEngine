using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Asteria {
 // The caller owns the project. The SDK never compiles .ely script text.
 public sealed partial class Game2D : IDisposable {
  readonly Project project;
  WorldChunks chunks;
  public int ActiveChunks{get{return chunks==null?0:chunks.Active;}}
  public int ResidentChunks{get{return chunks==null?0:chunks.Resident;}}
  readonly PhysicsWorld world=new PhysicsWorld();
  readonly List<Item> items=new List<Item>(), pending=new List<Item>();
  readonly HashSet<Item> removed=new HashSet<Item>(), goals=new HashSet<Item>();
  readonly ScriptSet scripts=new ScriptSet();
  readonly Dictionary<string,List<Func<Behaviour>>> factories=new Dictionary<string,List<Func<Behaviour>>>(StringComparer.Ordinal);
  readonly Queue<SceneEvent> messages=new Queue<SceneEvent>();
  readonly HashSet<Keys> keys=new HashSet<Keys>();
  readonly AudioMixer mixer=new AudioMixer();
  Scene current,next;
  bool disposed,stepping;
  int complete;
  public int Score{get;private set;}
  public string Result{get;private set;}
  public bool Muted{get;set;}
  public InputFrame Input{get;private set;}
  public Camera2D Camera{get;private set;}
  public Hud2D Hud{get;private set;}
  public string SceneName{get{return current==null?null:current.Name;}}
  public Action<string> Logger=Console.WriteLine;
  public Game2D(Project data){
   if(data==null||data.Scenes.Count==0)throw new ArgumentException("Create at least one scene.");
   project=data;Input=new InputFrame();Input.Bind(project.Actions);
   world.run=items;world.removed=removed;world.live=scripts;mixer.Levels=project.Mixer.Copy();
  }
  public void Attach(string objectName,Func<Behaviour> factory){
   if(current!=null||disposed||factory==null)throw new InvalidOperationException("Register valid factories before starting.");
   if(!factories.ContainsKey(objectName))factories.Add(objectName,new List<Func<Behaviour>>());
   factories[objectName].Add(factory);
  }
  public Item Find(string name){return items.FirstOrDefault(o=>o.Name==name&&!removed.Contains(o));}
  public void SetKey(Keys key,bool down){
   if(down){if(keys.Add(key))Input.NewPress(key);}else keys.Remove(key);
  }
  public bool LoadScene(string name){
   var target=project.Scenes.FirstOrDefault(s=>s.Name==name);
   if(target==null)return false;
   next=target;return true;
  }
  Item Spawn(string name,int x,int y){
   var prefab=project.Prefabs.FirstOrDefault(v=>v.Name==name);
   if(prefab==null)return null;
   var obj=prefab.Spawn(x,y);pending.Add(obj);return obj;
  }
  bool Sound(string name,AudioChannel channel,float volume,bool loop,float pan){
   var a=project.Assets.FirstOrDefault(t=>t.Audio&&(t.Name==name||t.Folder+"/"+t.Name==name));
   if(a==null)return false;
   if(!Muted)mixer.Play(a,channel,volume,loop,pan,false);
   return true;
  }
  void Bind(Item obj){
   obj.StartDefaultAnimation();
   List<Func<Behaviour>> group;if(!factories.TryGetValue(obj.Name,out group))return;
   foreach(var factory in group){
    var b=factory();
    if(b==null||b.Self!=null)throw new InvalidOperationException("The factory must create a new instance.");
    b.entities=()=>items;b.land=chunks==null?current:chunks.source;b.library=project;b.GraphicsOptions=renderer.Options;b.Canvas=Canvas;b.Self=obj;b.Input=Input;b.Camera=Camera;b.Hud=Hud;b.Player=items.FirstOrDefault(o=>o.IsPlayer);
    b.InfiniteWorld=current.InfiniteWorld;b.SceneWidth=current.Width;b.SceneHeight=current.Height;b.SceneName=current.Name;
    b.Key=Input.Key;b.Find=Find;b.Request=LoadScene;b.create=Spawn;b.remove=o=>removed.Add(o);
    b.DestroySelf=()=>removed.Add(obj);b.Score=()=>Score;b.AddScore=n=>Score+=n;
    b.RegisterGoal=()=>goals.Add(obj);b.GoalsCompleted=()=>complete;
    b.CompleteGoal=()=>{if(goals.Remove(obj))complete++;};
    b.EndGame=s=>Result=s??"";b.Log=s=>Logger(s);b.PauseEditor=b.Log;b.send=messages.Enqueue;
    b.SoundRequest=Sound;b.StopChannel=c=>mixer.Stop(c);
    b.PlaySound=()=>{if(obj.Sound>=0&&obj.Sound<project.Assets.Count)Sound(project.Assets[obj.Sound].Name,obj.SoundChannel,obj.SoundVolume*.01f,obj.SoundLoop,0);};
    scripts.Add(b);
   }
  }
  void Enter(Scene scene){
   foreach(var b in scripts)b.Stop();
   scripts.Clear();items.Clear();removed.Clear();pending.Clear();goals.Clear();messages.Clear();mixer.Stop();
   if(Canvas!=null)Canvas.Dispose();Canvas=scene.Canvas.Copy();renderer.Options=scene.Graphics.Copy();
   current=world.current=scene;next=null;Score=complete=0;Result=null;Hud=new Hud2D();
   chunks=scene.InfiniteWorld?new WorldChunks(scene,items,i=>i.Name!=null&&factories.ContainsKey(i.Name)):null;
   if(chunks==null)items.AddRange(scene.Items.Select(o=>o.Copy()));else current=world.current=chunks.window;
   Item.BindHierarchy(items);
   Camera=new Camera2D(scene,scene.Camera.Resolve(items));Camera.Snap();if(chunks!=null)chunks.Update(Camera,world);world.PhysicsReset();
   foreach(var o in items)Bind(o);
   world.PhysicsBind();foreach(var b in scripts)b.Start();
  }
  public void Start(){
   if(disposed||current!=null)throw new InvalidOperationException("Game already started or disposed.");
   Enter(next??project.Scenes[project.LaunchIndex]);
  }
  void Changes(){
   if(pending.Count==0&&removed.Count==0)return;
   foreach(var o in items)if(o.Parent!=null&&removed.Contains(o.Parent))o.SetParent(null);
   foreach(var b in scripts)if(removed.Contains(b.Self))b.Stop();
   scripts.RemoveAll(b=>removed.Contains(b.Self));items.RemoveAll(removed.Contains);
   foreach(var o in removed)world.physics.Remove(o);
   var added=pending.Where(o=>!removed.Contains(o)).ToList();
   pending.Clear();removed.Clear();int first=scripts.Count;
   items.AddRange(added);
   foreach(var o in added){o.Body.Reset();Bind(o);}
   world.PhysicsBind();for(int i=first;i<scripts.Count;i++)scripts[i].Start();
  }
  public void Step(float seconds){
   if(disposed||stepping)throw new InvalidOperationException("Simulation unavailable.");
   if(!(seconds>0&&seconds<=.25f))throw new ArgumentOutOfRangeException("seconds");
   stepping=true;
   try{
    if(current==null)Start();else if(next!=null)Enter(next);
    if(Result!=null)return;
    Input.Capture(keys,seconds);Hud.Tick(seconds);if(chunks!=null)chunks.Update(Camera,world);world.BeforeMotion();
    foreach(var b in scripts.Updates)if(b.Self.ActiveInHierarchy&&!removed.Contains(b.Self))b.Update(seconds);
    foreach(var o in items)if(o.KeyboardControl&&o.ActiveInHierarchy&&!removed.Contains(o)){
     o.X+=4*Input.Axis("Left","Right");o.Y+=4*Input.Axis("Up","Down");
    }
    world.ResolveMotion(seconds);
    foreach(var o in Item.AdvanceAll(items,seconds))
     foreach(var b in scripts.Ends)if(b.Self==o&&o.Playing!=null&&!removed.Contains(o))b.OnAnimationEnd(o.Playing.Name);
    int count=0;
    while(messages.Count>0){
     if(++count>1024)throw new InvalidOperationException("Event loop in "+SceneName);
     var e=messages.Dequeue();foreach(var b in scripts.Events)if(!removed.Contains(b.Self))b.OnEvent(e);
    }
    Changes();Camera.Tick(seconds);if(chunks!=null)chunks.Update(Camera,world);
    if(complete>0&&goals.Count==0&&Hud.AutomaticVictory&&next==null&&Result==null)Result=Hud.WinText;
   }finally{stepping=false;}
  }
  public void Dispose(){
   if(disposed)return;disposed=true;
   try{foreach(var b in scripts)b.Stop();}finally{if(Canvas!=null)Canvas.Dispose();renderer.Dispose();mixer.Dispose();}
  }
 }
}
