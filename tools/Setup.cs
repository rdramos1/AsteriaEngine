using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:AssemblyTitle("Instalador da Astéria")]
[assembly:AssemblyProduct("Astéria Engine")]
[assembly:AssemblyVersion("@VERSION@.0")]

// Installs for the current user only. No administrator, no service, nothing outside the user profile.
static class Setup {
 const string Name="Astéria Engine",Version="@VERSION@",ProgId="Asteria.Project",Entry=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Asteria";
 static readonly string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Asteria");
 static string Exe{get{return Path.Combine(home,"Asteria.exe");}}
 static string Dll{get{return Path.Combine(home,"Asteria.Runtime.dll");}}
 static string Remover{get{return Path.Combine(home,"Desinstalar.exe");}}
 static string StartLink{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Astéria Engine.lnk");}}
 static string DeskLink{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Astéria Engine.lnk");}}
 static readonly bool pt=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="pt";
 static string T(string p,string e){return pt?p:e;}

 internal static string FindGit(){
  var places=((Environment.GetEnvironmentVariable("PATH")??"")+";"+Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment","Path","")).Split(';').Select(s=>s.Trim().Trim('"')).Where(s=>s!="").ToList();
  foreach(var root in new[]{Environment.GetEnvironmentVariable("ProgramW6432"),Environment.GetEnvironmentVariable("ProgramFiles"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")})if(!String.IsNullOrEmpty(root))places.Add(Path.Combine(root,"Git","cmd"));
  foreach(var dir in places)try{var file=Path.Combine(dir,"git.exe");if(File.Exists(file))return file;}catch(ArgumentException){}
  return null;
 }
 static byte[] Part(string name){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))using(var m=new MemoryStream()){s.CopyTo(m);return m.ToArray();}}
 // A running program can be renamed, so an open editor does not stop the update.
 static void Put(string file,byte[] data){
  string next=file+".new";File.WriteAllBytes(next,data);
  if(File.Exists(file)){try{File.Delete(file);}catch(Exception e){if(!(e is IOException||e is UnauthorizedAccessException))throw;File.Move(file,file+"."+DateTime.UtcNow.Ticks+".old");}}
  File.Move(next,file);
 }
 static void Link(string link){
  var type=Type.GetTypeFromProgID("WScript.Shell");object shell=Activator.CreateInstance(type);
  object s=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});Action<string,object> set=(n,v)=>s.GetType().InvokeMember(n,BindingFlags.SetProperty,null,s,new[]{v});
  set("TargetPath",Exe);set("WorkingDirectory",home);set("IconLocation",Exe+",0");set("Description","Astéria Engine");s.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,s,null);
 }
 static void Key(string path,string name,object value){using(var k=Registry.CurrentUser.CreateSubKey(path))k.SetValue(name,value);}
 internal static void Install(bool desktop,bool files,Action<string> say){
  say(T("Copiando a Astéria…","Copying Astéria…"));Directory.CreateDirectory(home);
  Put(Dll,Part("runtime"));Put(Exe,Part("editor"));Put(Remover,File.ReadAllBytes(Assembly.GetExecutingAssembly().Location));
  say(T("Criando atalhos…","Creating shortcuts…"));Link(StartLink);if(desktop)Link(DeskLink);
  if(files){
   string classes=@"Software\Classes\",open="\""+Exe+"\" \"%1\"";
   Key(classes+ProgId,"","Projeto da Astéria");Key(classes+ProgId+@"\DefaultIcon","","\""+Exe+"\",0");Key(classes+ProgId+@"\shell\open\command","",open);Key(classes+@".ely\OpenWithProgids",ProgId,"");
   using(var k=Registry.CurrentUser.CreateSubKey(classes+".ely")){var now=k.GetValue("") as string;if(String.IsNullOrEmpty(now)||now==ProgId)k.SetValue("",ProgId);}
  }
  Key(Entry,"DisplayName",Name);Key(Entry,"DisplayVersion",Version);Key(Entry,"Publisher","Astéria");Key(Entry,"DisplayIcon",Exe);Key(Entry,"InstallLocation",home);
  Key(Entry,"UninstallString","\""+Remover+"\" /remove");Key(Entry,"NoModify",1);Key(Entry,"NoRepair",1);Key(Entry,"EstimatedSize",(int)((new FileInfo(Exe).Length+new FileInfo(Dll).Length)/1024));
 }
 // Comes from the official Windows package source, which checks the file.
 internal static bool InstallGit(Action<string> say){
  say(T("Instalando o Git. O Windows pode pedir permissão…","Installing Git. Windows may ask for permission…"));
  try{
   using(var process=Process.Start(new ProcessStartInfo("winget","install --id Git.Git -e --source winget --accept-source-agreements --accept-package-agreements"){UseShellExecute=true,WindowStyle=ProcessWindowStyle.Minimized}))process.WaitForExit();
  }catch(System.ComponentModel.Win32Exception){}
  return FindGit()!=null;
 }
 static void Remove(){
  if(MessageBox.Show(T("Remover a Astéria deste computador?\n\nSeus projetos não são apagados.","Remove Astéria from this computer?\n\nYour projects are not deleted."),Name,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  foreach(var process in Process.GetProcessesByName("Asteria"))using(process){
   string where="";try{where=process.MainModule.FileName;}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
   if(where.StartsWith(home,StringComparison.OrdinalIgnoreCase)){MessageBox.Show(T("Salve e feche a Astéria primeiro.","Save and close Astéria first."),Name);return;}
  }
  var gone=new List<string>{Exe,Dll,Remover,Path.Combine(home,"Current","Asteria.exe"),Path.Combine(home,"Current","Asteria.Runtime.dll"),StartLink,DeskLink};
  if(Directory.Exists(home))gone.AddRange(Directory.GetFiles(home,"Asteria*.old"));
  foreach(var file in gone)for(int i=0;i<5&&File.Exists(file);i++)try{File.Delete(file);}catch(IOException){Thread.Sleep(300);}catch(UnauthorizedAccessException){Thread.Sleep(300);}
  foreach(var dir in new[]{Path.Combine(home,"Current"),home})try{if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir);}catch(IOException){}
  Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\"+ProgId,false);Registry.CurrentUser.DeleteSubKeyTree(Entry,false);
  using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Classes\.ely",true))if(k!=null&&(k.GetValue("") as string)==ProgId)k.DeleteValue("",false);
  MessageBox.Show(T("Astéria removida.","Astéria removed."),Name);
 }
 [STAThread] static void Main(string[] args){
  Application.EnableVisualStyles();
  try{
   if(args.Contains("/remove")){
    string self=Assembly.GetExecutingAssembly().Location;
    // The remover cannot delete itself while it runs from the same folder.
    if(self.StartsWith(home,StringComparison.OrdinalIgnoreCase)){string copy=Path.Combine(Path.GetTempPath(),"Asteria-"+Guid.NewGuid().ToString("N")+".exe");File.Copy(self,copy);Process.Start(copy,"/remove");return;}
    Remove();return;
   }
   Application.Run(new Window());
  }catch(Exception e){MessageBox.Show(e.Message,Name,MessageBoxButtons.OK,MessageBoxIcon.Error);}
 }
 sealed class Window:Form {
  static readonly Color ink=Color.FromArgb(18,19,24),panel=Color.FromArgb(30,31,40),soft=Color.FromArgb(150,152,168),mint=Color.FromArgb(190,174,255);
  readonly CheckBox desktop,files,git;readonly Label state;readonly Button go,close;readonly ProgressBar bar;bool done;
  T2 Add<T2>(T2 c,int x,int y,int w,int h) where T2:Control{c.SetBounds(x,y,w,h);Controls.Add(c);return c;}
  internal Window(){
   Text=T("Instalar a Astéria","Install Astéria");Font=new Font("Segoe UI",9.5f);BackColor=panel;ForeColor=Color.White;ClientSize=new Size(520,380);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
   try{Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);}catch(ArgumentException){}
   var head=Add(new Panel{BackColor=ink},0,0,520,92);if(Icon!=null)head.Paint+=(s,e)=>e.Graphics.DrawIcon(Icon,new Rectangle(24,22,48,48));
   head.Controls.Add(new Label{Text="Astéria",Font=new Font("Segoe UI",18,FontStyle.Bold),Bounds=new Rectangle(86,18,400,38)});head.Controls.Add(new Label{Text="Engine  "+Version,ForeColor=mint,Bounds=new Rectangle(90,56,400,22)});
   bool update=File.Exists(Exe),have=FindGit()!=null;
   Add(new Label{Text=update?T("A Astéria já está aqui. Ela vai ser atualizada, e seus projetos ficam como estão.","Astéria is already here. It will be updated and your projects stay as they are."):T("Instala só para o seu usuário. Não precisa de administrador.","Installs for your user only. No administrator needed."),ForeColor=soft},24,108,472,40);
   git=Add(new CheckBox{Text=have?T("Git: já instalado","Git: already installed"):T("Instalar o Git (para trabalhar em dupla)","Install Git (to work together)"),Checked=!have,Enabled=!have},24,156,472,26);
   Add(new Label{Text=T("Baixado da fonte oficial. O login fica só no Git.","Downloaded from the official source. Sign-in stays in Git."),ForeColor=soft},44,182,460,22);
   desktop=Add(new CheckBox{Text=T("Atalho na área de trabalho","Desktop shortcut"),Checked=File.Exists(DeskLink)||!update},24,214,472,26);
   files=Add(new CheckBox{Text=T("Abrir projetos .ely com a Astéria","Open .ely projects with Astéria"),Checked=true},24,242,472,26);
   bar=Add(new ProgressBar{Style=ProgressBarStyle.Marquee,Visible=false},24,284,472,8);state=Add(new Label{ForeColor=mint},24,298,472,24);
   close=Add(Flat(T("Cancelar","Cancel"),false),250,332,110,34);go=Add(Flat(update?T("Atualizar","Update"):T("Instalar","Install"),true),370,332,126,34);
   close.Click+=delegate{Close();};go.Click+=delegate{if(done){Process.Start(Exe);Close();}else Work();};AcceptButton=go;CancelButton=close;
  }
  static Button Flat(string text,bool main){var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=main?mint:Color.FromArgb(48,50,62),ForeColor=main?ink:Color.White};b.FlatAppearance.BorderSize=0;return b;}
  void Say(string text){if(InvokeRequired)BeginInvoke(new Action(()=>state.Text=text));else state.Text=text;}
  void Work(){
   bool wantGit=git.Checked&&git.Enabled,onDesk=desktop.Checked,open=files.Checked;foreach(Control c in new Control[]{git,desktop,files,go,close})c.Enabled=false;bar.Visible=true;
   var thread=new Thread(()=>{
    Exception error=null;bool gitOk=true;try{Install(onDesk,open,Say);if(wantGit)gitOk=InstallGit(Say);}catch(Exception e){error=e;}
    BeginInvoke(new Action(()=>{
     bar.Visible=false;go.Enabled=close.Enabled=true;
     if(error!=null){state.ForeColor=Color.LightSalmon;state.Text=error.Message;go.Text=T("Tentar de novo","Try again");return;}
     done=true;go.Text=T("Abrir","Open");close.Text=T("Fechar","Close");state.Text=gitOk?T("Pronto! A Astéria está no menu Iniciar.","Done! Astéria is in the Start menu."):T("Astéria instalada. O Git não instalou.","Astéria installed. Git was not installed.");
     if(!gitOk&&MessageBox.Show(this,T("O Git não instalou sozinho. Abrir a página oficial para baixar?","Git did not install by itself. Open the official page to download it?"),Name,MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start("https://git-scm.com/download/win");
    }));
   });thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
  }
 }
}
