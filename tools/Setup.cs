using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly:AssemblyTitle("Instalador da Astéria")]
[assembly:AssemblyDescription("Instalador da Astéria Engine")]
[assembly:AssemblyCompany("rdramos1")]
[assembly:AssemblyProduct("Astéria Engine")]
[assembly:AssemblyCopyright("github.com/rdramos1/AsteriaEngine")]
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
   using(var process=Process.Start(new ProcessStartInfo("winget","install --id Git.Git -e --silent --source winget --accept-source-agreements --accept-package-agreements"){UseShellExecute=false,CreateNoWindow=true}))process.WaitForExit();
  }catch(System.ComponentModel.Win32Exception){}
  return FindGit()!=null;
 }
 // Windows 10 and 11 already include it. Only an old Windows can be behind.
 internal static bool DotNetReady(){
  if(Type.GetType("Mono.Runtime")!=null)return true;
  var release=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release",0);return release is int&&(int)release>=393295;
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
 static class Look {
  internal static readonly Color Back=Color.FromArgb(22,20,34),Line=Color.FromArgb(58,54,82),Soft=Color.FromArgb(166,162,190),Accent=Color.FromArgb(190,174,255),Deep=Color.FromArgb(124,92,230),Bad=Color.FromArgb(255,160,140);
  internal static float Scale=1;
  internal static int S(float v){return (int)Math.Round(v*Scale);}
  internal static Font Face(float size,bool strong){return new Font(strong?"Segoe UI Semibold":"Segoe UI",size*Scale,FontStyle.Regular,GraphicsUnit.Pixel);}
  internal static GraphicsPath Round(RectangleF r,float d){var p=new GraphicsPath();d=Math.Min(d,Math.Min(r.Width,r.Height));p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  internal static void Tick(Graphics g,RectangleF r,Color color){using(var pen=new Pen(color,r.Width*.14f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(pen,new[]{new PointF(r.X+r.Width*.24f,r.Y+r.Height*.52f),new PointF(r.X+r.Width*.43f,r.Y+r.Height*.7f),new PointF(r.X+r.Width*.76f,r.Y+r.Height*.32f)});}
 }
 // Night sky with the logo. The stars blink slowly.
 sealed class Sky:Control {
  readonly PointF[] stars;readonly float[] sizes;readonly Bitmap logo;readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=60};float time;Bitmap ground;
  internal Sky(Bitmap picture){
   DoubleBuffered=true;TabStop=false;logo=picture;var random=new Random(7);stars=Enumerable.Range(0,70).Select(i=>new PointF((float)random.NextDouble(),(float)random.NextDouble())).ToArray();sizes=stars.Select(p=>.7f+(float)Math.Pow(random.NextDouble(),3)*2.4f).ToArray();
   timer.Tick+=delegate{time+=.06f;Invalidate();};timer.Start();
  }
  protected override void Dispose(bool all){if(all){timer.Dispose();if(ground!=null)ground.Dispose();if(logo!=null)logo.Dispose();}base.Dispose(all);}
  void Prepare(){
   ground=new Bitmap(Width,Height);using(var g=Graphics.FromImage(ground)){
    g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    using(var fill=new LinearGradientBrush(new Rectangle(0,0,Width,Height),Color.FromArgb(38,26,84),Color.FromArgb(112,62,158),65f))g.FillRectangle(fill,0,0,Width,Height);
    Glow(g,Width*.5f,Height*.4f,Width*.75f,Color.FromArgb(120,170,130,255));Glow(g,Width*.95f,Height*.98f,Width*.8f,Color.FromArgb(95,255,150,190));
    if(logo!=null){int size=Look.S(128);g.DrawImage(logo,(Width-size)/2,(int)(Height*.4f)-size/2,size,size);}
    using(var name=Look.Face(27,true))using(var small=Look.Face(13,false))using(var center=new StringFormat{Alignment=StringAlignment.Center})using(var pale=new SolidBrush(Color.FromArgb(225,214,255))){g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;g.DrawString("Astéria",name,Brushes.White,Width/2f,Height*.4f+Look.S(74),center);g.DrawString("Engine "+Version,small,pale,Width/2f,Height*.4f+Look.S(112),center);}
   }
  }
  static void Glow(Graphics g,float x,float y,float r,Color color){using(var path=new GraphicsPath()){path.AddEllipse(x-r,y-r,r*2,r*2);using(var b=new PathGradientBrush(path){CenterColor=color,SurroundColors=new[]{Color.FromArgb(0,color)}})g.FillPath(b,path);}}
  protected override void OnPaint(PaintEventArgs e){
   if(Width<1||Height<1)return;if(ground==null||ground.Width!=Width||ground.Height!=Height){if(ground!=null)ground.Dispose();Prepare();}
   var g=e.Graphics;g.DrawImageUnscaled(ground,0,0);g.SmoothingMode=SmoothingMode.AntiAlias;
   for(int i=0;i<stars.Length;i++){
    float x=stars[i].X*Width,y=stars[i].Y*Height;if(Math.Abs(x-Width/2f)<Look.S(74)&&y>Height*.4f-Look.S(66)&&y<Height*.4f+Look.S(134))continue;
    float r=sizes[i]*Look.Scale;using(var b=new SolidBrush(Color.FromArgb((int)(120+100*Math.Sin(time*(.5+i%5*.22)+i)),255,248,255))){g.FillEllipse(b,x-r/2,y-r/2,r,r);if(sizes[i]>2.1f){g.FillEllipse(b,x-r*2.2f,y-r*.12f,r*4.4f,r*.24f);g.FillEllipse(b,x-r*.12f,y-r*2.2f,r*.24f,r*4.4f);}}
   }
  }
 }
 // A normal check box with another drawing, so the keyboard and screen readers still work.
 sealed class Switch:CheckBox {
  internal string Note="";bool hot;
  internal Switch(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);AutoSize=false;Cursor=Cursors.Hand;}
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Look.Back);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var box=Look.Round(new RectangleF(.5f,.5f,Width-1.5f,Height-1.5f),Look.S(20)))using(var fill=new SolidBrush(hot&&Enabled?Color.FromArgb(42,38,62):Color.FromArgb(33,30,49)))using(var edge=new Pen(Focused&&ShowFocusCues?Look.Accent:Look.Line)){g.FillPath(fill,box);g.DrawPath(edge,box);}
   float w=Look.S(38),h=Look.S(22),x=Width-w-Look.S(16),y=(Height-h)/2;
   if(Enabled){using(var track=Look.Round(new RectangleF(x,y,w,h),h))using(var fill=new SolidBrush(Checked?Look.Deep:Color.FromArgb(78,74,100)))g.FillPath(fill,track);float d=h-Look.S(6);g.FillEllipse(Brushes.White,Checked?x+w-d-Look.S(3):x+Look.S(3),y+Look.S(3),d,d);}
   else Look.Tick(g,new RectangleF(x+w-h,y,h,h),Look.Accent);
   int left=Look.S(16),room=(int)x-left-Look.S(8);
   TextRenderer.DrawText(g,Text,Font,new Rectangle(left,Look.S(8),room,Look.S(22)),Color.White,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
   using(var small=Look.Face(12,false))TextRenderer.DrawText(g,Note,small,new Rectangle(left,Look.S(29),room,Look.S(19)),Look.Soft,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding);
  }
 }
 sealed class Pill:Button {
  internal bool Main;bool hot,down;
  internal Pill(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;}
  protected override void OnMouseEnter(EventArgs e){hot=true;Invalidate();base.OnMouseEnter(e);}
  protected override void OnMouseLeave(EventArgs e){hot=down=false;Invalidate();base.OnMouseLeave(e);}
  protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
  protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Look.Back);g.SmoothingMode=SmoothingMode.AntiAlias;var r=new RectangleF(.5f,.5f,Width-1.5f,Height-1.5f);
   if(Main){
    int more=!Enabled?-40:down?-14:hot?16:0;Func<int,int> c=v=>Math.Max(0,Math.Min(255,v+more));
    using(var path=Look.Round(r,Look.S(20)))using(var fill=new LinearGradientBrush(new RectangleF(0,0,Width,Height),Color.FromArgb(c(118),c(84),c(228)),Color.FromArgb(c(176),c(88),c(204)),0f))g.FillPath(fill,path);
   }else if(hot&&Enabled)using(var path=Look.Round(r,Look.S(12)))using(var fill=new SolidBrush(Color.FromArgb(52,48,74)))g.FillPath(fill,path);
   if(Focused&&ShowFocusCues)using(var path=Look.Round(new RectangleF(2.5f,2.5f,Width-5.5f,Height-5.5f),Look.S(16)))using(var pen=new Pen(Color.White))g.DrawPath(pen,path);
   TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?(Main?Color.White:Look.Soft):Color.FromArgb(190,186,210),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
  }
 }
 // The list shown while it works: done, now and next.
 sealed class Steps:Control {
  internal string[] Names=new string[0];internal int Now;internal bool Failed;float turn;readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer{Interval=30};
  internal Steps(){DoubleBuffered=true;TabStop=false;timer.Tick+=delegate{turn=(turn+8)%360;Invalidate();};VisibleChanged+=delegate{timer.Enabled=Visible;};}
  protected override void Dispose(bool all){if(all)timer.Dispose();base.Dispose(all);}
  protected override void OnPaint(PaintEventArgs e){
   var g=e.Graphics;g.Clear(Look.Back);g.SmoothingMode=SmoothingMode.AntiAlias;int row=Look.S(46),d=Look.S(24);
   for(int i=0;i<Names.Length;i++){
    var r=new RectangleF(Look.S(2),i*row+(row-d)/2f,d,d);
    if(i<Now){using(var fill=new SolidBrush(Look.Deep))g.FillEllipse(fill,r);Look.Tick(g,r,Color.White);}
    else using(var ring=new Pen(Look.Line,Look.S(3))){g.DrawEllipse(ring,r);if(i==Now)using(var arc=new Pen(Failed?Look.Bad:Look.Accent,Look.S(3)){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(arc,r,Failed?0:turn,Failed?360:100);}
    TextRenderer.DrawText(g,Names[i],Font,new Rectangle(Look.S(42),i*row,Width-Look.S(42),row),i<=Now?Color.White:Look.Soft,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
   }
  }
 }
 sealed class Window:Form {
  [DllImport("user32.dll")]static extern bool ReleaseCapture();
  [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr a,IntPtr b);
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int name,ref int value,int size);
  readonly Switch desktop,files,git;readonly Label title,state;readonly Pill go,close,small;readonly Steps steps;bool done,busy;
  T2 Add<T2>(T2 c,float x,float y,float w,float h) where T2:Control{c.SetBounds(Look.S(x),Look.S(y),Look.S(w),Look.S(h));Controls.Add(c);return c;}
  protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ClassStyle|=0x20000;p.Style|=0x20000;return p;}}
  internal Window(){
   using(var g=Graphics.FromHwnd(IntPtr.Zero))Look.Scale=g.DpiX/96f;
   Text=T("Instalar a Astéria","Install Astéria");AutoScaleMode=AutoScaleMode.None;Font=Look.Face(14,false);BackColor=Look.Back;ForeColor=Color.White;FormBorderStyle=FormBorderStyle.None;ClientSize=new Size(Look.S(700),Look.S(440));StartPosition=FormStartPosition.CenterScreen;DoubleBuffered=true;
   Bitmap logo=null;try{using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo"))if(stream!=null){logo=Picture(Part("logo"));Icon=new Icon(stream);}}catch(ArgumentException){}
   var sky=Add(new Sky(logo),0,0,260,440);sky.MouseDown+=Drag;MouseDown+=Drag;
   bool update=File.Exists(Exe),have=FindGit()!=null;
   title=Add(new Label{Text=update?T("Atualizar a Astéria","Update Astéria"):T("Vamos instalar a Astéria","Let's install Astéria"),Font=Look.Face(23,true)},290,46,380,34);
   state=Add(new Label{Text=update?T("Seus projetos ficam como estão.","Your projects stay as they are."):T("Só para o seu usuário, sem precisar de administrador.","For your user only, no administrator needed."),ForeColor=Look.Soft},291,84,382,42);
   git=Add(new Switch{Text="Git",Note=have?T("Já instalado neste computador","Already on this computer"):T("Para fazer o jogo em dupla. Vem da fonte oficial","To make the game together. Official source"),Checked=true,Enabled=!have,Font=Look.Face(14,true)},290,138,382,56);
   desktop=Add(new Switch{Text=T("Atalho na área de trabalho","Desktop shortcut"),Note=T("O menu Iniciar já recebe um","The Start menu always gets one"),Checked=File.Exists(DeskLink)||!update,Font=Look.Face(14,true)},290,202,382,56);
   files=Add(new Switch{Text=T("Abrir projetos com dois cliques","Open projects with a double click"),Note=T("Liga os arquivos .ely à Astéria","Connects .ely files to Astéria"),Checked=true,Font=Look.Face(14,true)},290,266,382,56);
   steps=new Steps{Visible=false,Font=Look.Face(15,false)};Add(steps,292,142,378,180);
   go=Add(new Pill{Main=true,Text=update?T("Atualizar","Update"):T("Instalar","Install"),Font=Look.Face(16,true)},290,362,382,48);
   small=Add(new Pill{Text="–",TabStop=false,AccessibleName=T("Minimizar","Minimize")},620,8,34,28);close=Add(new Pill{Text="×",Font=Look.Face(18,false),TabStop=false,AccessibleName=T("Fechar","Close")},658,8,34,28);
   MouseEventHandler drag=Drag;title.MouseDown+=drag;state.MouseDown+=drag;small.Click+=delegate{WindowState=FormWindowState.Minimized;};close.Click+=delegate{Close();};
   go.Click+=delegate{if(done){Process.Start(Exe);Close();}else Work();};AcceptButton=go;CancelButton=close;ActiveControl=go;
   FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
  }
  // The largest picture inside the icon.
  static Bitmap Picture(byte[] ico){
   int best=-1;for(int i=0;i<BitConverter.ToUInt16(ico,4);i++){int at=6+16*i;if(ico[at]==0||best<0||(ico[best]!=0&&ico[at]>ico[best]))best=at;}
   int size=BitConverter.ToInt32(ico,best+8),from=BitConverter.ToInt32(ico,best+12);
   if(ico[from]==0x89)using(var stream=new MemoryStream(ico,from,size))using(var image=Image.FromStream(stream))return new Bitmap(image);
   using(var stream=new MemoryStream(ico))using(var icon=new Icon(stream,256,256))return icon.ToBitmap();
  }
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);try{int round=2;DwmSetWindowAttribute(Handle,33,ref round,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
  void Drag(object sender,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;try{ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}catch(DllNotFoundException){}}
  void Next(){BeginInvoke(new Action(()=>{steps.Now++;steps.Invalidate();}));}
  static void Page(string address){try{Process.Start(address);}catch(System.ComponentModel.Win32Exception){}}
  void Work(){
   if(!DotNetReady()){if(MessageBox.Show(this,T("Este Windows está com o .NET Framework antigo, e a Astéria precisa de um mais novo.\n\nAbrir a página oficial da Microsoft para baixar? Depois é só abrir este instalador de novo.","This Windows has an old .NET Framework and Astéria needs a newer one.\n\nOpen the official Microsoft page to download it? Then open this installer again."),Name,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)Page("https://dotnet.microsoft.com/download/dotnet-framework/net48");return;}
   bool wantGit=git.Checked&&git.Enabled,onDesk=desktop.Checked,open=files.Checked;busy=true;done=false;
   var names=new List<string>{T("Copiar a Astéria","Copy Astéria"),T("Criar os atalhos","Create shortcuts")};if(wantGit)names.Add(T("Instalar o Git","Install Git"));
   foreach(var c in new Control[]{git,desktop,files,close})c.Visible=false;steps.Names=names.ToArray();steps.Now=0;steps.Failed=false;steps.Visible=true;go.Enabled=false;go.Text=T("Instalando…","Installing…");title.Text=T("Instalando…","Installing…");state.ForeColor=Look.Soft;state.Text=T("Leva só um instante.","Just a moment.");
   var thread=new Thread(()=>{
    Exception error=null;bool gitOk=true;
    try{int told=0;Install(onDesk,open,text=>{if(told++>0)Next();});Next();if(wantGit)gitOk=InstallGit(text=>BeginInvoke(new Action(()=>state.Text=T("Baixando o Git. Se o Windows pedir permissão, veja a barra de tarefas e aceite.","Downloading Git. If Windows asks for permission, look at the taskbar and accept."))));if(gitOk&&wantGit)Next();}catch(Exception e){error=e;}
    BeginInvoke(new Action(()=>{
     busy=false;close.Visible=go.Enabled=true;steps.Failed=error!=null||!gitOk;steps.Invalidate();
     if(error!=null){title.Text=T("Não deu certo","Something went wrong");state.ForeColor=Look.Bad;state.Text=error.Message;go.Text=T("Tentar de novo","Try again");return;}
     done=true;go.Text=T("Abrir a Astéria","Open Astéria");title.Text=T("Tudo pronto!","All done!");state.Text=gitOk?T("A Astéria já está no menu Iniciar.","Astéria is in the Start menu."):T("A Astéria foi instalada, mas o Git não.","Astéria was installed, but Git was not.");
     if(!gitOk&&MessageBox.Show(this,T("O Git não instalou sozinho. Abrir a página oficial para baixar?","Git did not install by itself. Open the official page to download it?"),Name,MessageBoxButtons.YesNo)==DialogResult.Yes)Page("https://git-scm.com/download/win");
    }));
   });thread.SetApartmentState(ApartmentState.STA);thread.IsBackground=true;thread.Start();
  }
 }
}
