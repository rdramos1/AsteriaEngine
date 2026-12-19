using System;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using System.IO;

partial class Studio {
 string InspectSnapshot(Item item){
  var report=new StringBuilder();
  if(item==null)return Ui.T("No objects in scene.");
  report.AppendLine(item.Name+"   /   "+item.Id);
  report.AppendLine(Ui.T("Position ")+item.X+", "+item.Y+Ui.T("    Rotation ")+item.Rotation+Ui.T("°    Layer ")+item.Layer);
  report.AppendLine(Ui.T("Size ")+item.Width+" × "+item.Height+" px");
  if(gameCamera!=null&&gameCamera.Target==item)report.AppendLine(Ui.T("Camera target"));
  var body=item.Body;
  report.AppendLine().AppendLine(Ui.T("PHYSICS"));
  report.AppendLine(body.Mode+"    "+(item.Collidable?(item.IsTrigger?Ui.T("Trigger"):Ui.T("Solid")):Ui.T("No contact"))+"    "+body.Shape);
  report.AppendFormat(CultureInfo.InvariantCulture,Ui.T("Velocity {0:0.##}, {1:0.##} px/s\r\n"),body.VelocityX,body.VelocityY);
  report.AppendLine(Ui.T("Grounded ")+(body.Grounded?Ui.T("yes"):Ui.T("no"))+"    Wall "+(body.HitWall?Ui.T("yes"):Ui.T("no")));
  foreach(var pair in priorHits){
   var k=pair.Key;if(k.A!=item&&k.B!=item)continue;
   var other=k.A==item?k.B:k.A;
   string name=other!=null?other.Name:k.Plane==null?Ui.T("Scene boundary"):k.Plane.Name+" ["+k.X+", "+k.Y+"]";
   report.AppendLine((k.Trigger?Ui.T("Trigger"):Ui.T("Contact"))+" • "+name);
  }
  if(item.Playing!=null)report.AppendLine().AppendLine(Ui.T("ANIMATION")).AppendLine(item.Playing.Name+"    "+(item.FrameIndex+1)+" / "+item.Playing.Frames.Count);
  report.AppendLine().AppendLine(Ui.T("C# COMPONENTS"));
  // Read primitive fields only. Do not invoke user properties or methods.
  foreach(var component in live.Where(c=>c.Self==item)){
   report.AppendLine(component.GetType().Name);
   foreach(var field in component.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly)){
    if(!Supported(field.FieldType)||field.Name.StartsWith("<"))continue;
    string value=Convert.ToString(field.GetValue(component),CultureInfo.InvariantCulture)??"";
    if(value.Length>160)value=value.Substring(0,160)+"…";
    report.AppendLine("   "+field.Name+" = "+value);
   }
  }
  foreach(var link in item.Components.Where(l=>l.Disabled)){
   var source=Lookup(link.Id);if(source!=null)report.AppendLine(source.Name+Ui.T(" • disabled"));
  }
  report.AppendLine().AppendLine(Ui.T("INPUT"));
  var pressed=p.Actions.Where(a=>input.Held(a.Name)).Select(a=>a.Name).ToArray();
  report.AppendLine(pressed.Length>0?string.Join(", ",pressed):Ui.T("No actions held"));
  return report.ToString();
 }
 void InspectRuntime(string capture=null){
  if(bundle!=null||run==null)return;
  bool old=paused;SetPause(true);
  try{
   using(var f=Config(Ui.T("Frame inspector ")+frameNumber,534)){
    f.ClientSize=new Size(848,534);f.KeyPreview=true;
    Title(f,Ui.T("Active objects"),16,10,196).ForeColor=mint;
    Title(f,Ui.T("Simulation state    /    read only"),268,10,545).ForeColor=mint;
    var list=Put(f,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false},16,45,236,414);
    list.BackColor=ink;list.ItemHeight=23;
    var data=Put(f,new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,WordWrap=false,ScrollBars=ScrollBars.Both},268,45,564,414);
    data.BackColor=ink;data.ForeColor=Color.FromArgb(217,235,255);data.Font=new Font("Consolas",10);
    foreach(var obj in run)list.Items.Add(obj);
    list.SelectedIndexChanged+=(s,e)=>data.Text=InspectSnapshot(list.SelectedItem as Item);
    if(run.Count>0)list.SelectedIndex=Math.Max(0,run.FindIndex(o=>pick!=null&&pick.Id==o.Id));
    else data.Text=InspectSnapshot(null);
    Title(f,"Score "+score+Ui.T("    •    Progress ")+completed+" / "+total+"    •    "+physicsContacts+Ui.T(" contacts"),16,481,605).ForeColor=dim;
    var close=Btn(f,Ui.T("Close    Esc"),674,479,158,()=>f.Close(),true);f.CancelButton=close;
    if(testing&&capture!=null){
     f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();
     using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save(capture);}
     f.Close();
    }else f.ShowDialog(this);
   }
  }finally{ClearControls();SetPause(old);}
 }
 bool DebugBinding(Keys key,Keys function){
  if(key==(Keys.Control|function))return true;
  return key==function&&!p.Actions.Any(a=>a.Primary==(int)function||a.Alternate==(int)function);
 }
 void VerifyRuntimeView(string dir){
  SetProject(Project.Example(),null);SelectCrystal();EnterScene(scene);
  var gem=run.First(o=>o.Id==pick.Id);
  var actual=InspectSnapshot(gem);
  Expect(actual.Contains("SoundEnabled = True")&&actual.Contains("collected = False")&&actual.Contains(Ui.T("Trigger")),"Inspection reads crystal fields and geometry without modifying script");
  InspectRuntime(Path.Combine(dir,"inspection.png"));
  Expect(!paused&&!mixer.Paused,"Closing inspector resumes play");
  SetPause(true);InspectRuntime(Path.Combine(dir,"inspection-paused.png"));
  Expect(paused&&mixer.Paused,"Inspector preserves existing pause");
  p.Actions[0].Primary=(int)Keys.F9;
  Expect(!DebugBinding(Keys.F9,Keys.F9)&&DebugBinding(Keys.Control|Keys.F9,Keys.F9),"Console shortcut preserves legacy F9 binding");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}

