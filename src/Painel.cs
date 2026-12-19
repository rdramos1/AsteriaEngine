using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Reflection;
using System.Text.RegularExpressions;

partial class Studio {
 readonly TreeView tree=new TreeView();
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
  Title(left,"Hierarquia",12,6,130).ForeColor=mint;
  Put(left,count,160,6,56,27);count.ForeColor=dim;count.TextAlign=ContentAlignment.MiddleRight;
  Put(left,objects,10,38,230,164);InitList(objects);
  objects.SelectedIndexChanged+=(s,e)=>{if(!busy){SelectItem(objects.SelectedItem as Item);RememberSelection();}};
  objects.DoubleClick+=(s,e)=>Safe(ProgramObject);
  Btn(left,"Duplicar",10,210,102,Duplicate);Btn(left,"Excluir",118,210,102,Remove);
  Put(left,shelf,0,250,250,390);
  Title(shelf,"Projeto",12,0,108).ForeColor=mint;
  Btn(shelf,"Importar",120,0,100,Import);
  Btn(shelf,"+ Pasta",10,38,95,()=>NewFolder());
  Btn(shelf,"+ Script C#",110,38,110,()=>CreateCode(false),true);
  Put(shelf,tree,10,78,210,192);tree.BackColor=ink;tree.BorderStyle=BorderStyle.None;tree.HideSelection=false;tree.ItemHeight=24;tree.ShowLines=false;tree.Indent=15;
  tree.AfterSelect+=(s,e)=>{selection.Text="Recursos"+(Folder()==""?"":"  /  "+Folder())+(Resource() is string?"":"   ›   "+Resource());cards.Invalidate(true);if(Resource() is Source&&options.Items.Contains(Resource()))options.SelectedItem=Resource();
   var a=Resource() as Asset;preview.Image=a==null?null:a.Image;context.Text=a!=null?a.Name:Resource() is Source?"C#   /   "+Resource():"Arraste arquivos entre pastas";};
  tree.NodeMouseDoubleClick+=(s,e)=>{tree.SelectedNode=e.Node;Safe(Insert);};
  tree.AllowDrop=true;
  tree.ItemDrag+=(s,e)=>{var n=(TreeNode)e.Item;if(!(n.Tag is string))tree.DoDragDrop(n,DragDropEffects.Move|DragDropEffects.Copy);};
  tree.DragOver+=(s,e)=>{var n=tree.GetNodeAt(tree.PointToClient(new Point(e.X,e.Y)));e.Effect=n!=null&&n.Tag is string&&e.Data.GetDataPresent(typeof(TreeNode))?DragDropEffects.Move:DragDropEffects.None;};
  tree.DragDrop+=(s,e)=>{
   var dest=tree.GetNodeAt(tree.PointToClient(new Point(e.X,e.Y)));var node=e.Data.GetData(typeof(TreeNode)) as TreeNode;
   if(dest!=null&&dest.Tag is string&&node!=null&&node.TreeView==tree)Safe(()=>MoveFile(node.Tag,(string)dest.Tag));
  };
  preview.Visible=false;preview.SizeMode=PictureBoxSizeMode.Zoom;preview.BackColor=ink;
  context.Visible=false;context.TextAlign=ContentAlignment.MiddleLeft;context.AutoEllipsis=true;
  Btn(shelf,"Abrir / inserir",10,320,109,Insert);Btn(shelf,"Parar som",125,320,95,StopAudio);
 }
 void MoveFile(object obj,string dest){
  p.UniqueName(Project.FileNameOf(obj),dest,obj);
  Project.SetDir(obj,dest);
  RefreshTree(obj);Changed();
 }
 void RefreshTree(object current){
  CacheMedia();tree.BeginUpdate();tree.Nodes.Clear();root=tree.Nodes.Add("Recursos");root.Tag="";root.ForeColor=mint;
  var dirs=new Dictionary<string,TreeNode>{{"",root}};
  foreach(string f in p.Folders.OrderBy(x=>x.Length)){
   if(string.IsNullOrEmpty(f)||dirs.ContainsKey(f))continue;
   int pos=f.LastIndexOf('/');string parent=pos<0?"":f.Substring(0,pos);
   var n=dirs.ContainsKey(parent)?dirs[parent]:root;
   var d=n.Nodes.Add(f.Substring(pos+1));d.Tag=f;dirs[f]=d;d.ForeColor=Color.FromArgb(255,211,130);
  }
  TreeNode sel=root;
  foreach(object file in p.Library()){
   var src=file as Source;string folder=Project.DirOf(file);
   var node=(dirs.ContainsKey(folder)?dirs[folder]:root).Nodes.Add(src==null?file.ToString():"C#   "+src.Name);
   node.Tag=file;if(src!=null)node.ForeColor=mint;else if(file is Prefab)node.ForeColor=Color.Aquamarine;
   if(current==file)sel=node;
  }
  if(current is string&&dirs.ContainsKey((string)current))sel=dirs[(string)current];
  tree.ExpandAll();
  if(current is string&&(string)current=="")foreach(var entry in dirs)if(entry.Key!=""&&!p.Sources.Any(s=>s.Folder==entry.Key))entry.Value.Collapse();
  tree.SelectedNode=sel;tree.EndUpdate();sel.EnsureVisible();Populate();
  options.Items.Clear();foreach(var source in p.Sources)options.Items.Add(source);
  if(options.Items.Count>0)options.SelectedIndex=Math.Max(0,options.Items.IndexOf(current as Source??p.Sources[0]));
 }
 string Ask(string title,string value){
  using(var d=new Form{Icon=Icon,Text=title,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(380,105),BackColor=panel,FormBorderStyle=FormBorderStyle.FixedDialog}){
   var name=Put(d,new TextBox{Text=value},16,16,348,28);name.BackColor=ink;
   var ok=Btn(d,"Confirmar",249,56,114,()=>d.DialogResult=DialogResult.OK,true);d.AcceptButton=ok;
   return d.ShowDialog(this)==DialogResult.OK?name.Text.Trim():"";
  }
 }
 void NewFolder(){
  string name=Ask("Nova pasta em Recursos/"+Folder(),"Nova pasta");if(name=="")return;
  if(name.Contains("/")||name.Contains("\\"))throw new Exception("Digite um nome sem barras.");
  string dest=(Folder()+"/"+name).TrimStart('/');
  if(p.Folders.Contains(dest))throw new Exception("A pasta já existe.");
  p.Folders.Add(dest);RefreshTree(dest);Changed();
 }
 Source AddSource(string name,string text,string folder){
  if(p.Sources.Any(v=>string.Equals(v.Name,name,StringComparison.OrdinalIgnoreCase)))throw new Exception("Nome de script já utilizado.");
  var src=new Source{Name=name,Text=text,Folder=folder};p.Sources.Add(src);RefreshTree(src);Changed();return src;
 }
 void CreateCode(bool attach){
  string name=Ask("Classe C# em Recursos/"+Folder(),"Movimento"+(p.Sources.Count+1));if(name=="")return;
  if(!Regex.IsMatch(name,@"^[A-Za-z_][A-Za-z_0-9]*$"))throw new Exception("Use um nome de classe, sem extensão ou espaços.");
  var src=AddSource(name+".cs",Source.Template(name),Folder());
  if(attach)Attach(src);Edit(src);
 }
 void SetupInspector(){
  Title(right,"Inspetor",12,5,130).ForeColor=mint;
  Put(right,inspector,60,45,217,32);inspector.Font=new Font("Segoe UI",12,FontStyle.Bold);inspector.AutoEllipsis=true;
  Title(right,"Transformação",12,89,240).ForeColor=mint;
  
  Btn(right,"Componentes…",10,261,142,ComponentMenu);
  Btn(right,"Animação…",157,261,123,()=>{if(pick!=null)AnimationEditor();});
  InitList(sound);
  Btn(right,"Fonte de áudio…",10,299,142,SoundDialog);
  Btn(right,"Mixer…",157,299,123,MixDialog);
  Title(right,"Componentes C#",12,342,166).ForeColor=mint;
  code=Btn(right,"+ Novo",188,339,92,()=>CreateCode(true));
  Put(right,options,10,384,166,28);InitList(options);
  Btn(right,"+ Vincular",182,380,98,()=>Attach(options.SelectedItem as Source),true);
  Put(right,attached,10,423,270,80);InitList(attached);
  ScriptActions();attached.DoubleClick+=(s,e)=>Safe(ProgramObject);
  Btn(right,"Editar",10,512,85,ProgramObject);Btn(right,"Campos",101,512,85,Fields);
  Btn(right,"Remover",192,512,88,()=>{if(pick!=null&&attached.SelectedIndex>=0){pick.Components.RemoveAt(attached.SelectedIndex);Bindings();Changed();}});
  
 }
 void Bindings(){
  inspector.Text=pick==null?"Sem seleção":(Linked==null?"":"◇ ")+pick.Nome;
  hints.SetToolTip(inspector,Linked==null?"Objeto da cena":"Prefab • "+Linked.Name);
  attached.Items.Clear();
  if(pick!=null)foreach(var l in pick.Components){var src=Lookup(l.Id);attached.Items.Add(src==null?"Ausente":(l.Disabled?"OFF   ":"C#    ")+src.Name+(l.Fields.Count==0?"":"    ·    "+l.Fields.Count+" ajustes"));}
  if(attached.Items.Count>0)attached.SelectedIndex=0;
 }
 void Attach(Source src){
  if(pick==null||src==null)throw new Exception("Escolha um objeto e um script da biblioteca.");
  if(pick.Components.Any(l=>l.Id==src.Id))throw new Exception("Este componente já está vinculado.");
  pick.Components.Add(new Link{Id=src.Id});Bindings();attached.SelectedIndex=attached.Items.Count-1;Changed();
 }
 void ProgramObject(){
  if(pick==null||run!=null)return;
  if(attached.SelectedIndex<0){CreateCode(true);return;}
  var src=Lookup(pick.Components[attached.SelectedIndex].Id);if(src!=null)Edit(src);
 }
 void Fields(){
  int index=attached.SelectedIndex;if(pick==null||index<0)throw new Exception("Selecione um componente.");
  var l=pick.Components[index];var src=Lookup(l.Id);var t=Build(src.Name,src.Text);
  using(var d=new Form{Icon=Icon,Text=pick.Nome+" • "+src.Name,ClientSize=new Size(490,400),BackColor=panel,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog}){
   Title(d,"Valor vazio usa o inicializador C# • decimais com ponto",12,10,470);
   var area=Put(d,new Panel{AutoScroll=true},10,48,470,290);
   var inputs=new Dictionary<FieldInfo,TextBox>();int y=0;
   foreach(var f in t.GetFields(BindingFlags.Instance|BindingFlags.Public).Where(f=>!f.IsInitOnly&&Supported(f.FieldType))){
    Title(area,f.Name+"   /   "+f.FieldType.Name,2,y,232);
    var setting=l.Fields.FirstOrDefault(v=>v.Name==f.Name);
    var box=Put(area,new TextBox{Text=setting==null?"":setting.Value},240,y,196,26);box.BackColor=ink;
    inputs[f]=box;y+=36;
   }
   if(inputs.Count==0)Title(area,"Nenhum campo público compatível",4,4,400);
   Btn(d,"Aplicar",344,350,130,()=>{
    var values=new List<Setting>();
    foreach(var pair in inputs)if(pair.Value.Text!=""){
     try{ConvertField(pair.Key.FieldType,pair.Value.Text);}catch{throw new Exception("Valor inválido em "+pair.Key.Name);}
     values.Add(new Setting{Name=pair.Key.Name,Value=pair.Value.Text});
    }
    l.Fields=values;Bindings();attached.SelectedIndex=index;Changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
}
partial class Studio {
 void ExportSource(Source src,string text){
  using(var d=new SaveFileDialog{FileName=Path.GetFileName(src.Name),Filter="Código C#|*.cs",DefaultExt="cs"})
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
 void EditSource(Source src,string capture){
  using(var f=new Form{Icon=Icon,Text="Astéria Engine @VERSION@   /   C#   •   "+src.Name,StartPosition=FormStartPosition.CenterParent,BackColor=panel,ClientSize=new Size(860,610),MinimumSize=new Size(876,490),KeyPreview=true}){
   Title(f,"C#    /    "+src.Name,16,10,240).ForeColor=mint;

   var editor=Put(f,new RichTextBox{Font=new Font("Consolas",11),WordWrap=false,AcceptsTab=true,DetectUrls=false,BorderStyle=BorderStyle.None,Text=src.Text},16,52,828,417);
   Btn(f,"Exportar .cs",265,9,118,()=>ExportSource(src,editor.Text));
   editor.BackColor=ink;editor.ForeColor=Color.FromArgb(217,235,255);editor.Anchor=(AnchorStyles)15;
   Highlight(editor);
   var log=Put(f,new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None},16,478,828,112);
   log.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;log.BackColor=tile;log.ForeColor=mint;
   log.Text="Ctrl+S aplica ao projeto. Compilar verifica o código sem iniciar o jogo.\r\nAs alterações valem para todas as instâncias deste arquivo.";
   Action reference=()=>OpenReference(f,editor.SelectionLength>0&&editor.SelectionLength<48?editor.SelectedText.Trim():"");
   Btn(f,"API   F1",388,9,76,reference);
   f.KeyDown+=(s,e)=>{if(e.KeyData==Keys.F1){reference();e.SuppressKeyPress=true;}};
   var pos=Title(f,"",472,10,92);pos.Anchor=AnchorStyles.Top|AnchorStyles.Right;
   editor.SelectionChanged+=(s,e)=>pos.Text="Linha "+(1+editor.GetLineFromCharIndex(editor.SelectionStart));
   Action apply=()=>{src.Text=editor.Text;Changed();log.Text="Aplicado. Salve o projeto .ely na janela principal.";};
   var compile=Btn(f,"Compilar",568,9,130,()=>{
    try{Highlight(editor);Build(src.Name,editor.Text);log.ForeColor=mint;log.Text="Compilado com sucesso.\r\n"+diagnostics;}
    catch(Exception e){log.ForeColor=Color.LightSalmon;log.Text=e.Message;var m=Regex.Match(e.Message,@"\((\d+),(\d+)\)");
     if(m.Success)GoToCode(editor,int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value));}
   });
   compile.Anchor=AnchorStyles.Top|AnchorStyles.Right;
   EditorTools(f,editor,log,compile);
   Btn(f,"Aplicar",706,9,138,()=>{apply();f.Close();},true).Anchor=AnchorStyles.Top|AnchorStyles.Right;
   f.KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.S){apply();e.SuppressKeyPress=true;}};
   f.FormClosing+=(s,e)=>{
    if(editor.Text.Replace("\r","")==src.Text.Replace("\r",""))return;
    var a=MessageBox.Show(f,"Aplicar alterações ao projeto?",src.Name,MessageBoxButtons.YesNoCancel);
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
  hints.SetToolTip(attached,"Botão direito para ativar, desativar ou ordenar componentes");
  attached.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)attached.SelectedIndex=attached.IndexFromPoint(e.Location);};
  var status=Command(list,"Desativar componente",()=>ChangeLink(0),"Espaço");
  Command(list,"Mover para cima",()=>ChangeLink(-1),"Alt+↑",()=>attached.SelectedIndex>0);
  Command(list,"Mover para baixo",()=>ChangeLink(1),"Alt+↓",()=>attached.SelectedIndex<attached.Items.Count-1);
  Command(list,"Mostrar na biblioteca",()=>RefreshTree(Lookup(pick.Components[attached.SelectedIndex].Id)));
  Command(list,"Editar C#",ProgramObject);
  list.Opening+=(s,e)=>{
   if(pick==null||run!=null||attached.SelectedIndex<0){e.Cancel=true;return;}
   status.Text=pick.Components[attached.SelectedIndex].Disabled?"Ativar componente":"Desativar componente";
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
  Expect(pick.Components[0].Id==extra.Id&&attached.SelectedIndex==0,"Ordem de execução de componentes editável");
  ChangeLink(0);Expect(pick.Copy().Components[0].Disabled,"Estado do componente preservado ao duplicar");
  var path=Path.Combine(dir,"componente.ely");p.Save(path);
  var loaded=Project.Load(path);
  var obj=loaded.Scenes[0].Items.First(o=>o.Components.Count==2);
  Expect(obj.Components[0].Disabled&&obj.Components[1].Id==first.Id,"Ordem e estado de scripts persistem");
  loaded.Release();
  EnterScene(scene);
  Expect(live.Count(o=>o.Self.Nome=="Cristal")==5,"Script desativado não é instanciado");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}





