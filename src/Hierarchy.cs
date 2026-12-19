using System;
using System.Linq;
using System.Windows.Forms;
partial class Studio {
 void EditHierarchy(){
  if(pick==null)return;
  using(var d=Config(Ui.T("Hierarchy and groups"),370)){
   Put(d,new Label{Text=Ui.T("Parent")},14,16,120,26);
   var parent=Put(d,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},130,14,215,28);
   parent.Items.Add(Ui.T("Root"));
   foreach(var o in scene.Items)if(o!=pick&&!o.DescendsFrom(pick))parent.Items.Add(o);
   parent.SelectedIndex=pick.Parent==null?0:parent.Items.IndexOf(pick.Parent);
   Put(d,new Label{Text="Tag"},14,54,110,26);
   var tag=Put(d,new TextBox{Text=pick.Tag},130,52,215,28);
   Put(d,new Label{Text=Ui.T("Groups")},14,94,110,26);
   var groups=Put(d,new TextBox{Text=pick.Groups},130,92,215,28);
   var active=Put(d,new CheckBox{Text=Ui.T("Enabled"),Checked=pick.Enabled},14,130,315,30);
   Put(d,new Label{Text=Ui.T("Local position and rotation")},14,170,325,28);
   var coords=new[]{pick.LocalX,pick.LocalY,pick.LocalRotation}.Select((v,i)=>Put(d,new NumericUpDown{Minimum=-1000000,Maximum=1000000,Value=v},14+i*114,204,105,26)).ToArray();
   parent.SelectedIndexChanged+=(s,e)=>{
    var copy=pick.Copy();copy.SetParent(parent.SelectedItem as Item);
    coords[0].Value=copy.LocalX;coords[1].Value=copy.LocalY;coords[2].Value=copy.LocalRotation;
   };
   Put(d,new Label{Text=Ui.T("World")+"   "+pick.X+", "+pick.Y+"   "+pick.Rotation+"°"},14,248,335,28);
   Btn(d,Ui.T("Apply"),190,310,155,()=>{
    pick.SetParent(parent.SelectedItem as Item);pick.Tag=tag.Text;pick.Groups=groups.Text;pick.Enabled=active.Checked;
    pick.LocalX=(int)coords[0].Value;pick.LocalY=(int)coords[1].Value;pick.LocalRotation=(int)coords[2].Value;
    RefreshScene(pick);Changed();d.Close();
   },true);
   d.ShowDialog(this);
  }
 }
 void CheckHierarchy(){
  var a=new Item{X=10,Y=20};var b=new Item{X=30,Y=20,Groups="UI, team"};
  b.SetParent(a);a.Rotation=90;a.X=15;
  Expect(b.X==15&&b.Y==40&&b.LocalX==20&&b.Rotation==90&&b.InGroup("team"),"Local rotation, translation and groups");
  bool refused=false;try{a.SetParent(b);}catch(InvalidOperationException){refused=true;}
  a.Enabled=false;Expect(refused&&!b.ActiveInHierarchy,"Cycle rejected and parent activation inherited");
  var clone=new[]{a.Copy(),b.Copy()};Item.BindHierarchy(clone);clone[0].Y+=3;
  Expect(clone[1].Y==43&&b.Y==40,"Runtime hierarchy isolated from original");
 }
}
