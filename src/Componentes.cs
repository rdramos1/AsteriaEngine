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
partial class Studio {
 readonly HashSet<Item> goals=new HashSet<Item>(),removed=new HashSet<Item>();
 void ConnectGame(Asteria.Behaviour b,Item item){
  b.Hud=hud;b.Player=player;
  b.RegisterGoal=()=>{if(goals.Add(item))total++;};
  b.CompleteGoal=()=>{if(goals.Remove(item))completed++;};
  b.AddScore=points=>score+=points;
  b.SoundRequest=PlayNamed;b.StopChannel=channel=>mixer.Stop(channel);
  b.GoalsCompleted=()=>completed;
  b.create=SpawnRuntime;b.remove=QueueRemove;b.DestroySelf=()=>QueueRemove(item);
  b.EndGame=text=>result=text??"Fim de jogo";
 }
 void SelectCrystal(){
  var crystal=scene.Items.FirstOrDefault(i=>i.Components.Any(l=>Lookup(l.Id)!=null&&Lookup(l.Id).Text.Contains("class Cristal")));
  if(crystal==null)return;
  SelectItem(crystal);
  var src=Lookup(crystal.Components.Last().Id);
  if(src!=null)SelectResource(src);
  attached.SelectedIndex=crystal.Components.Count-1;
  Message("Cristal selecionado   •   Editar abre o C#   •   F5 executa   •   Cena → Mostrar enquadramento");
 }
 void ApplyExample(){
  if(MessageBox.Show(this,"Aplicar componentes aos sprites Cristal, Mina, Ilha e Veleiro desta cena? Os scripts existentes serão mantidos. Você pode desfazer com Ctrl+Z.","Aplicar scripts da demonstração",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
  int n=p.ScriptedScene(scene,false);RefreshMedia("");SelectCrystal();Message(n+" objetos atualizados. Use Salvar como para conservar uma cópia do projeto anterior.");
 }
 void VerifyCrystal(string dir){
  var sample=Project.Example();previewCamera=true;SetProject(sample,null);SelectCrystal();
  Expect(!previewCamera&&!right.Controls.Cast<Control>().Any(c=>c.Text=="Papel"),"Sem seletor Papel ou moldura inicial");
  Expect(scene.Items.All(o=>String.IsNullOrEmpty(o.Papel))&&pick.Nome=="Cristal"&&attached.SelectedIndex==0,"Cristal selecionado com script C# vinculado");
  sample.Save(Path.Combine(dir,"Enseada-CSharp.ely"));
  File.WriteAllText(Path.Combine(dir,"Cristal.cs"),Project.CrystalCode);
  var exe=Path.Combine(dir,"Enseada-CSharp.exe");Package(exe);CheckPlayer(exe);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);EnterScene(scene);
  var packedGem=run.First(o=>o.Nome=="Cristal");
  player.X=packedGem.X;player.Y=packedGem.Y;Motion(.016f);Motion(.016f);
  Expect(score==1&&completed==1&&mixer.LastResource==p.Assets.Single(a=>a.Name=="Sino.wav").ResourceId,"Coleta com scripts compilados do pacote e som correto");
  Toggle();bundle=null;built.Clear();
  sample=Project.Example();SetProject(sample,null);SelectCrystal();
  Expect(pick.Sound==-1,"Cristal não depende de uma fonte de áudio fixa");
  int prior=mixer.Requests;EnterScene(scene);
  var gem=run.First(o=>o.Nome=="Cristal");player.X=gem.X;player.Y=gem.Y;
  Motion(.016f);Motion(.016f);
  Expect(mixer.Requests==prior+1&&mixer.LastResource==p.Assets.Single(a=>a.Name=="Sino.wav").ResourceId,"Exatamente uma solicitação ao recurso Sino.wav pelo C#");
  Expect(completed==1&&score==1,"Progresso e pontuação atualizados separadamente");
  var other=live.First(b=>b.Self.Nome=="Cristal"&&b.Self!=gem);other.CompleteGoal();
  Expect(completed==2&&score==1,"CompleteGoal sozinho não atribui pontos");
  Expect(score==1&&total==5&&!run.Contains(gem),"Cristal.cs pontua uma vez e remove a instância");
  Toggle();
  pick.Components.Clear();EnterScene(scene);
  gem=run.First(o=>o.Nome=="Cristal");player.X=gem.X;player.Y=gem.Y;Step();
  Expect(score==0&&total==4&&run.Contains(gem),"Sem componente não existe coleta implícita");
  Toggle();
  var old=Project.ClassicFixture();string previous=old.Scenes[0].Items[4].Papel;
  old.ScriptedScene(old.Scenes[0],false);
  Expect(previous=="Coleta"&&old.Scenes[0].Items[4].Papel==previous&&!old.Scenes[0].Items[4].Legacy("Coleta"),"Conversão preserva dado legado sem duplicar o efeito");
  SetProject(Project.ClassicFixture(),null);
 }
}
partial class Studio {
 void ComponentMenu(){
  if(pick==null)return;
  using(var d=Config("Componentes • "+pick.Nome,340)){
   var camera=Put(d,new CheckBox{Text="Alvo da câmera / Player",Checked=pick.IsPlayer},14,12,340,32);
   var control=Put(d,new CheckBox{Text="Movimento pelo teclado",Checked=pick.KeyboardControl||pick.Legacy("Jogador")&&pick.Components.Count==0},14,52,340,32);
   var play=Put(d,new CheckBox{Text="Reproduzir áudio ao iniciar",Checked=pick.PlayAtStart||pick.Legacy("Cenário")||pick.Legacy("Jogador")},14,92,340,32);
   var legacy=Put(d,new CheckBox{Text="Manter lógica da versão antiga",Enabled=!string.IsNullOrEmpty(pick.Papel),Checked=!pick.ComponentsOnly&&!string.IsNullOrEmpty(pick.Papel)},14,132,340,32);
   Put(d,new Label{Text="Adicione quantos scripts desejar no inspetor. Colisor e animação são configurados separadamente."},14,183,338,75).ForeColor=dim;
   Btn(d,"Corpo físico…",14,280,165,EditBody);
   Btn(d,"Aplicar",206,280,148,()=>{
    pick.CameraTarget=camera.Checked;pick.KeyboardControl=control.Checked;pick.PlayAtStart=play.Checked;pick.ComponentsOnly=!legacy.Checked;
    Changed();d.Close();
   },true);d.ShowDialog(this);
  }
 }
}





partial class Studio {
 static bool LegacyCrystal(Source source){
  if(source==null||source.Text==null)return false;
  string old=Project.CrystalCode.Replace("\r","").Replace("        AddScore(1);\n","").Replace("PlayAudio(\"Sino.wav\")","PlaySound()");
  return source.Text.Replace("\r","").Trim()==old.Trim();
 }
 void UpdateCrystal(){
  var changes=p.Sources.Where(LegacyCrystal).ToList();
  if(changes.Count==0){Message("Nenhum cristal da primeira prévia encontrado.");return;}
  if(!p.Assets.Any(a=>a.Audio&&string.Equals(a.Name,"Sino.wav",StringComparison.OrdinalIgnoreCase)))
   throw new InvalidOperationException("Importe Sino.wav antes de atualizar o cristal.");
  if(!testing&&MessageBox.Show(this,"Atualizar o exemplo original para usar AddScore(1) e PlayAudio(\"Sino.wav\")? Todos os vínculos serão mantidos. Use Ctrl+Z para desfazer.","Atualizar cristal",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  foreach(var source in changes)source.Text=Project.CrystalCode;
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
   Expect(run==null&&live.Count==0&&p.Sources.Select(s=>s.Text).SequenceEqual(sources),"Leitura e regravação sem executar código • "+name);
   if(name=="Enseada-CSharp.ely"){
    var link=p.Sources.First(LegacyCrystal);string id=link.Id;
    var original=link.Text;link.Text+="\n// minha regra";
    Expect(!LegacyCrystal(link),"Migração não modifica cristal personalizado");
    link.Text=original;UpdateCrystal();
    Expect(Lookup(id).Text==Project.CrystalCode&&pick.Components.Any(c=>c.Id==id),"Migração opcional do cristal mantém o vínculo");
    Jump(-1);Expect(Lookup(id).Text.Replace("\r","")==original.Replace("\r",""),"Migração do cristal reversível");
   }
  }
  SetProject(Project.ClassicFixture(),null);
 }
}



