using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows.Forms;

// Editor versions for the team, self check and small Windows details.
partial class Studio {
 // Raise it on every build given to someone else.
 internal const int EditorBuild=2026122501;
 const string EngineFolder="Engine";static bool updateAsked;
 [DllImport("user32.dll")] static extern void DisableProcessWindowsGhosting();
 [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window,string app,string ids);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr show,string text);
 static void Cue(TextBox box,string text){if(OnWindows)SendMessage(box.Handle,0x1501,new IntPtr(1),text);}
 static bool OnWindows{get{return Environment.OSVersion.Platform==PlatformID.Win32NT;}}
 static void KeepAnswering(){if(OnWindows)try{DisableProcessWindowsGhosting();}catch(EntryPointNotFoundException){}catch(DllNotFoundException){}}
 void DarkBars(Control root){
  if(!OnWindows)return;
  Action<Control> paint=null;paint=c=>{
   if(c is Panel||c is ListView||c is TextBoxBase||c is ListBox||c is TreeView||c is ScrollBar)try{SetWindowTheme(c.Handle,"DarkMode_Explorer",null);}catch(EntryPointNotFoundException){return;}catch(DllNotFoundException){return;}
   foreach(Control child in c.Controls)paint(child);
  };
  paint(root);
 }
 static string HashFile(string file){using(var stream=File.OpenRead(file))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
 static string RuntimeFile{get{return Path.Combine(Application.StartupPath,"Asteria.Runtime.dll");}}
 // Puts this editor inside the project. The team receives it with the next pull.
 void ShareEditor(){
  if(folder==null||run!=null)return;string dir=Path.Combine(Path.GetDirectoryName(folder.FileName),EngineFolder);int there=SharedBuild(dir);
  if(there>=EditorBuild){Message(BF("The project already has this version of the editor.","O projeto já tem esta versão do editor."));return;}
  Directory.CreateDirectory(dir);string exe=Path.Combine(dir,"Asteria.exe"),dll=Path.Combine(dir,"Asteria.Runtime.dll");
  File.Copy(Application.ExecutablePath,exe,true);File.Copy(RuntimeFile,dll,true);
  File.WriteAllText(Path.Combine(dir,"version.txt"),EditorBuild+"\n"+HashFile(exe)+"\n"+HashFile(dll)+"\n");
  gitStale=true;LookForChanges();Message(BF("Editor added to the project. Click Send and your team is asked to update.","Editor colocado no projeto. Clique em Enviar, e a sua equipe recebe o aviso para atualizar."));
 }
 static int SharedBuild(string dir){int n;var file=Path.Combine(dir,"version.txt");try{return File.Exists(file)&&Int32.TryParse(File.ReadLines(file).FirstOrDefault()??"",out n)?n:0;}catch(IOException){return 0;}}
 static bool SharedIsWhole(string dir){
  try{var lines=File.ReadAllLines(Path.Combine(dir,"version.txt"));return lines.Length>2&&HashFile(Path.Combine(dir,"Asteria.exe"))==lines[1]&&HashFile(Path.Combine(dir,"Asteria.Runtime.dll"))==lines[2];}catch(IOException){return false;}
 }
 // Never installs without asking: this program comes from whoever can send to the project.
 void OfferUpdate(){
  if(folder==null||testing||bundle!=null||updateAsked)return;string dir=Path.Combine(Path.GetDirectoryName(folder.FileName),EngineFolder);if(SharedBuild(dir)<=EditorBuild)return;
  if(!SharedIsWhole(dir)){Message(BF("The editor sent with the project is incomplete.","O editor que veio com o projeto está incompleto."));return;}updateAsked=true;
  string who=GitTool.Find()==null?"":Git().Ask("log","-1","--format=%an • %ad","--date=format:%d/%m/%Y %H:%M","--",EngineFolder+"/version.txt");
  if(MessageBox.Show(this,BF("A newer version of Astéria came with the project.","Veio uma versão mais nova da Astéria com o projeto.")+(who==""?"":"\n"+BF("Sent by: ","Enviada por: ")+who)+"\n\n"+BF("Update and restart now? Accept only if you know who sent it.","Atualizar e reabrir agora? Só aceite se você conhece quem enviou."),"Astéria",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  if(dirty)ManualSave(path);
  Replace(dir,Application.StartupPath,Path.GetFileName(Application.ExecutablePath));
  var file=path;dirty=false;Process.Start(Application.ExecutablePath,GitTool.Quote(file));Application.Exit();
 }
 // Windows lets a program in use be renamed, but not overwritten.
 static void Replace(string from,string to,string exeName){
  string exe=Path.Combine(to,exeName),dll=Path.Combine(to,"Asteria.Runtime.dll"),mark="."+DateTime.UtcNow.Ticks+".old";
  File.Copy(Path.Combine(from,"Asteria.exe"),exe+".new",true);File.Copy(Path.Combine(from,"Asteria.Runtime.dll"),dll+".new",true);
  File.Move(exe,exe+mark);
  try{File.Move(dll,dll+mark);try{File.Move(dll+".new",dll);File.Move(exe+".new",exe);}catch{if(File.Exists(dll))File.Delete(dll);File.Move(dll+mark,dll);throw;}}
  catch{if(!File.Exists(exe))File.Move(exe+mark,exe);throw;}
 }
 static void SweepOld(){
  try{foreach(var old in Directory.GetFiles(Application.StartupPath,"*.old"))if(Path.GetFileName(old).StartsWith("Asteria",StringComparison.OrdinalIgnoreCase))try{File.Delete(old);}catch(IOException){}catch(UnauthorizedAccessException){}}catch(IOException){}catch(UnauthorizedAccessException){}
 }

 // Self check -----------------------------------------------------------
 void CheckInstallation(){
  using(var d=Config(BF("Check this installation","Verificar esta instalação"),330))using(var timer=new Timer{Interval=700}){
   d.ClientSize=new Size(560,330);var text=Hint(d,BF("Runs the editor's own tests in a separate copy. Your projects are not touched. It takes a few minutes and goes on if you close this window.","Roda os testes do próprio editor em separado. Seus projetos não são tocados. Leva alguns minutos e continua se você fechar esta janela."),18,12,524,40);
   var log=Put(d,new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=ink,ForeColor=Color.Gainsboro},18,60,524,212);
   Process process=null;string dir=null;
   d.CancelButton=Btn(d,BF("Close","Fechar"),282,284,120,d.Close);Button start=null;
   start=Btn(d,BF("Start","Começar"),412,284,130,()=>{
    // The first run waits for the antivirus to look at the program.
    text.Text=BF("Preparing…","Preparando…");start.Enabled=false;d.Refresh();
    dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","Check",DateTime.Now.ToString("yyyyMMdd-HHmmss"));Directory.CreateDirectory(dir);
    process=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--check"){WorkingDirectory=dir,UseShellExecute=false});log.Text=dir+"\r\n";timer.Start();
   },true);
   timer.Tick+=delegate{
    string[] lines=new string[0];try{var file=Directory.GetFiles(dir,"tests.log",SearchOption.AllDirectories).FirstOrDefault();if(file!=null)using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))using(var reader=new StreamReader(stream))lines=reader.ReadToEnd().Split('\n');}catch(IOException){return;}
    int ok=lines.Count(l=>l.Contains("OK •")),bad=lines.Count(l=>l.Contains("FAILED"));text.Text=ok+BF(" checks passed"," verificações passaram")+(bad>0?BF(" • failed: "," • falhas: ")+bad:"")+(process.HasExited?"":"…");
    if(!process.HasExited)return;timer.Stop();start.Enabled=true;bool good=process.ExitCode==0&&lines.Any(l=>l.Contains("code 0"));
    text.ForeColor=good?mint:Color.LightSalmon;text.Text=(good?BF("All good • ","Tudo certo • "):BF("Something failed • ","Algo falhou • "))+ok+BF(" checks passed"," verificações passaram");
    log.Text+=String.Join("\r\n",lines.Reverse().Where(l=>l.Trim()!="").Where(l=>good||l.Contains("FAILED")||l.Contains("ERROR")||l.Contains("code")).Take(good?3:14).Reverse().Select(l=>l.TrimEnd('\r')));
   };
   d.ShowDialog(this);timer.Stop();
  }
 }
 void FirstGame(){
  string[] steps=Ui.Portuguese?new[]{
   "Crie o projeto|Arquivo → Novo projeto. Marque Mundo infinito se o mapa for grande. Depois Ctrl+S e escolha uma pasta vazia.",
   "Traga as imagens|Arraste as pastas do Windows para a Biblioteca, ou copie direto para a pasta Assets do projeto.",
   "Faça o chão|Objetos → + Objeto → Terreno, escolha o tileset e clique em Aplicar. Pinte com Chão, Alto e Rampa.",
   "Faça o personagem|+ Objeto → Personagem, escolha a imagem e crie. Ele já vem com colisor, movimento no teclado e câmera. Botão direito → Colocar um na cena.",
   "Encha o mapa|+ Objeto → Cenário para pintar: árvores e pedras. Use área, retângulo e tamanho para não pintar um por um.",
   "Dê comportamento|Botão direito no objeto → Adicionar → Script. Ctrl+S no código aplica.",
   "Jogue e gere o .exe|F5 joga, Esc volta. Jogo → Compilar e executar cria o arquivo para mandar aos amigos.",
   "Trabalhe em dupla|Aba Git: Enviar manda o seu trabalho, Puxar traz o do outro."
  }:new[]{
   "Create the project|File → New project. Tick Infinite World for a large map. Then Ctrl+S and choose an empty folder.",
   "Bring the art|Drag folders from Windows into the Library, or copy them straight into the Assets folder of the project.",
   "Make the ground|Objects → + Object → Terrain, choose the tileset and click Apply. Paint with Ground, High and Ramp.",
   "Make the character|+ Object → Character, choose the image and create it. It comes with collider, keyboard movement and camera. Right-click → Insert one into scene.",
   "Fill the map|+ Object → Scenery to paint: trees and rocks. Use area, rectangle and size instead of painting one by one.",
   "Add behaviour|Right-click the object → Add → Script. Ctrl+S in the code applies it.",
   "Play and build|F5 plays, Esc returns. Game → Build and run creates the file you give to friends.",
   "Work together|Git tab: Send shares your work, Receive brings the other person's."
  };
  using(var d=Config(BF("Your first game","Seu primeiro jogo"),500)){
   d.ClientSize=new Size(640,56+steps.Length*56);
   for(int i=0;i<steps.Length;i++){
    var part=steps[i].Split('|');int y=14+i*56;var number=Title(d,(i+1).ToString(),18,y,30);number.Font=Face(14,true);number.ForeColor=mint;number.Height=30;
    var title=Title(d,part[0],54,y-4,560);title.Font=Face(9.5f,true);Hint(d,part[1],54,y+18,570,36);
   }
   d.CancelButton=d.AcceptButton=Btn(d,BF("Got it","Entendi"),500,d.ClientSize.Height-42,122,d.Close,true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
