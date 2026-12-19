using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

public partial class Item {
 public bool ComponentsOnly;
 public bool CameraTarget,KeyboardControl,PlayAtStart;
 internal bool Legacy(string name){return !ComponentsOnly&&Papel==name;}
 internal bool IsPlayer{get{return CameraTarget||Legacy("Jogador");}}
}
public partial class Project {
 public const string CrystalCode=@"using Asteria;

public class Cristal : Behaviour
{
    public bool TocarSom = true;
    private bool coletado;

    public override void Start()
    {
        Self.Collidable = true;
        Self.IsTrigger = true;
        RegisterGoal();
    }

    public override void OnTriggerEnter(Item outro)
    {
        if (coletado || outro != Player) return;
        coletado = true;

        AddScore(1);
        if (TocarSom) PlayAudio(""Sino.wav"");
        CompleteGoal();
        DestroySelf();
    }
}";
 const string MineCode=@"using Asteria;
public class Mina : Behaviour
{
    public override void Start() {
        Self.Collidable = true;
        Self.IsTrigger = true;
    }
    public override void OnTriggerEnter(Item outro) {
        if (outro == Player) EndGame(""Fim de jogo"");
    }
}";
 const string IslandCode=@"using Asteria;
public class Ilha : Behaviour
{
    public override void Start() {
        Self.Collidable = true;
        Self.IsTrigger = false;
    }
}";
 internal static string ExampleSourceForTest(string name){
  return name=="Cristal.cs"?CrystalCode:name=="Mina.cs"?MineCode:name=="Ilha.cs"?IslandCode:name=="Veleiro.cs"?Source.Template("Veleiro"):"";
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
   string body=key=="Cristal"?CrystalCode:key=="Mina"?MineCode:key=="Ilha"?IslandCode:key=="Veleiro"?Source.Template("Veleiro"):null;
   if(body==null){if(clean){o.Papel=null;o.ComponentsOnly=true;}continue;}
   if(o.ComponentsOnly&&!clean)continue;
   if(key=="Veleiro"){o.CameraTarget=true;o.Collidable=true;}
   if(key=="Cristal"||key=="Mina"){o.Collidable=true;o.IsTrigger=true;}
   if(key!="Veleiro"||o.Components.Count==0){
    var match=Sources.FirstOrDefault(s=>s.Text.Replace("\r","")==body.Replace("\r",""));
    if(match==null){
     string filename=key+".cs";int suffix=2;
     while(Sources.Any(s=>s.Name==filename))filename=key+"-"+(suffix++)+".cs";
     match=new Source{Name=filename,Text=body,Folder="Scripts"};Sources.Add(match);
    }
    if(!o.Components.Any(l=>l.Id==match.Id))o.Components.Add(new Link{Id=match.Id});
   }
   o.ComponentsOnly=true;if(clean){o.Papel=null;o.Sound=-1;}
   count++;
  }
  return count;
 }
}
