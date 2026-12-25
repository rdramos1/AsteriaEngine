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

partial class Studio {
 // Guard against concurrent saves from other windows.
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
  get{return testing?Path.Combine(evidenceDir,"recovery"):
   Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Asteria","Recovery");}
 }
 int SelectionIndex{get{return pick==null?-1:scene.Items.IndexOf(pick);}}
 void InitHistory(){
  if(bundle==null)ReadPreferences();
  lateEdit.Tick+=(s,e)=>{if(drag||rotating||origin!=null||freeStroke||stroking||groupOrigins!=null)return;lateEdit.Stop();settled=true;changeName=batch==0?null:changeName;FlushEdit();settled=false;};
  rescueTimer.Tick+=(s,e)=>SaveRecovery();
  if(!testing)rescueTimer.Start();
  FormClosed+=(s,e)=>{
   rescueTimer.Dispose();lateEdit.Dispose();
   if(recovery!=null)recovery.Discard();
  };
 }
 void NewDocument(){
  if(historyJump||bundle!=null)return;
  if(recovery!=null)recovery.Discard();
  recovery=new RecoverySession(RecoveryFolder);
  queued=null;lateEdit.Stop();
  diskVersion=VersionOf(path);
  history.Reset(p,SelectionIndex);unfinished=false;
  ShowHistory();
 }
 void SaveRecovery(){
  if(bundle!=null||run!=null||recovery==null)return;
  if(recovery.LastError!=null&&!recovery.Busy){
   Message(Ui.T("Recovery failed • ")+recovery.LastError);queued=null;
  }
  if(!dirty||queued==history.Current||history.Current==null)return;
  if(!testing&&!recovery.Rested)return;
  queued=history.Current;
  recovery.Queue(queued);
 }
 void ManualSave(string dest){
  FlushEdit();
  string full=Path.GetFullPath(dest);
  if(String.Equals(full,Application.ExecutablePath,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException(Ui.T("Select an .ely project file."));
  string backup=full+".asteria-anterior";
  bool sameFile=path!=null&&String.Equals(Path.GetFullPath(path),full,StringComparison.OrdinalIgnoreCase);
  Func<bool> check=sameFile?(Func<bool>)(()=>VersionOf(full)==diskVersion):null;
  if(gitBusy)throw new InvalidOperationException(BF("Git is still working on this project. Try again in a moment.","O Git ainda está mexendo neste projeto. Tente de novo daqui a pouco."));
  if(folder!=null&&sameFile){
   SyncFolder(true);Cursor=Cursors.WaitCursor;var clock=System.Diagnostics.Stopwatch.StartNew();
   folder.Progress=(n,all)=>{if(clock.ElapsedMilliseconds<400||testing)return;note.Text="    "+BF("Saving ","Salvando ")+n+" / "+all;note.Refresh();};
   try{folder.Save(p);}finally{folder.Progress=null;Cursor=Cursors.Default;}
   gitStale=true;
  }
  else{p.SaveAtomic(full,backup,check);folder=null;}
  diskVersion=VersionOf(full);
  path=full;RememberProject(full);dirty=false;history.Clean();queued=null;
  if(recovery!=null)recovery.Discard();
  Caption();ShowHistory();Message(Ui.T("Project saved to ")+full);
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
  if(!settled)drawing.Doubt=true;settled=false;lateEdit.Stop();Timed("step",()=>history.Record(p,SelectionIndex,changeName??(pick==null?Ui.T("Project"):Ui.T("Edit ")+pick.Name)));
  unfinished=false;dirty=history.Dirty;
  Timed("panels",ShowHistory);Caption();
 }
 // settled: the step only added, moved or removed objects, and the view already saw it.
 bool settled;readonly System.Windows.Forms.Timer lateEdit=new System.Windows.Forms.Timer{Interval=700};
 // Small settings that change many times in a row become one step when they rest.
 void TrackLater(){
  if(historyJump||run!=null||bundle!=null)return;
  if(unfinished&&!lateEdit.Enabled)return;
  unfinished=true;dirty=true;Caption();lateEdit.Stop();lateEdit.Start();if(testing)FlushEdit();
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
  bool wasGallery=brushOnly||BrushCardFocused,onlyBrushes=brushOnly;
  bool cardFocus=BrushCardFocused||addBrushCard.Focused;
  string cardId=activeBrush==null?null:activeBrush.Id;
  int cardIndex=presets.SelectedIndex;
  string armedId=armedObject==null?null:armedObject.Id;
  var restored=target.Restore(true,p,history.Current);
  var title=Math.Abs(direction)>1?Ui.T("Recovered state • ")+target.Summary:direction<0?Ui.T("Undone • ")+history.Current.Summary:Ui.T("Redone • ")+target.Summary;
  historyJump=true;
  try{
   SetProject(restored,path);
   history.Advance(direction);
   SelectItem(scene.Items.ElementAtOrDefault(target.Selection));
   if(wasGallery){
    int index=p.SceneBrushes.FindIndex(b=>b.Id==cardId);
    if(index>=0)Browse(false,p.SceneBrushes[index].Folder,false);
    ShowBrushes(onlyBrushes);
    if(index<0)index=Math.Max(0,Math.Min(cardIndex,p.SceneBrushes.Count-1));
    if(index<presets.Items.Count)presets.SelectedIndex=index;
    if(cardFocus)FocusBrushCard();
   }
   dirty=history.Dirty;queued=null;Caption();ShowHistory();
   if(!dirty&&recovery!=null)recovery.Discard();
   if(armedId!=null)ArmObject(p.Prefabs.Find(m=>m.Id==armedId));
   Message(title);
  }finally{historyJump=false;}
 }
 void Recover(){
  if(!Directory.Exists(RecoveryFolder)||Directory.GetFiles(RecoveryFolder,"*.ely").Length==0){
   Message(Ui.T("No local draft available."));return;
  }
  using(var d=new OpenFileDialog{Title=Ui.T("Recover as a new copy"),InitialDirectory=RecoveryFolder,Filter=Ui.T("Astéria drafts|*.ely")}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   RecoverFile(d.FileName);
  }
 }
 void RecoverFile(string file){
  var recovered=Project.Load(file);
  if(!Confirm()){recovered.Release();return;}
  SetProject(recovered,null);history.ForgetSaved();dirty=true;Caption();
  Message(Ui.T("Copy recovered • use Save As to choose a destination."));
 }
 void RestorePrevious(){
  if(path==null||!File.Exists(path+".asteria-anterior")){
   Message(Ui.T("No previous save exists for this project."));return;
  }
  RecoverFile(path+".asteria-anterior");
 }
 bool HistoryShortcut(KeyEventArgs e){
  if(run!=null||bundle!=null||!e.Control)return false;
  bool z=e.KeyCode==Keys.Z,y=e.KeyCode==Keys.Y;
  if(!z&&!y)return false;
  var edit=inputs.FirstOrDefault(t=>t.Focused);
  if(edit!=null&&edit.Modified&&edit.CanUndo&&z&&!e.Shift){edit.Undo();return true;}
  Safe(()=>Timed("undo",()=>Jump(y||e.Shift?1:-1)));return true;
 }
 void VerifyHistory(string dir){
  SetProject(Project.ClassicFixture(),null);
  int initial=pick.X;
  string testProject=Path.Combine(dir,"history.ely");
  var a=p.Assets[0].Data;
  pick.X+=11;Changed();
  Expect(history.Count==2&&dirty&&history.CanUndo,"History captures change");
  Expect(Object.ReferenceEquals(a,history.Current.Media[0]),"History shares original bytes across edits");
  ManualSave(testProject);
  BeginBatch("Test drag");
  for(int i=0;i<70;i++){pick.Y++;Changed();}
  EndBatch();
  int end=pick.Y;
  Expect(history.Count==3&&history.Current.Summary=="Test drag","One gesture with 70 changes takes one entry");
  SaveRecovery();recovery.Join();
  Expect(recovery.LastError==null&&File.Exists(recovery.Recent),"Draft saved without changing original");
  var restored=Project.Load(recovery.Recent);
  Expect(restored.Scenes[0].Items.Last().Y==end,"Draft contains geometry and assets");
  restored.Release();
  pick.X+=4;Changed();SaveRecovery();recovery.Join();
  Expect(File.Exists(recovery.Previous),"Two independent local recovery generations");
  Jump(-1);Jump(-1);
  Expect(pick.X==initial+11&&pick.Y==end-70&&!dirty,"Undo to saved version clears indicator");
  Jump(1);Expect(pick.Y==end&&dirty,"Redo restores drag state");
  pick.Name="Canoe";Changed();
  Expect(!history.CanRedo,"Edit after undo discards branch");
  ManualSave(testProject);
  var old=Project.Load(testProject+".asteria-anterior");
  Expect(old.Scenes[0].Items.Last().Name!="Canoe","Automatic backup preserves last valid save");old.Release();
  var invalid=history.Current.Restore(false);
  invalid.Scenes[0].Width=0;
  bool rejected=false;
  try{invalid.Save(testProject);}catch(InvalidDataException){rejected=true;}
  var check=Project.Load(testProject);
  Expect(rejected&&check.Scenes[0].Items.Last().Name=="Canoe","Validation failure preserves destination");check.Release();
  var other=Project.Load(testProject);
  other.Scenes[0].Name="Another session";
  other.Save(testProject);
  other.Release();
  pick.X++;Changed();
  bool conflict=false;
  try{ManualSave(testProject);}catch(IOException){conflict=true;}
  var concurrent=Project.Load(testProject);
  Expect(conflict&&dirty&&concurrent.Scenes[0].Name=="Another session","Save detects concurrent edits and preserves both states");
  concurrent.Release();
  ManualSave(Path.Combine(dir,"alternative.ely"));
  Expect(!dirty,"Save As resolves conflict without changing original");
  string held=Path.Combine(dir,"locked.ely");p.Save(held);
  var lockError=false;
  using(var hold=new FileStream(held,FileMode.Open,FileAccess.Read,FileShare.None)){
   try{p.Save(held);}catch(IOException){lockError=true;}
  }
  Expect(lockError&&!Directory.GetFiles(dir,".asteria-*.tmp").Any(),"Locked file remains intact and temporary file is removed");
  var badXml=Path.Combine(dir,"invalid.ely");File.WriteAllText(badXml,"<!DOCTYPE Project [<!ENTITY a 'test'>]><Project/>");
  bool refused=false;
  try{Project.Load(badXml);}catch(InvalidOperationException){refused=true;}catch(XmlException){refused=true;}
  Expect(refused,"Project reader rejects DTD");
  for(int i=0;i<97;i++){pick.X++;Changed();}
  Expect(history.Count==80,"History bounded by count and memory");
  SetProject(Project.ClassicFixture(),null);
 }
}





partial class Studio {
 void HistoryPanel(){
  EndDrag();FlushEdit();
  int destination=history.Position;
  using(var form=Config(Ui.T("Edit history"),470)){
   form.ClientSize=new Size(700,470);
   Title(form,Ui.T("Session steps"),18,10,330).ForeColor=mint;
   var list=Put(form,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false},16,48,308,346);
   list.BackColor=ink;list.Font=new Font("Consolas",10);
   for(int i=0;i<history.Count;i++){
    var record=history.At(i);
    list.Items.Add((i==history.Position?"► ":"  ")+record.When.ToString("HH:mm:ss")+"  "+(history.IsSaved(i)?"✓ ":"  ")+record.Summary);
   }
   var preview=Put(form,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},342,48,341,205);preview.BackColor=ink;
   var detail=Put(form,new Label(),342,266,338,127);detail.ForeColor=dim;
   Title(form,Ui.T("► current     ✓ saved   •   Editing after undo discards later steps."),16,410,490).ForeColor=dim;
   var apply=Btn(form,Ui.T("Go to step"),533,412,150,()=>form.DialogResult=DialogResult.OK,true);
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
      foreach(var obj in level.Items.OrderBy(o=>o.Layer)){
       var layer=level.Layer(obj.Layer);if(layer!=null&&!layer.Visible)continue;
       var art=snapshot.Assets[obj.Art];var frame=obj.CurrentFrame;
       if(frame!=null)art=snapshot.Assets.First(a=>a.ResourceId==frame.AssetId);
       var source=frame==null?new Rectangle(0,0,art.Image.Width,art.Image.Height):frame.Region(art.Image);
       var save=g.Save();g.TranslateTransform(obj.X,obj.Y);g.RotateTransform(obj.Rotation);
       g.DrawImage(art.Image,new Rectangle(-obj.Width/2,-obj.Height/2,obj.Width,obj.Height),source,GraphicsUnit.Pixel);g.Restore(save);
      }
     }
     detail.Text=level.Name+"   •   "+level.Width+" × "+level.Height+"\n"+level.Items.Count+Ui.T(" objects    •    ")+level.Maps.Sum(m=>m.Cells.Count)+Ui.T(" tiles\n")+snapshot.Assets.Count+Ui.T(" assets    •    ")+snapshot.Sources.Count+Ui.T(" scripts\n\nSprite preview only. No tiles or code execution.");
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
  Expect(history.Count==80&&!history.IsSaved(history.Position),"History detects eviction of saved version");
  Jump(-70);Expect(pick.X==x+22&&history.CanRedo,"Undo seventy steps with one restore");
  Jump(69);Expect(pick.X==x+91&&history.CanRedo,"Redo sixty-nine steps without discarding branch");
  pick.X=x+93;Changed();Expect(!history.CanRedo,"New edit branches after jump");
  SetProject(Project.ClassicFixture(),null);
 }
}
