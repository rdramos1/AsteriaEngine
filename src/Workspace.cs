using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Studio {
 string WorkspaceFolder{get{return testing?Path.Combine(evidenceDir,"workspace"):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria");}}
 string[] WorkspaceRead(string name){
  try{string file=Path.Combine(WorkspaceFolder,name);if(File.Exists(file))return File.ReadAllLines(file);}catch(IOException){}catch(UnauthorizedAccessException){}
  return new string[0];
 }
 void WorkspaceWrite(string name,IEnumerable<string> lines){
  Directory.CreateDirectory(WorkspaceFolder);string file=Path.Combine(WorkspaceFolder,name);
  string tmp=file+Guid.NewGuid().ToString("N")+".tmp";
  File.WriteAllLines(tmp,lines);
  if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
 }
 void RememberProject(string file){
  if(bundle!=null||String.IsNullOrWhiteSpace(file)||!File.Exists(file))return;
  try{WorkspaceWrite("recent.txt",new[]{Path.GetFullPath(file)}.Concat(WorkspaceRead("recent.txt")).Distinct(StringComparer.OrdinalIgnoreCase).Take(15));}
  catch(IOException){}catch(UnauthorizedAccessException){}
 }
 readonly string[] actionNames={"Copy objects","Paste objects","Select all objects","Align left","Center vertically","Project hub","Shortcuts and autosave","Save","Open","New project","Duplicate selection","Import"};
 readonly Keys[] defaults={Keys.Control|Keys.C,Keys.Control|Keys.V,Keys.Control|Keys.A,Keys.Control|Keys.Shift|Keys.L,Keys.Control|Keys.Shift|Keys.E,Keys.Control|Keys.Shift|Keys.H,Keys.Control|Keys.Shift|Keys.K,Keys.Control|Keys.S,Keys.Control|Keys.O,Keys.Control|Keys.N,Keys.Control|Keys.D,Keys.Control|Keys.I};
 Keys[] bindings;
 void ReadPreferences(){
  bindings=(Keys[])defaults.Clone();
  var lines=WorkspaceRead("shortcuts.txt");int seconds;
  if(lines.Length!=defaults.Length+1||!int.TryParse(lines[0],out seconds)||seconds<5||seconds>600)return;
  var list=lines.Skip(1).Select(t=>{int n;return int.TryParse(t,out n)?(Keys)n:Keys.None;}).ToArray();
  if(list.Distinct().Count()!=list.Length||!list.All(AllowedKey))return;
  bindings=list;rescueTimer.Interval=seconds*1000;Hints();
 }
 bool AllowedKey(Keys key){
  int code=(int)(key&Keys.KeyCode);
  return (key&Keys.Control)!=0&&(key&Keys.Alt)==0&&code>=65&&code<=90&&key!=(Keys.Control|Keys.Shift|Keys.S)&&code!=(int)Keys.Z&&code!=(int)Keys.Y;
 }
 void Hints(){
  foreach(var menu in menus)foreach(var item in menu.Items.OfType<ToolStripMenuItem>()){
   if(item.Tag==null)for(int i=0;i<defaults.Length;i++)if(item.ShortcutKeyDisplayString==KeyLabel(defaults[i]))item.Tag=i;
   if(item.Tag is int&&(int)item.Tag>=0&&(int)item.Tag<bindings.Length)item.ShortcutKeyDisplayString=KeyLabel(bindings[(int)item.Tag]);
  }
 }
 string KeyLabel(Keys k){return new KeysConverter().ConvertToInvariantString(k);}
 void SavePreferences(Keys[] list,int seconds){
  WorkspaceWrite("shortcuts.txt",new[]{seconds.ToString()}.Concat(list.Select(k=>((int)k).ToString())));ReadPreferences();
 }
 bool HandleBinding(KeyEventArgs e){
  if(bindings==null||!e.Control)return false;
  int index=Array.IndexOf(bindings,e.KeyData);
  if(index<0)return Array.IndexOf(defaults,e.KeyData)>=0&&e.KeyCode!=Keys.C&&e.KeyCode!=Keys.V&&e.KeyCode!=Keys.A;
  if((rectDock.ContainsFocus||assetFilter.Focused||inputs.Any(t=>t.Focused)||output.Focused)&&(index<=4))return false;
  Safe(()=>{
   switch(index){
    case 0:CopyGroup();break;case 1:PasteGroup();break;
    case 2:if(layoutMode||!(view.ContainsFocus||objects.ContainsFocus))break;SetGroup(scene.Items.Where(Selectable));break;
    case 3:ArrangeGroup(0);break;case 4:ArrangeGroup(4);break;
    case 5:ProjectHub();break;case 6:Preferences();break;
    case 7:Save(false);break;case 8:Open();break;case 9:Replace(false);break;
    case 10:DuplicateGroup();break;
    case 11:Import();break;
   }
  });return true;
 }
 void Preferences(){
  using(var d=Config(Ui.T("Shortcuts and autosave"),566)){
   var list=(Keys[])bindings.Clone();
   Title(d,Ui.T("Recovery copy every (seconds)"),12,10,248);
   var seconds=Put(d,new NumericUpDown{Minimum=5,Maximum=600,Value=rescueTimer.Interval/1000},265,10,90,26);
   Title(d,Ui.T("Select a box and press Ctrl + letter, optionally Shift."),12,47,350).ForeColor=mint;
   var boxes=new TextBox[list.Length];
   for(int i=0;i<list.Length;i++){
    int n=i;Title(d,Ui.T(actionNames[i]),12,78+i*32,196);
    var box=boxes[i]=Put(d,new TextBox{Text=KeyLabel(list[i]),ReadOnly=true},214,78+i*32,141,26);
    box.KeyDown+=(s,e)=>{e.SuppressKeyPress=true;if(AllowedKey(e.KeyData)){list[n]=e.KeyData;box.Text=KeyLabel(list[n]);}};
   }
   Btn(d,BF("Check installation…","Verificar instalação…"),12,524,186,CheckInstallation);
   Btn(d,Ui.T("Reset"),12,481,125,()=>{for(int i=0;i<list.Length;i++)boxes[i].Text=KeyLabel(list[i]=defaults[i]);seconds.Value=15;});
   Btn(d,Ui.T("Apply"),199,481,156,()=>{
    if(list.Distinct().Count()!=list.Length){MessageBox.Show(d,Ui.T("Duplicate shortcut."));return;}
    SavePreferences(list,(int)seconds.Value);d.Close();
   },true);d.ShowDialog(this);
  }
 }
 bool StartHub(){
  if(bundle!=null)return true;
  using(var hub=HubWindow()){
   hub.StartPosition=FormStartPosition.CenterScreen;
   PrepareTestDialog(hub);
   return hub.ShowDialog()==DialogResult.OK;
  }
 }
 Form HubWindow(){
  var d=Config(Ui.T("Project hub"),480);d.ClientSize=new Size(790,480);d.BackColor=ink;
  Action enter=()=>d.DialogResult=DialogResult.OK;
  Action<Action> choose=action=>{
   var before=p;action();if(p!=before)enter();
  };
  var rail=Put(d,new Panel{BackColor=panel},0,0,228,480);
  rail.Paint+=(s,e)=>{e.Graphics.DrawIcon(Icon,new Rectangle(22,24,42,42));};
  var brand=Title(rail,"Astéria",74,28,147);brand.Font=Face(17,true);brand.Height=39;
  Title(rail,"ENGINE   /   @VERSION@",24,78,187).ForeColor=mint;
  Btn(rail,Ui.T("New project"),19,135,190,()=>choose(()=>Replace(false)),true);
  Btn(rail,Ui.T("Open…"),19,179,190,()=>choose(Open));
  Btn(rail,Ui.T("Recover draft…"),19,223,190,()=>choose(Recover));
  Btn(rail,Ui.T("Shortcuts and autosave"),19,267,190,Preferences);
  Btn(rail,BF("Download from Git…","Baixar do Git…"),19,311,190,()=>{if(CloneProject())enter();});
  Btn(rail,Ui.T("Continue to editor"),19,414,190,enter);
  var header=Title(d,Ui.T("Recent projects"),254,25,490);header.BackColor=ink;header.Font=Face(15,true);header.Height=36;
  var recent=Put(d,new Panel{AutoScroll=true},250,79,523,373);
  Action refresh=null;
  refresh=()=>{
   foreach(Control ctl in recent.Controls.Cast<Control>().ToArray())ctl.Dispose();
   int y=0;
   foreach(var file in WorkspaceRead("recent.txt").Where(t=>!string.IsNullOrWhiteSpace(t))){
    var row=Put(recent,new Panel{BackColor=panel},0,y,492,66);
    bool exists=File.Exists(file);
    var title=Title(row,Path.GetFileNameWithoutExtension(file),13,7,428);title.ForeColor=exists?mint:Color.Salmon;title.AutoEllipsis=true;
    var pathText=Title(row,testing?Path.GetFileName(file):file,13,34,428);pathText.ForeColor=dim;pathText.AutoEllipsis=true;
    foreach(Control ctl in new Control[]{title,pathText,row}){
     ctl.Cursor=Cursors.Hand;
     ctl.Click+=(s,e)=>Safe(()=>{if(!File.Exists(file)){MessageBox.Show(d,Ui.T("Project not found."));return;}if(Confirm()){OpenArgument(file);enter();}});
    }
    Btn(row,"×",449,16,32,()=>{WorkspaceWrite("recent.txt",WorkspaceRead("recent.txt").Where(f=>f!=file));refresh();});
    y+=74;
   }
   if(y==0){Title(recent,Ui.T("Open an .ely project or create a new scene."),10,12,493).ForeColor=dim;
    Btn(recent,Ui.T("Example • Moonlit Cove"),10,58,290,()=>choose(()=>Replace(true)));}
  };
  refresh();return d;
 }
 bool hideLeft,hideRight;
 void PanelActions(ContextMenuStrip tools){
  Command(tools,Ui.T("Toggle hierarchy"),()=>{hideLeft=!hideLeft;Arrange();},"",()=>run==null);
  Command(tools,Ui.T("Toggle inspector"),()=>{hideRight=!hideRight;Arrange();},"",()=>run==null);
  Command(tools,Ui.T("Reset workspace"),ResetDock,"",()=>run==null);
 }
 void ProjectHub(){if(run==null&&bundle==null)using(var d=HubWindow())d.ShowDialog(this);}
}
