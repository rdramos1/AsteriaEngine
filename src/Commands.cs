using System;
using System.Linq;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

partial class Studio {
 Button backEdit,forwardEdit;
 List<ContextMenuStrip> menus=new List<ContextMenuStrip>();
 sealed class Palette:ProfessionalColorTable {
  public override Color ToolStripDropDownBackground{get{return Color.FromArgb(34,35,43);}}
  public override Color MenuItemSelected{get{return Color.FromArgb(68,58,92);}}
  public override Color MenuBorder{get{return Color.FromArgb(65,63,80);}}
  public override Color MenuItemBorder{get{return Color.FromArgb(108,96,148);}}
  public override Color SeparatorDark{get{return Color.FromArgb(63,64,78);}}
  public override Color SeparatorLight{get{return Color.FromArgb(33,34,41);}}
 }
 ContextMenuStrip Drop(string name,int x,int w){
  var list=new ContextMenuStrip{ShowImageMargin=false,BackColor=panel,ForeColor=Color.White,Font=Font,Renderer=new ToolStripProfessionalRenderer(new Palette())};
  menus.Add(list);
  Button button=null;
  button=Btn(top,name,x,12,w,()=>list.Show(button,0,button.Height));
  button.BackColor=panel;button.Font=Face(9.5f);
  return list;
 }
 ToolStripMenuItem Command(ContextMenuStrip menu,string name,Action action,string hint="",Func<bool> can=null){
  var cmd=new ToolStripMenuItem(name){ForeColor=Color.WhiteSmoke,BackColor=panel,ShortcutKeyDisplayString=hint,Padding=new Padding(9,5,9,5)};
  cmd.Click+=(s,e)=>Safe(action);menu.Items.Add(cmd);
  if(can!=null)menu.Opening+=(s,e)=>cmd.Enabled=can();
  return cmd;
 }
 void SetupCommands(){
  var file=Drop("File",154,70);
  var edit=Drop("Edit",225,61);
  var world=Drop("Scene",287,58);
  var content=Drop("Assets",346,82);
  var game=Drop("Game",429,54);
  var tools=Drop("Window",484,64);
  Command(file,"New project",()=>Replace(false),"Ctrl+N");
  Command(file,"Open project…",Open,"Ctrl+O");
  Command(file,"Save",()=>Save(false),"Ctrl+S");
  Command(file,"Save as…",()=>Save(true),"Ctrl+Shift+S");
  file.Items.Add(new ToolStripSeparator());
  Command(file,"Recover draft…",Recover);
  Command(file,"Restore previous version",RestorePrevious,"",()=>path!=null&&System.IO.File.Exists(path+".asteria-anterior"));
  Command(file,"Example • Moonlit Cove",()=>Replace(true));
  Command(file,"Example • Star Route",()=>{if(Confirm()){SetProject(Project.Route(),null);SelectCrystal();}});
  Command(file,"Example • Sky Gardens",OpenGardens);
  Command(file,"Close",Close,"Alt+F4");
  Command(edit,"Undo",()=>Jump(-1),"Ctrl+Z",()=>history.CanUndo);
  Command(edit,"Redo",()=>Jump(1),"Ctrl+Y",()=>history.CanRedo);
  edit.Items.Add(new ToolStripSeparator());
  Command(edit,"Edit history…",HistoryPanel);
  Command(edit,"Duplicate selection",Duplicate,"Ctrl+D",()=>pick!=null);
  Command(edit,"Delete selection",Remove,"Delete",()=>pick!=null);
  Command(world,"New scene…",NewScene);
  Command(world,"Name and dimensions…",Rename);
  SceneTools(world);
  Command(world,"20-pixel grid",()=>grid.PerformClick(),"G");
  Command(content,"Import…",Import,"Ctrl+I");
  Command(content,"Create folder…",NewFolder);
  Command(content,"Create C# script…",()=>CreateCode(false));
  Command(content,"Open or insert",Insert);
  Command(game,"Apply demo scripts…",ApplyExample);
  Command(game,"Update early preview crystal…",UpdateCrystal,"",()=>p.Sources.Any(LegacyCrystal));
  Command(game,"Input actions…",ActionDialog);
  Command(game,"Audio mixer…",MixDialog);
  Command(game,"Play scene",Toggle,"F5");
  Command(game,"Export last session metrics…",MetricsDialog,"",()=>observations>0);
  Command(game,"Build and run…",ExportRun);
  Command(tools,"Maximize or restore scene",()=>focus.PerformClick());
  Command(tools,"Quick start",HelpEditor,"F1");
  Command(tools,"Editor manual",()=>OpenReference(this,"",true));
  Command(tools,"C# reference",()=>OpenReference(this));
  Command(edit,"Selection animations…",AnimationEditor,"",()=>pick!=null);
  SetupAssets(edit,content);SetupWorldCommands(world);
  ExtendCommands(file,edit,world,content,game,tools);
  backEdit=Btn(top,"↶",555,12,40,()=>Jump(-1));
  forwardEdit=Btn(top,"↷",600,12,40,()=>Jump(1));
  backEdit.Font=forwardEdit.Font=Face(14);
  hints.SetToolTip(backEdit,"Undo  Ctrl+Z");hints.SetToolTip(forwardEdit,"Redo  Ctrl+Y");
  FormClosed+=(s,e)=>{foreach(var m in menus)m.Dispose();};
 }
 partial void ExtendCommands(ContextMenuStrip file,ContextMenuStrip edit,ContextMenuStrip world,ContextMenuStrip content,ContextMenuStrip game,ContextMenuStrip tools);
 void ShowHistory(){
  if(backEdit==null)return;
  backEdit.Enabled=history.CanUndo&&run==null;
  forwardEdit.Enabled=history.CanRedo&&run==null;
 }
 bool ContinuousEdit{get{return stroking;}}
 bool Shortcut(KeyEventArgs e){
  if(bundle!=null||run!=null||e.Alt||assetFilter.Focused&&!e.Control)return false;
  if(HistoryShortcut(e))return true;
  Action a=null;
  if(e.Control){
   switch(e.KeyCode){
    case Keys.S:a=()=>Save(e.Shift);break;
    case Keys.D:a=Duplicate;break;
    case Keys.N:a=()=>Replace(false);break;
    case Keys.O:a=Open;break;
    case Keys.I:a=Import;break;
   }
  }else if(!inputs.Any(t=>t.Focused)){
   if(e.KeyCode==Keys.Delete&&pick!=null)a=Remove;
   if(e.KeyCode==Keys.G)a=()=>grid.PerformClick();
   if(e.KeyCode==Keys.F1)a=HelpEditor;
   if(e.KeyCode==Keys.B)a=PaintDialog;
   if(e.KeyCode==Keys.Escape&&Painting)a=ExitPaint;
   if(e.KeyCode==Keys.R&&Painting)a=()=>{brush.Turns=(brush.Turns+1)%4;Message("Brush rotation • "+brush.Turns*90+"°");};
   if(e.KeyCode==Keys.F)a=FrameSelection;
   if(e.KeyCode==Keys.Home)a=ResetView;
  }
  if(a==null)return false;
  Safe(a);return true;
 }
}















