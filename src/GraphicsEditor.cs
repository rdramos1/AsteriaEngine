using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Asteria;

partial class Studio {
 sealed class ShaderPreset {
  internal string English,Portuguese,Code;
  internal string Text(int strength){return Code.Replace("{F}",(strength*.01).ToString("0.00",CultureInfo.InvariantCulture));}
 }
 // Colors arrive multiplied by alpha. Every preset keeps color.a untouched.
 static readonly ShaderPreset[] shaderPresets={
  new ShaderPreset{English="None",Portuguese="Nenhum",Code="return color;"},
  new ShaderPreset{English="Black and white",Portuguese="Preto e branco",Code="float force = {F};\nfloat gray = dot(color.rgb, vec3(0.299, 0.587, 0.114));\ncolor.rgb = mix(color.rgb, vec3(gray), force);\nreturn color;"},
  new ShaderPreset{English="Old photo",Portuguese="Foto antiga",Code="float force = {F};\nfloat gray = dot(color.rgb, vec3(0.299, 0.587, 0.114));\ncolor.rgb = mix(color.rgb, gray * vec3(1.10, 0.86, 0.60), force);\nreturn color;"},
  new ShaderPreset{English="Night",Portuguese="Noite",Code="float force = {F};\ncolor.rgb *= mix(vec3(1.0), vec3(0.28, 0.38, 0.78), force);\nreturn color;"},
  new ShaderPreset{English="Sunset",Portuguese="Pôr do sol",Code="float force = {F};\ncolor.rgb *= mix(vec3(1.0), vec3(1.18, 0.78, 0.55), force);\nreturn color;"},
  new ShaderPreset{English="Strong colors",Portuguese="Cores fortes",Code="float force = {F};\nfloat gray = dot(color.rgb, vec3(0.299, 0.587, 0.114));\ncolor.rgb = clamp(mix(vec3(gray), color.rgb, 1.0 + force), 0.0, color.a);\nreturn color;"},
  new ShaderPreset{English="Inverted colors",Portuguese="Cores invertidas",Code="float force = {F};\ncolor.rgb = mix(color.rgb, vec3(color.a) - color.rgb, force);\nreturn color;"},
  new ShaderPreset{English="Old TV",Portuguese="TV antiga",Code="float force = {F};\nfloat line = mod(floor(gl_FragCoord.y), 3.0);\ncolor.rgb *= line < 1.0 ? 1.0 - 0.6 * force : 1.0;\nreturn color;"},
  new ShaderPreset{English="Pulse (moves)",Portuguese="Pulsar (animado)",Code="float force = {F};\ncolor.rgb *= 1.0 + 0.5 * force * sin(TIME * 3.0);\nreturn color;"},
  new ShaderPreset{English="Underwater (moves)",Portuguese="Debaixo d'água (animado)",Code="float force = {F};\nfloat wave = sin(gl_FragCoord.x * 0.03 + TIME * 1.6) * sin(gl_FragCoord.y * 0.04 - TIME * 1.2);\ncolor.rgb *= vec3(0.62, 0.92, 1.12) + 0.28 * force * wave;\nreturn color;"},
  new ShaderPreset{English="Rainbow (moves)",Portuguese="Arco-íris (animado)",Code="float force = {F};\nvec3 rainbow = 0.5 + 0.5 * cos(TIME + gl_FragCoord.x * 0.01 + vec3(0.0, 2.1, 4.2));\ncolor.rgb = mix(color.rgb, color.rgb * rainbow * 1.6, force);\nreturn color;"}
 };
 static bool MovingShader(string code){return (code??"").Contains("TIME");}
 // 0 when the code is not one of the presets.
 static int FindPreset(string code,out int strength){
  strength=100;string flat=(code??"").Replace("\r","").Trim();if(flat==shaderPresets[0].Code)return 0;
  for(int i=0;i<shaderPresets.Length;i++)for(int n=0;n<=100;n++)if(shaderPresets[i].Text(n)==flat){strength=n;return i;}
  return -1;
 }
 sealed class PreviewGpu:IDisposable {
  Gpu2D gpu;string failed;internal string Error="";
  internal Bitmap Draw(SceneRenderer renderer,Projection view,RenderOptions options){
   string code=options.Shader??"return color;";if(failed==code)return null;
   try{
    if(gpu!=null&&gpu.Shader!=code){gpu.Dispose();gpu=null;}
    if(gpu==null)gpu=new Gpu2D(code);
    var image=gpu.Draw(renderer,view,options);Error="";failed=null;return image;
   }catch(Exception e){
    if(gpu!=null)gpu.Dispose();gpu=null;failed=code;Error=e is DllNotFoundException||e is EntryPointNotFoundException||e is NotSupportedException?"OpenGL":e.Message;return null;
   }
  }
  public void Dispose(){if(gpu!=null)gpu.Dispose();gpu=null;}
 }
 void EditGraphics(){
  if(run!=null)return;
  var draft=scene.Graphics.Copy();if(String.IsNullOrWhiteSpace(draft.Shader))draft.Shader="return color;";
  using(var d=Config(BF("Graphics and shaders","Gráficos e shaders"),664))
  using(var gpu=new PreviewGpu())
  using(var timer=new Timer{Interval=40})using(var settle=new Timer{Interval=450}){
   d.ClientSize=new Size(1040,664);bool loading=false;
   var enable=Put(d,new CheckBox{Text=BF("Use the graphics card (OpenGL)","Usar a placa de vídeo (OpenGL)"),Checked=draft.OpenGL},20,12,320,28);enable.Font=Face(10,true);
   Hint(d,BF("Needed for light, shadow, particles and shaders.","Necessário para luz, sombra, partículas e shaders."),20,40,330,22);
   var pad=Put(d,new Surface{Cursor=Cursors.Cross},372,12,648,330);pad.BackColor=ink;
   var help=Hint(d,"",372,344,648,22);
   Action changed=()=>pad.Invalidate();
   // Touching any effect turns the graphics card on, so no control looks dead.
   Action need=()=>{if(!loading&&!enable.Checked)enable.Checked=true;};
   Func<string,int,int,int,int,Func<int,string>,Action<int>,TrackBar> slider=(text,y,min,max,value,format,store)=>{
    var label=Title(d,text,20,y,130);label.Font=Face(9);
    var bar=Put(d,new TrackBar{Minimum=min,Maximum=max,TickStyle=TickStyle.None,AutoSize=false,Value=Math.Max(min,Math.Min(max,value))},148,y,142,28);
    var shown=Title(d,format(bar.Value),292,y,62);shown.Font=Face(9);shown.ForeColor=mint;
    bar.ValueChanged+=delegate{shown.Text=format(bar.Value);if(!loading){store(bar.Value);need();changed();}};return bar;
   };
   Title(d,BF("Light","Luz"),20,72,120).ForeColor=mint;
   slider(BF("Darkness","Escuridão"),100,0,100,(int)Math.Round((1-draft.Ambient)*100),v=>v+"%",v=>draft.Ambient=1-v*.01f);
   slider(BF("Light size","Tamanho da luz"),132,0,2000,(int)draft.Radius,v=>v==0?BF("off","sem luz"):v+" px",v=>draft.Radius=v);
   Title(d,BF("Light follows","Luz segue"),20,166,120).Font=Face(9);
   var follow=Put(d,new GraphiteCombo(),150,166,198,28);InitList(follow);
   follow.Items.Add(BF("Fixed place","Lugar fixo"));foreach(var n in scene.Items.Select(o=>o.Name).Where(n=>!String.IsNullOrEmpty(n)).Distinct().OrderBy(n=>n).Take(400))follow.Items.Add(n);
   if(!String.IsNullOrEmpty(draft.Follow)&&!follow.Items.Contains(draft.Follow))follow.Items.Add(draft.Follow);
   follow.SelectedIndex=String.IsNullOrEmpty(draft.Follow)?0:Math.Max(0,follow.Items.IndexOf(draft.Follow));
   follow.SelectedIndexChanged+=delegate{draft.Follow=follow.SelectedIndex==0?null:(string)follow.SelectedItem;need();changed();};
   var shadow=Put(d,new CheckBox{Text=BF("Items cast a shadow","Itens fazem sombra"),Checked=draft.Shadows},20,200,320,28);shadow.CheckedChanged+=delegate{draft.Shadows=shadow.Checked;need();changed();};
   Title(d,BF("Picture","Imagem"),20,238,120).ForeColor=mint;
   slider(BF("Brightness","Brilho"),266,0,300,(int)Math.Round(draft.Exposure*100),v=>v+"%",v=>draft.Exposure=v*.01f);
   slider(BF("Dark corners","Cantos escuros"),298,0,200,(int)Math.Round(draft.Vignette*100),v=>v+"%",v=>draft.Vignette=v*.01f);
   slider(BF("Sparks in the light","Faíscas na luz"),330,0,2048,draft.Particles,v=>v.ToString(),v=>draft.Particles=v);
   Title(d,BF("Selected item","Item selecionado"),20,374,320).ForeColor=mint;
   string material=pick==null?"":pick.Material??"";
   var target=Hint(d,pick==null?BF("Select an item in the scene to change its color.","Selecione um item na cena para mudar a cor dele."):pick.Name,20,402,330,24);target.AutoEllipsis=true;
   var swatch=Put(d,new Panel(),20,432,32,30);
   var noShadow=Put(d,new CheckBox{Text=BF("No shadow","Sem sombra"),Checked=material=="Unlit",Enabled=pick!=null},20,468,150,28);
   Action paintSwatch=()=>{Color c=Color.White;try{if(material.StartsWith("#"))c=ColorTranslator.FromHtml(material);}catch(Exception){}swatch.BackColor=pick==null?tile:c;};paintSwatch();
   var tint=Btn(d,BF("Color…","Cor…"),60,431,96,()=>{using(var dialog=new ColorDialog{FullOpen=true,Color=swatch.BackColor})if(dialog.ShowDialog(d)==DialogResult.OK){material="#"+dialog.Color.R.ToString("X2")+dialog.Color.G.ToString("X2")+dialog.Color.B.ToString("X2");noShadow.Checked=false;paintSwatch();}});
   var clear=Btn(d,BF("Original color","Cor original"),164,431,130,()=>{material=noShadow.Checked?"Unlit":"";paintSwatch();});
   tint.Enabled=clear.Enabled=pick!=null;noShadow.CheckedChanged+=delegate{if(noShadow.Checked)material="Unlit";else if(material=="Unlit")material="";paintSwatch();};

   Title(d,"Shader",372,374,90).ForeColor=mint;
   var preset=Put(d,new GraphiteCombo(),372,404,214,28);InitList(preset);
   foreach(var item in shaderPresets)preset.Items.Add(BF(item.English,item.Portuguese));preset.Items.Add(BF("My code","Meu código"));
   int strength;int found=FindPreset(draft.Shader,out strength);preset.SelectedIndex=found<0?shaderPresets.Length:found;
   Title(d,BF("Strength","Força"),372,440,70).Font=Face(9);
   var force=Put(d,new TrackBar{Minimum=0,Maximum=100,Value=strength,TickStyle=TickStyle.None,AutoSize=false},438,440,148,28);
   Hint(d,BF("The shader runs on everything in the scene.\n\ncolor: pixel color\nuv: position in the image\nTIME: seconds, to animate\nSCREEN: screen size","O shader vale para tudo na cena.\n\ncolor: cor do pixel\nuv: posição na imagem\nTIME: segundos, para animar\nSCREEN: tamanho da tela"),372,476,214,130);
   var code=Put(d,new TextBox{Multiline=true,AcceptsReturn=true,AcceptsTab=true,WordWrap=false,ScrollBars=ScrollBars.Both,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Consolas",10),Text=draft.Shader.Replace("\r","").Replace("\n","\r\n")},602,404,418,152);code.BackColor=ink;code.ForeColor=Color.FromArgb(217,235,255);
   Title(d,BF("Code (GLSL)","Código (GLSL)"),602,374,200).ForeColor=mint;
   var state=Put(d,new Label{AutoEllipsis=true},602,562,418,44);state.ForeColor=mint;
   Action use=()=>{draft.Shader=code.Text.Replace("\r","").Trim();if(draft.Shader=="")draft.Shader="return color;";force.Enabled=preset.SelectedIndex>0&&preset.SelectedIndex<shaderPresets.Length;changed();};
   Action fill=()=>{
    if(loading||preset.SelectedIndex>=shaderPresets.Length)return;
    loading=true;code.Text=shaderPresets[preset.SelectedIndex].Text(force.Value).Replace("\n","\r\n");loading=false;need();use();
   };
   preset.SelectedIndexChanged+=delegate{fill();};force.ValueChanged+=delegate{fill();};
   code.TextChanged+=delegate{if(loading)return;loading=true;preset.SelectedIndex=shaderPresets.Length;loading=false;need();settle.Stop();settle.Start();};
   settle.Tick+=delegate{settle.Stop();use();};
   Action toggle=()=>{
    draft.OpenGL=enable.Checked;use();
    help.Text=enable.Checked?BF("Live preview. With a fixed light, click the picture to place it.","Prévia ao vivo. Com a luz em lugar fixo, clique na imagem para posicionar."):BF("Effects off. Change anything here to turn them on.","Efeitos desligados. Mexa em qualquer controle para ligar.");changed();
   };
   enable.CheckedChanged+=delegate{toggle();};
   var window=scene.InfiniteWorld?Viewport().Clip:new RectangleF(0,0,W,H);
   Func<Projection> projection=()=>new Projection(pad.ClientSize,window,1,PointF.Empty,0,true);
   pad.MouseDown+=(s,e)=>{if(!enable.Checked||follow.SelectedIndex!=0)return;var q=projection().World(e.Location);draft.LightX=(float)Math.Round(q.X);draft.LightY=(float)Math.Round(q.Y);if(draft.Radius<1)help.Text=BF("Raise the light size to see it.","Aumente o tamanho da luz para ver o efeito.");changed();};
   pad.Paint+=(s,e)=>{
    var g=e.Graphics;SyncRender();var view3=projection();Bitmap image=null;
    if(enable.Checked)image=gpu.Draw(drawing,view3,draft);
    if(image!=null)g.DrawImageUnscaled(image,0,0);
    else{
     var saved=g.Save();g.TranslateTransform(view3.HalfX,view3.HalfY);g.ScaleTransform(view3.K,view3.K);g.TranslateTransform(-view3.Cx,-view3.Cy);g.SetClip(view3.Clip);RenderLayers(g,view3);g.Restore(saved);
    }
    string text=!enable.Checked?"":gpu.Error==""?BF("Shader working.","Shader funcionando."):gpu.Error=="OpenGL"?BF("This computer has no OpenGL here. The game will use the simple renderer.","Sem OpenGL neste computador. O jogo usa o modo simples."):BF("Error in the code: ","Erro no código: ")+gpu.Error.Replace("\n","  ").Replace("\0","").Trim();
    var tone=gpu.Error==""?mint:Color.LightSalmon;if(state.Text!=text)state.Text=text;if(state.ForeColor!=tone)state.ForeColor=tone;
   };
   timer.Tick+=delegate{if(enable.Checked&&(MovingShader(draft.Shader)||draft.Particles>0))pad.Invalidate();};
   Btn(d,BF("Back to default","Voltar ao padrão"),20,616,170,()=>{
    var clean=new RenderOptions();loading=true;code.Text=clean.Shader;preset.SelectedIndex=0;loading=false;
    foreach(var bar in d.Controls.OfType<TrackBar>())if(bar!=force)bar.Value=bar.Location.Y==266?100:0;
    follow.SelectedIndex=0;shadow.Checked=false;enable.Checked=false;draft.LightX=clean.LightX;draft.LightY=clean.LightY;use();
   });
   d.CancelButton=Btn(d,Ui.T("Cancel"),770,616,116,d.Close);
   Btn(d,Ui.T("Apply"),896,616,124,()=>{
    settle.Stop();use();
    if(enable.Checked&&gpu.Error!=""&&gpu.Error!="OpenGL"){MessageBox.Show(d,BF("Fix the shader first, or choose None.","Corrija o shader primeiro ou escolha Nenhum.")+"\n\n"+gpu.Error,"Shader");return;}
    BeginBatch(BF("Graphics","Gráficos"));try{if(pick!=null)pick.Material=material;scene.Graphics=draft;Changed();}finally{EndBatch();}
    d.DialogResult=DialogResult.OK;
   },true);
   toggle();timer.Start();PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
