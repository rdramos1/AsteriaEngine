using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Asteria;
partial class Studio {
 Canvas2D gameCanvas;
 void CanvasEvents(){
  view.MouseMove+=(s,e)=>{if(run!=null&&!paused)Safe(()=>gameCanvas.Hover(e.Location,view.ClientSize));};
  view.MouseDown+=(s,e)=>{if(run!=null&&!paused&&e.Button==MouseButtons.Left)Safe(()=>gameCanvas.Pointer(e.Location,view.ClientSize,true));};
  view.MouseUp+=(s,e)=>{if(run!=null&&!paused&&e.Button==MouseButtons.Left)Safe(()=>gameCanvas.Pointer(e.Location,view.ClientSize,false));};
  FormClosed+=(s,e)=>{if(gameCanvas!=null)gameCanvas.Dispose();};
 }
 void LegacyCanvas(){
  using(var draft=scene.Canvas.Copy())
  using(var d=Config(Ui.T("Game canvas"),460)){
   d.ClientSize=new Size(900,482);
   var title=Put(d,new TextBox{Text=draft.Name},12,402,214,25);
   var list=Put(d,new ListBox(),12,12,214,235);
   var panelView=Put(d,new Panel{BackColor=Color.FromArgb(26,28,42)},237,12,644,235);
   var gridView=Put(d,new PropertyGrid{HelpVisible=false,ToolbarVisible=false},237,255,644,211);
   var menu=Put(d,new TextBox{Text=draft.Menu},12,292,214,25);
   Put(d,new Label{Text=Ui.T("Initial menu")},12,262,214,25);
   menu.TextChanged+=(s,e)=>{draft.Menu=menu.Text;panelView.Invalidate();};
   panelView.Paint+=(s,e)=>draft.Draw(e.Graphics,panelView.ClientSize,p);
   list.SelectedIndexChanged+=(s,e)=>gridView.SelectedObject=list.SelectedItem;
   foreach(var widget in draft.Widgets)list.Items.Add(widget);
   if(list.Items.Count>0)list.SelectedIndex=Math.Max(0,scene.Canvas.Widgets.IndexOf(objects.SelectedItem as Widget));
   gridView.PropertyValueChanged+=(s,e)=>{if(list.SelectedIndex>=0)list.Items[list.SelectedIndex]=gridView.SelectedObject;panelView.Invalidate();};
   Btn(d,Ui.T("Add"),12,326,98,()=>{
    var w=new Widget{Name="Widget"+(draft.Widgets.Count+1),Menu=draft.Menu,Anchor=Anchor2D.Center};draft.Widgets.Add(w);list.Items.Add(w);list.SelectedItem=w;panelView.Invalidate();
   });
   Btn(d,Ui.T("Remove"),115,326,111,()=>{if(list.SelectedIndex>=0){var old=draft.Widgets[list.SelectedIndex];foreach(var child in draft.Widgets.Where(q=>q.ParentId==old.Id))child.ParentId=old.ParentId;draft.Widgets.RemoveAt(list.SelectedIndex);list.Items.RemoveAt(list.SelectedIndex);panelView.Invalidate();}});
   Btn(d,Ui.T("Import font…"),12,364,214,()=>{
    using(var f=new OpenFileDialog{Filter="TrueType|*.ttf"})if(f.ShowDialog(d)==DialogResult.OK){
     var bytes=File.ReadAllBytes(f.FileName);
     using(var probe=new System.Drawing.Text.PrivateFontCollection()){probe.AddFontFile(f.FileName);if(probe.Families.Length==0)throw new InvalidDataException("Invalid font.");}
     draft.Dispose();draft.FontData=bytes;panelView.Invalidate();
    }
   });
   Btn(d,Ui.T("Apply"),12,434,214,()=>{draft.Created=true;draft.Name=title.Text;scene.Canvas=draft.Copy();RefreshScene(pick);Changed();d.Close();},true);
   d.ShowDialog(this);
  }
 }
 void CheckCanvas(string dir){
  var project=Project.ClassicFixture();var ui=project.Scenes[0].Canvas;
  ui.Widgets.Add(new Widget{Anchor=Anchor2D.BottomRight,Text="",Menu="home",OpenMenu="play",Tint="#FF0000"});
  ui.Menu="home";int clicks=0;ui.Click+=w=>clicks++;
  var size=new Size(480,270);var point=new Point(465,260);
  using(var bmp=new Bitmap(480,270))using(var g=Graphics.FromImage(bmp)){
   ui.Draw(g,size,project);Expect(bmp.GetPixel(465,260).R==255&&bmp.GetPixel(12,12).A==0,"Anchored button at half resolution");
  }
  var file=Path.Combine(dir,"Canvas.ely");project.Save(file);
  ui.Pointer(point,size,true);ui.Pointer(point,size,false);ui.Pointer(point,size,false);
  Expect(clicks==1&&ui.Menu=="play","Canvas dispatches one click and changes menu");
  var copy=Project.Load(file);
  using(var game=new Game2D(copy)){game.Start();Expect(game.Canvas.Menu=="home"&&game.Canvas.Widgets.Count==1,"Canvas persists and isolates game state");}
  project.Release();copy.Release();
 }
}
