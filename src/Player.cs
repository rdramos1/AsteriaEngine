using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Xml.Serialization;
using System.CodeDom.Compiler;
using Microsoft.CSharp;
using System.Collections.Generic;
using System.Diagnostics;

public static class AsteriaPlayer {
 public static int ValidatePackage(){
  return Studio.ValidateBundle(Assembly.GetEntryAssembly());
 }
 public static void Launch(){
  Application.EnableVisualStyles();
  using(var window=Studio.PlayerWindow(Assembly.GetEntryAssembly()))Application.Run(window);
 }
}
partial class Studio {
 Assembly bundle;
 readonly Dictionary<string,Type> built=new Dictionary<string,Type>();
 Button publish;
 const string Launcher=@"using System;
using System.Reflection;
using System.Windows.Forms;
[assembly:AssemblyVersion(""@VERSION@.0"")]
[assembly:AssemblyProduct(""Astéria Player"")]
class Program {
 [STAThread] static int Main(string[] args){
  bool verify=args.Length==1&&args[0]==""--verify"";
  try {
   using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(""AstEngine.bin""))
   using(var r=new System.IO.BinaryReader(stream)){
    Assembly core;
    using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(""Asteria.Runtime.dll""))
    using(var reader=new System.IO.BinaryReader(input))core=Assembly.Load(reader.ReadBytes((int)input.Length));
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name==core.FullName?core:null;
    var engine=Assembly.Load(r.ReadBytes((int)stream.Length));
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name==engine.FullName?engine:null;
    if(verify)return (int)engine.GetType(""AsteriaPlayer"").GetMethod(""ValidatePackage"").Invoke(null,null);
    engine.GetType(""AsteriaPlayer"").GetMethod(""Launch"").Invoke(null,null);
    return 0;
   }
  } catch(Exception e){if(verify)Console.Error.WriteLine(e.ToString());else MessageBox.Show(e.GetBaseException().Message,""Astéria Player"");return 99;}
 }
}";
 void ExportRun(){
  using(var d=new SaveFileDialog{Filter=Ui.T("Windows game|*.exe"),DefaultExt="exe",FileName="MyGame.exe",Title=Ui.T("Build and run • Windows")}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   if(String.Equals(d.FileName,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new Exception(Ui.T("Choose another name."));
   var names=p.AllObjects().SelectMany(o=>o.Components).Where(l=>!l.Disabled).Select(l=>Lookup(l.Id)).Where(s=>s!=null).Select(s=>s.Name).Distinct().ToArray();
   if(names.Length>0&&MessageBox.Show(this,Ui.T("Compile linked scripts in all scenes and launch the game?\n\n")+string.Join(", ",names)+Ui.T("\n\nThe game can access files and the network as your user. Only continue with trusted code."),Ui.T("Astéria • Build and run"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   UseWaitCursor=true;
   try{Package(d.FileName);}finally{UseWaitCursor=false;}
   Message(Ui.T("Game built at ")+d.FileName);
   Process.Start(new ProcessStartInfo(d.FileName){WorkingDirectory=Path.GetDirectoryName(d.FileName),UseShellExecute=true});
  }
 }
 void Package(string dest,int labCases=0){
  string temp=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Asteria-"+Guid.NewGuid().ToString("N"))).FullName;
  try{
   string exe=Path.Combine(temp,"Player.exe"),icon=Path.Combine(temp,"Game.ico");
   using(var s=File.Create(icon))Icon.Save(s);
   using(var provider=new CSharpCodeProvider()){
    var args=new CompilerParameters{GenerateExecutable=true,GenerateInMemory=false,OutputAssembly=exe,CompilerOptions="/target:winexe /optimize+ /win32icon:\""+icon+"\""};
    args.ReferencedAssemblies.AddRange(new[]{"System.dll","System.Windows.Forms.dll"});
    string engine=Path.Combine(temp,"AstEngine.bin");
    args.EmbeddedResources.Add(typeof(Asteria.Behaviour).Assembly.Location);
    File.Copy(Application.ExecutablePath,engine);args.EmbeddedResources.Add(engine);
    var links=p.AllObjects().SelectMany(o=>o.Components).Where(l=>!l.Disabled).Select(l=>l.Id).Distinct();
    foreach(var id in links){
     var src=Lookup(id);if(src==null)throw new Exception(Ui.T("Missing C# reference."));
     int index=p.Sources.IndexOf(src);
     string dll=Path.Combine(temp,"Script"+index+".dll");
     Build(src.Name,src.Text,dll);args.EmbeddedResources.Add(dll);
    }
    string data=Path.Combine(temp,"Game.xml.gz");
    var sources=p.Sources.Select(s=>s.Text).ToArray();int editing=p.Active;
    try{
     foreach(var src in p.Sources)src.Text="";
     p.Active=p.LaunchIndex;using(var file=File.Create(data))
      using(var gzip=new System.IO.Compression.GZipStream(file,System.IO.Compression.CompressionMode.Compress))Project.Codec.Serialize(gzip,p);
    }finally{p.Active=editing;for(int i=0;i<sources.Length;i++)p.Sources[i].Text=sources[i];}
    args.EmbeddedResources.Add(data);
    var startup=Launcher;
    if(labCases>0){
     if(!testing||bundle!=null)throw new InvalidOperationException(Ui.T("Test launch unavailable."));
     startup=Launcher.Replace("class Program","class RouteLabLauncher")
      .Replace("if(verify)return (int)engine.GetType(\"AsteriaPlayer\").GetMethod(\"ValidatePackage\").Invoke(null,null);","")
      .Replace("engine.GetType(\"AsteriaPlayer\").GetMethod(\"Launch\").Invoke(null,null);","return (int)engine.GetType(\"RouteLab\").GetMethod(\"Play\").Invoke(null,new object[]{"+labCases+"});")
      .Replace("if(verify)Console.Error.WriteLine(e.ToString());else MessageBox.Show(e.GetBaseException().Message,\"Astéria Player\");","Console.Error.WriteLine(e.ToString());");
    }
    var result=provider.CompileAssemblyFromSource(args,startup);
    if(result.Errors.HasErrors)throw new Exception(string.Join("\n",result.Errors.Cast<CompilerError>().Select(e=>e.ToString())));
    string stage=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dest)),".asteria-"+Guid.NewGuid().ToString("N")+".tmp");
    try{
     File.Copy(exe,stage);
     if(File.Exists(dest))File.Replace(stage,dest,null);else File.Move(stage,dest);
    }finally{if(File.Exists(stage))File.Delete(stage);}
   }
  }finally{
   try{foreach(var file in Directory.GetFiles(temp))File.Delete(file);Directory.Delete(temp);}catch(IOException){}
  }
 }
 internal static int ValidateBundle(Assembly game){
  // Package validation draws the scene without constructing script components.
  testing=true;
  using(var studio=new Studio(game)){
   studio.bundle=game;studio.SetProject(GameProject(game),null);
   var files=game.GetManifestResourceNames();
   if(studio.p.Scenes.Count==0)return 11;
   using(var bmp=new Bitmap(800,450))using(var g=Graphics.FromImage(bmp)){
    studio.view.Size=bmp.Size;
    foreach(var level in studio.p.Scenes){
     foreach(var obj in studio.ScriptScope(level))foreach(var link in obj.Components){
      if(link.Disabled)continue;
      var src=studio.Lookup(link.Id);
      if(src==null)return 12;
      string name="Script"+studio.p.Sources.IndexOf(src)+".dll";
      if(!files.Contains(name))return 13;
      using(var stream=game.GetManifestResourceStream(name)){
       if(stream.Length<512||stream.ReadByte()!=77||stream.ReadByte()!=90)return 14;
      }
     }
     studio.running=level;studio.run=new List<Item>();
     var chunks=level.InfiniteWorld?new WorldChunks(level,studio.run,i=>false):null;
     if(chunks==null)studio.run.AddRange(level.Items.Select(o=>o.Copy()));else studio.running=chunks.window;
     Item.BindHierarchy(studio.run);
     studio.gameCamera=new Asteria.Camera2D(level,level.Camera.Resolve(studio.run));
     studio.gameCamera.Snap();if(chunks!=null)chunks.Update(studio.gameCamera,studio.simulation);studio.Dimensions();studio.DrawWorld(g);g.ResetTransform();g.ResetClip();
    }
   }
   studio.run=null;studio.running=null;
  }
  return 0;
 }
 void CheckPlayer(string path){
  var info=new ProcessStartInfo(path,"--verify"){UseShellExecute=false,RedirectStandardError=true,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Path.GetDirectoryName(path)};
  using(var child=Process.Start(info)){
   if(!child.WaitForExit(30000)){child.Kill();throw new Exception("Timed out validating the test package.");}
   if(child.ExitCode!=0)throw new Exception(child.StandardError.ReadToEnd());
   Expect(child.ExitCode==0,"Separate player process loads assets and draws without running scripts • "+Path.GetFileName(path)+" • exit code "+child.ExitCode);
  }
 }
 static Project GameProject(Assembly game){
  using(var stream=game.GetManifestResourceStream("Game.xml.gz")){
   Project project;
   using(var gzip=new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress))project=Project.Deserialize(gzip);
   project.StreamImages();
   return project;
  }
 }
 Type Packed(Source src){
  if(!built.ContainsKey(src.Id)){
   string name="Script"+p.Sources.IndexOf(src)+".dll";
   using(var stream=bundle.GetManifestResourceStream(name))
   using(var r=new BinaryReader(stream))
    built[src.Id]=Assembly.Load(r.ReadBytes((int)stream.Length)).GetExportedTypes().Single(t=>typeof(Asteria.Behaviour).IsAssignableFrom(t)&&!t.IsAbstract&&!t.ContainsGenericParameters);
  }
  return built[src.Id];
 }
 internal static Studio PlayerWindow(Assembly game){
  var f=new Studio(game);
  f.SetProject(GameProject(game),null);
  f.WindowState=FormWindowState.Normal;f.MinimumSize=new Size(480,320);
  f.StartPosition=FormStartPosition.CenterScreen;
  var area=Screen.PrimaryScreen.WorkingArea;
  f.ClientSize=new Size(Math.Min(1100,area.Width-50),Math.Min(670,area.Height-110));
  foreach(Control c in f.Controls)c.Visible=c==f.view;
  f.view.Dock=DockStyle.Fill;f.pick=null;f.Text=Path.GetFileNameWithoutExtension(Application.ExecutablePath)+"   •   Astéria Player @VERSION@";
  f.Shown+=(s,e)=>{f.Toggle();if(f.run==null)f.Close();};
  return f;
 }
}
