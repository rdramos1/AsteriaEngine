using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Serialization;
using System.Threading;
using System.Security.Cryptography;

// XML compatível com os projetos antigos. Os bytes dos recursos são imutáveis
// durante a edição. Uma reimportação troca o array inteiro.
public partial class Asset {
 internal Asset Header(){
  var h=(Asset)MemberwiseClone();
  h.Image=null;
  h.Data=null;
  return h;
 }
}

public partial class Project {
 internal static readonly XmlSerializer Codec=new XmlSerializer(typeof(Project));

 internal Project Headers(){
  var h=(Project)MemberwiseClone();
  h.Assets=Assets.Select(a=>a.Header()).ToList();
  return h;
 }

 internal void Release(){
  foreach(var a in Assets){
   if(a.Image!=null)a.Image.Dispose();
   a.Image=null;
  }
 }

 internal static Project Deserialize(Stream stream){
  var options=new XmlReaderSettings();
  options.DtdProcessing=DtdProcessing.Prohibit;
  options.XmlResolver=null;
  options.MaxCharactersInDocument=512L*1024*1024;
  using(var reader=XmlReader.Create(stream,options))return (Project)Codec.Deserialize(reader);
 }

 internal void Check(){
  if(Active<0||Active>=Scenes.Count)throw new InvalidDataException("A cena inicial não existe.");
  var names=new HashSet<string>();
  foreach(var s in Sources){
   if(s==null||String.IsNullOrWhiteSpace(s.Id)||!names.Add(s.Id))throw new InvalidDataException("Identificador C# duplicado ou vazio.");
   if(s.Text==null)s.Text="";
  }
  foreach(var a in Assets){
   if(a==null||a.Data==null||a.Data.Length==0)throw new InvalidDataException("Recurso vazio ou ausente.");
  }
  foreach(var s in Scenes){
   if(s==null||s.Width<128||s.Width>8192||s.Height<128||s.Height>8192)
    throw new InvalidDataException("Dimensões de cena inválidas. Use de 128 a 8192 pixels.");
   foreach(var o in s.Items)CheckItem(o);
  }
  CheckExtensions();
 }

 internal void CheckItem(Item o){
  if(o==null||o.Art<0||o.Art>=Assets.Count||Assets[o.Art].Audio)throw new InvalidDataException("Imagem ausente em um objeto.");
  if(o.Sound<-1||o.Sound>=Assets.Count||(o.Sound>=0&&!Assets[o.Sound].Audio))
   throw new InvalidDataException("Referência de som inválida em "+o.Nome);
  if(o.Largura<1||o.Largura>8192||o.Altura<1||o.Altura>8192)
   throw new InvalidDataException("Dimensões inválidas em "+o.Nome);
  if(o.Components.Any(c=>c==null||String.IsNullOrEmpty(c.Id)))throw new InvalidDataException("Componente inválido em "+o.Nome);
  CheckFrames(o);CheckItemExtensions(o);
 }
 partial void CheckExtensions();
 partial void CheckItemExtensions(Item o);

 internal void DecodeAll(){
  Check();
  try{
   foreach(var a in Assets){a.Decode();CheckSheet(a);}
  }catch{
   Release();throw;
  }
 }

 public static Project Load(string file){
  Project result;
  using(var stream=File.OpenRead(file))result=Deserialize(stream);
  result.DecodeAll();
  return result;
 }
 public void Save(string file){SaveAtomic(file,null);}
 internal void SaveAtomic(string file,string previous,Func<bool> unchanged=null){
  Check();
  string dest=Path.GetFullPath(file);
  string temp=Path.Combine(Path.GetDirectoryName(dest),".asteria-"+Guid.NewGuid().ToString("N")+".tmp");
  bool created=false;
  try{
   using(var fs=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.SequentialScan)){
    created=true;
    Codec.Serialize(fs,this);
    fs.Flush(true);
   }
   if(unchanged!=null&&!unchanged())throw new IOException("O projeto foi modificado em outra janela. Use Salvar como em um novo arquivo.");
   if(File.Exists(dest))File.Replace(temp,dest,previous);
   else File.Move(temp,dest);
   created=false;
  }finally{
   if(created&&File.Exists(temp))File.Delete(temp);
  }
 }
}

