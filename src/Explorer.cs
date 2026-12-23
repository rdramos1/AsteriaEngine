using System;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using Asteria;

partial class Studio {
 void ExplorerActions(){
  var menu=new ContextMenuStrip();
  objects.ContextMenuStrip=menu;
  objects.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right)objects.SelectedIndex=objects.IndexFromPoint(e.Location);};
  objects.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.F2){e.Handled=true;Safe(EditSprite);}};
  Command(menu,Ui.T("Save as object…"),()=>SaveHierarchyObject(objects.SelectedItem as Item),"",()=>objects.SelectedItem is Item&&run==null&&bundle==null);
  Command(menu,BF("Show in Objects panel","Mostrar na aba Objetos"),()=>RevealObject(Linked),"",()=>Linked!=null&&run==null);
  Command(menu,BF("Select all with this ID","Selecionar todos com este ID"),()=>SelectSameId(pick.PrefabId),"",()=>Linked!=null&&run==null);
  Command(menu,Ui.T("Rename or replace sprite…"),EditSprite,"F2",()=>pick!=null&&run==null);
  Command(menu,Ui.T("Create or edit canvas…"),EditCanvas,"",()=>run==null);
  Command(menu,Ui.T("Hierarchy and groups"),EditHierarchy,"",()=>pick!=null&&run==null);
  menus.Add(menu);
  selection.Cursor=Cursors.Hand;
  selection.Click+=(s,e)=>ParentFolder();
  assetFilter.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)assetFilter.Clear();};
 }
 void EditSprite(){
  if(pick==null||run!=null)return;
  using(var d=Config(Ui.T("Rename or replace sprite…"),340)){
   var name=Put(d,new TextBox{Text=pick.Name},14,14,338,26);
   var art=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},14,56,338,28);
   var previewBox=Put(d,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom},14,98,338,170);
   foreach(var a in p.Assets.Where(a=>!a.Audio))art.Items.Add(a);
   art.SelectedIndexChanged+=(s,e)=>previewBox.Image=((Asset)art.SelectedItem).Image;
   art.SelectedItem=p.Assets[pick.Art];
   Btn(d,Ui.T("Apply"),196,284,156,()=>{ReplaceArt(name.Text,(Asset)art.SelectedItem);d.Close();},true);
   d.ShowDialog(this);
  }
 }
 void ReplaceArt(string name,Asset asset){
  if(string.IsNullOrWhiteSpace(name)||asset==null||asset.Audio||!p.Assets.Contains(asset))return;
  pick.Name=name.Trim();pick.Art=p.Assets.IndexOf(asset);RefreshScene(pick);Changed();
 }
 void AddHierarchy(){PopulateTree();}
 void AddBranch(Item obj){
  if(filtering&&!matches.Contains(obj))return;
  treeRows.Add(obj);if(children.ContainsKey(obj))parentsInTree.Add(obj);
  if(!filtering&&folded.Contains(BranchId(obj)))return;
  if(children.ContainsKey(obj))foreach(var child in children[obj])AddBranch(child);
 }
 System.Collections.Generic.Dictionary<Item,Item[]> children;
 void UpdateHierarchy(){
  children=scene.Items.Where(o=>o.Parent!=null).GroupBy(o=>o.Parent).ToDictionary(g=>g.Key,g=>g.ToArray());
  AddHierarchy();
 }
 void CheckExplorer(string dir){
  SetProject(Project.ClassicFixture(),null);
  var id=pick.Id;var old=pick.Art;
  ReplaceArt("Renamed",p.Assets[3]);FlushEdit();Jump(-1);
  Expect(pick!=null&&pick.Id==id&&pick.Art==old,"Hierarchy art replacement undo");
  Jump(1);Expect(pick.Art==3&&pick.Name=="Renamed","Hierarchy rename and sprite redo");
  scene.Canvas.Created=true;scene.Canvas.Name="Menu UI";scene.Canvas.Widgets.Add(new Widget{Name="Play"});
  RefreshScene(pick);Expect(objects.Items[0]==scene.Canvas&&objects.Items[1] is Widget,"Explicit canvas and child widget in hierarchy");
  var file=System.IO.Path.Combine(dir,"EditorUI.ely");p.Save(file);
  var other=Project.Load(file);Expect(other.Scenes[0].Canvas.Name=="Menu UI"&&other.Scenes[0].Items.Last().Art==3,"Canvas and sprite replacement persist");other.Release();
  SetProject(Project.ClassicFixture(),null);
 }
}
