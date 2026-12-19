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
  if(item==null)return "Nenhum objeto na cena.";
  report.AppendLine(item.Nome+"   /   "+item.Id);
  report.AppendLine("Posição "+item.X+", "+item.Y+"    Rotação "+item.Grau+"°    Camada "+item.Camada);
  report.AppendLine("Tamanho "+item.Largura+" × "+item.Altura+" px");
  if(gameCamera!=null&&gameCamera.Target==item)report.AppendLine("Alvo da câmera");
  var body=item.Body;
  report.AppendLine().AppendLine("FÍSICA");
  report.AppendLine(body.Mode+"    "+(item.Collidable?(item.IsTrigger?"Gatilho":"Sólido"):"Sem contato")+"    "+body.Shape);
  report.AppendFormat(CultureInfo.InvariantCulture,"Velocidade {0:0.##}, {1:0.##} px/s\r\n",body.VelocityX,body.VelocityY);
  report.AppendLine("No chão "+(body.Grounded?"sim":"não")+"    Parede "+(body.HitWall?"sim":"não"));
  foreach(var pair in priorHits){
   var k=pair.Key;if(k.A!=item&&k.B!=item)continue;
   var other=k.A==item?k.B:k.A;
   string name=other!=null?other.Nome:k.Plane==null?"Borda da cena":k.Plane.Name+" ["+k.X+", "+k.Y+"]";
   report.AppendLine((k.Trigger?"Gatilho":"Contato")+" • "+name);
  }
  if(item.Playing!=null)report.AppendLine().AppendLine("ANIMAÇÃO").AppendLine(item.Playing.Name+"    "+(item.FrameIndex+1)+" / "+item.Playing.Frames.Count);
  report.AppendLine().AppendLine("COMPONENTES C#");
  // Não leia propriedades ou objetos definidos pelo programa. Apenas dados primitivos da instância.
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
   var source=Lookup(link.Id);if(source!=null)report.AppendLine(source.Name+" • desativado");
  }
  report.AppendLine().AppendLine("ENTRADA");
  var pressed=p.Actions.Where(a=>input.Held(a.Name)).Select(a=>a.Name).ToArray();
  report.AppendLine(pressed.Length>0?string.Join(", ",pressed):"Nenhuma ação pressionada");
  return report.ToString();
 }
 void InspectRuntime(string capture=null){
  if(bundle!=null||run==null)return;
  bool old=paused;SetPause(true);
  try{
   using(var f=Config("Inspeção do quadro "+frameNumber,534)){
    f.ClientSize=new Size(848,534);f.KeyPreview=true;
    Title(f,"Objetos ativos",16,10,196).ForeColor=mint;
    Title(f,"Estado da simulação    /    somente leitura",268,10,545).ForeColor=mint;
    var list=Put(f,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false},16,45,236,414);
    list.BackColor=ink;list.ItemHeight=23;
    var data=Put(f,new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,WordWrap=false,ScrollBars=ScrollBars.Both},268,45,564,414);
    data.BackColor=ink;data.ForeColor=Color.FromArgb(217,235,255);data.Font=new Font("Consolas",10);
    foreach(var obj in run)list.Items.Add(obj);
    list.SelectedIndexChanged+=(s,e)=>data.Text=InspectSnapshot(list.SelectedItem as Item);
    if(run.Count>0)list.SelectedIndex=Math.Max(0,run.FindIndex(o=>pick!=null&&pick.Id==o.Id));
    else data.Text=InspectSnapshot(null);
    Title(f,"Pontos "+score+"    •    Progresso "+completed+" / "+total+"    •    "+physicsContacts+" contatos",16,481,605).ForeColor=dim;
    var close=Btn(f,"Fechar    Esc",674,479,158,()=>f.Close(),true);f.CancelButton=close;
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
  Expect(actual.Contains("TocarSom = True")&&actual.Contains("coletado = False")&&actual.Contains("Gatilho"),"Inspeção mostra campos do cristal e geometria sem alterar o script");
  InspectRuntime(Path.Combine(dir,"inspecao.png"));
  Expect(!paused&&!mixer.Paused,"Inspeção restaura a execução ao fechar");
  SetPause(true);InspectRuntime(Path.Combine(dir,"inspecao-pausa.png"));
  Expect(paused&&mixer.Paused,"Inspeção também conserva pausa anterior");
  p.Actions[0].Primary=(int)Keys.F9;
  Expect(!DebugBinding(Keys.F9,Keys.F9)&&DebugBinding(Keys.Control|Keys.F9,Keys.F9),"Atalho de console preserva ação antiga na tecla F9");
  Toggle();SetProject(Project.ClassicFixture(),null);
 }
}