// Não duplica PNG, WAV ou bitmaps a cada movimento.
sealed class EditState {
 internal readonly byte[] Xml;
 internal readonly byte[][] Media;
 internal readonly string Summary;
 internal readonly DateTime When=DateTime.Now;
 internal int Selection;
 internal EditState(Project p,int selection,string summary){
  Selection=selection;Summary=summary;
  Media=p.Assets.Select(a=>a.Data).ToArray();
  using(var stream=new MemoryStream()){
   Project.Codec.Serialize(stream,p.Headers());
   Xml=stream.ToArray();
  }
 }
 internal Project Restore(bool decode){
  Project result;
  using(var stream=new MemoryStream(Xml,false))result=Project.Deserialize(stream);
  if(result.Assets.Count!=Media.Length)throw new InvalidDataException("Inventário do histórico incompleto.");
  for(int i=0;i<Media.Length;i++)result.Assets[i].Data=Media[i];
  if(decode)result.DecodeAll();
  return result;
 }
 internal bool Same(EditState other){
  return other!=null&&other.Media.SequenceEqual(Media)&&Xml.SequenceEqual(other.Xml);
 }
}

sealed class Timeline {
 readonly List<EditState> states=new List<EditState>();
 int index=-1;
 EditState saved;
 internal int Count{get{return states.Count;}}
 internal int Position{get{return index;}}
 internal EditState At(int i){return states[i];}
 internal bool IsSaved(int i){return states[i]==saved;}
 internal bool CanUndo{get{return index>0;}}
 internal bool CanRedo{get{return index+1<states.Count;}}
 internal EditState Current{get{return index<0?null:states[index];}}
 internal bool Dirty{get{return saved!=Current;}}
 internal void Clean(){saved=Current;}
 internal void ForgetSaved(){saved=null;}
 internal void Reset(Project project,int sel){
  states.Clear();index=0;
  states.Add(new EditState(project,sel,"Abrir projeto"));
  Clean();
 }
 internal bool Record(Project project,int sel,string label){
  var next=new EditState(project,sel,label);
  if(next.Same(Current))return false;
  if(CanRedo){
   if(saved!=null&&states.IndexOf(saved)>index)saved=null;
   states.RemoveRange(index+1,states.Count-index-1);
  }
  states.Add(next);index=states.Count-1;
  Trim();
  return true;
 }
 void Trim(){
  long xml=0,media=0;
  var counted=new HashSet<byte[]>();
  for(int i=index;i>=0;i--){
   xml+=states[i].Xml.Length;
   foreach(var bytes in states[i].Media)if(counted.Add(bytes))media+=bytes.Length;
   if(i<index-1&&(index-i>=80||xml>48L*1024*1024||media>192L*1024*1024)){
    if(saved!=null&&states.IndexOf(saved)<=i)saved=null;
    states.RemoveRange(0,i+1);index-=i+1;
    break;
   }
  }
 }
 internal EditState Target(int direction){
  if(index+direction<0||index+direction>=states.Count)throw new ArgumentOutOfRangeException("direction");
  return states[index+direction];
 }
 internal void Advance(int direction){index+=direction;}
}

