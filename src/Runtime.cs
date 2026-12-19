using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using System.Globalization;
using System.Windows.Forms;

public class Source {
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
        int dx = Input.Axis(""Esquerda"", ""Direita"");
        int dy = Input.Axis(""Cima"", ""Baixo"");
        x = Math.Max(0, Math.Min(SceneWidth, x + Speed * dt * dx));
        y = Math.Max(0, Math.Min(SceneHeight, y + Speed * dt * dy));
        Self.X = (int)Math.Round(x);
        Self.Y = (int)Math.Round(y);
        if (Input.Held(""Girar"")) Self.Grau += Turn;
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
partial class Studio {
 readonly List<Asteria.Behaviour> live=new List<Asteria.Behaviour>();
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 string diagnostics;
 static bool Supported(Type t){return t==typeof(int)||t==typeof(float)||t==typeof(double)||t==typeof(bool)||t==typeof(string);}
 static object ConvertField(Type type,string value){
  if(!Supported(type))throw new Exception("Tipo de campo não configurável.");
  return Convert.ChangeType(value,type,CultureInfo.InvariantCulture);
 }
 Type Build(string name,string text,string dest=null){
  if(dest==null){var cached=Reuse(name,text);if(cached!=null)return cached;}
  compilerStarts++;
  using(var provider=new CSharpCodeProvider()){
   var opts=new CompilerParameters{GenerateExecutable=false,GenerateInMemory=dest==null,OutputAssembly=dest,WarningLevel=4};
   opts.ReferencedAssemblies.AddRange(new[]{"System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll",Application.ExecutablePath});
   var r=provider.CompileAssemblyFromSource(opts,text);
   diagnostics=string.Join(Environment.NewLine,r.Errors.Cast<CompilerError>().Select(e=>name+" ("+e.Line+","+e.Column+") "+e.ErrorNumber+" "+e.ErrorText));
   if(r.Errors.HasErrors)throw new Exception(diagnostics);
   var candidates=(dest==null?r.CompiledAssembly:Assembly.Load(System.IO.File.ReadAllBytes(dest))).GetExportedTypes().Where(t=>typeof(Asteria.Behaviour).IsAssignableFrom(t)&&!t.IsAbstract&&!t.ContainsGenericParameters).ToArray();
   if(candidates.Length!=1||candidates[0].GetConstructor(Type.EmptyTypes)==null)throw new Exception(name+" precisa de uma classe pública concreta derivada de Behaviour com construtor público sem argumentos.");
   if(dest==null)RememberType(name,text,candidates[0]);
   return candidates[0];
  }
 }
 Source Lookup(string id){return p.Sources.FirstOrDefault(s=>s.Id==id);}
 void StartScripts(){
  ResetDebugger();input.Bind(p.Actions);
  types.Clear();pendingObjects.Clear();ending=false;
  foreach(var item in ScriptScope(current))foreach(var link in item.Components){
   if(link.Disabled)continue;
   var src=Lookup(link.Id);
   if(src==null)throw new Exception("Script não encontrado em "+item.Nome);
   try{
    if(!types.ContainsKey(src.Id))types[src.Id]=bundle==null?Build(src.Name,src.Text):Packed(src);
   }catch(Exception e){throw new Exception(item.Nome+" • "+e.Message);}
  }
  foreach(var item in run)InstallScripts(item);
  foreach(var b in live)b.Start();
  clock.Restart();
 }
 void InstallScripts(Item item){
  foreach(var link in item.Components){
   if(link.Disabled)continue;
   Type t=types[link.Id];
   var b=(Asteria.Behaviour)Activator.CreateInstance(t);
   b.Camera=gameCamera;b.SceneWidth=W;b.SceneHeight=H;b.SceneName=current.Name;b.Request=RequestScene;
   b.Input=input;ConnectGame(b,item);b.Self=item;b.Key=k=>keys.Contains(k);b.Find=n=>run.FirstOrDefault(v=>v.Nome==n);
   ConfigureDebug(b);b.Score=()=>score;
   b.PlaySound=()=>PlayItem(item);
   foreach(var setting in link.Fields){
    var field=t.GetField(setting.Name,BindingFlags.Public|BindingFlags.Instance);
    if(field==null||field.IsInitOnly)throw new Exception(t.Name+" • revise Campos de "+item.Nome+" ("+setting.Name+")");
    field.SetValue(b,ConvertField(field.FieldType,setting.Value));
   }
   live.Add(b);
  }
 }
 void StopScripts(){
  ending=true;pendingObjects.Clear();types.Clear();
  foreach(var b in live)try{b.Stop();}catch(Exception e){Message("Stop • "+e.Message);}
  live.Clear();signals.Clear();paused=mixer.Paused=false;clock.Reset();
 }
 bool Trust(Scene target){
  var names=ScriptScope(target).SelectMany(o=>o.Components).Where(l=>!l.Disabled).Select(l=>Lookup(l.Id)).Where(s=>s!=null).Select(s=>s.Name).Distinct().ToArray();
  if(!target.Items.Any(o=>o.Components.Any(l=>!l.Disabled)))return true;
  if(testing)throw new InvalidOperationException("O teste não concede confiança a projetos carregados.");
  return MessageBox.Show(this,"Executar C# em "+target.Name+" e nos prefabs disponíveis?\n\n"+string.Join(", ",names)+"\n\nO código roda com as permissões da sua conta, inclusive acesso a arquivos e rede. Não há isolamento. Prossiga somente se você revisou e confia em todos os scripts.","Astéria Engine @VERSION@ • Autorizar execução local",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
 }
 void Frame(float dt){
  SampleControls(dt);
  foreach(var b in live){
   if(!run.Contains(b.Self))continue;
   try{b.Update(dt);}catch(Exception e){throw new Exception(b.Self.Nome+" / "+b.GetType().Name+".Update — "+e.Message);}
  }
 }
}
partial class Studio {
 int VerifyScripts(string dir,int width,int height){
  p.Folders.Add("Scripts/Teste");MoveFile(p.Sources[0],"Scripts/Teste");
  MoveFile(p.Assets[3],"Scripts/Teste");
  pick.Components[0].Fields.Add(new Setting{Name="Speed",Value="300"});
  string file=System.IO.Path.Combine(dir,"Giro.cs");
  System.IO.File.WriteAllText(file,@"using Elyndor;
public class Giro : Behaviour {
 public override void Start(){Self.Camada=15;}
 public override void Update(float dt){Move(0,2);}
 public override void Stop(){Self.Camada=16;}
}");
  ImportFile(file);Attach(p.Sources[1]);
  if(attached.Items.Count!=2||tree.SelectedNode.Tag!=p.Sources[1])return 20;
  string path3=System.IO.Path.Combine(dir,"studio3.ely");
  p.Save(path3);SetProject(Project.Load(path3),path3);
  if(pick.Largura!=width||pick.Altura!=height||pick.Components.Count!=2||p.Assets[3].Folder!="Scripts/Teste"||p.Sources[0].Folder!="Scripts/Teste"||pick.Camada==15)return 21;
  try{Build("Bad.cs","public class Broken {\n ! }");return 22;}catch(Exception e){if(!e.Message.Contains("Bad.cs (2,"))return 23;}
  // Apenas código de exemplo gerado pelo próprio teste.
  if(p.Sources.Count!=2||p.Sources[0].Text.Replace("\r","")!=Source.Template("Veleiro").Replace("\r","")||p.Sources[1].Text.Replace("\r","")!=System.IO.File.ReadAllText(file).Replace("\r",""))return 24;
  run=scene.Items.Select(v=>v.Copy()).ToList();var o=run.Last();int x=o.X,y=o.Y;
  StartScripts();if(o.Camada!=15)return 25;
  keys.Add(Keys.D);keys.Add(Keys.Space);Frame(.02f);
  if(o.X!=x+6||o.Y!=y+2||o.Grau!=93)return 26;
  StopScripts();if(o.Camada!=16||pick.X!=x)return 27;
  keys.Clear();run=null;return 0;
 }
}











