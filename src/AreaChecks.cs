using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 void VerifyArea(string dir){
  SetProject(Project.ClassicFixture(),null);
  var b=new SceneBrush{Name="Flowers",Area=true,Layer=8,Symbol="✿",Spacing=40};
  b.Variants.Add(new BrushVariant{ImageId=p.Assets[3].ResourceId,Name="Crystal",Width=22,Height=22});
  b.Variants.Add(new BrushVariant{ImageId=p.Assets[4].ResourceId,Name="Mine",Width=22,Height=22});
  p.SceneBrushes.Add(b);p.SceneBrushes.Add(new SceneBrush{Name="Single",Variants={new BrushVariant{ImageId=p.Assets[1].ResourceId,Name="Island"}}});
  ShowBrushes(true);SelectBrush(1);Expect(freeMode&&!AreaMode,"One-click free brush selection");
  SelectBrush(0);Expect(gallery.Controls.Count==2&&AreaMode&&amountControl.Value==3,"Area card arms default three-point brush");
  var pt=new Point(view.Width/2,view.Height/2);
  var down=new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0);
  var erase=new MouseEventArgs(MouseButtons.Right,1,pt.X,pt.Y,0);
  var hover=new MouseEventArgs(MouseButtons.None,0,pt.X,pt.Y,0);
  int count=scene.Items.Count;Changed();FlushEdit();MoveObject(view,hover);
  var plan=marks.ToArray();var center=areaCenter;
  Expect(plan.Length==3&&plan.All(m=>Separation(m.Position,center)<=b.Radius*b.Radius)&&plan.Select(m=>m.Position).Distinct().Count()==3,"Three distinct marks inside radius");
  Down(view,down);EndDrag();
  var placed=scene.Items.Skip(count).ToArray();
  Expect(placed.Length==3&&placed.Select((o,i)=>o.Layer==8&&plan[i].Position==new Point(o.X,o.Y)&&p.Assets[o.Art].ResourceId==plan[i].Variant.ImageId).All(v=>v),"Each placement matches the visible marker and selected variant");
  var protectedItem=placed[0].NewInstance();protectedItem.Layer=9;scene.Items.Add(protectedItem);
  var independent=placed[1].NewInstance();independent.PaintedBy="Other";scene.Items.Add(independent);Changed();
  Down(view,erase);EndDrag();
  Expect(scene.Items.Count==count+2&&scene.Items.Contains(protectedItem)&&scene.Items.Contains(independent),"Area eraser preserves other layers and brushes");
  var layer=new Layer2D{Number=8,Locked=true};scene.Layers.Add(layer);
  Down(view,down);EndDrag();Expect(scene.Items.Count==count+2,"Locked layer blocks paint");layer.Locked=false;
  radiusControl.Value=64;amountControl.Value=4;
  MoveObject(view,hover);Expect(marks.Count==4&&b.Radius==64,"Inline amount and radius controls update preview");
  var file=Path.Combine(dir,"Area.ely");p.Save(file);
  var copy=Project.Load(file);var restored=copy.SceneBrushes.First();
  Expect(restored.Amount==4&&restored.Radius==64&&restored.Area&&restored.Symbol=="✿","Area configuration and badge persist");copy.Release();
  FlushEdit();int before=scene.Items.Count;
  var end=Point.Round(Viewport().Screen(new PointF(center.X+125,center.Y)));
  Down(view,down);MoveObject(view,new MouseEventArgs(MouseButtons.Left,0,end.X,end.Y,0));EndDrag();
  Expect(scene.Items.Count==before+16,"Drag spacing produces four applications of four marks");
  Jump(-1);Expect(scene.Items.Count==before,"Single undo removes the whole area stroke");
  Jump(1);Expect(scene.Items.Count==before+16,"Redo restores complete area stroke");
  SetProject(Project.ClassicFixture(),null);
 }
}
