using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

static class Launcher {
 static Assembly Load(string resource){
  using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
  using(var reader=new BinaryReader(stream))return Assembly.Load(reader.ReadBytes((int)stream.Length));
 }
 [STAThread] static int Main(string[] args){
  try{
   var runtime=Load("Runtime");
   AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name==runtime.FullName?runtime:null;
   var program=Load("Game");
   var entry=program.EntryPoint;
   object result=entry.Invoke(null,entry.GetParameters().Length==0?null:new object[]{args});
   return result is int?(int)result:0;
  }catch(Exception error){
   if(Array.IndexOf(args,"--test")<0)MessageBox.Show(error.GetBaseException().Message,"Game error");
   return 99;
  }
 }
}
