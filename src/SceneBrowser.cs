using System;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Asteria;
partial class Studio {
 readonly TextBox sceneSearch=new TextBox{BorderStyle=BorderStyle.FixedSingle};
 readonly CheckBox inView=new CheckBox();
 readonly HashSet<string> folded=new HashSet<string>();
 readonly HashSet<object> matches=new HashSet<object>();
 readonly HashSet<object> parentsInTree=new HashSet<object>();
 readonly Timer refreshVisible=new Timer{Interval=100};
 ContextMenuStrip createMenu;
 bool filtering;
 string BranchId(object row){
  var item=row as Item;if(item!=null)return "i:"+item.Id;
  var widget=row as Widget;return widget!=null?"w:"+widget.Id:"c:"+scene.SceneId;
 }
 void InitSceneBrowser(){
  var header=Put(left,new Panel(),5,2,86,34);
  var add=Btn(header,"+ "+Ui.T("Create"),0,0,84,()=>createMenu.Show(header,0,34));add.BackColor=panel;add.ForeColor=mint;
  add.Font=Face(9);
  createMenu=ExtraMenu();
  Command(createMenu,Ui.T("Sprite from library…"),()=>CreateVisual(false));
  Command(createMenu,Ui.T("Prefab from library…"),()=>CreateVisual(true));
  Command(createMenu,"Canvas",EditCanvas);
  foreach(WidgetKind kind in Enum.GetValues(typeof(WidgetKind))){
   var k=kind;Command(createMenu,"UI   /   "+Ui.T(k.ToString()),()=>NewWidget(k));
  }
  createMenu.Opening+=(s,e)=>{if(run!=null)e.Cancel=true;};
  Title(left,Ui.T("Search"),8,36,51).Font=Face(8.5f);
  Put(left,sceneSearch,60,42,84,24);sceneSearch.BackColor=ink;
  Put(left,inView,149,37,81,26);inView.Text=Ui.T("In view");inView.Font=Face(8.5f);
  sceneSearch.TextChanged+=delegate{if(!busy)RebuildTreeRows();};
  sceneSearch.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){sceneSearch.Clear();e.SuppressKeyPress=true;}};
  inView.CheckedChanged+=delegate{if(!busy)RebuildTreeRows();};
  objects.Disclose=(row,x)=>{
   if(x>=22||filtering||!parentsInTree.Contains(row))return false;
   string key=BranchId(row);if(!folded.Remove(key))folded.Add(key);
   RebuildTreeRows();return true;
  };
  refreshVisible.Tick+=delegate{refreshVisible.Stop();if(inView.Checked)RebuildTreeRows();};
  FormClosed+=delegate{refreshVisible.Dispose();};
  view.Resize+=delegate{ScheduleRows();};
 }
 void ScheduleRows(){if(inView.Checked&&!refreshVisible.Enabled)refreshVisible.Start();}
 void RebuildTreeRows(){
  if(p==null||run!=null||busy)return;
  var selected=layoutMode?((object)widget??scene.Canvas):pick;
  int scroll=objects.TopIndex;
  busy=true;
  try{
   UpdateHierarchy();
   if(selected!=null&&objects.Items.Contains(selected))objects.SelectedItem=selected;
   if(objects.Items.Count>0)objects.TopIndex=Math.Min(Math.Max(0,scroll),objects.Items.Count-1);
  }finally{busy=false;}
 }
 List<object> treeRows=new List<object>();
 void PopulateTree(){
  treeRows=new List<object>(scene.Items.Count+8);
  parentsInTree.Clear();matches.Clear();
  string q=sceneSearch.Text.Trim();filtering=inView.Checked||q!="";
  var clip=Viewport().Clip;
  if(filtering)foreach(var o in scene.Items){
   if((o.Name??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)<0)continue;
   if(inView.Checked){
    var layer=scene.Layer(o.Layer);if(!o.ActiveInHierarchy||o.Opacity<=0||layer!=null&&(!layer.Visible||layer.Opacity<=0))continue;
    double a=o.Rotation*Math.PI/180,c=Math.Abs(Math.Cos(a)),s=Math.Abs(Math.Sin(a));
    float w=(float)(o.Width*c+o.Height*s),h=(float)(o.Height*c+o.Width*s);
    if(!clip.IntersectsWith(new RectangleF(o.X-w/2,o.Y-h/2,w,h)))continue;
   }
   for(var i=o;i!=null&&matches.Add(i);i=i.Parent){}
  }
  var canvas=scene.Canvas;
  if(!inView.Checked&&(canvas.Created||canvas.Widgets.Count>0)){
   var ui=canvas.Widgets;
   var nodes=ui.ToLookup(w=>canvas.ParentOf(w));
   if(filtering)foreach(var w in ui)if((w.Name??"").IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0)
    for(var i=w;i!=null&&matches.Add(i);i=canvas.ParentOf(i))matches.Add(canvas);
   if(!filtering||matches.Contains(canvas)||"Canvas".IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0){
    treeRows.Add(canvas);if(ui.Count>0)parentsInTree.Add(canvas);
    Action<Widget> branch=null;
    branch=w=>{
     if(filtering&&!matches.Contains(w))return;
     treeRows.Add(w);if(nodes.Contains(w))parentsInTree.Add(w);
     if(filtering||!folded.Contains(BranchId(w)))foreach(var child in nodes[w])branch(child);
    };
    if(filtering||!folded.Contains(BranchId(canvas)))foreach(var rootWidget in nodes[null])branch(rootWidget);
   }
  }
  // Highest layer first, keeping the order of creation.
  var shelves=new SortedDictionary<int,List<Item>>();List<Item> shelf=null;int at=0;
  foreach(var o in scene.Items){if(o.Parent!=null)continue;if(shelf==null||o.Layer!=at){at=o.Layer;if(!shelves.TryGetValue(at,out shelf))shelves.Add(at,shelf=new List<Item>());}shelf.Add(o);}
  bool plain=!filtering&&children.Count==0;foreach(var list in shelves.Values.Reverse())if(plain)treeRows.AddRange(list);else foreach(var o in list)AddBranch(o);
  objects.SetRows(treeRows);treeRows=new List<object>();count.Text=objects.Items.Count.ToString();
 }
 void CreateVisual(bool prefab){
  var choices=p.Library().Where(o=>prefab?o is Prefab:o is Asset&&!((Asset)o).Audio).ToArray();
  if(choices.Length==0){Message(BF("No matching assets. Import an image or create a prefab.","Importe uma imagem ou crie um prefab."));return;}
  using(var d=Config(Ui.T(prefab?"Prefab from library…":"Sprite from library…"),128)){
   var box=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=480},12,14,340,28);
   box.Items.AddRange(choices.Select(o=>(Project.DirOf(o)+"/"+Project.FileNameOf(o)).TrimStart('/')).ToArray());
   box.SelectedIndex=Math.Max(0,Array.IndexOf(choices,Resource()));
   d.CancelButton=Btn(d,Ui.T("Cancel"),14,68,140,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Create"),186,68,168,()=>{ExitPaint();InsertAt(choices[box.SelectedIndex],InsertionPoint());d.Close();},true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
