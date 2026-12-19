using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

public partial class Item {
 public bool ComponentsOnly;
 public bool CameraTarget,KeyboardControl,PlayAtStart;
 internal bool Legacy(string name){return !ComponentsOnly&&LegacyName(LegacyRole)==name;}
 internal static string LegacyName(string role){
  switch(role){
   case "Jogador":return "Player";case "Parede":return "Wall";case "Cenário":return "Scenery";
   case "Coleta":return "Pickup";case "Perigo":return "Hazard";default:return role;
  }
 }
 internal bool IsPlayer{get{return CameraTarget||Legacy("Player");}}
}
public partial class Project {
 public const string CrystalCode=@"using Asteria;

public class Crystal : Behaviour
{
    public bool SoundEnabled = true;
    private bool collected;

    public override void Start()
    {
        Self.Collidable = true;
        Self.IsTrigger = true;
        RegisterGoal();
    }

    public override void OnTriggerEnter(Item other)
    {
        if (collected || other != Player) return;
        collected = true;

        AddScore(1);
        if (SoundEnabled) PlayAudio(""Bell.wav"");
        CompleteGoal();
        DestroySelf();
    }
}";
 const string MineCode=@"using Asteria;
public class Mine : Behaviour
{
    public override void Start() {
        Self.Collidable = true;
        Self.IsTrigger = true;
    }
    public override void OnTriggerEnter(Item other) {
        if (other == Player) EndGame(""Game over"");
    }
}";
 const string IslandCode=@"using Asteria;
public class Island : Behaviour
{
    public override void Start() {
        Self.Collidable = true;
        Self.IsTrigger = false;
    }
}";
 internal static string ExampleSourceForTest(string name){
  return name=="Crystal.cs"?CrystalCode:name=="Mine.cs"?MineCode:name=="Island.cs"?IslandCode:name=="Sailboat.cs"?Source.Template("Sailboat"):"";
 }
 public static Project Example(){
  var p=ClassicFixture();
  p.ScriptedScene(p.Scenes[0],true);p.Scenes[0].Camera.PixelArt=true;
  return p;
 }
 internal int ScriptedScene(Scene target,bool clean){
  if(!Folders.Contains("Scripts"))Folders.Add("Scripts");
  int count=0;
  foreach(var o in target.Items){
   string key=Path.GetFileNameWithoutExtension(Assets[o.Art].Name);
   switch(key){case "Cristal":key="Crystal";break;case "Veleiro":key="Sailboat";break;case "Ilha":key="Island";break;case "Mina":key="Mine";break;}
   string body=key=="Crystal"?CrystalCode:key=="Mine"?MineCode:key=="Island"?IslandCode:key=="Sailboat"?Source.Template("Sailboat"):null;
   if(key=="Crystal"&&!Assets.Any(a=>a.Name=="Bell.wav")&&Assets.Any(a=>a.Name=="Sino.wav"))body=body.Replace("Bell.wav","Sino.wav");
   if(body==null){if(clean){o.LegacyRole=null;o.ComponentsOnly=true;}continue;}
   if(o.ComponentsOnly&&!clean)continue;
   if(key=="Sailboat"){o.CameraTarget=true;o.Collidable=true;}
   if(key=="Crystal"||key=="Mine"){o.Collidable=true;o.IsTrigger=true;}
   if(key!="Sailboat"||o.Components.Count==0){
    var match=Sources.FirstOrDefault(s=>s.Text.Replace("\r","")==body.Replace("\r",""));
    if(match==null){
     string filename=key+".cs";int suffix=2;
     while(Sources.Any(s=>s.Name==filename))filename=key+"-"+(suffix++)+".cs";
     match=new Source{Name=filename,Text=body,Folder="Scripts"};Sources.Add(match);
    }
    if(!o.Components.Any(l=>l.Id==match.Id))o.Components.Add(new Link{Id=match.Id});
   }
   o.ComponentsOnly=true;if(clean){o.LegacyRole=null;o.Sound=-1;}
   count++;
  }
  return count;
 }
}
