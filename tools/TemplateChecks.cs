using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
class TemplateChecks{
 [STAThread]static int Main(){try{Studio.TemplateTest();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}
partial class Studio{
 Action<Form> exercise; Exception error;
 partial void PrepareTestDialog(Form d){
  d.Opacity=0;d.ShowInTaskbar=false;
  d.Shown+=delegate{d.BeginInvoke(new Action(()=>{try{exercise(d);}catch(Exception e){error=e;}finally{if(d.Visible)d.Close();}}));};
 }
 static void T(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS "+label);}
 static void ObjShot(Form f,string name){using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save(Path.GetFullPath("Distribution/"+name+"-pt-BR.png"));}}
 public static void TemplateTest(){
  Application.EnableVisualStyles();testing=true;
  evidenceDir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"AstObject-"+Guid.NewGuid().ToString("N"))).FullName;
  Ui.Load(Path.Combine(evidenceDir,"language.txt"));
  using(var f=new Studio())f.DoTemplateTest();
 }
 void TestHierarchySave(){
  var first=scene.Items[0];var other=scene.Items[1];var original=first.PrefabId;
  first.Collidable=true;first.ColliderWidth=22;other.SetParent(first);RefreshScene(other);Changed();FlushEdit();
  string id=first.Id;int x=first.X,y=first.Y;
  var rect=objects.GetItemRectangle(objects.Items.IndexOf(first));
  typeof(Control).GetMethod("OnMouseDown",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(objects,new object[]{new MouseEventArgs(MouseButtons.Right,1,50,rect.Top+5,0)});
  var menu=objects.ContextMenuStrip;
  System.ComponentModel.CancelEventHandler stop=(s,e)=>e.Cancel=true;
  menu.Opening+=stop;try{menu.Show(objects,Point.Empty);}finally{menu.Opening-=stop;}
  var cmd=menu.Items.OfType<ToolStripMenuItem>().Single(c=>c.Text=="Salvar como objeto…");
  T(cmd.Enabled&&pick==first,"Right click changes target");
  exercise=d=>{T(d.Controls.OfType<Label>().Any(l=>l.Text.Contains("filhos")&&l.Text.Contains("anterior")),"Children and relink warning");};
  cmd.PerformClick();if(error!=null)throw error;
  T(first.PrefabId==original&&p.Prefabs.Count==2,"Cancel keeps link");
  exercise=d=>{
   var dest=(ComboBox)d.Controls["ModelFolder"];dest.SelectedIndex=Enumerable.Range(0,dest.Items.Count).First(i=>dest.Items[i].ToString().EndsWith(" / Sprites"));
   d.Controls["ModelName"].Text="Sentinel";var ok=(Button)d.Controls["SaveModel"];ok.PerformClick();
   T(d.Controls["ModelWarning"].Text.Length>0&&p.Prefabs.Count==2,"Duplicate rejected");
   d.Controls["ModelName"].Text="Guard";ok.PerformClick();
  };
  cmd.PerformClick();if(error!=null)throw error;
  T(p.Prefabs.Count==3&&scene.Items.Count==2&&first.Id==id&&first.X==x&&first.Y==y&&other.ParentId==id&&other.PrefabId==original&&first.PrefabId!=original,"Only original relinked in place");
  Jump(-1);T(p.Prefabs.Count==2&&scene.Items[0].PrefabId==original,"Undo save");Jump(1);
  var file=Path.Combine(evidenceDir,"Hierarchy.ely");p.Save(file);SetProject(Project.Load(file),null);
  var model=p.Prefabs.Single(f=>f.Name=="Guard");var fresh=model.Spawn(500,400);
  T(model.Folder=="Sprites"&&scene.Items[0].PrefabId==model.Id&&fresh.Art==first.Art&&fresh.Clips.Count==1&&fresh.Components[0].Disabled&&fresh.Collidable&&fresh.ColliderWidth==22&&fresh.Id!=id&&fresh.X==500,"Redo persistence and standalone copy");
  other=scene.Items[1];other.SetParent(null);
  ChangeLanguage(false);T(menu.Items.OfType<ToolStripMenuItem>().Any(c=>c.Text=="Save as object…"),"English command");
 }
 void DoTemplateTest(){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();Size=new Size(1400,900);Arrange();
  var data=Project.ClassicFixture();data.Scenes[0].Items.Clear();data.Sources.Clear();data.Prefabs.Clear();
  var source=new Source{Name="FixtureMotion.cs",Text="using Asteria; public class FixtureMotion : Behaviour { public override void Update(float dt){Self.X+=1;} }"};data.Sources.Add(source);
  SetProject(data,null);ChangeLanguage(true);ResetDock();ShowBrushes(false);Browse(false,"",true);Application.DoEvents();
  var add=filesUI.strip.Controls.OfType<Button>().First(btn=>btn.Text==Ui.T("+ Object"));
  exercise=d=>{d.Controls["ObjectName"].Text="Sentinela";((ComboBox)d.Controls["Sprite"]).SelectedIndex=1;d.Controls.OfType<Button>().Single(btn=>btn.Text==Ui.T("+ Attach")).PerformClick();};
  add.PerformClick();if(error!=null)throw error;
  T(p.Prefabs.Count==0&&scene.Items.Count==0,"Cancel");
  var setup=exercise;exercise=d=>{setup(d);((Button)d.Controls["SaveObject"]).PerformClick();};
  add.PerformClick();if(error!=null)throw error;
  var m=p.Prefabs.Single();T(m.Blueprint.Components.Count==1&&scene.Items.Count==0,"Create without scene");
  var draft=m.Blueprint.Copy();var clip=new SpriteClip{Name="Idle",Loop=true};
  for(int i=1;i<=2;i++)clip.Frames.Add(new SpriteFrame{AssetId=p.Assets[i].ResourceId,Duration=100});
  draft.Clips.Add(clip);draft.DefaultClip="Idle";SaveObject(m,m.Name,m.Folder,draft,new List<Source>(),false);
  exercise=d=>{ObjShot(d,"Object");d.Controls["ObjectName"].Text="Cancelled";};
  var card=cards.Controls.Cast<Control>().First(c=>c.Tag==m);
  typeof(Control).GetMethod("OnDoubleClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(card,new object[]{EventArgs.Empty});
  if(error!=null)throw error;T(m.Name=="Sentinela"&&File.Exists("Distribution/Object-pt-BR.png"),"Double click and cancel");
  for(int j=0;j<2;j++){
   StageDrag(m);var node=Nodes(root).First(n=>n.Tag==m);var pos=view.PointToScreen(ScreenPoint(new PointF(330+j*200,250)));
   var args=new DragEventArgs(new DataObject(node),1,pos.X,pos.Y,DragDropEffects.Copy,DragDropEffects.Copy);
   typeof(Control).GetMethod("OnDragDrop",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{args});moving=null;FlushEdit();
  }
  var a=scene.Items[0];var b=scene.Items[1];T(a.Id!=b.Id&&a.PrefabId==m.Id&&Math.Abs(b.X-530)<2&&Math.Abs(a.Y-250)<2&&a.Components[0]!=b.Components[0],"Drop and independent links");
  Application.DoEvents();ObjShot(this,"ObjectLibrary");
  a.Width=123;a.Name="Local";a.Components[0].Disabled=true;Changed();FlushEdit();
  draft=m.Blueprint.Copy();draft.Width=151;draft.Height=99;SaveObject(m,m.Name,m.Folder,draft,new List<Source>(),false);
  var file=Path.Combine(evidenceDir,"Model.ely");p.Save(file);SetProject(Project.Load(file),null);m=p.Prefabs.Single();
  SaveObject(m,m.Name,m.Folder,m.Blueprint.Copy(),new List<Source>(),true);
  a=scene.Items[0];b=scene.Items[1];T(a.Width==123&&a.Name=="Local"&&a.Components[0].Disabled&&b.Width==151&&a.Height==99&&Math.Abs(b.X-530)<2,"Explicit sync keeps overrides after reload");
  Jump(-1);T(scene.Items[1].Width!=151,"Undo");Jump(1);T(scene.Items[1].Width==151,"Redo");
  m=p.Prefabs.Single();var copy=DuplicateObject(m);T(copy.Id!=m.Id&&copy.Blueprint.Clips[0]!=m.Blueprint.Clips[0],"Duplicate");
  MoveSelection(new object[]{m},"Sprites");RefreshMedia(p.RenameEntry(m,"Sentinel"));
  T(m.Folder=="Sprites"&&p.Uses(m).Count>0&&p.Uses(p.Sources[0]).Count>0,"Move, rename, protect links");
  var path=Path.Combine(evidenceDir,"Data","Model.ely");FolderProject.Create(path,p);SetProject(Project.Load(path),null);
  T(p.Prefabs.Any(o=>o.Name=="Sentinel"&&o.Folder=="Sprites")&&p.Prefabs.Count==2&&scene.Items[0].PrefabId==m.Id,"Folder persistence");
  TestHierarchySave();
  Build(source.Name,source.Text);EnterScene(scene);Motion(.016f);
  T(run[1].X>scene.Items[1].X,"Execute C#");run[1].AdvanceAnimation(.11);T(run[1].CurrentFrame.AssetId==p.Assets[2].ResourceId,"Animation");
  StopScripts();run=null;running=null;chunks=null;
  string exe=Path.Combine(evidenceDir,"Fixture.exe");Package(exe);CheckPlayer(exe);Console.WriteLine("PASS player");
 }
}