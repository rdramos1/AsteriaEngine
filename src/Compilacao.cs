using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.IO;
using System.Globalization;

partial class Studio {
 // Cache local ao editor. Limita referências aos textos, inclusive após reedições.
 // Não muda a autorização de cada teste. A exportação sempre compila do código atual.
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
public class Comando : Behaviour {
 public int Repeticoes;
 public override void Start(){Repeticoes++; AddScore(Repeticoes);}
}";
  var basic=Build("Comando.cs",src);
  var second=Build("Comando.cs",src);
  Expect(basic==second&&compilerStarts==start+1&&compilerHits==cache+1,"C# sem estado estático reutiliza o módulo sem recompilar");
  var other=Build("Comando.cs",src.Replace("Repeticoes++;","Repeticoes+=2;"));
  Expect(other!=basic&&compilerStarts==start+2,"Alteração de fonte invalida a compilação anterior");
  var shared=src.Replace("public int Repeticoes","public static int Repeticoes");
  var t1=Build("Estado.cs",shared);var t2=Build("Estado.cs",shared);
  Expect(t1!=t2,"Scripts com estado estático recebem novo módulo no teste");
  var project=Project.Example();SetProject(project,null);
  bool denied=false;
  try{Trust(scene);}catch(InvalidOperationException){denied=true;}
  Expect(denied,"Reuso de compilação não autoriza execução");
  compiledScripts.Clear();
  using(var writer=new StreamWriter(Path.Combine(dir,"reinicios.csv"))){
   writer.WriteLine("partida,tempo_us,compilacoes,reusos,modulos,pontos");
   int baseCount=0;
   for(int i=0;i<=200;i++){
    int attempts=compilerStarts,reused=compilerHits;
    var timer=Stopwatch.StartNew();
    EnterScene(scene);
    long elapsed=timer.ElapsedTicks*1000000/Stopwatch.Frequency;
    if(score!=0||completed!=0||total!=5)throw new Exception("Estado residual após reinício");
    var gem=run.First(o=>o.Nome=="Cristal");player.X=gem.X;player.Y=gem.Y;Motion(.016f);
    if(score!=1||completed!=1)throw new Exception("Coleta não inicializou no teste "+i);
    StopScripts();StopAudio();ClearControls();run=null;running=null;
    int modules=AppDomain.CurrentDomain.GetAssemblies().Length;
    if(i==0)baseCount=modules;
    if(i>0&&(compilerStarts!=attempts||modules>baseCount+1))throw new Exception("Recompilação inesperada de script idêntico na rodada "+i);
    writer.WriteLine(string.Join(",",i,elapsed,compilerStarts-attempts,compilerHits-reused,modules,score));
   }
  }
  Expect(true,"200 reinícios no editor sem novas compilações ou pontos residuais");
  SetProject(Project.ClassicFixture(),null);
 }
}

