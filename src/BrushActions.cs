using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 partial void PrepareTestDialog(Form dialog);
 Button addBrushCard;
 ContextMenuStrip cardMenu;
 SceneBrush menuBrush;
 void ActivateCard(Control card){
  var b=card.Tag as SceneBrush;
  if(run!=null||!p.SceneBrushes.Contains(b))return;
  selectedFiles.Clear();RefreshSelection();SelectBrush(p.SceneBrushes.IndexOf(b));
  card.Focus();
 }
 void FocusBrushCard(){
  var card=gallery.Controls.Cast<Control>().FirstOrDefault(c=>c.Tag==activeBrush);
  if(card==null){addBrushCard.Focus();return;}
  gallery.ScrollControlIntoView(card);card.Focus();
 }
 bool TargetCard(Control card){
  var b=card==null?null:card.Tag as SceneBrush;
  if(run!=null||card==null||card.Parent!=gallery||b==null||!p.SceneBrushes.Contains(b))return false;
  // Selecting a menu target must not arm a grid brush or allocate a tile plane.
  ExitPaint();brushInspector.Visible=false;
  presets.SelectedIndex=p.SceneBrushes.IndexOf(b);
  selectedFiles.Clear();RefreshSelection();menuBrush=b;card.Focus();return activeBrush==b;
 }
 void InitCardMenu(){
  cardMenu=ExtraMenu();
  Command(cardMenu,Ui.T("Edit"),()=>{if(activeBrush==menuBrush)OpenBrushEditor(false);});
  Command(cardMenu,Ui.T("Rename…"),()=>RenameCard(menuBrush));
  Command(cardMenu,Ui.T("Duplicate"),()=>ChangeCard(menuBrush,"Duplicate"));
  cardMenu.Items.Add(new ToolStripSeparator());
  Command(cardMenu,Ui.T("Delete"),()=>ChangeCard(menuBrush,"Delete"),"Delete");
  Command(cardMenu,BF("Move to folder…","Mover para pasta…"),()=>ChooseBrushDestination(menuBrush));
  cardMenu.Opening+=(s,e)=>{if(!TargetCard(cardMenu.SourceControl))e.Cancel=true;};
 }
 bool CardDelete(){
  if(run!=null||!gallery.ContainsFocus||activeBrush==null)return false;
  if(!gallery.Controls.Cast<Control>().Any(card=>card.Focused&&card.Tag==activeBrush))return false;
  Safe(()=>ChangeCard(activeBrush,"Delete"));return true;
 }
 void RenameCard(SceneBrush b){
  if(run!=null||b==null||!p.SceneBrushes.Contains(b))return;
  using(var d=Config(Ui.T("Rename brush"),124)){
   var field=Put(d,new TextBox{Text=b.Name},14,16,340,28);
   var cancel=Btn(d,Ui.T("Cancel"),14,68,140,d.Close);
   var ok=Btn(d,Ui.T("Apply"),186,68,168,()=>{
    if(String.IsNullOrWhiteSpace(field.Text))return;
    ChangeCard(b,"Rename…",field.Text.Trim());d.Close();
   },true);
   d.AcceptButton=ok;d.CancelButton=cancel;
   field.TextChanged+=delegate{ok.Enabled=!String.IsNullOrWhiteSpace(field.Text);};
   d.Shown+=delegate{field.Focus();field.SelectAll();};PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
 void ChangeCard(SceneBrush b,string action,string name=null){
  if(run!=null||b==null)return;
  int index=p.SceneBrushes.IndexOf(b);if(index<0)return;
  ExitPaint();brushInspector.Visible=false;FlushEdit();
  BeginBatch(Ui.T(action));
  try{
   if(action=="Delete")p.SceneBrushes.RemoveAt(index);
   else if(action=="Duplicate"){
    var copy=b.Duplicate();copy.Name=Ui.T("Copy of")+" "+b.Name;
    p.SceneBrushes.Insert(++index,copy);
   }else if(action=="Rename…"&&!String.IsNullOrWhiteSpace(name))b.Name=name;
   else return;
   FillBrushes(index,0);Changed();
  }finally{EndBatch();}
  menuBrush=null;FocusBrushCard();
 }

 Asset menuImage;
 ToolStripMenuItem imageCreate,imageVariant,imageInsert,imageReplace;
 void ImageActions(ContextMenuStrip local){
  imageCreate=Command(local,BF("Create object with this image…","Criar objeto com esta imagem…"),()=>{if(CurrentImage())NewObjectDialog("",menuImage);});
  imageVariant=Command(local,BF("Add to object","Adicionar ao objeto"),()=>{});
  imageInsert=Command(local,Ui.T("Insert into scene"),()=>{if(CurrentImage())InsertAt(menuImage,new Point(W/2,H/2));});
  imageReplace=Command(local,Ui.T("Replace selected sprite"),ReplaceFromLibrary);
  var open=Command(local,Ui.T("Open / insert"),Insert);
  local.Opening+=delegate{
   var source=local.SourceControl;
   var target=source==tree||source==null?Resource():source.Tag;
   PrepareImages(target);open.Available=!CurrentImage()&&!(target is Prefab);
  };
 }
 bool CurrentImage(){return run==null&&menuImage!=null&&!menuImage.Audio&&p.Assets.Contains(menuImage);}
 void PrepareImages(object target){
  menuImage=target as Asset;
  bool valid=CurrentImage();
  imageCreate.Available=imageInsert.Available=imageVariant.Available=imageReplace.Available=valid;
  imageReplace.Enabled=valid&&CanMoveSelection()&&groupItems.Count==1;
  while(imageVariant.DropDownItems.Count>0)imageVariant.DropDownItems[0].Dispose();
  if(!valid)return;
  imageVariant.Enabled=p.Prefabs.Count>0;
  var image=menuImage;
  foreach(var entry in p.Prefabs.OrderBy(m=>m.Name).Take(40)){
   var model=entry;
   var choice=new ToolStripMenuItem(JoinBrushPath(model.Folder??"",model.Name).Replace("&","&&"));
   choice.Click+=delegate{if(run==null&&p.Assets.Contains(image)&&p.Prefabs.Contains(model))Safe(()=>DropIntoObject(model,new object[]{image}));};
   imageVariant.DropDownItems.Add(choice);
  }
 }
 void ReplaceFromLibrary(){
  if(!CurrentImage()||!CanMoveSelection()||groupItems.Count!=1)return;
  pick.StopAnimation();pick.DefaultClip="";
  pick.Art=p.Assets.IndexOf(menuImage);RefreshScene(pick);Changed();
 }
}
