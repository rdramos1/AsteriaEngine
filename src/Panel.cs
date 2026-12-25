using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using System.Text.RegularExpressions;

partial class Studio {
 readonly AssetTree tree=new AssetTree();
 readonly ComboBox options=new GraphiteCombo();
 readonly ListBox attached=new ListBox();
 readonly Panel shelf=new Panel();
 readonly Label context=new Label(),inspector=new Label();
 Button code;
 TreeNode root;
 string Folder(){
  var n=tree.SelectedNode;if(n==null)return "";
  return (n.Tag as string)??(n.Parent.Tag as string)??"";
 }
 object Resource(){return tree.SelectedNode==null?null:tree.SelectedNode.Tag;}
 void SetupLibrary(){
  
  InitSceneBrowser();
  Put(left,count,160,6,56,27);count.ForeColor=dim;count.TextAlign=ContentAlignment.MiddleRight;
  Put(left,objects,10,38,230,164);objects.BackColor=ink;StyleRows();
  objects.PressRow=SelectRow;
  objects.SelectedIndexChanged+=(s,e)=>{if(!busy&&!objects.Dispatching)SelectRow(objects.SelectedIndex,Keys.None);};
  objects.DoubleClick+=(s,e)=>{if(objects.SelectedItem is Asteria.Widget||objects.SelectedItem is Asteria.Canvas2D)Safe(EditCanvas);else Safe(ProgramObject);};
  Btn(left,Ui.T("Duplicate"),10,210,102,DuplicateGroup);Btn(left,Ui.T("Delete"),118,210,102,DeleteGroup);
  Put(left,shelf,0,250,250,390);
  Title(shelf,Ui.T("Project"),12,0,76).ForeColor=mint;
  var up=Btn(shelf,Ui.T("↑ Up"),76,0,70,ParentFolder);up.Font=Face(8.5f);hints.SetToolTip(up,Ui.T("Parent folder"));
  Btn(shelf,Ui.T("Import"),148,0,75,Import);
  Btn(shelf,Ui.T("+ Folder"),10,38,95,()=>NewFolder());
  Btn(shelf,Ui.T("+ C# script"),110,38,110,()=>CreateCode(false),true);
  Put(shelf,tree,10,78,210,192);tree.BackColor=ink;tree.BorderStyle=BorderStyle.None;tree.HideSelection=false;tree.ItemHeight=24;tree.ShowLines=false;tree.Indent=15;
  tree.AfterSelect+=(s,e)=>{NavigationChanged();if(Resource() is Source&&options.Items.Contains(Resource()))options.SelectedItem=Resource();
   var a=Resource() as Asset;preview.Image=a==null?null:a.Image;context.Text=a!=null?a.Name:Resource() is Source?"C#   /   "+Resource():Ui.T("Drag files between folders");};
  tree.NodeMouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left&&e.Node.Tag is string&&e.X>=e.Node.Bounds.Left){assetFilter.Clear();tree.SelectedNode=e.Node;e.Node.Expand();NavigationChanged();}};
  tree.NodeMouseDoubleClick+=(s,e)=>{tree.SelectedNode=e.Node;Safe(Insert);};
  StartBrowser();
  preview.Visible=false;preview.SizeMode=PictureBoxSizeMode.Zoom;preview.BackColor=ink;
  context.Visible=false;context.TextAlign=ContentAlignment.MiddleLeft;context.AutoEllipsis=true;
  Btn(shelf,Ui.T("Open / insert"),10,320,109,Insert);Btn(shelf,Ui.T("Stop audio"),125,320,95,StopAudio);
 }
 void MoveFile(object obj,string dest){
  p.UniqueName(Project.FileNameOf(obj),dest,obj);
  Project.SetDir(obj,dest);
  RefreshTree(obj);Changed();
 }
 void RefreshTree(object current){
  // Materialize only paths now used by regular assets in legacy brush-only folders.
  foreach(var file in p.Library()){
   for(var dir=Project.DirOf(file);!String.IsNullOrEmpty(dir)&&!p.Folders.Contains(dir);dir=ParentBrushPath(dir))p.Folders.Add(dir);
  }
  if(current!=null&&!(current is string)&&brushOnly&&browserReady){brushOnly=false;FilterColors();}
  CacheMedia();tree.BeginUpdate();tree.Nodes.Clear();root=tree.Nodes.Add(Ui.T("Assets"));root.Tag="";root.ForeColor=mint;
  var dirs=new Dictionary<string,TreeNode>{{"",root}};
  foreach(string f in LibraryPaths().OrderBy(x=>x.Length)){
   if(string.IsNullOrEmpty(f)||dirs.ContainsKey(f))continue;
   int pos=f.LastIndexOf('/');string parent=pos<0?"":f.Substring(0,pos);
   var n=dirs.ContainsKey(parent)?dirs[parent]:root;
   var d=n.Nodes.Add(f.Substring(pos+1));d.Tag=f;dirs[f]=d;d.ForeColor=Color.FromArgb(255,211,130);
  }
  TreeNode sel=root;
  foreach(object file in p.Library()){
   if(file is Prefab||file is Asset&&((Asset)file).Name==PlaceholderName)continue;
   var src=file as Source;string folder=Project.DirOf(file);
   var node=(dirs.ContainsKey(folder)?dirs[folder]:root).Nodes.Add(src==null?file.ToString():"C#   "+src.Name);
   node.Tag=file;if(src!=null)node.ForeColor=mint;else if(file is Prefab)node.ForeColor=Color.Aquamarine;
   if(current==file)sel=node;
  }
  if(current is Prefab&&dirs.ContainsKey(browsePath))sel=dirs[browsePath];
  if(current is string&&dirs.ContainsKey((string)current))sel=dirs[(string)current];
  tree.ExpandAll();
  if(current is string&&(string)current=="")foreach(var entry in dirs)if(entry.Key!=""&&!p.Sources.Any(s=>s.Folder==entry.Key))entry.Value.Collapse();
  tree.SelectedNode=sel;tree.EndUpdate();sel.EnsureVisible();NavigationChanged();
  options.Items.Clear();foreach(var source in p.Sources)options.Items.Add(source);
  if(options.Items.Count>0)options.SelectedIndex=Math.Max(0,options.Items.IndexOf(current as Source??p.Sources[0]));
  RebuildObjectTree();
 }
 string Ask(string title,string value){
  using(var d=new Form{Icon=Icon,Text=title,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(380,105),BackColor=panel,FormBorderStyle=FormBorderStyle.FixedDialog}){
   var name=Put(d,new TextBox{Text=value},16,16,348,28);name.BackColor=ink;
   var ok=Btn(d,Ui.T("Confirm"),249,56,114,()=>d.DialogResult=DialogResult.OK,true);d.AcceptButton=ok;
   return d.ShowDialog(this)==DialogResult.OK?name.Text.Trim():"";
  }
 }
 void NewFolder(){
  string name=Ask(Ui.T("New folder in Assets/")+Folder(),"New folder");if(name=="")return;
  if(name.Contains("/")||name.Contains("\\"))throw new Exception(Ui.T("Enter a name without slashes."));
  string dest=(Folder()+"/"+name).TrimStart('/');
  if(LibraryPaths().Contains(dest))throw new Exception(Ui.T("Folder already exists."));
  p.Folders.Add(dest);RefreshTree(dest);Changed();
 }
 Source AddSource(string name,string text,string folder){
  if(p.Sources.Any(v=>string.Equals(v.Name,name,StringComparison.OrdinalIgnoreCase)))throw new Exception(Ui.T("Script name already used."));
  var src=new Source{Name=name,Text=text,Folder=folder};p.Sources.Add(src);RefreshTree(src);Changed();return src;
 }
 void CreateCode(bool attach){
  string name=Ask(Ui.T("C# class in Assets/")+Folder(),"Motion"+(p.Sources.Count+1));if(name=="")return;
  if(!Regex.IsMatch(name,@"^[A-Za-z_][A-Za-z_0-9]*$"))throw new Exception(Ui.T("Enter a class name without spaces or extension."));
  var src=AddSource(name+".cs",Source.Template(name),Folder());
  if(attach)Attach(src);Edit(src);
 }
 void SetupInspector(){
  var transform=Title(right,Ui.T("Transform"),8,5,96);transform.Font=Face(8.5f,true);transform.ForeColor=mint;
  Put(right,inspector,60,45,217,32);inspector.Font=new Font("Segoe UI",12,FontStyle.Bold);inspector.AutoEllipsis=true;
  
  
  Btn(right,Ui.T("Components…"),10,261,142,ComponentMenu);
  Btn(right,Ui.T("Animation…"),157,261,123,()=>{if(pick!=null)AnimationEditor();});
  InitList(sound);
  Btn(right,Ui.T("Audio source…"),10,299,142,SoundDialog);
  Btn(right,"Mixer…",157,299,123,MixDialog);
  Title(right,Ui.T("C# components"),12,342,166).ForeColor=mint;
  code=Btn(right,Ui.T("+ New"),188,339,92,()=>CreateCode(true));
  Put(right,options,10,384,166,28);InitList(options);
  Btn(right,Ui.T("+ Attach"),182,380,98,()=>Attach(options.SelectedItem as Source),true);
  Put(right,attached,10,423,270,80);InitList(attached);
  ScriptActions();attached.DoubleClick+=(s,e)=>Safe(ProgramObject);
  Btn(right,Ui.T("Edit"),10,512,85,ProgramObject);Btn(right,Ui.T("Fields"),101,512,85,Fields);
  Btn(right,Ui.T("Remove"),192,512,88,()=>{if(pick!=null&&attached.SelectedIndex>=0){pick.Components.RemoveAt(attached.SelectedIndex);Bindings();Changed();}});
  
 }
 void Bindings(){
  inspector.Text=pick==null?Ui.T("No selection"):(Linked==null?"":"◇ ")+pick.Name;
  hints.SetToolTip(inspector,Linked==null?Ui.T("Scene object"):Ui.T("Object")+" • "+Linked.Name+" • ID "+ShortId(Linked));
  attached.Items.Clear();
  if(pick!=null)foreach(var l in pick.Components){var src=Lookup(l.Id);attached.Items.Add(src==null?Ui.T("Missing"):(l.Disabled?"OFF   ":"C#    ")+src.Name+(l.Fields.Count==0?"":"    ·    "+l.Fields.Count+Ui.T(" settings")));}
  if(attached.Items.Count>0)attached.SelectedIndex=0;
 }
 void Attach(Source src){
  if(pick==null||src==null)throw new Exception(Ui.T("Choose an object and a library script."));
  if(pick.Components.Any(l=>l.Id==src.Id))throw new Exception(Ui.T("This component is already attached."));
  pick.Components.Add(new Link{Id=src.Id});Bindings();attached.SelectedIndex=attached.Items.Count-1;Changed();
 }
 void ProgramObject(){
  if(pick==null||run!=null)return;
  if(attached.SelectedIndex<0){CreateCode(true);return;}
  var src=Lookup(pick.Components[attached.SelectedIndex].Id);if(src!=null)Edit(src);
 }
 void Fields(){
  int index=attached.SelectedIndex;if(pick==null||index<0)throw new Exception(Ui.T("Select a component."));
  var link=pick.Components[index];
  ComponentFields(pick.Name,link,Lookup(link.Id),()=>{Bindings();attached.SelectedIndex=index;Changed();});
 }
 void ComponentFields(string title,Link l,Source src,Action changed){
  var t=Build(src.Name,src.Text);
  using(var d=new Form{Icon=Icon,Text=title+" • "+src.Name,ClientSize=new Size(490,400),BackColor=panel,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog}){
   Title(d,Ui.T("Blank uses the C# default • use a decimal point"),12,10,470);
   var area=Put(d,new Panel{AutoScroll=true},10,48,470,290);
   var inputs=new Dictionary<FieldInfo,TextBox>();int y=0;
   foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public).Where(f=>!f.IsInitOnly&&Supported(f.FieldType))){
    Title(area,f.Name+"   /   "+f.FieldType.Name,2,y,232);
    var setting=l.Fields.FirstOrDefault(v=>v.Name==f.Name);
    var box=Put(area,new TextBox{Text=setting==null?"":setting.Value},240,y,196,26);box.BackColor=ink;
    inputs[f]=box;y+=36;
   }
   if(inputs.Count==0)Title(area,Ui.T("No supported public fields"),4,4,400);
   Btn(d,Ui.T("Apply"),344,350,130,()=>{
    var values=new List<Setting>();
    foreach(var pair in inputs)if(pair.Value.Text!=""){
     try{ConvertField(pair.Key.FieldType,pair.Value.Text);}catch{throw new Exception(Ui.T("Invalid value in ")+pair.Key.Name);}
     values.Add(new Setting{Name=pair.Key.Name,Value=pair.Value.Text});
    }
    l.Fields=values;changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
}
partial class Studio {
 void ExportSource(Source src,string text){
  using(var d=new SaveFileDialog{FileName=Path.GetFileName(src.Name),Filter=Ui.T("C# code|*.cs"),DefaultExt="cs"})
   if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllText(d.FileName,text);
 }
 void Highlight(RichTextBox editor){
  if(editor.TextLength>24000)return;
  int caret=editor.SelectionStart;
  editor.SelectAll();editor.SelectionColor=editor.ForeColor;
  foreach(Match m in Regex.Matches(editor.Text,@"//[^\n]*|""[^""\n]*""|\b(public|class|private|protected|using|namespace|static|sealed|override|void|return|new|if|else|for|while|foreach|int|string|double|float|bool|var|true|false|Behaviour|Self|Keys|Start|Stop|Update|Move|Key|Find|Log|PlaySound|OnEvent|Emit|Input|FixedUpdate|OnTriggerEnter|PlayAudio|AddScore|RegisterGoal|CompleteGoal|DestroySelf|OnCollisionEnter|Camera|LoadScene)\b")){
   editor.Select(m.Index,m.Length);
   editor.SelectionColor=m.Value.StartsWith("//")?Color.DarkSeaGreen:m.Value[0]=='"'?Color.SandyBrown:char.IsUpper(m.Value[0])?mint:Color.FromArgb(175,165,255);
  }
  editor.Select(caret,0);editor.SelectionColor=editor.ForeColor;
 }
 void Edit(Source src){EditSource(src,null);}
 void EditSource(Source src,string capture,bool staging=false){
  using(var f=new Form{Icon=Icon,Text="Astéria Engine @VERSION@   /   C#   •   "+src.Name,StartPosition=FormStartPosition.CenterParent,BackColor=panel,ClientSize=new Size(860,610),MinimumSize=new Size(876,490),KeyPreview=true}){
   Title(f,"C#    /    "+src.Name,16,10,240).ForeColor=mint;

   var editor=Put(f,new RichTextBox{Font=new Font("Consolas",11),WordWrap=false,AcceptsTab=true,DetectUrls=false,BorderStyle=BorderStyle.None,Text=src.Text},16,52,828,417);
   Btn(f,Ui.T("Export .cs"),265,9,118,()=>ExportSource(src,editor.Text));
   editor.BackColor=ink;editor.ForeColor=Color.FromArgb(217,235,255);editor.Anchor=(AnchorStyles)15;
   Highlight(editor);
   var log=Put(f,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None},16,478,828,112);
   log.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;log.BackColor=tile;log.ForeColor=mint;
   log.Text=Ui.T("Ctrl+S applies changes. Compile checks code without starting the game.\r\nChanges affect every instance of this file.");
   Action reference=()=>OpenReference(f,editor.SelectionLength>0&&editor.SelectionLength<48?editor.SelectedText.Trim():"");
   Btn(f,"API   F1",388,9,76,reference);
   f.KeyDown+=(s,e)=>{if(e.KeyData==Keys.F1){reference();e.SuppressKeyPress=true;}};
   var pos=Title(f,"",472,10,92);pos.Anchor=AnchorStyles.Top|AnchorStyles.Right;
   editor.SelectionChanged+=(s,e)=>pos.Text=Ui.T("Line ")+(1+editor.GetLineFromCharIndex(editor.SelectionStart));
   Action apply=()=>{src.Text=editor.Text;if(staging){log.Text=BF("Draft only. Save the object to commit.","Rascunho. Salve o objeto para aplicar.");return;}Changed();log.Text=Ui.T("Applied. Save the .ely project in the main window.");};
   var compile=Btn(f,Ui.T("Compile"),568,9,130,()=>{
    try{Highlight(editor);Build(src.Name,editor.Text);log.ForeColor=mint;log.Text=Ui.T("Compiled successfully.\r\n")+diagnostics;}
    catch(Exception e){log.ForeColor=Color.LightSalmon;log.Text=e.Message;var m=Regex.Match(e.Message,@"\((\d+),(\d+)\)");
     if(m.Success)GoToCode(editor,int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value));}
   });
   compile.Anchor=AnchorStyles.Top|AnchorStyles.Right;
   EditorTools(f,editor,log,compile);
   Btn(f,Ui.T("Apply"),706,9,138,()=>{apply();f.Close();},true).Anchor=AnchorStyles.Top|AnchorStyles.Right;
   f.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.S){apply();e.SuppressKeyPress=true;}};
   f.FormClosing+=(s,e)=>{
    if(editor.Text.Replace("\r","")==src.Text.Replace("\r",""))return;
    var a=MessageBox.Show(f,Ui.T("Apply changes to project?"),src.Name,MessageBoxButtons.YesNoCancel);
    if(a==DialogResult.Yes)apply();e.Cancel=a==DialogResult.Cancel;
   };
   if(testing&&capture!=null){
    f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));PrintSource(editor,bmp,f);bmp.Save(capture);}
    f.Close();return;
   }
   f.ShowDialog(this);
  }
 }
}






