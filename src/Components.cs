using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

partial class Studio {
 readonly HashSet<Item> goals=new HashSet<Item>(),removed=new HashSet<Item>();
 void ConnectGame(Asteria.Behaviour b,Item item){
  b.GraphicsOptions=drawing.Options;b.Canvas=gameCanvas;b.entities=()=>run;b.Hud=hud;b.Player=player;
  b.RegisterGoal=()=>{if(goals.Add(item))total++;};
  b.CompleteGoal=()=>{if(goals.Remove(item))completed++;};
  b.AddScore=points=>score+=points;
  b.SoundRequest=PlayNamed;b.StopChannel=channel=>mixer.Stop(channel);
  b.GoalsCompleted=()=>completed;
  b.create=SpawnRuntime;b.remove=QueueRemove;b.DestroySelf=()=>QueueRemove(item);
  b.EndGame=text=>result=text??"Game over";
 }
 void SelectCrystal(){
  var crystal=scene.Items.FirstOrDefault(i=>i.Components.Any(l=>Lookup(l.Id)!=null&&Lookup(l.Id).Text.Contains("class Crystal")));
  if(crystal==null)return;
  SelectItem(crystal);
  var src=Lookup(crystal.Components.Last().Id);
  if(src!=null)SelectResource(src);
  attached.SelectedIndex=crystal.Components.Count-1;
  Message(Ui.T("Crystal selected   •   Edit opens C#   •   F5 plays   •   Scene → Show camera frame"));
 }
 void ApplyExample(){
  if(MessageBox.Show(this,Ui.T("Apply components to Crystal, Mine, Island and Sailboat sprites in this scene? Existing scripts are preserved. Ctrl+Z undoes this action."),Ui.T("Apply demo scripts"),MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  int n=p.ScriptedScene(scene,false);RefreshMedia("");SelectCrystal();Message(n+Ui.T(" objects updated. Use Save As to keep the previous project."));
 }
 void VerifyCrystal(string dir){
  var sample=Project.Example();previewCamera=true;SetProject(sample,null);SelectCrystal();
  Expect(!previewCamera&&!right.Controls.Cast<Control>().Any(c=>c.Text=="Role"),"No role selector or initial frame");
  Expect(scene.Items.All(o=>String.IsNullOrEmpty(o.LegacyRole))&&pick.Name=="Crystal"&&attached.SelectedIndex==0,"Crystal selected with C# script attached");
  sample.Save(Path.Combine(dir,"Cove-CSharp.ely"));
  File.WriteAllText(Path.Combine(dir,"Crystal.cs"),Project.CrystalCode);
  var exe=Path.Combine(dir,"Cove-CSharp.exe");Package(exe);CheckPlayer(exe);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);EnterScene(scene);
  var packedGem=run.First(o=>o.Name=="Crystal");
  player.X=packedGem.X;player.Y=packedGem.Y;Motion(.016f);Motion(.016f);
  Expect(score==1&&completed==1&&mixer.LastResource==p.Assets.Single(a=>a.Name=="Bell.wav").ResourceId,"Pickup uses packaged scripts and correct sound");
  Toggle();bundle=null;built.Clear();
  sample=Project.Example();SetProject(sample,null);SelectCrystal();
  Expect(pick.Sound==-1,"Crystal needs no fixed audio source");
  int prior=mixer.Requests;EnterScene(scene);
  var gem=run.First(o=>o.Name=="Crystal");player.X=gem.X;player.Y=gem.Y;
  Motion(.016f);Motion(.016f);
  Expect(mixer.Requests==prior+1&&mixer.LastResource==p.Assets.Single(a=>a.Name=="Bell.wav").ResourceId,"Exactly one C# request for Bell.wav");
  Expect(completed==1&&score==1,"Progress and score updated separately");
  var other=live.First(b=>b.Self.Name=="Crystal"&&b.Self!=gem);other.CompleteGoal();
  Expect(completed==2&&score==1,"CompleteGoal alone awards no points");
  Expect(score==1&&total==5&&!run.Contains(gem),"Crystal.cs scores once and removes the instance");
  Toggle();
  pick.Components.Clear();EnterScene(scene);
  gem=run.First(o=>o.Name=="Crystal");player.X=gem.X;player.Y=gem.Y;Step();
  Expect(score==0&&total==4&&run.Contains(gem),"No implicit pickup without a component");
  Toggle();
  var old=Project.ClassicFixture();string previous=old.Scenes[0].Items[4].LegacyRole;
  old.ScriptedScene(old.Scenes[0],false);
  Expect(previous=="Pickup"&&old.Scenes[0].Items[4].LegacyRole==previous&&!old.Scenes[0].Items[4].Legacy("Pickup"),"Conversion preserves legacy data without duplicate effects");
  SetProject(Project.ClassicFixture(),null);
 }
}
partial class Studio {
 void ComponentMenu(){
  if(pick==null)return;
  using(var d=Config(Ui.T("Components • ")+pick.Name,340)){
   var camera=Put(d,new CheckBox{Text=Ui.T("Camera target / Player"),Checked=pick.IsPlayer},14,12,340,32);
   var control=Put(d,new CheckBox{Text=Ui.T("Keyboard movement"),Checked=pick.KeyboardControl||pick.Legacy("Player")&&pick.Components.Count==0},14,52,340,32);
   var play=Put(d,new CheckBox{Text=Ui.T("Play audio on start"),Checked=pick.PlayAtStart||pick.Legacy("Scenery")||pick.Legacy("Player")},14,92,340,32);
   var legacy=Put(d,new CheckBox{Text=Ui.T("Keep legacy behavior"),Enabled=!string.IsNullOrEmpty(pick.LegacyRole),Checked=!pick.ComponentsOnly&&!string.IsNullOrEmpty(pick.LegacyRole)},14,132,340,32);
   Put(d,new Label{Text=Ui.T("Attach scripts in the inspector. Configure collisions and animation separately.")},14,183,338,75).ForeColor=dim;
   Btn(d,Ui.T("Hierarchy and groups"),14,237,326,EditHierarchy);
   Btn(d,Ui.T("Rigid body…"),14,280,165,EditBody);
   Btn(d,Ui.T("Apply"),206,280,148,()=>{
    pick.CameraTarget=camera.Checked;pick.KeyboardControl=control.Checked;pick.PlayAtStart=play.Checked;pick.ComponentsOnly=!legacy.Checked;
    Changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
}





partial class Studio {
 static bool LegacyCrystal(Source source){
  if(source==null||source.Text==null)return false;
  string old=Project.CrystalCode.Replace("\r","").Replace("        AddScore(1);\n","").Replace("PlayAudio(\"Bell.wav\")","PlaySound()");
  var previous=old.Replace("Crystal","Cristal").Replace("SoundEnabled","TocarSom").Replace("collected","coletado").Replace("other","outro");
  var raw=source.Text.Replace("\r","").Trim();
  return raw==old.Trim()||raw==previous.Trim();
 }
 void UpdateCrystal(){
  var changes=p.Sources.Where(LegacyCrystal).ToList();
  if(changes.Count==0){Message(Ui.T("No early preview crystal found."));return;}
  if(!p.Assets.Any(a=>a.Audio&&(string.Equals(a.Name,"Bell.wav",StringComparison.OrdinalIgnoreCase)||a.Name=="Sino.wav")))
   throw new InvalidOperationException(Ui.T("Import Bell.wav before updating the crystal."));
  if(!testing&&MessageBox.Show(this,Ui.T("Update the original example to use AddScore(1) and PlayAudio(\"Bell.wav\")? All links are preserved. Ctrl+Z undoes this action."),Ui.T("Update crystal"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  foreach(var source in changes)source.Text=p.Assets.Any(a=>a.Audio&&string.Equals(a.Name,"Bell.wav",StringComparison.OrdinalIgnoreCase))?Project.CrystalCode:Project.CrystalCode.Replace("Bell.wav","Sino.wav");
  RefreshMedia("");SelectCrystal();Changed();
 }
 void VerifyCompatibility(string dir){
  string fixtures=Path.Combine(Application.StartupPath,"compat");
  if(!Directory.Exists(fixtures))return;
  foreach(string file in Directory.GetFiles(fixtures,"*.ely")){
   var project=Project.Load(file);
   var sources=project.Sources.Select(s=>s.Text).ToArray();
   string name=Path.GetFileName(file);
   SetProject(project,null);
   string output=Path.Combine(dir,"compat-"+name);
   p.Save(output);VerifyDocument(output,0,0);
   Expect(run==null&&live.Count==0&&p.Sources.Select(s=>s.Text).SequenceEqual(sources),"Read and save without running code • "+name);
   if(name=="Enseada-CSharp.ely"){
    var link=p.Sources.First(LegacyCrystal);string id=link.Id;
    var original=link.Text;link.Text+="\n// my rule";
    Expect(!LegacyCrystal(link),"Migration preserves custom crystal");
    link.Text=original;UpdateCrystal();
    Expect(Lookup(id).Text.Replace("Sino.wav","Bell.wav")==Project.CrystalCode&&pick.Components.Any(c=>c.Id==id),"Optional crystal migration retains link");
    Jump(-1);Expect(Lookup(id).Text.Replace("\r","")==original.Replace("\r",""),"Crystal migration can be undone");
   }
  }
  SetProject(Project.ClassicFixture(),null);
 }
}