// Um único gravador por documento. A UI entrega snapshots imutáveis, e nenhuma
// tarefa em segundo plano toca controles WinForms ou bitmaps do usuário.
sealed class RecoverySession {
 readonly object gate=new object();
 internal readonly string Recent,Previous;
 EditState next;
 bool writing;
 string error;
 internal RecoverySession(string folder){
  var token=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N");
  Recent=Path.Combine(folder,token+".ely");
  Previous=Path.Combine(folder,token+"-anterior.ely");
 }
 internal string LastError{get{lock(gate)return error;}}
 internal bool Busy{get{lock(gate)return writing;}}
 internal void Queue(EditState state){
  lock(gate){
   next=state;
   if(writing)return;
   writing=true;
   ThreadPool.QueueUserWorkItem(SaveLoop);
  }
 }
 void SaveLoop(object simulated){
  for(;;){
   EditState work;
   lock(gate){
    work=next;next=null;
    if(work==null){writing=false;Monitor.PulseAll(gate);return;}
   }
   string failure=null;
   try{
    Directory.CreateDirectory(Path.GetDirectoryName(Recent));
    work.Restore(false).SaveAtomic(Recent,Previous);
   }catch(Exception e){failure=e.GetBaseException().Message;}
   lock(gate)error=failure;
  }
 }
 internal void Join(){lock(gate)while(writing)Monitor.Wait(gate);}
 internal void Discard(){
  Join();
  foreach(var own in new[]{Recent,Previous}){
   try{if(File.Exists(own))File.Delete(own);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}
partial class Studio {
 // Protege contra a maioria das gravações concorrentes em outra janela.
 string diskVersion;
 static string VersionOf(string name){
  if(name==null||!File.Exists(name))return null;
  using(var stream=new FileStream(name,FileMode.Open,FileAccess.Read,FileShare.Read))
  using(var digest=SHA256.Create())return Convert.ToBase64String(digest.ComputeHash(stream));
 }
 void RememberSelection(){
  if(!historyJump&&!unfinished&&history.Current!=null&&pick!=null)history.Current.Selection=SelectionIndex;
 }
 readonly Timeline history=new Timeline();
 readonly System.Windows.Forms.Timer rescueTimer=new System.Windows.Forms.Timer{Interval=15000};
 RecoverySession recovery;
 EditState queued;
 bool historyJump,unfinished;
 string changeName;
 int batch=0;
 string RecoveryFolder{
  get{return testing?Path.Combine(evidenceDir,"recuperacao"):
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","Recovery");}
 }
 int SelectionIndex{get{return pick==null?-1:scene.Items.IndexOf(pick);}}
 void InitHistory(){
  rescueTimer.Tick+=(s,e)=>SaveRecovery();
  if(!testing)rescueTimer.Start();
  FormClosed+=(s,e)=>{
   rescueTimer.Dispose();
   if(recovery!=null)recovery.Discard();
  };
 }
 void NewDocument(){
  if(historyJump||bundle!=null)return;
  if(recovery!=null)recovery.Discard();
  recovery=new RecoverySession(RecoveryFolder);
  queued=null;
  diskVersion=VersionOf(path);
  history.Reset(p,SelectionIndex);unfinished=false;
  ShowHistory();
 }
 void SaveRecovery(){
  if(bundle!=null||run!=null||recovery==null)return;
  if(recovery.LastError!=null&&!recovery.Busy){
   Message("Falha na recuperação • "+recovery.LastError);queued=null;
  }
  if(!dirty||queued==history.Current||history.Current==null)return;
  queued=history.Current;
  recovery.Queue(queued);
 }
 void ManualSave(string dest){
  FlushEdit();
  string full=Path.GetFullPath(dest);
  if(String.Equals(full,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Escolha um arquivo de projeto .ely.");
  string backup=full+".asteria-anterior";
  bool sameFile=path!=null&&String.Equals(Path.GetFullPath(path),full,StringComparison.OrdinalIgnoreCase);
  Func<bool> check=sameFile?(Func<bool>)(()=>VersionOf(full)==diskVersion):null;
  p.SaveAtomic(full,backup,check);
  diskVersion=VersionOf(full);
  path=full;dirty=false;history.Clean();queued=null;
  if(recovery!=null)recovery.Discard();
  Caption();ShowHistory();Message("Projeto salvo em "+full);
 }
 void BeginBatch(string title){
  if(batch++==0)changeName=title;
 }
 void EndBatch(){
  if(batch<=0)return;
  batch--;
  if(batch==0){FlushEdit();changeName=null;}
 }
 void FlushEdit(){
  if(!unfinished||batch>0||historyJump||run!=null||p==null||bundle!=null)return;
  history.Record(p,SelectionIndex,changeName??(pick==null?"Projeto":"Editar "+pick.Nome));
  unfinished=false;dirty=history.Dirty;
  ShowHistory();Caption();
 }
 void Track(string what=null){
  if(historyJump||run!=null||bundle!=null)return;
  if(what!=null&&batch==0)changeName=what;
  unfinished=true;dirty=true;
  if(!drag&&!rotating&&origin==null&&!ContinuousEdit){
   FlushEdit();if(batch==0)changeName=null;
  }
 }
 void Jump(int direction){
  if(run!=null||bundle!=null||historyJump)return;
  EndDrag();FlushEdit();
  if((direction<0&&!history.CanUndo)||(direction>0&&!history.CanRedo))return;
  var target=history.Target(direction);
  var restored=target.Restore(true);
  var title=Math.Abs(direction)>1?"Estado recuperado • "+target.Summary:direction<0?"Desfeito • "+history.Current.Summary:"Refeito • "+target.Summary;
  historyJump=true;
  try{
   SetProject(restored,path);
   history.Advance(direction);
   SelectItem(scene.Items.ElementAtOrDefault(target.Selection));
   dirty=history.Dirty;queued=null;Caption();ShowHistory();
   if(!dirty&&recovery!=null)recovery.Discard();
   Message(title);
  }finally{historyJump=false;}
 }
 void Recover(){
  if(!Directory.Exists(RecoveryFolder)||Directory.GetFiles(RecoveryFolder,"*.ely").Length==0){
   Message("Nenhum rascunho local disponível.");return;
  }
  using(var d=new OpenFileDialog{Title="Recuperar como uma nova cópia",InitialDirectory=RecoveryFolder,Filter="Rascunhos Astéria|*.ely"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   RecoverFile(d.FileName);
  }
 }
 void RecoverFile(string file){
  var recovered=Project.Load(file);
  if(!Confirm()){recovered.Release();return;}
  SetProject(recovered,null);history.ForgetSaved();dirty=true;Caption();
  Message("Cópia recuperada • use Salvar como para escolher um destino.");
 }
 void RestorePrevious(){
  if(path==null||!File.Exists(path+".asteria-anterior")){
   Message("Não há uma versão de salvamento anterior para este projeto.");return;
  }
  RecoverFile(path+".asteria-anterior");
 }
 bool HistoryShortcut(KeyEventArgs e){
  if(run!=null||bundle!=null||!e.Control)return false;
  bool z=e.KeyCode==Keys.Z,y=e.KeyCode==Keys.Y;
  if(!z&&!y)return false;
  var edit=inputs.FirstOrDefault(t=>t.Focused);
  if(edit!=null&&edit.Modified&&edit.CanUndo&&z&&!e.Shift){edit.Undo();return true;}
  Safe(()=>Jump(y||e.Shift?1:-1));return true;
 }
 void VerifyHistory(string dir){
  SetProject(Project.ClassicFixture(),null);
  int initial=pick.X;
  string testProject=Path.Combine(dir,"historico.ely");
  var a=p.Assets[0].Data;
  pick.X+=11;Changed();
  Expect(history.Count==2&&dirty&&history.CanUndo,"Histórico captura alteração");
  Expect(Object.ReferenceEquals(a,history.Current.Media[0]),"Histórico compartilha os bytes originais em vez de criar cópias por movimento");
  ManualSave(testProject);
  BeginBatch("Arraste de teste");
  for(int i=0;i<70;i++){pick.Y++;Changed();}
  EndBatch();
  int end=pick.Y;
  Expect(history.Count==3&&history.Current.Summary=="Arraste de teste","Um gesto com 70 mudanças ocupa uma entrada");
  SaveRecovery();recovery.Join();
  Expect(recovery.LastError==null&&File.Exists(recovery.Recent),"Rascunho gravado sem alterar o arquivo original");
  var restored=Project.Load(recovery.Recent);
  Expect(restored.Scenes[0].Items.Last().Y==end,"Rascunho inclui geometria e recursos");
  restored.Release();
  pick.X+=4;Changed();SaveRecovery();recovery.Join();
  Expect(File.Exists(recovery.Previous),"Duas gerações independentes de recuperação local");
  Jump(-1);Jump(-1);
  Expect(pick.X==initial+11&&pick.Y==end-70&&!dirty,"Desfazer até a versão salva limpa o indicador");
  Jump(1);Expect(pick.Y==end&&dirty,"Refazer repõe o estado do arraste");
  pick.Nome="Canoa";Changed();
  Expect(!history.CanRedo,"Mudança após desfazer elimina o ramo descartado");
  ManualSave(testProject);
  var old=Project.Load(testProject+".asteria-anterior");
  Expect(old.Scenes[0].Items.Last().Nome!="Canoa","Backup automático preserva o último salvamento válido");old.Release();
  var invalid=history.Current.Restore(false);
  invalid.Scenes[0].Width=0;
  bool rejected=false;
  try{invalid.Save(testProject);}catch(InvalidDataException){rejected=true;}
  var check=Project.Load(testProject);
  Expect(rejected&&check.Scenes[0].Items.Last().Nome=="Canoa","Falha de validação não destrói o destino");check.Release();
  var other=Project.Load(testProject);
  other.Scenes[0].Name="Outra sessão";
  other.Save(testProject);
  other.Release();
  pick.X++;Changed();
  bool conflict=false;
  try{ManualSave(testProject);}catch(IOException){conflict=true;}
  var concurrent=Project.Load(testProject);
  Expect(conflict&&dirty&&concurrent.Scenes[0].Name=="Outra sessão","Salvar detecta edição concorrente e conserva ambos os estados");
  concurrent.Release();
  ManualSave(Path.Combine(dir,"alternativa.ely"));
  Expect(!dirty,"Salvar como resolve o conflito sem modificar o original");
  string held=Path.Combine(dir,"travado.ely");p.Save(held);
  var lockError=false;
  using(var hold=new FileStream(held,FileMode.Open,FileAccess.Read,FileShare.None)){
   try{p.Save(held);}catch(IOException){lockError=true;}
  }
  Expect(lockError&&!Directory.GetFiles(dir,".asteria-*.tmp").Any(),"Arquivo bloqueado deixa o original intacto e remove temporário");
  var badXml=Path.Combine(dir,"invalido.ely");File.WriteAllText(badXml,"<!DOCTYPE Project [<!ENTITY a 'test'>]><Project/>");
  bool refused=false;
  try{Project.Load(badXml);}catch(InvalidOperationException){refused=true;}catch(XmlException){refused=true;}
  Expect(refused,"Leitor de projeto recusa DTD");
  for(int i=0;i<97;i++){pick.X++;Changed();}
  Expect(history.Count==80,"Histórico limitado por contagem e orçamento");
  SetProject(Project.ClassicFixture(),null);
 }
}





partial class Studio {
 void HistoryPanel(){
  EndDrag();FlushEdit();
  int destination=history.Position;
  using(var form=Config("Histórico de edições",470)){
   form.ClientSize=new Size(700,470);
   Title(form,"Etapas desta sessão",18,10,330).ForeColor=mint;
   var list=Put(form,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false},16,48,308,346);
   list.BackColor=ink;list.Font=new Font("Consolas",10);
   for(int i=0;i<history.Count;i++){
    var record=history.At(i);
    list.Items.Add((i==history.Position?"► ":"  ")+record.When.ToString("HH:mm:ss")+"  "+(history.IsSaved(i)?"✓ ":"  ")+record.Summary);
   }
   var preview=Put(form,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},342,48,341,205);preview.BackColor=ink;
   var detail=Put(form,new Label(),342,266,338,127);detail.ForeColor=dim;
   Title(form,"► atual     ✓ salvo   •   Alterar após voltar descarta as etapas futuras.",16,410,490).ForeColor=dim;
   var apply=Btn(form,"Voltar à etapa",533,412,150,()=>form.DialogResult=DialogResult.OK,true);
   form.AcceptButton=apply;
   list.SelectedIndexChanged+=(s,e)=>{
    int i=list.SelectedIndex;if(i<0)return;
    destination=i;apply.Enabled=false;
    if(preview.Image!=null){var old=preview.Image;preview.Image=null;old.Dispose();}
    Project snapshot=null;
    try{
     snapshot=history.At(i).Restore(true);
     var level=snapshot.Scenes[snapshot.Active];
     var bmp=new Bitmap(682,410);preview.Image=bmp;
     using(var g=Graphics.FromImage(bmp)){
      g.Clear(ink);
      var projection=new Projection(bmp.Size,new RectangleF(0,0,level.Width,level.Height),1,PointF.Empty,6,true);
      g.TranslateTransform(projection.HalfX,projection.HalfY);g.ScaleTransform(projection.K,projection.K);g.TranslateTransform(-projection.Cx,-projection.Cy);
      g.SetClip(projection.Clip);
      foreach(var obj in level.Items.OrderBy(o=>o.Camada)){
       var layer=level.Layer(obj.Camada);if(layer!=null&&!layer.Visible)continue;
       var art=snapshot.Assets[obj.Art];var frame=obj.CurrentFrame;
       if(frame!=null)art=snapshot.Assets.First(a=>a.ResourceId==frame.AssetId);
       var source=frame==null?new Rectangle(0,0,art.Image.Width,art.Image.Height):frame.Region(art.Image);
       var save=g.Save();g.TranslateTransform(obj.X,obj.Y);g.RotateTransform(obj.Grau);
       g.DrawImage(art.Image,new Rectangle(-obj.Largura/2,-obj.Altura/2,obj.Largura,obj.Altura),source,GraphicsUnit.Pixel);g.Restore(save);
      }
     }
     detail.Text=level.Name+"   •   "+level.Width+" × "+level.Height+"\n"+level.Items.Count+" objetos    •    "+level.Maps.Sum(m=>m.Cells.Count)+" blocos\n"+snapshot.Assets.Count+" recursos    •    "+snapshot.Sources.Count+" scripts\n\nMiniatura de sprites. Sem blocos ou execução de código.";
     apply.Enabled=i!=history.Position;
    }catch(Exception ex){detail.Text=ex.Message;}
    finally{if(snapshot!=null)snapshot.Release();}
   };
   list.DoubleClick+=(s,e)=>{if(apply.Enabled)apply.PerformClick();};
   list.SelectedIndex=destination;
   try{if(form.ShowDialog(this)==DialogResult.OK)Jump(destination-history.Position);}
   finally{if(preview.Image!=null)preview.Image.Dispose();}
  }
 }
 void VerifyTimeline(){
  SetProject(Project.Example(),null);
  int x=pick.X;
  for(int i=1;i<=92;i++){pick.X=x+i;Changed();}
  Expect(history.Count==80&&!history.IsSaved(history.Position),"Histórico limita retenção e reconhece versão salva removida");
  Jump(-70);Expect(pick.X==x+22&&history.CanRedo,"Voltar setenta etapas com uma única restauração");
  Jump(69);Expect(pick.X==x+91&&history.CanRedo,"Avançar sessenta e nove etapas sem descartar o ramo");
  pick.X=x+93;Changed();Expect(!history.CanRedo,"Nova edição cria ramo após salto");
  SetProject(Project.ClassicFixture(),null);
 }
}