partial class Studio {
 void ScriptActions(){
  var list=new ContextMenuStrip{ShowImageMargin=false,BackColor=panel,ForeColor=Color.White,Font=Font,Renderer=new ToolStripProfessionalRenderer(new Palette())};
  attached.ContextMenuStrip=list;
  hints.SetToolTip(attached,Ui.T("Right-click to enable, disable or reorder components"));
  attached.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)attached.SelectedIndex=attached.IndexFromPoint(e.Location);};
  var status=Command(list,Ui.T("Disable component"),()=>ChangeLink(0),Ui.T("Space"));
  Command(list,Ui.T("Move up"),()=>ChangeLink(-1),"Alt+↑",()=>attached.SelectedIndex>0);
  Command(list,Ui.T("Move down"),()=>ChangeLink(1),"Alt+↓",()=>attached.SelectedIndex<attached.Items.Count-1);
  Command(list,Ui.T("Show in library"),()=>RefreshTree(Lookup(pick.Components[attached.SelectedIndex].Id)));
  Command(list,Ui.T("Edit C#"),ProgramObject);
  list.Opening+=(s,e)=>{
   if(pick==null||run!=null||attached.SelectedIndex<0){e.Cancel=true;return;}
   status.Text=pick.Components[attached.SelectedIndex].Disabled?Ui.T("Enable component"):Ui.T("Disable component");
  };
  attached.KeyDown+=(s,e)=>{
   if(run!=null)return;
   if(e.KeyData==Keys.Space)ChangeLink(0);
   else if(e.KeyData==(Keys.Alt|Keys.Up))ChangeLink(-1);
   else if(e.KeyData==(Keys.Alt|Keys.Down))ChangeLink(1);
   else return;
   e.SuppressKeyPress=true;
  };
 }
 void ChangeLink(int delta){
  int i=attached.SelectedIndex;
  if(pick==null||run!=null||i<0||i+delta<0||i+delta>=pick.Components.Count)return;
  var link=pick.Components[i];
  if(delta==0)link.Disabled=!link.Disabled;
  else{pick.Components.RemoveAt(i);pick.Components.Insert(i+delta,link);}
  Bindings();attached.SelectedIndex=i+delta;Changed();
 }
 void VerifyLinks(string dir){
  SetProject(Project.Example(),null);SelectCrystal();
  var first=pick.Components[0];var extra=p.Sources.First(src=>src.Id!=first.Id);
  Attach(extra);ChangeLink(-1);
  Expect(pick.Components[0].Id==extra.Id&&attached.SelectedIndex==0,"Editable component execution order");
  ChangeLink(0);Expect(pick.Copy().Components[0].Disabled,"Duplicating preserves component state");
  var path=Path.Combine(dir,"component.ely");p.Save(path);
  var loaded=Project.Load(path);
  var obj=loaded.Scenes[0].Items.First(o=>o.Components.Count==2);
  Expect(obj.Components[0].Disabled&&obj.Components[1].Id==first.Id,"Script order and state persist");
  loaded.Release();
  EnterScene(scene);
  Expect(live.Count(o=>o.Self.Name=="Crystal")==5,"Disabled script not instantiated");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}





