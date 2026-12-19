using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.CSharp;
using Asteria;

partial class Studio {
 static readonly string compilerDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","Roslyn-4.12.0","tasks","net472");
 static bool ModernCompiler{get{return File.Exists(Path.Combine(compilerDirectory,"csc.exe"));}}
 static CSharpCodeProvider ScriptCompiler(){
  if(!ModernCompiler)return new CSharpCodeProvider();
  return new CSharpCodeProvider(new Dictionary<string,string>{{"CompilerDirectoryPath",compilerDirectory}});
 }
 void PluginPanel(){
  using(var dialog=new OpenFileDialog{Title=Ui.T("Open plugin panel"),Filter="DLL|*.dll"}){
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   var bytes=File.ReadAllBytes(dialog.FileName);
   if(MessageBox.Show(this,Ui.T("Run this trusted plugin with full local permissions?")+"\n"+dialog.FileName,"Astéria",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   using(var form=Config(Ui.T("Open plugin panel"),440)){
    var plugin=LoadPanel(bytes);form.Text=plugin.Title;
    var copy=Snapshot();
    try{var control=plugin.Create(copy);control.Dock=DockStyle.Fill;form.Controls.Add(control);form.ShowDialog(this);}
    finally{copy.Release();}
   }
  }
 }
 static IEditorPanel LoadPanel(byte[] bytes){
  var type=Assembly.Load(bytes).GetExportedTypes().Single(t=>!t.IsAbstract&&typeof(IEditorPanel).IsAssignableFrom(t));
  return (IEditorPanel)Activator.CreateInstance(type);
 }
 Project Snapshot(){
  using(var buffer=new MemoryStream()){
   Project.Codec.Serialize(buffer,p);buffer.Position=0;
   var copy=Project.Deserialize(buffer);copy.DecodeAll();return copy;
  }
 }
 void ReloadExternal(){
  if(folder==null||dirty||run==null||bundle!=null)throw new InvalidOperationException(Ui.T("Save a folder project before testing."));
  bool active=timer.Enabled;timer.Stop();
  try{
   Project next;FolderProject.Open(path,out next);
   try{
    var changed=next.Sources.Where(src=>types.ContainsKey(src.Id)&&Lookup(src.Id)!=null).ToArray();
    if(MessageBox.Show(this,Ui.T("Reload trusted C# scripts with local permissions?")+"\n"+string.Join(", ",changed.Select(c=>c.Name)),"Astéria",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    SwapScripts(changed);
    Message(Ui.T("Scripts reloaded"));
   }finally{next.Release();}
  }finally{clock.Restart();if(active)timer.Start();}
 }
 void SwapScripts(IEnumerable<Source> sources){
  var compiled=sources.ToDictionary(s=>s.Id,s=>Build(s.Name,s.Text));
  var replacements=new Dictionary<int,Behaviour>();
  for(int i=0;i<live.Count;i++){
   var old=live[i];Type type;
   if(!compiled.TryGetValue(old.LinkId,out type)||type==old.GetType())continue;
   var link=old.Self.Components.First(l=>l.Id==old.LinkId);
   var fresh=Construct(old.Self,link,type);
   foreach(var field in type.GetFields(BindingFlags.Public|BindingFlags.Instance)){
    if(field.IsInitOnly||!Supported(field.FieldType))continue;
    var prior=old.GetType().GetField(field.Name,BindingFlags.Public|BindingFlags.Instance);
    if(prior!=null&&prior.FieldType==field.FieldType)field.SetValue(fresh,prior.GetValue(old));
   }
   replacements.Add(i,fresh);
  }
  // No live bindings change until all compilation and field conversion succeeds.
  foreach(var pair in replacements){
   try{live[pair.Key].Stop();}catch(Exception e){Message(e.Message);}
   live[pair.Key]=pair.Value;
  }
  foreach(var pair in compiled)types[pair.Key]=pair.Value;
  PhysicsBind();
  foreach(var script in replacements.Values)script.OnReload();
 }
 void CheckExtensions(string dir){
  var src=p.Sources[0];var saved=src.Text;
  src.Text="using Asteria; public class Hot:Behaviour {public int Count=4;}";
  EnterScene(scene);
  var before=live.First();
  bool rejected=false;
  try{SwapScripts(new[]{new Source{Id=src.Id,Name=src.Name,Text="broken synt@x"}});}catch(Exception){rejected=true;}
  Expect(rejected&&live.First()==before,"Compilation failure preserves live components");
  string statement=ModernCompiler?"Count = Count switch { 4 => 9, _ => 0 };":"Count+=5;";
  SwapScripts(new[]{new Source{Id=src.Id,Name=src.Name,Text="using Asteria; public class Hot:Behaviour {public int Count;public override void OnReload(){"+statement+"}}" }});
  var after=live.First();Expect(after!=before&&after.Self==before.Self&&(int)after.GetType().GetField("Count").GetValue(after)==9,"Reload retains instance data and calls OnReload • "+(ModernCompiler?"Roslyn":"Framework"));
  StopScripts();run=null;running=pending=null;src.Text=saved;
  using(var provider=ScriptCompiler()){
   var options=new System.CodeDom.Compiler.CompilerParameters{GenerateInMemory=false,OutputAssembly=Path.Combine(dir,"ProbePanel.dll")};
   options.ReferencedAssemblies.AddRange(new[]{"System.dll","System.Windows.Forms.dll",typeof(Behaviour).Assembly.Location});
   var result=provider.CompileAssemblyFromSource(options,"using System.Windows.Forms; public class PanelProbe:Asteria.IEditorPanel {public string Title{get{return \"Probe\";}} public Control Create(Project p){return new Label{Text=p.Scenes.Count.ToString()};}}");
   if(result.Errors.HasErrors)throw new Exception(result.Errors[0].ErrorText);
   var plugin=LoadPanel(File.ReadAllBytes(options.OutputAssembly));
   var copy=Snapshot();using(var panel=plugin.Create(copy))Expect(panel.Text==p.Scenes.Count.ToString(),"Plugin panel DLL receives a detached scene snapshot");copy.Release();
  }
 }
}
