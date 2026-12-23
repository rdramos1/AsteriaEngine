using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 readonly List<Item> pendingObjects=new List<Item>();
 readonly Dictionary<string,Type> types=new Dictionary<string,Type>();
 bool ending;
 IEnumerable<Item> ScriptScope(Scene level){
  foreach(var o in level.Items)yield return o;
  if(level.Items.Any(o=>o.Components.Any(c=>!c.Disabled)))
   foreach(var model in p.Prefabs)yield return model.Blueprint;
 }
 Item SpawnRuntime(string name,int x,int y){
  if(ending||run==null)throw new InvalidOperationException(Ui.T("Scene is closing."));
  if(pendingObjects.Count>=1024)throw new InvalidOperationException(Ui.T("Limit of 1024 spawns per frame. Check Spawn loops."));
  var key=(name??"").Replace('\\','/').Trim('/');
  var choices=p.Prefabs.Where(t=>string.Equals(t.Name,key,StringComparison.OrdinalIgnoreCase)||
    string.Equals((t.Folder+"/"+t.Name).Trim('/'),key,StringComparison.OrdinalIgnoreCase)).ToList();
  if(choices.Count!=1)throw new ArgumentException(choices.Count==0?Ui.T("Prefab not found: ")+key:Ui.T("Ambiguous prefab. Use folder/name: ")+key);
  var item=choices[0].Spawn(current.InfiniteWorld?x:Math.Max(0,Math.Min(W,x)),current.InfiniteWorld?y:Math.Max(0,Math.Min(H,y)));
  item.Body.Reset();pendingObjects.Add(item);
  return item;
 }
 void QueueRemove(Item target){
  if(!ending&&run!=null&&(run.Contains(target)||pendingObjects.Contains(target))){foreach(var child in run.Where(o=>o.Parent==target))child.SetParent(null);removed.Add(target);}
 }
 void AcceptObjects(){
  if(pendingObjects.Count==0)return;
  var batch=pendingObjects.Where(item=>!removed.Contains(item)).ToArray();
  pendingObjects.Clear();
  int first=live.Count;
  foreach(var item in batch){
   item.StartDefaultAnimation();
   if(player==null&&item.IsPlayer){
    player=item;
    foreach(var script in live)script.Player=player;
   }
   run.Add(item);InstallScripts(item);
  }
  for(int i=first;i<live.Count;i++)if(!removed.Contains(live[i].Self))live[i].Start();
  foreach(var item in batch)if(item.PlayAtStart&&item.Sound>=0&&!removed.Contains(item))PlayItem(item);
  PhysicsBind();
 }
 void RetireObjects(){
  if(removed.Count==0)return;
  var retiring=new HashSet<Item>(removed);removed.Clear();
  foreach(var item in retiring){
   physics.Remove(item);callbacks.Remove(item);
   if(gameCamera!=null&&gameCamera.Target==item)gameCamera.Follow(null);
   if(player==item)player=null;
   if(goals.Remove(item))total=Math.Max(completed,total-1);
  }
  run.RemoveAll(retiring.Contains);pendingObjects.RemoveAll(retiring.Contains);
  foreach(var script in live){
   script.Player=player;
   if(retiring.Contains(script.Self)){
    try{script.Stop();}catch(Exception ex){TraceGame(script.GetType().Name+".Stop • "+ex.Message);}
   }
  }
  live.RemoveAll(script=>retiring.Contains(script.Self));
 }
 void VerifySpawning(string dir){
  var sample=Project.ClassicFixture();sample.Scenes[0].Items.Clear();sample.Sources.Clear();
  var source=new Source{Name="Generator.cs",Folder="Scripts",Text=@"using Asteria;
public class Generator : Behaviour{
 public override void Start(){
  var created=Spawn(""Templates/Spark"",100,88);
  created.Name=""Active"";
  Destroy(Spawn(""Spark"",200,100));
 }
}"};
  var action=new Source{Name="Effect.cs",Folder="Scripts",Text=@"using Asteria;
public class Effect : Behaviour{
 public override void Start(){AddScore(1);}
 public override void Update(float dt){Move(2,0);if(Self.X>=104)DestroySelf();}
 public override void Stop(){AddScore(10);}
}"};
  sample.Sources.Add(source);sample.Sources.Add(action);
  sample.Folders.Add("Templates");
  var origin=sample.Place(0,10,10,20,20,1,null);origin.Components.Add(new Link{Id=source.Id});
  var obj=sample.Place(1,0,0,20,20,2,null);obj.Components.Add(new Link{Id=action.Id});
  sample.Define(obj,"Spark","Templates");sample.Scenes[0].Items.Remove(obj);
  SetProject(sample,null);
  var file=Path.Combine(dir,"spawn.exe");Package(file);CheckPlayer(file);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(file));built.Clear();
  SetProject(GameProject(bundle),null);EnterScene(scene);
  Expect(run.Count==1&&pendingObjects.Count==2,"Spawn queues instances without changing the active list");
  Motion(.016f);
  Expect(score==1&&run.Count==2&&run.Last().X==102&&run.Last().Name=="Active"&&live.Count==2,"Library-only prefab starts in exported game");
  Motion(.016f);Motion(.016f);
  Expect(score==11&&live.Count==1&&run.Count==1,"Destroy cancels creation and Stop runs once per active object");
  bool failed=false;try{live[0].Spawn("missing",0,0);}catch(ArgumentException){failed=true;}
  Expect(failed&&scene.Items.Count==1&&p.Prefabs[0].Blueprint.X==0,"Missing prefab error and project isolation");
  Toggle();bundle=null;built.Clear();SetProject(Project.ClassicFixture(),null);
 }
}
