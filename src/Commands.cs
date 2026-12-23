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
  var file=Drop(Ui.T("File"),154,70);
  var edit=Drop(Ui.T("Edit"),225,61);
  var world=Drop(Ui.T("Scene"),287,58);
  var content=Drop(Ui.T("Assets"),346,82);
  var game=Drop(Ui.T("Game"),429,54);
  var tools=Drop(Ui.T("Window"),484,64);
  LanguageMenu(tools);

  Command(tools,Ui.T("Shortcuts and autosave"),Preferences);
  PanelActions(tools);
  Command(file,Ui.T("New project"),()=>Replace(false),"Ctrl+N");
  Command(file,Ui.T("Open project…"),Open,"Ctrl+O");
  Command(file,Ui.T("Save"),()=>Save(false),"Ctrl+S");
  Command(file,Ui.T("Save as folder…"),()=>Save(true),"Ctrl+Shift+S");
  Command(file,BF("Organize project folders…","Organizar as pastas do projeto…"),()=>OrganizeFolders(false),"",()=>folder!=null&&!folder.UsesLibraryPaths&&run==null);
  Command(file,BF("Open project folder","Abrir a pasta do projeto"),()=>ShowOnDisk(null),"",()=>folder!=null);
  file.Items.Add(new ToolStripSeparator());
  Command(file,Ui.T("Project hub"),ProjectHub);
  Command(file,Ui.T("Recover draft…"),Recover);
  Command(file,Ui.T("Restore previous version"),RestorePrevious,"",()=>path!=null&&System.IO.File.Exists(path+".asteria-anterior"));
  Command(file,Ui.T("Example • Moonlit Cove"),()=>Replace(true));
  Command(file,Ui.T("Example • Star Route"),()=>{if(Confirm()){SetProject(Project.Route(),null);SelectCrystal();}});
  Command(file,Ui.T("Example • Sky Gardens"),OpenGardens);
  Command(file,Ui.T("Close"),Close,"Alt+F4");
  Command(edit,Ui.T("Undo"),()=>Jump(-1),"Ctrl+Z",()=>history.CanUndo);
  Command(edit,Ui.T("Redo"),()=>Jump(1),"Ctrl+Y",()=>history.CanRedo);
  edit.Items.Add(new ToolStripSeparator());
  Command(edit,Ui.T("Edit history…"),HistoryPanel);
  GroupActions(edit);
  Command(edit,Ui.T("Duplicate selection"),DuplicateGroup,"Ctrl+D",()=>pick!=null);
  Command(edit,Ui.T("Delete selection"),DeleteGroup,"Delete",()=>pick!=null);
  Command(world,Ui.T("Create or edit canvas…"),EditCanvas,"",()=>run==null);
  Command(world,Ui.T("Animator"),EditAnimator,"",()=>pick!=null&&run==null);
  Command(world,Ui.T("Hierarchy and groups"),EditHierarchy,"",()=>pick!=null&&run==null);
  Command(world,Ui.T("New scene…"),NewScene);
  Command(world,Ui.T("Name and dimensions…"),Rename);
  SceneTools(world);
  Command(world,Ui.T("20-pixel grid"),()=>grid.PerformClick(),"G");
  Command(content,Ui.T("Import…"),Import,"Ctrl+I");
  Command(content,Ui.T("Create folder…"),NewFolder);
  Command(content,Ui.T("Create C# script…"),()=>CreateCode(false));
  Command(content,Ui.T("Open or insert"),Insert);
  Command(game,Ui.T("Apply demo scripts…"),ApplyExample);
  Command(game,Ui.T("Update early preview crystal…"),UpdateCrystal,"",()=>p.Sources.Any(LegacyCrystal));
  Command(game,Ui.T("Graphics and materials"),EditGraphics,"",()=>run==null);
  Command(game,Ui.T("Game canvas"),EditCanvas,"",()=>run==null);
  Command(game,Ui.T("Input actions…"),ActionDialog);
  Command(game,Ui.T("Audio mixer…"),MixDialog);
  Command(game,Ui.T("Play scene"),Toggle,"F5");
  Command(game,Ui.T("Export last session metrics…"),MetricsDialog,"",()=>observations>0);
  Command(game,Ui.T("Build and run…"),ExportRun);
  Command(tools,Ui.T("Maximize or restore scene"),()=>focus.PerformClick());
  Command(tools,Ui.T("Open plugin panel"),PluginPanel,"",()=>run==null);
  Command(tools,Ui.T("Quick start"),HelpEditor,"F1");
  Command(tools,Ui.T("Editor manual"),()=>OpenReference(this,"",true));
  Command(tools,Ui.T("C# reference"),()=>OpenReference(this));
  Command(edit,Ui.T("Selection animations…"),AnimationEditor,"",()=>pick!=null);
  SetupAssets(edit,content);SetupWorldCommands(world);
  ExtendCommands(file,edit,world,content,game,tools);
  backEdit=Btn(top,"↶",555,12,40,()=>Jump(-1));
  forwardEdit=Btn(top,"↷",600,12,40,()=>Jump(1));
  backEdit.Font=forwardEdit.Font=Face(14);
  hints.SetToolTip(backEdit,Ui.T("Undo  Ctrl+Z"));hints.SetToolTip(forwardEdit,Ui.T("Redo  Ctrl+Y"));
  FormClosed+=(s,e)=>{foreach(var m in menus)m.Dispose();};
 }
 partial void ExtendCommands(ContextMenuStrip file,ContextMenuStrip edit,ContextMenuStrip world,ContextMenuStrip content,ContextMenuStrip game,ContextMenuStrip tools);
 void ShowHistory(){
  ObjectsChanged();
  if(backEdit==null)return;
  backEdit.Enabled=history.CanUndo&&run==null;
  forwardEdit.Enabled=history.CanRedo&&run==null;
 }
 bool ContinuousEdit{get{return stroking;}}
 bool Shortcut(KeyEventArgs e){
  if(bundle==null&&run==null&&layoutMode&&e.KeyCode==Keys.Escape){ExitLayout();SelectItem(null);return true;}
  if(bundle==null&&run==null&&e.KeyCode==Keys.Delete&&
     (filesUI.strip.ContainsFocus||BrushCardFocused||brushInspector.ContainsFocus||galleryTools.ContainsFocus)){
   if(e.KeyData==Keys.Delete&&CardDelete())return true;
   return false;
  }
  if(objectSearch.Focused)return false;
  if(ObjectKeys(e))return true;
  if(AssetKeys(e))return true;
  if(bundle==null&&run==null&&HandleBinding(e))return true;
  if(rectDock.ContainsFocus)return false;
  if(brushSearch.Focused)return false;
  if(sceneSearch.Focused)return false;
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
   if(e.KeyCode==Keys.Delete&&pick!=null)a=DeleteGroup;
   if(e.KeyCode==Keys.G)a=()=>grid.PerformClick();
   if(e.KeyCode==Keys.F1)a=HelpEditor;
   if(e.KeyCode==Keys.B)a=()=>ArmObject(SelectedObject());
   if(e.KeyCode==Keys.Escape&&(Painting||freeMode))a=ExitPaint;
   else if(e.KeyCode==Keys.Escape&&sceneTool!=SceneTool.Move)a=()=>SetSceneTool(SceneTool.Move);
   if(e.KeyCode==Keys.V)a=()=>SetSceneTool(SceneTool.Move);
   if(e.KeyCode==Keys.M)a=()=>SetSceneTool(SceneTool.Box);
   if(e.KeyCode==Keys.N)a=()=>SetSceneTool(SceneTool.Brush);
   if(e.KeyCode==Keys.R&&Painting&&autoPaint==null)a=()=>{brush.Turns=(brush.Turns+1)%4;Message(Ui.T("Brush rotation • ")+brush.Turns*90+"°");};
   if(e.KeyCode==Keys.F)a=FrameSelection;
   if(e.KeyCode==Keys.Home)a=ResetView;
  }
  if(a==null)return false;
  Safe(a);return true;
 }
}















