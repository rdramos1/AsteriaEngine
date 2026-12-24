using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using System.Globalization;
using System.Windows.Forms;

partial class Studio {
 readonly List<Asteria.Behaviour> live=new List<Asteria.Behaviour>();
 readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
 string diagnostics;
 static bool Supported(Type t){return t==typeof(int)||t==typeof(float)||t==typeof(double)||t==typeof(bool)||t==typeof(string);}
 static object ConvertField(Type type,string value){
  if(!Supported(type))throw new Exception(Ui.T("Unsupported field type."));
  return Convert.ChangeType(value,type,CultureInfo.InvariantCulture);
 }
 Type Build(string name,string text,string dest=null){
  if(dest==null){var cached=Reuse(name,text);if(cached!=null)return cached;}
  compilerStarts++;
  using(var provider=ScriptCompiler()){
   var opts=new CompilerParameters{GenerateExecutable=false,GenerateInMemory=dest==null,OutputAssembly=dest,WarningLevel=4};
   opts.ReferencedAssemblies.AddRange(new[]{"System.dll","System.Core.dll","System.Drawing.dll","System.Windows.Forms.dll",typeof(Asteria.Behaviour).Assembly.Location,Application.ExecutablePath});
   var open=WorldEdges.Open(text);var r=provider.CompileAssemblyFromSource(opts,open);
   if(r.Errors.HasErrors&&open!=text)r=provider.CompileAssemblyFromSource(opts,text);
   if(r.Errors.HasErrors){
    var migrated=LegacyScript.RetrySource(text,r.Errors);
    if(migrated!=text)r=provider.CompileAssemblyFromSource(opts,migrated);
   }
   diagnostics=string.Join(Environment.NewLine,r.Errors.Cast<CompilerError>().Select(e=>name+" ("+e.Line+","+e.Column+") "+e.ErrorNumber+" "+e.ErrorText));
   if(r.Errors.HasErrors)throw new Exception(diagnostics);
   var candidates=(dest==null?r.CompiledAssembly:Assembly.Load(System.IO.File.ReadAllBytes(dest))).GetExportedTypes().Where(t=>typeof(Asteria.Behaviour).IsAssignableFrom(t)&&!t.IsAbstract&&!t.ContainsGenericParameters).ToArray();
   if(candidates.Length!=1||candidates[0].GetConstructor(Type.EmptyTypes)==null)throw new Exception(name+Ui.T(" requires a public concrete Behaviour class with a public parameterless constructor."));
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
   if(src==null)throw new Exception(Ui.T("Script not found in ")+item.Name);
   try{
    if(!types.ContainsKey(src.Id))types[src.Id]=bundle==null?Build(src.Name,src.Text):Packed(src);
   }catch(Exception e){throw new Exception(item.Name+" • "+e.Message);}
  }
  foreach(var item in run)InstallScripts(item);
  foreach(var b in live)b.Start();
  clock.Restart();
 }
 void InstallScripts(Item item){
  foreach(var link in item.Components){
   if(link.Disabled)continue;
   live.Add(Construct(item,link,types[link.Id]));
  }
 }
 Asteria.Behaviour Construct(Item item,Link link,Type t){
   var b=(Asteria.Behaviour)Activator.CreateInstance(t);
   b.LinkId=link.Id;b.Camera=gameCamera;b.InfiniteWorld=current.InfiniteWorld;b.SceneWidth=W;b.SceneHeight=H;b.SceneName=current.Name;b.Request=RequestScene;
   b.Input=input;ConnectGame(b,item);b.Self=item;b.Key=k=>keys.Contains(k);b.Find=n=>run.FirstOrDefault(v=>v.Name==n);
   ConfigureDebug(b);b.Score=()=>score;
   b.PlaySound=()=>PlayItem(item);
   ApplyComponentFields(b,link);
   return b;
 }
 void ApplyComponentFields(Asteria.Behaviour component,Link link){
  var type=component.GetType();
  foreach(var setting in link.Fields){
   var field=type.GetField(setting.Name,BindingFlags.Public|BindingFlags.Instance);
   if(field==null||field.IsInitOnly)throw new Exception(type.Name+Ui.T(" • check Fields for ")+component.Self.Name+" ("+setting.Name+")");
   field.SetValue(component,ConvertField(field.FieldType,setting.Value));
  }
 }
 void StopScripts(){
  ending=true;pendingObjects.Clear();types.Clear();
  foreach(var b in live)try{b.Stop();}catch(Exception e){Message("Stop • "+e.Message);}
  live.Clear();signals.Clear();paused=mixer.Paused=false;clock.Reset();
 }
 bool Trust(Scene target){
  if(target.Graphics.OpenGL&&target.Graphics.Shader!="return color;"&&bundle==null&&(testing||MessageBox.Show(this,Ui.T("Run trusted custom GLSL?"),"OpenGL",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes))return false;
  var names=ScriptScope(target).SelectMany(o=>o.Components).Where(l=>!l.Disabled).Select(l=>Lookup(l.Id)).Where(s=>s!=null).Select(s=>s.Name).Distinct().ToArray();
  if(!target.Items.Any(o=>o.Components.Any(l=>!l.Disabled)))return true;
  if(testing)throw new InvalidOperationException("Tests cannot authorize loaded projects.");
  return MessageBox.Show(this,Ui.T("Run C# in ")+target.Name+Ui.T(" and available prefabs?\n\n")+string.Join(", ",names)+Ui.T("\n\nCode runs with your account permissions, including file and network access. There is no sandbox. Only continue if you have reviewed and trust every script."),Ui.T("Astéria Engine @VERSION@ • Allow local execution"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
 }
 readonly HashSet<Item> frameMembers=new HashSet<Item>();
 void Frame(float dt){
  frameMembers.Clear();if(live.Count>12)frameMembers.UnionWith(run);
  SampleControls(dt);
  foreach(var b in live){
   if(!b.Self.ActiveInHierarchy||!(live.Count>12?frameMembers.Contains(b.Self):run.Contains(b.Self)))continue;
   try{b.Update(dt);}catch(Exception e){throw new Exception(b.Self.Name+" / "+b.GetType().Name+".Update — "+e.Message);}
  }
 }
}
partial class Studio {
 int VerifyScripts(string dir,int width,int height){
  string legacy=@"using Asteria;
public class LegacyProbe:Behaviour {
 public override void Start(){
  Self.Nome=""Self.Grau"";
  Self.Camada=2;Self.Largura=21;Self.Altura=34;
  Self.Grau=7;Self.Papel=""Jogador"";
 }
}";
  var legacyType=Build("LegacyProbe.cs",legacy);
  var probe=(Asteria.Behaviour)Activator.CreateInstance(legacyType);
  probe.Self=new Item();probe.Start();
  Expect(probe.Self.Name=="Self.Grau"&&probe.Self.Layer==2&&probe.Self.Width==21&&probe.Self.Height==34&&probe.Self.Rotation==7&&probe.Self.IsPlayer,"Legacy compiler resolves Item members without rewriting text literals");
  var bindings=new Asteria.InputFrame();
  bindings.Bind(new[]{new ControlAction("Direita",Keys.D)});
  bindings.Capture(new HashSet<Keys>{Keys.D},.01f);
  Expect(bindings.Held("Right")&&bindings.Held("Direita"),"Legacy and English input names resolve to the same action");
  p.Folders.Add("Scripts/Test");MoveFile(p.Sources[0],"Scripts/Test");
  MoveFile(p.Assets[3],"Scripts/Test");
  pick.Components[0].Fields.Add(new Setting{Name="Speed",Value="300"});
  string file=System.IO.Path.Combine(dir,"Spin.cs");
  System.IO.File.WriteAllText(file,@"using Elyndor;
public class Spin : Behaviour {
 public override void Start(){Self.Camada=15;}
 public override void Update(float dt){Move(0,2);}
 public override void Stop(){Self.Camada=16;}
}");
  ImportFile(file);Attach(p.Sources[1]);
  if(attached.Items.Count!=2||tree.SelectedNode.Tag!=p.Sources[1])return 20;
  var legacyPlayer=System.IO.Path.Combine(dir,"LegacyScriptGame.exe");
  Package(legacyPlayer);CheckPlayer(legacyPlayer);
  Expect(p.Sources[1].Text.Contains("Self.Camada=15;"),"Legacy script export preserves original project source");
  string path3=System.IO.Path.Combine(dir,"studio3.ely");
  p.Save(path3);SetProject(Project.Load(path3),path3);
  if(pick.Width!=width||pick.Height!=height||pick.Components.Count!=2||p.Assets[3].Folder!="Scripts/Test"||p.Sources[0].Folder!="Scripts/Test"||pick.Layer==15)return 21;
  try{Build("Bad.cs","public class Broken {\n ! }");return 22;}catch(Exception e){if(!e.Message.Contains("Bad.cs (2,"))return 23;}
  // Only example code generated by the test itself.
  if(p.Sources.Count!=2||p.Sources[0].Text.Replace("\r","")!=Source.Template("Sailboat").Replace("\r","")||p.Sources[1].Text.Replace("\r","")!=System.IO.File.ReadAllText(file).Replace("\r",""))return 24;
  run=scene.Items.Select(v=>v.Copy()).ToList();var o=run.Last();int x=o.X,y=o.Y;
  StartScripts();if(o.Layer!=15)return 25;
  keys.Add(Keys.D);keys.Add(Keys.Space);Frame(.02f);
  if(o.X!=x+6||o.Y!=y+2||o.Rotation!=93)return 26;
  StopScripts();if(o.Layer!=16||pick.X!=x)return 27;
  keys.Clear();run=null;return 0;
 }
}
