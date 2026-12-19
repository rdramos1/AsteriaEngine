using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Globalization;

partial class Studio {
 // Bound editor-local cache retains only a limited number of source revisions.
 // Trust is checked on every run. Exports always compile the current code.
 sealed class CompiledScript{
  internal string Name,Source,Warnings;
  internal Type Class;
 }
 readonly LinkedList<CompiledScript> compiledScripts=new LinkedList<CompiledScript>();
 int compilerStarts,compilerHits;
 Type Reuse(string name,string source){
  for(var node=compiledScripts.First;node!=null;node=node.Next){
   var entry=node.Value;
   if(entry.Name!=name||entry.Source!=source)continue;
   compiledScripts.Remove(node);compiledScripts.AddFirst(node);
   diagnostics=entry.Warnings;compilerHits++;
   return entry.Class;
  }
  return null;
 }
 void RememberType(string name,string source,Type result){
  if(source.Length>250000)return;
  const BindingFlags statics=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.DeclaredOnly;
  foreach(var t in result.Assembly.GetTypes()){
   if(t.TypeInitializer!=null||t.GetFields(statics).Any(f=>!f.IsLiteral))return;
  }
  compiledScripts.AddFirst(new CompiledScript{Name=name,Source=source,Class=result,Warnings=diagnostics});
  while(compiledScripts.Count>48)compiledScripts.RemoveLast();
 }
 void VerifyCompiler(string dir){
  compiledScripts.Clear();int start=compilerStarts,cache=compilerHits;
  var src=@"using Asteria;
public class Command : Behaviour {
 public int Repeats;
 public override void Start(){Repeats++; AddScore(Repeats);}
}";
  var basic=Build("Command.cs",src);
  var second=Build("Command.cs",src);
  Expect(basic==second&&compilerStarts==start+1&&compilerHits==cache+1,"Stateless C# module reused without recompilation");
  var other=Build("Command.cs",src.Replace("Repeats++;","Repeats+=2;"));
  Expect(other!=basic&&compilerStarts==start+2,"Source edits invalidate previous compilation");
  var shared=src.Replace("public int Repeats","public static int Repeats");
  var t1=Build("State.cs",shared);var t2=Build("State.cs",shared);
  Expect(t1!=t2,"Scripts with static state receive a fresh module");
  var project=Project.Example();SetProject(project,null);
  bool denied=false;
  try{Trust(scene);}catch(InvalidOperationException){denied=true;}
  Expect(denied,"Compilation reuse does not grant permission");
  compiledScripts.Clear();
  using(var writer=new StreamWriter(Path.Combine(dir,"restarts.csv"))){
   writer.WriteLine("run,time_us,compilations,reuses,modules,score");
   int baseCount=0;
   for(int i=0;i<=200;i++){
    int attempts=compilerStarts,reused=compilerHits;
    var timer=Stopwatch.StartNew();
    EnterScene(scene);
    long elapsed=timer.ElapsedTicks*1000000/Stopwatch.Frequency;
    if(score!=0||completed!=0||total!=5)throw new Exception("Residual state after restart");
    var gem=run.First(o=>o.Name=="Crystal");player.X=gem.X;player.Y=gem.Y;Motion(.016f);
    if(score!=1||completed!=1)throw new Exception("Pickup did not initialize "+i);
    StopScripts();StopAudio();ClearControls();run=null;running=null;
    int modules=AppDomain.CurrentDomain.GetAssemblies().Length;
    if(i==0)baseCount=modules;
    if(i>0&&(compilerStarts!=attempts||modules>baseCount+1))throw new Exception("Unexpected recompilation of identical script in round "+i);
    writer.WriteLine(string.Join(",",i,elapsed,compilerStarts-attempts,compilerHits-reused,modules,score));
   }
  }
  Expect(true,"200 editor restarts without new compilations or residual score");
  SetProject(Project.ClassicFixture(),null);
 }
}

