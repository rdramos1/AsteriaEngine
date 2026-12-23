using System;
using System.Linq;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
class BrushActionChecks{
 [STAThread] static void Main(){Studio.TestBrushActions();}
}
partial class Studio{
 Action<Form> dialogCheck;
 Exception dialogFailure;
 partial void PrepareTestDialog(Form dialog){
  dialog.ShowInTaskbar=false;dialog.Opacity=0;
  dialog.Shown+=delegate{
   dialog.BeginInvoke(new Action(()=>{
    try{dialogCheck(dialog);}catch(Exception ex){dialogFailure=ex;}
    finally{if(!dialog.IsDisposed&&dialog.Visible)dialog.Close();}
   }));
  };
 }
 void DialogResultCheck(){if(dialogFailure!=null)throw dialogFailure;}
 static void ClickButton(Form d,string text){d.Controls.OfType<Button>().Single(b=>b.Text==Ui.T(text)).PerformClick();}
 static void OpenMenuForTest(Control target,ContextMenuStrip menu){
  System.ComponentModel.CancelEventHandler last=(s,e)=>e.Cancel=true;
  menu.Opening+=last;try{menu.Show(target,Point.Empty);}finally{menu.Opening-=last;}
 }
 internal static void TestBrushActions(){
  Application.EnableVisualStyles();testing=true;
  evidenceDir=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"language.txt"));
  using(var f=new Studio())f.TestCardFlow();
  Console.WriteLine(File.ReadAllText(Path.Combine(evidenceDir,"tests.log")));
 }
 void TestCardFlow(){
  dialogCheck=d=>{
   Expect(!Visible&&d.Text.Contains("Project hub"),"Startup hub is first");
   d.Controls.OfType<Panel>().SelectMany(rail=>rail.Controls.OfType<Button>()).Single(btn=>btn.Text=="Continue to editor").PerformClick();
  };
  bool enter=StartHub();DialogResultCheck();Expect(enter&&!Visible,"Continue leaves hub ready for editor");
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Size=new Size(1366,768);Arrange();
  var fixture=Project.ClassicFixture();
  fixture.SceneBrushes.Add(new SceneBrush{Name="Tree",Folder="Meadow/Trees"});
  fixture.SceneBrushes.Add(new SceneBrush{Name="Tree"});
  SetProject(fixture,null);ShowBrushes(true);
  Expect(BrushPaths().Length==3&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==1&&brushPaths.Text=="Brushes / Root","Implicit folders and legacy root");
  Browse(true,"Meadow",true);Browse(true,"Meadow/Trees",true);
  Expect(brushPath=="Meadow/Trees"&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==1,"Navigate to nested folder");
  ChangeBrushFolder(null,"Meadow/Trees/Empty");
  Expect(gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==0&&brushPath.EndsWith("/Empty"),"Empty subfolder");
  ChangeBrushFolder("Meadow","Forest");
  Expect(p.SceneBrushes[0].Folder=="Forest/Trees"&&BrushPaths().Contains("Forest/Trees/Empty"),"Subtree rename");
  string id=p.SceneBrushes[1].Id;
  ChangeBrushFolder(null,"Forest/Trees",p.SceneBrushes[1]);
  Expect(gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==2&&activeBrush.Id==id,"Move by identity");
  Jump(-1);Expect(p.SceneBrushes[1].Folder==""&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==1,"Undo folder move");
  Jump(1);Expect(p.SceneBrushes[1].Folder=="Forest/Trees"&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==2,"Redo folder move");
  ChangeBrushFolder("Forest/Trees","Trees");
  string manifest=Path.Combine(evidenceDir,"TestFolders","TestFolders.ely");
  Directory.CreateDirectory(Path.GetDirectoryName(manifest));
  FolderProject.Create(manifest,p);OpenArgument(manifest);
  Expect(BrushPaths().Contains("Trees/Empty")&&p.SceneBrushes.All(entry=>entry.Folder=="Trees")&&p.SceneBrushes[1].Id==id,"Folder project reload");
  var data=Project.ClassicFixture();var image=data.Assets[1];
  var one=new SceneBrush{Name="Maple Tree",Area=true};one.AddSheet(image,2,1);
  var two=one.Duplicate();two.Grid=true;two.Area=false;two.Layer=81;
  data.SceneBrushes.Add(one);data.SceneBrushes.Add(two);
  var level=data.Scenes[0];var stamp=one.Variants[1].Create(data,one,230,150);level.Items.Add(stamp);
  var plane=new TilePlane{Number=81,Size=32,Name="Map"};plane.Set(1,2,two.Variants[0].Cell());level.Maps.Add(plane);
  SetProject(data,null);int count=scene.Items.Count,assets=p.Assets.Count;
  ShowBrushes(true);OpenMenuForTest(gallery.Controls[1],cardMenu);
  Expect(menuBrush==two&&activeBrush==two&&!Painting&&cardMenu.Items[0].Text=="Edit","Context targets exact card without painting");
  cardMenu.Items[0].PerformClick();Expect(brushInspector.Visible&&brushSettings.SelectedObject==two,"Edit correct brush");
  OpenMenuForTest(gallery.Controls[1],cardMenu);cardMenu.Items[2].PerformClick();
  var copy=activeBrush;
  Expect(copy.Id!=two.Id&&copy.Variants.Count==2&&copy.Variants[0]!=two.Variants[0]&&copy.Variants[0].ImageId==image.ResourceId,"Independent copy with shared image");
  copy.Variants[0].Weight=15;Changed();Expect(two.Variants[0].Weight!=15,"Copy has independent values");
  dialogCheck=d=>{d.Controls.OfType<TextBox>().Single().Text="Birch";ClickButton(d,"Apply");};
  OpenMenuForTest(gallery.Controls[2],cardMenu);cardMenu.Items[1].PerformClick();DialogResultCheck();
  Expect(copy.Name=="Birch"&&two.Name=="Maple Tree","Rename applies only to target");
  OpenMenuForTest(gallery.Controls[1],cardMenu);cardMenu.Items[4].PerformClick();
  Expect(!p.SceneBrushes.Contains(two)&&p.SceneBrushes.Contains(one)&&p.SceneBrushes.Contains(copy)&&plane.Get(1,2)!=null&&scene.Items.Count==count&&assets==p.Assets.Count,"Delete second same-name brush preserves paintings, tile and assets");
  Jump(-1);Expect(cards.Visible&&brushOnly&&p.SceneBrushes[1].Id==two.Id&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==3,"Undo restores gallery and exact ID");
  Jump(1);Expect(gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==2&&p.SceneBrushes[1].Id==copy.Id,"Redo removes only target");
  ActivateCard(gallery.Controls[0]);
  radiusControl.Focus();Expect(!Shortcut(new KeyEventArgs(Keys.Delete))&&scene.Items.Count==count&&p.SceneBrushes.Count==2,"Delete ignored in input");
  ActivateCard(gallery.Controls[0]);Expect(freeMode&&gallery.ContainsFocus,"Active paint with card focus");
  Expect(Shortcut(new KeyEventArgs(Keys.Delete))&&!freeMode&&p.SceneBrushes.Count==1&&scene.Items.Any(o=>o.Id==stamp.Id),"Delete stops paint without deleting sprite");
  ActivateCard(gallery.Controls[0]);Expect(Painting,"Grid brush armed");
  Expect(Shortcut(new KeyEventArgs(Keys.Delete))&&!Painting&&gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==0&&addBrushCard.Focused&&!editBrush.Enabled,"Last brush leaves plus focused");
  Expect(!Shortcut(new KeyEventArgs(Keys.Delete))&&scene.Items.Count==count,"Plus cannot delete scene selection");
  Jump(-1);Expect(gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==1&&activeBrush.Id==copy.Id,"Undo last card deletion");
  Jump(1);Expect(gallery.Controls.Cast<Control>().Count(cardItem=>cardItem.Tag is SceneBrush)==0&&addBrushCard.Focused,"Redo last deletion returns focus to plus");
  string file=Path.Combine(evidenceDir,"gallery copy.ely");p.Save(file);OpenArgument(file);
  Expect(p.SceneBrushes.Count==0&&scene.Maps.Any(m=>m.Number==81&&m.Get(1,2)!=null)&&scene.Items.Any(o=>o.Id==stamp.Id),"Direct project open retains painted data without brushes");
  ChangeLanguage(true);ShowBrushes(true);
  Expect(brushPaths.Text=="Pastas / Raiz"&&addBrushCard.Text=="+ Pincel"&&cardMenu.Items[5].Text=="Mover para pasta…","Live Portuguese brush folder controls");ShowBrushes(false);
  var a=p.Assets[0];var b=p.Assets[1];Browse(false,b.Folder,true);
  PressFile(a,Keys.None,false,false);PressFile(b,Keys.Control,false,false);PressFile(a,Keys.None,true,false);
  OpenMenuForTest(tree,tree.ContextMenuStrip);
  Expect(selectedFiles.Count==2&&menuImage==a&&imageCreate.Text=="Criar pincel…"&&cardMenu.Items[4].Text=="Excluir","Portuguese menu and multiselect");
  var thumb=cards.Controls.Cast<Control>().First(t=>t.Tag==b);
  PressFile(b,Keys.None,true,true);OpenMenuForTest(thumb,tree.ContextMenuStrip);
  Expect(menuImage==b&&selectedFiles.Count==2,"Right-click thumbnail targets clicked image and preserves selection");
  dialogCheck=d=>{
   Expect(d.Controls.OfType<ComboBox>().Any(box=>box.SelectedItem==b),"Image selected in brush dialog");
   d.Controls.OfType<NumericUpDown>().Single(n=>n.Left==100).Value=5;ClickButton(d,"Apply");
  };
  imageCreate.PerformClick();DialogResultCheck();
  Expect(activeBrush.Area&&activeBrush.Variants.Count==5&&activeBrush.Variants.All(v=>v.ImageId==b.ResourceId)&&cards.Visible&&brushOnly,"Create area brush from 5 x 1 sheet");
  ShowBrushes(false);PrepareImages(a);
  dialogCheck=d=>{d.Controls.OfType<NumericUpDown>().Single(n=>n.Left==270).Value=2;ClickButton(d,"Apply");};
  imageVariant.DropDownItems[0].PerformClick();DialogResultCheck();
  Expect(activeBrush.Variants.Count==7&&activeBrush.Variants.Last().ImageId==a.ResourceId,"Append two vertical variants from other image");
  p.Save(file);OpenArgument(file);
  Expect(p.SceneBrushes.Single().Variants.Count==7,"Reopen sheet and variants");
  ShowBrushes(false);PrepareImages(p.Assets[1]);imageInsert.PerformClick();
  Expect(scene.Items.Count==count+1&&pick.Art==1,"Insert clicked image");
  PrepareImages(p.Assets[0]);imageReplace.PerformClick();Expect(pick.Art==0,"Replace selected image");
  Jump(-1);Expect(pick.Art==1,"Undo replacement");Jump(-1);Expect(scene.Items.Count==count,"Undo insertion");
  PrepareImages(new Source());Expect(!imageCreate.Available&&!imageReplace.Available,"No image actions on scripts");
  ShowBrushes(true);var source=activeBrush;
  ChangeCard(source,"Duplicate");var second=activeBrush;ChangeCard(second,"Rename…",source.Name);
  ShowBrushes(false);PrepareImages(p.Assets[1]);
  dialogCheck=d=>ClickButton(d,"Apply");
  imageVariant.DropDownItems[1].PerformClick();DialogResultCheck();
  Expect(source.Variants.Count==7&&second.Variants.Count==8&&activeBrush==second,"Single image variant goes to second identically named brush");
  Jump(-1);Expect(p.SceneBrushes.All(brush=>brush.Variants.Count==7),"Undo variant in one step");
  Jump(1);Expect(p.SceneBrushes[1].Variants.Count==8,"Redo exact variant");
  ChangeLanguage(false);Expect(imageCreate.Text=="Create brush…"&&cardMenu.Items[2].Text=="Duplicate","English restored");
  ShowBrushes(true);SelectBrush(0);OpenBrushEditor(true);
  dialogCheck=d=>{
   var pad=d.Controls.OfType<Surface>().Single();
   Action<int,int,int,int> stroke=(x,y,u,v)=>{
    foreach(string method in new[]{"OnMouseDown","OnMouseMove","OnMouseUp"}){
     var ev=new MouseEventArgs(MouseButtons.Left,1,method=="OnMouseDown"?x:u,method=="OnMouseDown"?y:v,0);
     typeof(Control).GetMethod(method,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(pad,new object[]{ev});
    }
   };
   stroke(211,183,211,223);
   ClickButton(d,"Hitbox");stroke(191,154,234,192);
   ClickButton(d,"Occupancy");stroke(211,223,255,223);
   ClickButton(d,"Apply");
  };
  PlacementDialog();DialogResultCheck();
  Expect(activeVariant.Pivot==BrushPivot.Custom&&activeVariant.Solid&&activeVariant.BoxWidth>0&&activeVariant.OccupancyRadius>0,"Visual pivot, hitbox and occupancy tools respond independently to drag");
  Jump(-1);Expect(activeVariant.Pivot==BrushPivot.Legacy&&!activeVariant.Solid,"Undo one placement dialog");
  CheckBrushes(evidenceDir);VerifyArea(evidenceDir);CheckDense(evidenceDir);
  dirty=false;
 }
}
