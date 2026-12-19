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
  var file=Drop("Arquivo",154,70);
  var edit=Drop("Editar",225,61);
  var world=Drop("Cena",287,58);
  var content=Drop("Recursos",346,82);
  var game=Drop("Jogo",429,54);
  var tools=Drop("Janela",484,64);
  Command(file,"Novo projeto",()=>Replace(false),"Ctrl+N");
  Command(file,"Abrir projeto…",Open,"Ctrl+O");
  Command(file,"Salvar",()=>Save(false),"Ctrl+S");
  Command(file,"Salvar como…",()=>Save(true),"Ctrl+Shift+S");
  file.Items.Add(new ToolStripSeparator());
  Command(file,"Recuperar rascunho…",Recover);
  Command(file,"Recuperar versão anterior",RestorePrevious,"",()=>path!=null&&System.IO.File.Exists(path+".asteria-anterior"));
  Command(file,"Exemplo • Enseada lunar",()=>Replace(true));
  Command(file,"Exemplo • Rota das Estrelas",()=>{if(Confirm()){SetProject(Project.Route(),null);SelectCrystal();}});
  Command(file,"Exemplo • Jardins do Céu",OpenGardens);
  Command(file,"Fechar",Close,"Alt+F4");
  Command(edit,"Desfazer",()=>Jump(-1),"Ctrl+Z",()=>history.CanUndo);
  Command(edit,"Refazer",()=>Jump(1),"Ctrl+Y",()=>history.CanRedo);
  edit.Items.Add(new ToolStripSeparator());
  Command(edit,"Histórico de edições…",HistoryPanel);
  Command(edit,"Duplicar seleção",Duplicate,"Ctrl+D",()=>pick!=null);
  Command(edit,"Excluir seleção",Remove,"Delete",()=>pick!=null);
  Command(world,"Nova cena…",NewScene);
  Command(world,"Nome e dimensões…",Rename);
  SceneTools(world);
  Command(world,"Grade de 20 pixels",()=>grid.PerformClick(),"G");
  Command(content,"Importar…",Import,"Ctrl+I");
  Command(content,"Criar pasta…",NewFolder);
  Command(content,"Criar script C#…",()=>CreateCode(false));
  Command(content,"Abrir ou inserir",Insert);
  Command(game,"Aplicar scripts da demonstração…",ApplyExample);
  Command(game,"Atualizar cristal da primeira prévia…",UpdateCrystal,"",()=>p.Sources.Any(LegacyCrystal));
  Command(game,"Controles por ação…",ActionDialog);
  Command(game,"Mixer de áudio…",MixDialog);
  Command(game,"Executar cena",Toggle,"F5");
  Command(game,"Exportar medições do último teste…",MetricsDialog,"",()=>observations>0);
  Command(game,"Compilar e executar…",ExportRun);
  Command(tools,"Expandir ou restaurar cena",()=>focus.PerformClick());
  Command(tools,"Guia rápido",HelpEditor,"F1");
  Command(tools,"Manual do editor",()=>OpenReference(this,"",true));
  Command(tools,"Referência de C#",()=>OpenReference(this));
  Command(edit,"Animações da seleção…",AnimationEditor,"",()=>pick!=null);
  SetupAssets(edit,content);SetupWorldCommands(world);
  ExtendCommands(file,edit,world,content,game,tools);
  backEdit=Btn(top,"↶",555,12,40,()=>Jump(-1));
  forwardEdit=Btn(top,"↷",600,12,40,()=>Jump(1));
  backEdit.Font=forwardEdit.Font=Face(14);
  hints.SetToolTip(backEdit,"Desfazer  Ctrl+Z");hints.SetToolTip(forwardEdit,"Refazer  Ctrl+Y");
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
   if(e.KeyCode==Keys.R&&Painting)a=()=>{brush.Turns=(brush.Turns+1)%4;Message("Giro do pincel • "+brush.Turns*90+"°");};
   if(e.KeyCode==Keys.F)a=FrameSelection;
   if(e.KeyCode==Keys.Home)a=ResetView;
  }
  if(a==null)return false;
  Safe(a);return true;
 }
}















