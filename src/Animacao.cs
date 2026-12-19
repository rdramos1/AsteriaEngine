using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml.Serialization;

partial class Studio {
 readonly Dictionary<string,Asset> mediaById=new Dictionary<string,Asset>();
 void CacheMedia(){
  mediaById.Clear();
  foreach(var a in p.Assets)mediaById[a.ResourceId]=a;
 }
 void DrawFrame(Graphics g,Item item,int opacity,RectangleF visible,float cx,float cy){
  var frame=item.CurrentFrame;
  Asset art;
  if(frame==null||!mediaById.TryGetValue(frame.AssetId,out art))art=p.Assets[item.Art];
  var image=art.Image;
  var region=frame==null?new Rectangle(0,0,image.Width,image.Height):frame.Region(image);
  if(region.Width<1||region.Height<1)return;
  if(item.FlipX||item.FlipY)g.ScaleTransform(item.FlipX?-1:1,item.FlipY?-1:1);
  g.TranslateTransform(-item.Largura/2f,-item.Altura/2f);
  var box=new Rectangle(0,0,item.Largura,item.Altura);
  if(frame!=null&&frame.Columns*frame.Rows>1){
   g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
   g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
  }
  // Ao ampliar, não faça o GDI+ rasterizar um cenário inteiro de milhares de pixels fora do recorte.
  if(item.Grau==0&&!item.FlipX&&!item.FlipY&&box.Width==region.Width&&box.Height==region.Height&&
     (box.Width>visible.Width*1.2||box.Height>visible.Height*1.2)){
   int x0=Math.Max(0,(int)Math.Floor(visible.Left-cx+box.Width*.5)-2);
   int y0=Math.Max(0,(int)Math.Floor(visible.Top-cy+box.Height*.5)-2);
   int x1=Math.Min(box.Width,(int)Math.Ceiling(visible.Right-cx+box.Width*.5)+2);
   int y1=Math.Min(box.Height,(int)Math.Ceiling(visible.Bottom-cy+box.Height*.5)+2);
   if(x0>=x1||y0>=y1)return;
   box=Rectangle.FromLTRB(x0,y0,x1,y1);
   region=new Rectangle(region.X+x0,region.Y+y0,box.Width,box.Height);
  }
  g.DrawImage(image,box,region.X,region.Y,region.Width,region.Height,GraphicsUnit.Pixel,opacity<100?Alpha(opacity):null);
 }
 void TickAnimations(float dt){
  foreach(var o in run)if(o.AdvanceAnimation(dt))
   foreach(var b in live)if(b.Self==o)b.OnAnimationEnd(o.Playing.Name);
 }
 void AnimationEditor(){
  if(pick==null)return;
  var draft=pick.Copy();draft.StopAnimation();
  using(var d=Config("Animação • "+pick.Nome,550))
  using(var timerPreview=new Timer{Interval=20}){
   d.ClientSize=new Size(766,550);
   Title(d,"Clipes",14,12,155).ForeColor=mint;
   var clips=Put(d,new GraphiteCombo(),14,46,196,28);InitList(clips);
   var name=Put(d,new TextBox(),14,86,196,26);name.BackColor=ink;
   var loop=Put(d,new CheckBox{Text="Repetir"},14,125,94,28);
   var bounce=Put(d,new CheckBox{Text="Ida e volta"},106,125,108,28);
   var start=Put(d,new CheckBox{Text="Iniciar com este clipe"},14,161,200,28);
   var box=Put(d,new Surface(),228,46,284,225);box.BackColor=ink;
   var caption=Title(d,"",229,275,285);
   var frames=Put(d,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false,HorizontalScrollbar=true},528,46,223,225);frames.BackColor=ink;
   Title(d,"Sequência",528,12,180).ForeColor=mint;
   Title(d,"Prévia",228,12,215).ForeColor=mint;
   Title(d,"Origem do quadro",14,314,196).ForeColor=mint;
   var images=Put(d,new GraphiteCombo(),14,347,264,28);InitList(images);
   foreach(var a in p.Assets.Where(a=>!a.Audio))images.Items.Add(a);
   images.SelectedItem=p.Assets[pick.Art];
   Func<string,int,int,int,int,NumericUpDown> number=(label,x,min,max,value)=>{
    Title(d,label,x,314,112);
    return Put(d,new NumericUpDown{Minimum=min,Maximum=max,Value=value},x,347,96,25);
   };
   var cols=number("Colunas",293,1,1024,1);
   var rows=number("Linhas",402,1,1024,1);
   var duration=number("Duração (ms)",514,8,60000,100);
   var currentClip=(SpriteClip)null;
   bool updating=false;
   Action stop=()=>{timerPreview.Stop();draft.StopAnimation();};
   Action<int> fill=index=>{
    frames.Items.Clear();
    if(currentClip!=null){
     int pos=1;
     foreach(var f in currentClip.Frames){
      Asset asset;mediaById.TryGetValue(f.AssetId,out asset);
      frames.Items.Add((pos++)+"   "+(asset==null?"?":asset.Name)+"  ["+f.Column+","+f.Row+"]  "+f.Duration+" ms");
     }
     if(frames.Items.Count>0)frames.SelectedIndex=Math.Max(0,Math.Min(index,frames.Items.Count-1));
    }
    box.Invalidate();
   };
   Action<SpriteClip> refresh=target=>{
    updating=true;clips.Items.Clear();foreach(var c in draft.Clips)clips.Items.Add(c);
    if(target!=null)clips.SelectedItem=target;
    currentClip=target;name.Text=target==null?"":target.Name;
    loop.Checked=target!=null&&target.Loop;bounce.Checked=target!=null&&target.PingPong;
    start.Checked=target!=null&&target.Name==draft.DefaultClip;
    foreach(Control control in new Control[]{name,loop,bounce,start})control.Enabled=target!=null;
    updating=false;fill(0);
   };
   Action rename=()=>{
    if(currentClip==null)return;
    string value=name.Text.Trim();
    if(value==""||draft.Clips.Any(c=>c!=currentClip&&String.Equals(c.Name,value,StringComparison.OrdinalIgnoreCase)))
     throw new InvalidOperationException("Use um nome único para o clipe.");
    if(draft.DefaultClip==currentClip.Name)draft.DefaultClip=value;
    currentClip.Name=value;
   };
   clips.SelectedIndexChanged+=(s,e)=>{if(!updating){stop();var selected=clips.SelectedItem as SpriteClip;refresh(selected);}};
   name.Leave+=(s,e)=>{if(!updating&&currentClip!=null&&name.Text.Trim()!=currentClip.Name)Safe(()=>{rename();refresh(currentClip);});};
   loop.CheckedChanged+=(s,e)=>{if(!updating&&currentClip!=null)currentClip.Loop=loop.Checked;};
   bounce.CheckedChanged+=(s,e)=>{if(!updating&&currentClip!=null)currentClip.PingPong=bounce.Checked;};
   start.CheckedChanged+=(s,e)=>{if(!updating&&currentClip!=null)draft.DefaultClip=start.Checked?currentClip.Name:"";};
   frames.SelectedIndexChanged+=(s,e)=>{
    if(currentClip==null||frames.SelectedIndex<0)return;
    stop();duration.Value=currentClip.Frames[frames.SelectedIndex].Duration;box.Invalidate();
   };
   box.Paint+=(s,e)=>{
    if(currentClip==null||currentClip.Frames.Count==0){caption.Text="Adicione uma imagem ou folha";return;}
    int index=timerPreview.Enabled?draft.FrameIndex:Math.Max(0,frames.SelectedIndex);
    var f=currentClip.Frames[Math.Min(index,currentClip.Frames.Count-1)];var img=mediaById[f.AssetId].Image;
    var src=f.Region(img);if(src.Width<1||src.Height<1)return;
    float k=Math.Min((box.Width-20f)/src.Width,(box.Height-20f)/src.Height);
    int w=(int)(k*src.Width),h=(int)(k*src.Height);
    e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
    e.Graphics.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
    e.Graphics.DrawImage(img,new Rectangle((box.Width-w)/2,(box.Height-h)/2,w,h),src,GraphicsUnit.Pixel);
    caption.Text="Quadro "+(index+1)+" de "+currentClip.Frames.Count+"    •    "+f.Duration+" ms";
   };
   Action create=()=>{
    stop();int n=draft.Clips.Count+1;while(draft.Clips.Any(c=>c.Name=="Clipe "+n))n++;
    var clip=new SpriteClip{Name="Clipe "+n};draft.Clips.Add(clip);
    if(draft.Clips.Count==1)draft.DefaultClip=clip.Name;refresh(clip);
   };
   Btn(d,"+ Novo",14,204,92,create);
   Btn(d,"Excluir",112,204,98,()=>{stop();if(currentClip==null)return;if(draft.DefaultClip==currentClip.Name)draft.DefaultClip="";draft.Clips.Remove(currentClip);refresh(draft.Clips.FirstOrDefault());});
   var watch=new System.Diagnostics.Stopwatch();
   Btn(d,"▶   Prévia / pausar",14,248,196,()=>{
    if(timerPreview.Enabled){int idx=draft.FrameIndex;stop();frames.SelectedIndex=idx;return;}
    if(currentClip==null||!draft.PlayAnimation(currentClip.Name,true))return;
    watch.Restart();timerPreview.Start();
   },true);
   timerPreview.Tick+=(s,e)=>{
    bool done=draft.AdvanceAnimation(watch.Elapsed.TotalSeconds);watch.Restart();
    if(done){int ix=draft.FrameIndex;stop();frames.SelectedIndex=ix;}box.Invalidate();
   };
   Action<int> shift=step=>{
    int i=frames.SelectedIndex;
    if(currentClip==null||i<0||i+step<0||i+step>=currentClip.Frames.Count)return;
    stop();var f=currentClip.Frames[i];currentClip.Frames.RemoveAt(i);currentClip.Frames.Insert(i+step,f);fill(i+step);
   };
   Btn(d,"↑",528,278,49,()=>shift(-1));Btn(d,"↓",582,278,49,()=>shift(1));
   Btn(d,"Retirar",637,278,114,()=>{int i=frames.SelectedIndex;if(i>=0){stop();currentClip.Frames.RemoveAt(i);fill(i);}});
   Action<bool> append=sheet=>{
    if(currentClip==null)create();
    var a=images.SelectedItem as Asset;if(a==null)return;
    int w=sheet?(int)cols.Value:1,h=sheet?(int)rows.Value:1;
    if(w*h+currentClip.Frames.Count>4096||w>a.Image.Width||h>a.Image.Height)throw new Exception("A grade excede a imagem ou o máximo de 4096 quadros.");
    stop();int ix=currentClip.Frames.Count;
    for(int r=0;r<h;r++)for(int col=0;col<w;col++)currentClip.Frames.Add(new SpriteFrame{AssetId=a.ResourceId,Column=col,Row=r,Columns=w,Rows=h,Duration=(int)duration.Value});
    fill(ix);
   };
   Btn(d,"+ Imagem",14,388,130,()=>append(false));Btn(d,"+ Folha inteira",150,388,170,()=>append(true));
   Btn(d,"Duração atual",325,388,160,()=>{int i=frames.SelectedIndex;if(i>=0){currentClip.Frames[i].Duration=(int)duration.Value;fill(i);}});
   Btn(d,"Duração de todos",491,388,183,()=>{if(currentClip!=null){foreach(var f in currentClip.Frames)f.Duration=(int)duration.Value;fill(0);}});
   Put(d,new Label{Text="A folha é lida por linhas. Colunas e linhas indicam quantos quadros há na imagem. Use a lista para alterar a ordem e os tempos."},14,436,730,46).ForeColor=dim;
   Btn(d,"Cancelar",472,503,124,()=>d.Close());
   Btn(d,"Aplicar",604,503,147,()=>{
    rename();p.CheckFrames(draft);pick.Clips=draft.Clips;pick.DefaultClip=draft.DefaultClip;pick.StopAnimation();Changed();d.Close();
   },true);
   if(draft.Clips.Count==0)create();else refresh(draft.Clips.FirstOrDefault(c=>c.Name==draft.DefaultClip)??draft.Clips[0]);
   d.ShowDialog(this);
  }
 }
}
partial class Studio {
 void VerifyAnimation(string dir){
  SetProject(Project.ClassicFixture(),null);
  var clip=new SpriteClip{Name="Navegar",Loop=true};
  for(int i=0;i<3;i++)clip.Frames.Add(new SpriteFrame{AssetId=p.Assets[2+i].ResourceId,Duration=100});
  pick.Clips.Add(clip);pick.DefaultClip=clip.Name;
  Expect(pick.PlayAnimation("navegar")&&pick.FrameIndex==0,"Clipe começa pelo nome");
  pick.AdvanceAnimation(.25);
  Expect(pick.FrameIndex==2,"Tempo acumulado avança vários quadros");
  pick.AdvanceAnimation(.05);
  Expect(pick.FrameIndex==0,"Repetição retorna ao início");
  clip.PingPong=true;clip.Loop=false;
  pick.PlayAnimation(clip.Name,true);
  pick.AdvanceAnimation(.31);
  Expect(pick.FrameIndex==1&&pick.Animated,"Ida e volta retorna sem repetir a extremidade");
  pick.PauseAnimation();pick.AdvanceAnimation(.5);
  Expect(pick.FrameIndex==1,"Pausa mantém o quadro");
  pick.PauseAnimation(false);
  Expect(pick.AdvanceAnimation(.2)&&!pick.Animated&&!pick.AdvanceAnimation(.2),"Finalização não dispara duas vezes");
  var dup=pick.NewInstance();dup.Clips[0].Frames[0].Duration=211;
  Expect(pick.Clips[0].Frames[0].Duration==100&&!dup.Animated,"Dados do clipe independentes entre instâncias");
  var region=new SpriteFrame{Columns=3,Rows=2,Column=2,Row=1}.Region(p.Assets[2].Image);
  Expect(region.Right==128&&region.Bottom==128&&region.Width==43,"Recorte sem perda da última coluna de folha ímpar");
  Expect(p.Uses(p.Assets[3]).Any(u=>u.StartsWith("Animação")),"Referências de quadros impedem remoção da imagem");
  var file=Path.Combine(dir,"animacao.ely");p.Save(file);SetProject(Project.Load(file),file);
  Expect(pick.Clips[0].PingPong&&pick.DefaultClip=="Navegar"&&pick.CurrentFrame.AssetId==p.Assets[2].ResourceId,"Animação no projeto XML");
  var sheet=p.Assets[2];var oldBytes=sheet.Data;var oldImage=sheet.Image;
  var active=pick.Clips[0].Frames[0];int cols=active.Columns;active.Columns=2;
  using(var tiny=new Bitmap(1,1))using(var bytes=new MemoryStream()){
   tiny.Save(bytes,System.Drawing.Imaging.ImageFormat.Png);bool rejected=false;
   try{ReplaceMedia(sheet,bytes.ToArray());}catch(InvalidDataException){rejected=true;}
   Expect(rejected&&sheet.Data==oldBytes&&sheet.Image==oldImage&&sheet.Image.Width==128,"Reimportar folha pequena demais preserva a imagem original");
  }
  active.Columns=cols;
  CaptureView(dir,"animacao");
  SetProject(Project.ClassicFixture(),null);
 }
}
