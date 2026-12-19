using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

internal static class LegacyScript {
 static readonly Dictionary<string,string> members=new Dictionary<string,string>{
  {"Nome","Name"},{"Largura","Width"},{"Altura","Height"},{"Camada","Layer"},{"Grau","Rotation"},{"Papel","LegacyRole"}
 };
 // Only touch unresolved Item members reported by the compiler. Never edit stored source.
 internal static string RetrySource(string source,CompilerErrorCollection diagnostics){
  var lines=source.Split('\n');
  var patches=new Dictionary<int,Dictionary<int,string>>();
  foreach(CompilerError error in diagnostics){
   if((error.ErrorNumber!="CS1061"&&error.ErrorNumber!="CS0117")||error.Line<1||error.Line>lines.Length||!Regex.IsMatch(error.ErrorText,@"\bItem\b"))continue;
   var line=lines[error.Line-1];
   int pos=error.Column-1;
   if(pos<0||pos>=line.Length)continue;
   var name=Regex.Match(line.Substring(pos),@"^\w+").Value;
   if(!members.ContainsKey(name)||!error.ErrorText.Contains(name))continue;
   if(!patches.ContainsKey(error.Line-1))patches[error.Line-1]=new Dictionary<int,string>();
   patches[error.Line-1][pos]=name;
  }
  foreach(var row in patches)foreach(var change in row.Value.OrderByDescending(x=>x.Key)){
   lines[row.Key]=lines[row.Key].Remove(change.Key,change.Value.Length).Insert(change.Key,members[change.Value]);
  }
  return String.Join("\n",lines);
 }
}
