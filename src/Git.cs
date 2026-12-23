using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// Runs the Git installed on the computer. Accounts and passwords stay with it.
sealed class GitTool {
 internal readonly string Folder;internal Action<string> Say=t=>{};
 internal GitTool(string folder){Folder=folder;}
 static string found;
 internal static string Find(bool again=false){
  if(found!=null&&!again)return found==""?null:found;
  var places=(Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator).Select(p=>p.Trim().Trim('"')).Where(p=>p!="").ToList();
  foreach(var root in new[]{Environment.GetEnvironmentVariable("ProgramW6432"),Environment.GetEnvironmentVariable("ProgramFiles"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs")})if(!String.IsNullOrEmpty(root))places.Add(Path.Combine(root,"Git","cmd"));
  foreach(var dir in places)foreach(var name in new[]{"git.exe","git"}){
   try{var file=Path.Combine(dir,name);if(File.Exists(file))return found=file;}catch(ArgumentException){}
  }
  found="";return null;
 }
 internal static string Hide(string text){return Regex.Replace(text??"",@"(\w+://)[^/@\s]+@","$1***@");}
 internal static string Quote(string a){return a!=""&&!Regex.IsMatch(a,"[\\s\"]")?a:"\""+Regex.Replace(Regex.Replace(a,"(\\\\*)\"","$1$1\\\""),"(\\\\+)$","$1$1")+"\"";}
 internal sealed class Answer {internal int Code;internal string Out="",Error="";internal byte[] Data;internal bool Ok{get{return Code==0;}}internal string All{get{return (Out.TrimEnd()+"\n"+Error.TrimEnd()).Trim();}}}
 internal bool Silent;
 internal Answer Run(string input,params string[] args){
  var exe=Find();if(exe==null)throw new FileNotFoundException("Git not found.");
  var info=new ProcessStartInfo(exe,String.Join(" ",new[]{"-c","core.quotepath=false","-c","core.longpaths=true","-c","core.autocrlf=false","-c","color.ui=false"}.Concat(args).Select(Quote))){
   WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true,StandardErrorEncoding=Encoding.UTF8};
  // The editor has no terminal to type in. Git opens its own sign-in window when it needs one.
  info.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";info.EnvironmentVariables["GIT_EDITOR"]="true";info.EnvironmentVariables["LC_ALL"]="C.UTF-8";
  if(Silent){info.EnvironmentVariables["GCM_INTERACTIVE"]="never";info.EnvironmentVariables["GIT_ASKPASS"]="echo";info.EnvironmentVariables["GIT_SSH_COMMAND"]="ssh -oBatchMode=yes";}
  using(var process=Process.Start(info)){
   var error="";var reader=new Thread(()=>{error=process.StandardError.ReadToEnd();});reader.Start();
   var writer=new Thread(()=>{try{if(input!=null){var data=new UTF8Encoding(false).GetBytes(input);process.StandardInput.BaseStream.Write(data,0,data.Length);}process.StandardInput.Close();}catch(IOException){}});writer.Start();
   var bytes=new MemoryStream();process.StandardOutput.BaseStream.CopyTo(bytes);process.WaitForExit();reader.Join();writer.Join();
   var data2=bytes.ToArray();return new Answer{Code=process.ExitCode,Data=data2,Out=Encoding.UTF8.GetString(data2),Error=error};
  }
 }
 // Shows the command and what Git answered.
 internal Answer Tell(string input,params string[] args){
  Say("$ git "+Hide(String.Join(" ",args.Select(Quote))));var a=Run(input,args);
  foreach(var line in Hide(a.All).Replace("\r","\n").Split('\n').Where(l=>l.Trim()!="").Take(40))Say("  "+line);
  return a;
 }
 internal string Ask(params string[] args){var a=Run(null,args);return a.Ok?a.Out.Trim():"";}
 internal bool Repository{get{return Directory.Exists(Path.Combine(Folder,".git"))||File.Exists(Path.Combine(Folder,".git"));}}
 internal string Branch{get{return Ask("symbolic-ref","--short","HEAD");}}
 internal string Remote{get{return Ask("remote","get-url","origin");}}
 internal bool HasCommits{get{return Run(null,"rev-parse","-q","--verify","HEAD").Ok;}}
 // Path and kind of each change. Kind is new, changed or deleted.
 internal List<KeyValuePair<string,char>> Changes(){
  var list=new List<KeyValuePair<string,char>>();var a=Run(null,"status","--porcelain","-z","-uall","--no-renames");if(!a.Ok)return list;
  foreach(var entry in a.Out.Split('\0'))if(entry.Length>3){char x=entry[0],y=entry[1];list.Add(new KeyValuePair<string,char>(entry.Substring(3),x=='?'||x=='A'?'+':x=='D'||y=='D'?'-':'*'));}
  return list;
 }
}
// Send, receive and join. Has no screen, so it can run beside the editor.
sealed class TeamWork {
 readonly GitTool git;readonly string manifest;
 internal Func<string[],HashSet<string>> Choose; // Files where only one side can stay. Returns the ones to take from the other person.
 internal bool Reload,Joined;internal readonly List<string> Clashes=new List<string>();
 internal TeamWork(GitTool tool,string projectFile){git=tool;manifest=projectFile;}
 static readonly string[] own={".xml",".scene",".prefab",".mat",".ely"};
 internal void Prepare(){
  if(!git.Repository){if(!git.Tell(null,"init","-b","main").Ok){if(!git.Tell(null,"init").Ok)throw new InvalidOperationException(BF("Git could not create the repository.","O Git não conseguiu criar o repositório."));git.Run(null,"symbolic-ref","HEAD","refs/heads/main");}}
  // The editor joins its own files. Git must not mix them line by line or change line endings.
  string file=Path.Combine(git.Folder,".gitattributes");var lines=File.Exists(file)?File.ReadAllLines(file).ToList():new List<string>();
  var wanted=new[]{"* -text"}.Concat(own.Select(e=>"*"+e+" -merge")).Where(l=>!lines.Contains(l)).ToArray();if(wanted.Length>0)File.WriteAllText(file,String.Join("\n",lines.Concat(wanted))+"\n");
  file=Path.Combine(git.Folder,".gitignore");lines=File.Exists(file)?File.ReadAllLines(file).ToList():new List<string>();
  wanted=new[]{"/Library/","/Build/","*.asteria-tmp"}.Where(l=>!lines.Contains(l)).ToArray();if(wanted.Length>0)File.WriteAllText(file,String.Join("\n",lines.Concat(wanted))+"\n");
 }
 static string BF(string a,string b){return Ui.Portuguese?b:a;}
 internal bool Commit(string[] paths,bool all,string message){
  if(git.HasCommits)git.Run(null,"reset","-q");
  var added=all?git.Tell(null,"add","-A","."):Add(paths);
  if(!added.Ok)throw new InvalidOperationException(added.All);
  var staged=git.Run(null,"diff","--cached","--name-status","--no-renames").Out.Split(new[]{'\n'},StringSplitOptions.RemoveEmptyEntries);
  if(staged.Length==0)return false;
  foreach(var line in staged.Take(25))git.Say("  "+line.Replace('\t',' '));if(staged.Length>25)git.Say("  … +"+(staged.Length-25));
  var done=git.Run(message,"commit","-q","-F","-");if(!done.Ok)throw new InvalidOperationException(done.All);
  git.Say("$ git commit • "+message);git.Say("  "+git.Ask("log","-1","--format=%h • %an • %s")+" • "+staged.Length+BF(" files"," arquivos"));return true;
 }
 GitTool.Answer Add(string[] paths){
  git.Say("$ git add • "+paths.Length+BF(" selected"," selecionado(s)"));
  var last=new GitTool.Answer();for(int i=0;i<paths.Length;i+=60){last=git.Run(null,new[]{"add","-A","--"}.Concat(paths.Skip(i).Take(60).Select(p=>":(literal)"+p)).ToArray());if(!last.Ok)return last;}return last;
 }
 internal string Upstream{get{return "origin/"+git.Branch;}}
 internal bool Fetch(){
  var a=git.Tell(null,"fetch","origin");if(a.Ok)return true;
  throw new InvalidOperationException(BF("Git could not reach the address. Check the internet and sign in with Git on this computer.","O Git não conseguiu acessar o endereço. Confira a internet e o login do Git neste computador.")+"\n\n"+GitTool.Hide(a.Error.Trim()));
 }
 internal bool RemoteBranch{get{return git.Run(null,"rev-parse","-q","--verify","refs/remotes/"+Upstream).Ok;}}
 internal int Count(string range){int n;return Int32.TryParse(git.Ask("rev-list","--count",range),out n)?n:0;}
 internal int Behind{get{return RemoteBranch?git.HasCommits?Count("HEAD.."+Upstream):Count(Upstream):0;}}
 internal int Ahead{get{return git.HasCommits?RemoteBranch?Count(Upstream+"..HEAD"):Count("HEAD"):0;}}
 // Brings the other person's work. Everything is checked before it becomes part of the project.
 internal bool Integrate(){
  if(Behind==0){git.Say(BF("  Nothing new from the other side.","  Nada novo do outro lado."));return false;}
  foreach(var line in git.Ask("log","--format=%an: %s","-8",git.HasCommits?"HEAD.."+Upstream:Upstream).Split('\n'))git.Say("  ← "+line);
  if(!git.HasCommits||Ahead==0){
   var ff=git.Tell(null,"merge","--ff-only",Upstream);if(!ff.Ok)throw new InvalidOperationException(Blocked(ff));Reload=true;return true;
  }
  var merge=git.Tell(null,"merge","--no-commit","--no-ff",Upstream);
  if(!merge.Ok&&!File.Exists(Path.Combine(git.Ask("rev-parse","--absolute-git-dir"),"MERGE_HEAD")))throw new InvalidOperationException(Blocked(merge));
  try{
   Resolve();Project check;var folder=FolderProject.Open(manifest,out check);check.Release();
   var done=git.Tell(null,"commit","--no-edit","-q");if(!done.Ok)throw new InvalidOperationException(done.All);
  }catch(Exception e){
   git.Tell(null,"merge","--abort");
   throw new InvalidOperationException(BF("The two versions could not be joined. Nothing changed in your project.","Não consegui juntar as duas versões. Nada mudou no seu projeto.")+"\n\n"+e.GetBaseException().Message,e);
  }
  Reload=Joined=true;return true;
 }
 static string Blocked(GitTool.Answer a){
  return a.All.Contains("overwritten")||a.All.Contains("unstaged")||a.All.Contains("uncommitted")?BF("You have changes that were not sent and touch the same files. Select them all and send first.","Você tem mudanças não enviadas nos mesmos arquivos. Marque tudo e envie primeiro."):a.All;
 }
 byte[] Stage(int n,string path){var a=git.Run(null,"show",":"+n+":"+path);return a.Ok?a.Data:null;}
 void Resolve(){
  var paths=git.Run(null,"diff","--name-only","--diff-filter=U","-z").Out.Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();var hard=new List<string>();
  string box=Path.Combine(git.Folder,"Library","Conflicts",DateTime.Now.ToString("yyyy-MM-dd HHmmss"));
  Action<string,byte[]> write=(p,data)=>{string file=Path.Combine(git.Folder,p.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,data);git.Run(null,"add","-A","--",":(literal)"+p);};
  Action<string,byte[]> keep=(p,data)=>{if(data==null)return;string file=Path.Combine(box,p.Replace('/',Path.DirectorySeparatorChar));Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllBytes(file,data);};
  foreach(var path in paths){
   byte[] old=Stage(1,path),mine=Stage(2,path),theirs=Stage(3,path);
   // Deleted by one and changed by the other: the work stays.
   if(mine==null&&theirs==null){git.Run(null,"rm","-q","--cached","--",path);continue;}
   if(mine==null||theirs==null){write(path,mine??theirs);continue;}
   bool model=own.Contains(Path.GetExtension(path).ToLowerInvariant());
   if(old==null&&(!model||path.EndsWith(".prefab")&&XmlMerge.Identity(mine)!=XmlMerge.Identity(theirs))){
    // Two different files with the same name. Both stay.
    if(mine.SequenceEqual(theirs)){write(path,mine);continue;}
    if(path.EndsWith(".cs")){hard.Add(path);continue;}
    string stem=path.Substring(0,path.Length-Path.GetExtension(path).Length),ext=Path.GetExtension(path),other=path;for(int n=2;File.Exists(Path.Combine(git.Folder,other));n++)other=stem+" ("+n+")"+ext;
    write(path,mine);write(other,theirs);git.Say("  + "+other);continue;
   }
   if(old==null&&path.EndsWith(".scene")&&XmlMerge.Identity(mine)!=XmlMerge.Identity(theirs)){write(path,mine);keep(path,theirs);Clashes.Add(path);continue;}
   if(model){var join=new XmlMerge();write(path,join.Join(old,mine,theirs));if(join.Clashes.Count>0){keep(path,theirs);Clashes.AddRange(join.Clashes.Where(c=>!c.EndsWith("/ Active")).Select(c=>Path.GetFileNameWithoutExtension(path)+": "+c));}continue;}
   hard.Add(path);
  }
  if(hard.Count>0){
   var take=Choose==null?new HashSet<string>():Choose(hard.ToArray());if(take==null)throw new OperationCanceledException(BF("Canceled.","Cancelado."));
   foreach(var path in hard){bool other=take.Contains(path);keep(path,Stage(other?2:3,path));write(path,Stage(other?3:2,path));git.Say("  "+(other?BF("theirs: ","do outro: "):BF("yours: ","sua: "))+path);}
  }
  if(Clashes.Count>0)git.Say(BF("  Both changed the same thing, yours stayed: ","  Os dois mudaram a mesma coisa, ficou a sua: ")+String.Join("; ",Clashes.Take(6))+(Clashes.Count>6?"…":""));
  if(Directory.Exists(box))git.Say(BF("  The other versions were kept in ","  As outras versões ficaram em ")+"Library/Conflicts");
 }
 internal void Push(){
  for(int turn=0;;turn++){
   var a=git.Tell(null,"push","-u","origin","HEAD");if(a.Ok)return;
   // The other person sent something in the meantime.
   if(turn<2&&(a.Error.Contains("fetch first")||a.Error.Contains("non-fast-forward")||a.Error.Contains("rejected"))){Fetch();Integrate();continue;}
   throw new InvalidOperationException(BF("Git could not send. Check the sign-in of Git on this computer and your access to the repository.","O Git não conseguiu enviar. Confira o login do Git neste computador e se você tem acesso ao repositório.")+"\n\n"+GitTool.Hide(a.Error.Trim()));
  }
 }
}
partial class Studio {
 readonly Panel gitPane=new Panel();readonly ListView gitList=new ListView();readonly TextBox gitMessage=new TextBox();readonly CheckBox gitAuto=new CheckBox();
 readonly Label gitStatus=new Label(),gitEmpty=new Label();Button gitSend,gitPull,gitLook,gitMore,gitStart,gitClone;
 readonly HashSet<string> gitSkipped=new HashSet<string>();readonly System.Windows.Forms.Timer gitTimer=new System.Windows.Forms.Timer{Interval=1000};
 bool gitBusy,gitFilling,gitStale=true,gitQuiet;int gitWait=20,gitBehind;string gitSeen="";
 GitTool Git(){return folder==null?null:new GitTool(Path.GetDirectoryName(folder.FileName)){Say=Echo};}
 // Console line without the arrow. Can be called from any thread.
 void Echo(string text){
  if(InvokeRequired){BeginInvoke(new Action(()=>Echo(text)));return;}
  if(output.TextLength>24000)output.Text=output.Text.Substring(output.TextLength-12000);
  output.AppendText(text+Environment.NewLine);output.SelectionStart=output.TextLength;output.ScrollToCaret();
 }
 void InitGit(){
  var pane=gitPane;pane.BackColor=panel;ports['G'].Controls.Add(pane);
  gitSend=Btn(pane,"",8,6,92,SendWork,true);gitPull=Btn(pane,"",106,6,82,PullWork);gitLook=Btn(pane,"↻",194,6,34,()=>{gitStale=true;LookForChanges();});gitMore=Btn(pane,"•••",234,6,36,GitMenu);
  Put(pane,gitAuto,280,8,170,26);gitAuto.CheckedChanged+=delegate{if(!gitFilling){WriteGitSettings();gitWait=1;}};
  Put(pane,gitStatus,460,11,200,22);gitStatus.ForeColor=dim;gitStatus.AutoEllipsis=true;
  Put(pane,gitMessage,10,46,300,24);gitMessage.BackColor=ink;gitMessage.ForeColor=Color.White;gitMessage.BorderStyle=BorderStyle.FixedSingle;gitMessage.MaxLength=200;
  gitMessage.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Safe(SendWork);}};
  Put(pane,gitList,8,78,300,100);gitList.View=View.Details;gitList.HeaderStyle=ColumnHeaderStyle.None;gitList.CheckBoxes=true;gitList.FullRowSelect=true;gitList.BackColor=ink;gitList.ForeColor=Color.Gainsboro;gitList.BorderStyle=BorderStyle.None;gitList.Columns.Add("",400);gitList.ShowItemToolTips=true;
  gitList.ItemChecked+=(s,e)=>{if(gitFilling)return;var path=(string)e.Item.Tag;if(e.Item.Checked)gitSkipped.Remove(path);else gitSkipped.Add(path);GitButtons();};
  var menu=ExtraMenu();gitList.ContextMenuStrip=menu;Command(menu,BF("Select all","Marcar tudo"),()=>CheckAll(true));Command(menu,BF("Select none","Desmarcar tudo"),()=>CheckAll(false));
  Command(menu,BF("Only these","Só estes"),()=>{var keep=gitList.SelectedItems.Cast<ListViewItem>().ToArray();CheckAll(false);foreach(var i in keep)i.Checked=true;},"",()=>gitList.SelectedItems.Count>0);
  Put(pane,gitEmpty,16,50,400,60);gitEmpty.ForeColor=dim;
  gitStart=Btn(pane,"",16,104,210,StartGit,true);gitClone=Btn(pane,"",236,104,210,()=>CloneProject());
  gitTimer.Tick+=delegate{GitTick();};if(!testing)gitTimer.Start();FormClosed+=delegate{gitTimer.Dispose();};
  GitTexts();
 }
 void GitTexts(){
  if(gitSend==null)return;
  gitSend.Text=BF("Send","Enviar");gitPull.Text=BF("Receive","Puxar");gitAuto.Text=BF("Receive by itself","Receber sozinho");gitClone.Text=BF("Download a project…","Baixar um projeto…");
  hints.SetToolTip(gitSend,BF("Saves, adds the marked files, commits and pushes","Salva, faz git add do que está marcado, commit e push"));hints.SetToolTip(gitPull,BF("Fetches and joins the other person's work","Busca e junta o trabalho da outra pessoa"));
  hints.SetToolTip(gitAuto,BF("Checks every minute and updates the project when you have nothing pending","Confere a cada minuto e atualiza o projeto quando você não tem nada pendente"));
  Cue(gitMessage,BF("What changed? (optional)","O que mudou? (opcional)"));hints.SetToolTip(gitMessage,BF("What changed? (optional)","O que mudou? (opcional)"));hints.SetToolTip(gitLook,BF("Look for changes","Procurar mudanças"));ShowGit();
 }
 void FitGit(int w,int h){
  gitPane.SetBounds(0,0,Math.Max(280,w),Math.Max(120,h));w=gitPane.Width;h=gitPane.Height;bool wide=w>560;
  gitAuto.Location=wide?new Point(280,8):new Point(8,40);gitStatus.SetBounds(wide?456:180,wide?11:43,Math.Max(40,w-(wide?464:188)),22);
  int y=wide?44:72;gitMessage.SetBounds(10,y,w-20,24);gitList.SetBounds(8,y+31,w-16,Math.Max(30,h-y-37));gitList.Columns[0].Width=Math.Max(100,gitList.Width-26);
  gitEmpty.SetBounds(16,wide?46:72,w-32,48);gitStart.Location=new Point(16,gitEmpty.Bottom+4);gitClone.Location=w>470?new Point(236,gitEmpty.Bottom+4):new Point(16,gitEmpty.Bottom+42);
 }
 bool GitReady{get{var g=Git();return g!=null&&folder.UsesLibraryPaths&&GitTool.Find()!=null&&g.Repository;}}
 void ShowGit(){
  if(gitSend==null)return;bool ready=GitReady,tool=GitTool.Find()!=null;
  foreach(Control c in new Control[]{gitSend,gitPull,gitLook,gitMore,gitAuto,gitStatus,gitMessage,gitList})c.Visible=ready;
  if(ready){gitFilling=true;try{gitAuto.Checked=!File.Exists(GitSettings)||File.ReadAllText(GitSettings).Trim()!="off";}catch(IOException){}gitFilling=false;}
  gitEmpty.Visible=gitStart.Visible=!ready;gitClone.Visible=!ready&&tool;if(ready)return;
  gitEmpty.Text=!tool?BF("Git is not installed on this computer. Install it once and come back here.","O Git não está instalado neste computador. Instale uma vez e volte aqui."):folder==null?BF("Save the project as a folder to work together.","Salve o projeto como pasta para trabalhar em conjunto."):
   !folder.UsesLibraryPaths?BF("Organize the project folders first.","Organize as pastas do projeto primeiro."):BF("Turn this project into a shared one. Afterwards you paste the address of the repository.","Transforme este projeto em compartilhado. Depois você cola o endereço do repositório.");
  gitStart.Text=!tool?BF("Install Git","Instalar o Git"):folder==null?BF("Save as folder…","Salvar como pasta…"):!folder.UsesLibraryPaths?BF("Organize now","Organizar agora"):BF("Start here","Começar aqui");
 }
 void StartGit(){
  if(GitTool.Find(true)==null){InstallGit();return;}
  if(folder==null){SaveFolderCopy();ShowGit();return;}
  if(!folder.UsesLibraryPaths){OrganizeFolders(false);ShowGit();return;}
  var git=Git();if(!KnowsWho(git))return;new TeamWork(git,folder.FileName).Prepare();ShowGit();gitStale=true;LookForChanges();
  if(git.Remote=="")SetRemote();
 }
 void InstallGit(){
  if(MessageBox.Show(this,BF("Install Git for Windows from its official source, using the Windows package installer (winget)?","Instalar o Git para Windows da fonte oficial, pelo instalador de pacotes do Windows (winget)?"),"Git",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  try{
   var process=Process.Start(new ProcessStartInfo("winget","install --id Git.Git -e --source winget --accept-source-agreements --accept-package-agreements"){UseShellExecute=true});
   Message(BF("Installing Git. When the window closes, click again.","Instalando o Git. Quando a janela fechar, clique de novo."));
   ThreadPool.QueueUserWorkItem(delegate{process.WaitForExit();GitTool.Find(true);BeginInvoke(new Action(()=>{ShowGit();if(GitTool.Find()!=null)Message(BF("Git installed.","Git instalado."));}));});
  }catch(System.ComponentModel.Win32Exception){Process.Start("https://git-scm.com/download/win");}
 }
 // Git writes who made each change. This is a name, not an account.
 bool KnowsWho(GitTool git){
  if(git.Ask("config","user.name")!=""&&git.Ask("config","user.email")!="")return true;if(testing)return false;
  bool ok=false;
  using(var d=Config(BF("Who are you?","Quem é você?"),190)){
   d.ClientSize=new Size(420,190);Hint(d,BF("Git writes this name in what you send. It is not a login.","O Git escreve este nome no que você envia. Não é um login."),18,12,384,36);
   Title(d,BF("Name","Nome"),18,54,80);var name=Put(d,new TextBox{Text=Environment.UserName},104,54,296,26);StyleField(name);
   Title(d,"E-mail",18,90,80);var mail=Put(d,new TextBox(),104,90,296,26);StyleField(mail);
   d.CancelButton=Btn(d,Ui.T("Cancel"),160,140,110,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),280,140,120,()=>{
    if(name.Text.Trim()==""||!mail.Text.Contains("@"))return;if(!git.Repository)new TeamWork(git,folder.FileName).Prepare();
    git.Run(null,"config","user.name",name.Text.Trim());git.Run(null,"config","user.email",mail.Text.Trim());ok=true;d.Close();
   },true);d.ShowDialog(this);
  }
  return ok;
 }
 void SetRemote(){
  var git=Git();if(git==null)return;string now=git.Remote,url=Ask(BF("Address of the repository (https://… or git@…)","Endereço do repositório (https://… ou git@…)"),now);if(url==""||url==now)return;
  if(url.StartsWith("-"))throw new InvalidOperationException(BF("Invalid address.","Endereço inválido."));
  git.Tell(null,"remote",now==""?"add":"set-url","origin",url);Message(BF("Address saved. Click Send to share the project.","Endereço guardado. Clique em Enviar para compartilhar o projeto."));gitWait=1;
 }
 string GitSettings{get{return Path.Combine(Path.GetDirectoryName(folder.FileName),"Library","git-receive.txt");}}
 void WriteGitSettings(){if(folder==null)return;try{Directory.CreateDirectory(Path.GetDirectoryName(GitSettings));File.WriteAllText(GitSettings,gitAuto.Checked?"on":"off");}catch(IOException){}catch(UnauthorizedAccessException){}}
 void CheckAll(bool on){gitFilling=true;gitList.BeginUpdate();foreach(ListViewItem i in gitList.Items){i.Checked=on;if(on)gitSkipped.Remove((string)i.Tag);else gitSkipped.Add((string)i.Tag);}gitList.EndUpdate();gitFilling=false;GitButtons();}
 void GitButtons(){
  int on=gitList.CheckedItems.Count,all=gitList.Items.Count;gitSend.Enabled=gitPull.Enabled=!gitBusy&&run==null;
  gitStatus.Text=gitBusy?BF("Working…","Trabalhando…"):gitBehind>0?gitBehind+BF(" new from the other side • Receive"," novidade(s) do outro lado • Puxar"):all==0?BF("Everything sent","Tudo enviado"):on+" / "+all+BF(" to send"," para enviar");
  gitStatus.ForeColor=gitBehind>0&&!gitBusy?Color.Gold:dim;
 }
 string Friendly(string path){
  if(path.StartsWith("Assets/"))return path.Substring(7);if(path.StartsWith("Scenes/")){var parts=path.Split('/');return BF("Scene ","Cena ")+parts[1].Replace(".scene","")+(parts.Length>3?"  ("+parts[parts.Length-1].Replace(".xml","")+")":"");}
  if(path=="Settings/Project.xml")return BF("Project list and settings","Lista e ajustes do projeto");if(path.StartsWith("Settings/Animations/"))return BF("Animation ","Animação ")+path.Substring(20,8);return path;
 }
 void LookForChanges(){
  if(gitBusy||!GitReady)return;gitStale=false;var git=Git();if(folder==null)return;
  Background(git,()=>git.Changes(),(list,error)=>{if(error==null)FillChanges(list);GitButtons();},true);
 }
 void FillChanges(List<KeyValuePair<string,char>> list){
  string seen=String.Join("|",list.Select(x=>x.Value+x.Key));if(seen==gitSeen&&gitList.Items.Count==list.Count)return;gitSeen=seen;
  gitFilling=true;gitList.BeginUpdate();gitList.Items.Clear();
  foreach(var c in list.Take(3000)){
   string kind=c.Value=='+'?BF("new","novo"):c.Value=='-'?BF("deleted","apagado"):BF("changed","mudou");
   gitList.Items.Add(new ListViewItem(kind+"   "+Friendly(c.Key)){Tag=c.Key,Checked=!gitSkipped.Contains(c.Key),ToolTipText=c.Key,ForeColor=c.Value=='+'?mint:c.Value=='-'?Color.LightSalmon:Color.Gainsboro});
  }
  gitList.EndUpdate();gitFilling=false;
 }
 // Git runs beside the editor. The project folder is not read while it writes.
 void Background<T>(GitTool git,Func<T> work,Action<T,Exception> done,bool quiet=false){
  if(gitBusy)return;gitBusy=true;if(!quiet){GitButtons();gitSend.Enabled=gitPull.Enabled=false;}
  Action job=()=>{
   T value=default(T);Exception error=null;try{value=work();}catch(Exception e){error=e;}
   Action finish=()=>{gitBusy=false;try{done(value,error);}finally{if(!IsDisposed)GitButtons();}};
   if(testing)finish();else try{BeginInvoke(finish);}catch(InvalidOperationException){}
  };
  if(testing)job();else ThreadPool.QueueUserWorkItem(delegate{job();});
 }
 HashSet<string> ChooseSides(string[] files){
  if(testing)return testSides==null?new HashSet<string>():testSides(files);
  HashSet<string> result=null;
  Invoke(new Action(()=>{
   using(var d=Config(BF("Both changed these files","Os dois mudaram estes arquivos"),380)){
    d.ClientSize=new Size(560,380);Hint(d,BF("These cannot be joined. Mark the ones where the OTHER person's version should stay. The version left out is kept in Library/Conflicts.","Estes não dá para juntar. Marque os que devem ficar com a versão da OUTRA pessoa. A versão que sair fica guardada em Library/Conflicts."),18,12,524,54);
    var list=Put(d,new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BackColor=ink,ForeColor=Color.White,BorderStyle=BorderStyle.None},18,72,524,246);foreach(var f in files)list.Items.Add(f);
    d.CancelButton=Btn(d,BF("Cancel everything","Cancelar tudo"),230,332,150,d.Close);d.AcceptButton=Btn(d,Ui.T("Apply"),392,332,150,()=>{result=new HashSet<string>(list.CheckedItems.Cast<string>());d.Close();},true);d.ShowDialog(this);
   }
  }));
  return result;
 }
 Func<string[],HashSet<string>> testSides;
 void AfterGit(TeamWork team,Exception error,string done){
  gitStale=true;gitWait=60;
  if(team.Reload)ReloadProject(team.Joined);
  if(error!=null){Message(error.Message.Replace("\n","  "));if(!testing)MessageBox.Show(this,error.Message,"Git",MessageBoxButtons.OK,MessageBoxIcon.Information);else throw error;}
  else if(done!=null)Message(done);
  LookForChanges();if(team.Reload)OfferUpdate();
 }
 // Opens what arrived and stays in the same scene.
 void ReloadProject(bool retile){
  string id=scene.SceneId,file=path;var spot=browsePath;OpenDocument(file);
  int at=p.Scenes.FindIndex(s=>s.SceneId==id);if(at>=0&&at!=p.Active){p.Active=at;RefreshScenes();history.Reset(p,SelectionIndex);}
  // Terrain painted by both needs new edges where it met.
  if(retile&&p.Prefabs.Any(m=>m.AutoTile!=null)){foreach(var m in p.Prefabs)p.RefreshAutoTiles(m);Track(BF("Join terrain","Juntar terreno"));view.Invalidate();}
  if(LibraryPaths().Contains(spot))Browse(false,spot,false);dirty=history.Dirty;Caption();
 }
 string[] MarkedFiles(){return gitList.Items.Cast<ListViewItem>().Where(i=>i.Checked).Select(i=>(string)i.Tag).ToArray();}
 void SendWork(){
  if(gitBusy||run!=null||!GitReady)return;var git=Git();if(!KnowsWho(git))return;
  ManualSave(path);var team=new TeamWork(git,folder.FileName){Choose=ChooseSides};team.Prepare();
  // The save may have created files that are not in the list yet.
  FillChanges(git.Changes());var marked=MarkedFiles();bool all=marked.Length==gitList.Items.Count&&gitSkipped.Count==0;string message=gitMessage.Text.Trim();if(message=="")message=BF("Update of ","Atualização de ")+DateTime.Now.ToString("dd/MM HH:mm");
  if(marked.Length==0&&gitList.Items.Count>0){Message(BF("Mark what you want to send.","Marque o que você quer enviar."));return;}
  ActivatePanel('C');Echo("");
  Background(git,()=>{
   bool made=marked.Length>0&&team.Commit(marked,all,message);
   if(git.Remote=="")return made?BF("Saved only on this computer. Set the address in ••• to send.","Guardado só neste computador. Coloque o endereço em ••• para enviar."):BF("Nothing to send.","Nada para enviar.");
   team.Fetch();if(team.RemoteBranch)team.Integrate();
   if(team.Ahead==0)return BF("Nothing to send.","Nada para enviar.");
   int n=team.Ahead;team.Push();return BF("Sent • ","Enviado • ")+n+BF(" commit(s) to "," commit(s) para ")+GitTool.Hide(git.Remote);
  },(text,error)=>{if(error==null)gitMessage.Clear();gitBehind=0;AfterGit(team,error,text);});
 }
 void PullWork(){
  if(gitBusy||run!=null||!GitReady)return;var git=Git();if(git.Remote==""){SetRemote();return;}
  if(dirty)ManualSave(path);var pending=git.Changes();var team=new TeamWork(git,folder.FileName){Choose=ChooseSides};bool commit=false;
  if(pending.Count>0){
   if(!testing&&MessageBox.Show(this,BF("You have changes that were not sent. Keep them in a commit on this computer and join them with the other person's work?","Você tem mudanças que ainda não enviou. Quer guardar num commit neste computador e juntar com o trabalho da outra pessoa?"),"Git",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   if(!KnowsWho(git))return;commit=true;
  }
  ActivatePanel('C');Echo("");
  Background(git,()=>{
   if(commit)team.Commit(new string[0],true,BF("My changes","Minhas mudanças"));
   team.Fetch();return team.Integrate()?BF("Project updated with the other person's work.","Projeto atualizado com o trabalho da outra pessoa."):BF("You already have everything.","Você já tem tudo.");
  },(text,error)=>{gitBehind=0;AfterGit(team,error,text);});
 }
 // Every minute: looks at the address, and updates alone only when nothing of yours is in the way.
 void GitTick(){
  if(p==null||bundle!=null||gitBusy||run!=null||layoutRoot==null)return;
  if(gitStale||(!dirty&&gitList.Visible&&gitWait%5==0))LookForChanges();
  if(--gitWait>0||!GitReady)return;gitWait=60;var git=Git();git.Silent=true;git.Say=t=>{};var team=new TeamWork(git,folder.FileName);bool auto=gitAuto.Checked;string file=folder.FileName;
  Background(git,()=>{
   if(git.Remote==""||!git.Run(null,"fetch","-q","origin").Ok)return -1;return team.Behind;
  },(n,error)=>{
   if(error!=null||n<0){if(!gitQuiet&&error==null&&n<0){gitQuiet=true;}return;}
   gitQuiet=false;bool news=n>0&&n!=gitBehind;gitBehind=n;GitButtons();if(n==0)return;
   if(auto&&CanReceive()&&folder!=null&&folder.FileName==file&&git.Changes().Count==0&&team.Ahead==0){
    var visible=Git();var mine=new TeamWork(visible,file);Echo("");
    Background(visible,()=>mine.Integrate(),(ok,problem)=>{gitBehind=0;AfterGit(mine,problem,BF("Project updated by itself.","Projeto atualizado sozinho."));});
   }else if(news)Message(BF("The other person sent something. Open the Git tab and click Receive.","A outra pessoa enviou novidades. Abra a aba Git e clique em Puxar."));
  },true);
 }
 bool CanReceive(){return !dirty&&!unfinished&&batch==0&&!drag&&!stroking&&!Painting&&!freeMode&&!regionActive&&!boxActive&&moving==null&&Enabled&&!Application.OpenForms.Cast<Form>().Any(f=>f.Modal)&&!inputs.Any(i=>i.Focused);}
 void GitMenu(){
  var menu=ExtraMenu();menus.Remove(menu);var git=Git();
  Command(menu,BF("Address of the repository…","Endereço do repositório…"),SetRemote);
  Command(menu,BF("Show history in the console","Mostrar histórico no console"),()=>{Echo("");git.Tell(null,"log","--date=format:%d/%m %H:%M","--format=%h  %ad  %an  %s","-20");ActivatePanel('C');});
  Command(menu,BF("Show status in the console","Mostrar status no console"),()=>{Echo("");git.Tell(null,"status","-sb");ActivatePanel('C');});
  Command(menu,BF("Only git add of the marked files","Só git add do que está marcado"),()=>{Echo("");foreach(var group in MarkedFiles().Select((f,i)=>new{f,i}).GroupBy(x=>x.i/60))git.Tell(null,new[]{"add","-v","-A","--"}.Concat(group.Select(x=>x.f)).ToArray());ActivatePanel('C');});
  menu.Items.Add(new ToolStripSeparator());
  Command(menu,BF("Send this version of the editor to the team…","Mandar esta versão do editor para a equipe…"),ShareEditor);
  Command(menu,BF("Download a project…","Baixar um projeto…"),()=>CloneProject());
  menu.Closed+=delegate{BeginInvoke((Action)(()=>menu.Dispose()));};menu.Show(gitMore,0,gitMore.Height);
 }
 // Copies a project from its address to a new folder and opens it.
 bool CloneProject(){
  if(GitTool.Find(true)==null){InstallGit();return false;}if(p!=null&&!Confirm())return false;
  string url=Ask(BF("Address of the project (https://… or git@…)","Endereço do projeto (https://… ou git@…)"),"");if(url=="")return false;if(url.StartsWith("-"))throw new InvalidOperationException(BF("Invalid address.","Endereço inválido."));
  using(var pick2=new FolderBrowserDialog{Description=BF("Where should the project folder be created?","Onde a pasta do projeto deve ser criada?")}){
   if(pick2.ShowDialog(this)!=DialogResult.OK)return false;
   string file;Cursor=Cursors.WaitCursor;try{file=Clone(url,pick2.SelectedPath);}finally{Cursor=Cursors.Default;}
   OpenDocument(file);ShowGit();gitStale=true;return true;
  }
 }
 string Clone(string url,string place){
  string name=Regex.Replace(url.TrimEnd('/','\\').Split('/','\\',':').Last(),@"\.git$","");foreach(var c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');if(name.Trim(' ','.')=="")name="Projeto";
  string dest=Path.Combine(place,name);for(int n=2;Directory.Exists(dest)&&Directory.EnumerateFileSystemEntries(dest).Any();n++)dest=Path.Combine(place,name+" "+n);
  var git=new GitTool(place){Say=Echo};var a=git.Tell(null,"clone","--",url,dest);
  if(!a.Ok)throw new InvalidOperationException(BF("Git could not download the project. Check the address and the sign-in of Git on this computer.","O Git não conseguiu baixar o projeto. Confira o endereço e o login do Git neste computador.")+"\n\n"+GitTool.Hide(a.Error.Trim()));
  var file=Directory.GetFiles(dest,"*.ely").FirstOrDefault();if(file==null)throw new InvalidOperationException(BF("There is no Astéria project at this address yet. The files are in ","Ainda não há projeto da Astéria neste endereço. Os arquivos ficaram em ")+dest);
  return file;
 }
}
