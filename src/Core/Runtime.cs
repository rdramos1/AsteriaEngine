using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using System.Globalization;
using System.Windows.Forms;

public partial class Source {
 public string Id=Guid.NewGuid().ToString(),Name,Folder="",Text;
 public override string ToString(){return Name;}
 public static string Template(string name){
  return @"using System;
using System.Windows.Forms;
using Asteria;

public class "+name+@" : Behaviour
{
    public float Speed = 240f;
    public int Turn = 3;
    private float x, y;

    public override void Start()
    {
        x = Self.X;
        y = Self.Y;
    }

    public override void Update(float dt)
    {
        if (Math.Abs(x - Self.X) > 1) x = Self.X;
        if (Math.Abs(y - Self.Y) > 1) y = Self.Y;
        int dx = Input.Axis(""Left"", ""Right"");
        int dy = Input.Axis(""Up"", ""Down"");
        x = InfiniteWorld ? x + Speed * dt * dx : Math.Max(0, Math.Min(SceneWidth, x + Speed * dt * dx));
        y = InfiniteWorld ? y + Speed * dt * dy : Math.Max(0, Math.Min(SceneHeight, y + Speed * dt * dy));
        Self.X = (int)Math.Round(x);
        Self.Y = (int)Math.Round(y);
        if (Input.Held(""Turn"")) Self.Rotation += Turn;
    }

    public override void Stop() { }
}";
 }
}
public class Setting { public string Name,Value; }
public class Link {
 public bool Disabled;
 public string Id;
 public List<Setting> Fields=new List<Setting>();
 public Link Copy(){return new Link{Id=Id,Disabled=Disabled,Fields=Fields.Select(f=>new Setting{Name=f.Name,Value=f.Value}).ToList()};}
}
namespace Elyndor { public abstract class Behaviour:Asteria.Behaviour{} }
namespace Asteria {
 public abstract partial class Behaviour {
  public InputFrame Input{get;internal set;}
  public Camera2D Camera{get;internal set;}
  public bool InfiniteWorld{get;internal set;}
  // Where the world really ends. The same as the scene when it has a fixed size.
  public int WorldLeft{get{return InfiniteWorld?-Camera2D.PrecisionLimit:0;}}
  public int WorldTop{get{return WorldLeft;}}
  public int WorldRight{get{return InfiniteWorld?Camera2D.PrecisionLimit:SceneWidth;}}
  public int WorldBottom{get{return InfiniteWorld?Camera2D.PrecisionLimit:SceneHeight;}}
  public int SceneWidth{get;internal set;}
  public int SceneHeight{get;internal set;}
  public string SceneName{get;internal set;}
  internal Func<string,bool> Request;
  public bool LoadScene(string name){return Request(name);}
  public virtual void OnTriggerEnter(Item other){}
  public virtual void OnTriggerStay(Item other){}
  public virtual void OnTriggerExit(Item other){}
  public virtual void OnCollisionEnter(Contact2D contact){}
  public virtual void OnCollisionStay(Contact2D contact){}
  public virtual void OnCollisionExit(Contact2D contact){}
  public virtual void FixedUpdate(float step){}
  public virtual void OnAnimationEnd(string clip){}
  public Item Player{get;internal set;}
  public Action RegisterGoal,CompleteGoal,DestroySelf;
  public Action<int> AddScore{get;internal set;}
  public Func<int> GoalsCompleted{get;internal set;}
  internal Func<string,AudioChannel,float,bool,float,bool> SoundRequest;
  public bool PlayAudio(string resource,AudioChannel channel=AudioChannel.Effects,float volume=1,bool loop=false,float pan=0){
   return SoundRequest(resource,channel,volume,loop,pan);
  }
  public Action<AudioChannel> StopChannel{get;internal set;}
  public Action<string> EndGame;
  public Item Self{get;internal set;}
  public Func<Keys,bool> Key{get;internal set;}
  public Func<string,Item> Find{get;internal set;}
  public Action<string> Log{get;internal set;}
  public Action PlaySound{get;internal set;}
  public Func<int> Score{get;internal set;}
  public void Move(int dx,int dy){Self.X+=dx;Self.Y+=dy;}
  public virtual void Start(){}
  public virtual void Update(float dt){}
  public virtual void Stop(){}
 }
}
