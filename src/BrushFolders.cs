using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 string brushPath="";
 string BF(string en,string pt){return Ui.Portuguese?pt:en;}
 string RootLabel(){return BF("Brushes / Root","Pastas / Raiz");}
 static string ParentBrushPath(string path){int i=path.LastIndexOf('/');return i<0?"":path.Substring(0,i);}
 static string JoinBrushPath(string parent,string leaf){return parent==""?leaf:parent+"/"+leaf;}
 static bool UnderBrushPath(string path,string parent){return path==parent||path.StartsWith(parent+"/",StringComparison.Ordinal);}
 string[] BrushPaths(){
  var set=new HashSet<string>(StringComparer.Ordinal);
  foreach(var path in p.BrushFolders.Concat(p.SceneBrushes.Select(b=>b.Folder)))
   for(string s=path;!String.IsNullOrEmpty(s)&&set.Add(s);s=ParentBrushPath(s)){}
  return new[]{""}.Concat(set.OrderBy(s=>s,StringComparer.Ordinal)).ToArray();
 }
 Button folderUp,folderActions;
 void RefreshBrushHints(){folderUp.Font=Face(8.5f);hints.SetToolTip(folderUp,Ui.T("Parent folder"));hints.SetToolTip(folderActions,Ui.T("Folder actions"));hints.SetToolTip(addBrushCard,Ui.T("New brush"));}
 void InitBrushFolders(){
  brushPaths=Btn(brushDock,RootLabel(),3,2,140,()=>{});folderUp=Btn(brushDock,Ui.T("↑ Up"),3,35,65,()=>BrowseBrushes(ParentBrushPath(brushPath)));
  folderUp.Font=Face(8.5f);hints.SetToolTip(folderUp,Ui.T("Parent folder"));
  
  folderActions=Btn(brushDock,"•••",3,68,36,()=>FolderMenu());
  hints.SetToolTip(folderActions,BF("Folder actions","Ações da pasta"));
 }
 void RefreshBrushPaths(){
  var paths=LibraryPaths().Concat(new[]{""}).ToArray();
  while(!paths.Contains(brushPath))brushPath=ParentBrushPath(brushPath);
  brushPaths.Text=brushPath==""?RootLabel():brushPath;hints.SetToolTip(brushPaths,brushPaths.Text);Breadcrumbs(false);}
 void BrowseBrushes(string path){
  if(run!=null)return;
  ExitPaint();brushInspector.Visible=false;RefreshTree(path);RebuildGallery();
  gallery.AutoScrollPosition=System.Drawing.Point.Empty;
  var first=p.SceneBrushes.FirstOrDefault(b=>b.Folder==brushPath);
  if(first!=null)FillBrushes(p.SceneBrushes.IndexOf(first),0);
  SyncGallery();
 }
 void FolderMenu(){
  var menu=ExtraMenu();menus.Remove(menu);
  Command(menu,BF("New subfolder","Nova subpasta"),()=>EditBrushFolder(false));
  if(brushPath!=""){
   Command(menu,Ui.T("Rename…"),()=>EditBrushFolder(true));
   Command(menu,BF("Move folder…","Mover pasta…"),()=>ChooseBrushDestination(null));
   Command(menu,BF("Delete folder…","Excluir pasta…"),()=>RemoveLibraryFolder(brushPath));
  }
  menu.Closed+=delegate{BeginInvoke((Action)(()=>menu.Dispose()));};
  menu.Show(filesUI.action,0,30);
 }
 void EditBrushFolder(bool rename){
  string name=Ask(rename?Ui.T("Rename…"):BF("New folder","Nova pasta"),rename?brushPath.Split('/').Last():"");
  if(name=="")return;
  if(name=="."||name==".."||name.Contains("/")||name.Contains("\\"))throw new Exception(Ui.T("Enter a name without slashes."));
  ChangeBrushFolder(rename?brushPath:null,JoinBrushPath(rename?ParentBrushPath(brushPath):brushPath,name));
 }
 bool EmptyLibraryFolder(string path){
  return !p.Library().Any(o=>UnderBrushPath(Project.DirOf(o),path))&&!p.SceneBrushes.Any(b=>UnderBrushPath(b.Folder,path))&&!LibraryPaths().Any(s=>s!=path&&UnderBrushPath(s,path));
 }
 void RemoveLibraryFolder(string path){
  if(run!=null||String.IsNullOrEmpty(path)||!LibraryPaths().Contains(path))return;
  if(EmptyLibraryFolder(path)){ChangeBrushFolder(path,null);return;}
  string parent=ParentBrushPath(path);
  Func<string,string> destination=old=>old==path?parent:old.Substring(path.Length+1).Insert(0,parent==""?"":parent+"/");
  var assets=p.Library().ToArray();
  var unaffectedPaths=new HashSet<string>(LibraryPaths().Where(folder=>!UnderBrushPath(folder,path)),StringComparer.OrdinalIgnoreCase);
  var unaffectedNames=new HashSet<string>(assets.Where(a=>!UnderBrushPath(Project.DirOf(a),path)).Select(a=>JoinBrushPath(Project.DirOf(a),Project.FileNameOf(a))),StringComparer.OrdinalIgnoreCase);
  if(LibraryPaths().Any(folder=>folder!=path&&UnderBrushPath(folder,path)&&unaffectedPaths.Contains(destination(folder)))||
     assets.Any(a=>UnderBrushPath(Project.DirOf(a),path)&&unaffectedNames.Contains(JoinBrushPath(destination(Project.DirOf(a)),Project.FileNameOf(a)))))
   throw new InvalidOperationException(BF("Rename the conflicting folder or asset first.","Renomeie primeiro a pasta ou o recurso com nome em conflito."));
  if(MessageBox.Show(this,BF("Remove this folder and move its contents up one level?","Excluir esta pasta e mover o conteúdo para a pasta acima?"),
     path,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  ExitPaint();FlushEdit();BeginBatch(BF("Delete folder","Excluir pasta"));
  try{
   foreach(var asset in assets.Where(a=>UnderBrushPath(Project.DirOf(a),path)))Project.SetDir(asset,destination(Project.DirOf(asset)));
   foreach(var brush in p.SceneBrushes.Where(b=>UnderBrushPath(b.Folder,path)))brush.Folder=destination(brush.Folder);
   p.Folders=p.Folders.Where(s=>s!=path).Select(s=>UnderBrushPath(s,path)?destination(s):s).Distinct().ToList();
   p.BrushFolders=p.BrushFolders.Where(s=>s!=path).Select(s=>UnderBrushPath(s,path)?destination(s):s).Distinct().ToList();
   BrowseBrushes(parent);Changed();
  }finally{EndBatch();}
 }
 void ChangeBrushFolder(string source,string dest,SceneBrush brush=null){
  if(run!=null||source==dest)return;
  if(dest==null&&!EmptyLibraryFolder(source))return;
  var paths=LibraryPaths();
  if(brush!=null){
   if(!p.SceneBrushes.Contains(brush)||dest!=""&&!LibraryPaths().Contains(dest)||brush.Folder==dest)return;
  }else if(dest!=null&&(paths.Any(s=>s!=source&&String.Equals(s,dest,StringComparison.OrdinalIgnoreCase))||(source!=null&&UnderBrushPath(dest,source))))
   throw new Exception(Ui.T("Folder already exists."));
  ExitPaint();FlushEdit();BeginBatch(BF("Organize brushes","Organizar pincéis"));
  try{
   if(brush!=null){
    if(brush.Folder!=""&&!p.Folders.Contains(brush.Folder)&&!p.BrushFolders.Contains(brush.Folder))p.BrushFolders.Add(brush.Folder);
    brush.Folder=dest;
   }else if(source==null)p.BrushFolders.Add(dest);
   else{
    Func<string,string> remap=s=>UnderBrushPath(s,source)?dest==null?null:dest+s.Substring(source.Length):s;
    foreach(var file in p.Library())Project.SetDir(file,remap(Project.DirOf(file)));
    foreach(var b in p.SceneBrushes)b.Folder=remap(b.Folder);
    p.Folders=p.Folders.Select(remap).Where(s=>s!=null).ToList();
    p.BrushFolders=p.BrushFolders.Select(remap).Where(s=>s!=null).ToList();
   }
   BrowseBrushes(dest??ParentBrushPath(source));
   if(brush!=null)presets.SelectedIndex=p.SceneBrushes.IndexOf(brush);
   Changed();
  }finally{EndBatch();}
 }
 void ChooseBrushDestination(SceneBrush brush){
  var paths=LibraryPaths().Concat(new[]{""}).OrderBy(s=>s).Where(x=>brush!=null||!UnderBrushPath(x,brushPath)).ToArray();
  using(var d=Config(BF("Move to folder","Mover para pasta"),124)){
   var list=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,14,340,28);
   list.Items.AddRange(paths.Select(x=>x==""?RootLabel():x).ToArray());list.SelectedIndex=0;
   d.CancelButton=Btn(d,Ui.T("Cancel"),14,68,140,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),186,68,168,()=>{
    string path=paths[list.SelectedIndex];
    if(brush==null)ChangeBrushFolder(brushPath,JoinBrushPath(path,brushPath.Split('/').Last()));
    else ChangeBrushFolder(null,path,brush);
    d.Close();
   },true);
   d.ShowDialog(this);
  }
 }
}
