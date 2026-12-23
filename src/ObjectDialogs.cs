using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// A sheet the user can click. It keeps square pixels and scrolls inside its host.
sealed class SheetPicker:Surface {
 internal Bitmap Art;
 internal int Columns=1,Rows=1;
 internal Func<int,int,string> Mark;
 internal Action<int,int,MouseButtons> Picked;
 internal void Fit(){
  if(Art==null||Parent==null)return;
  float k=Math.Min((Parent.ClientSize.Width-2f)/Art.Width,(Parent.ClientSize.Height-2f)/Art.Height);
  float cell=Math.Min((float)Art.Width/Columns,(float)Art.Height/Rows);
  if(cell*k<22)k=22/cell;
  k=Math.Max(.02f,Math.Min(16,k));
  Size=new Size(Math.Max(1,Math.Min(30000,(int)(Art.Width*k))),Math.Max(1,Math.Min(30000,(int)(Art.Height*k))));
  Location=new Point(Math.Max(0,(Parent.ClientSize.Width-Width)/2),Math.Max(0,(Parent.ClientSize.Height-Height)/2));
  Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  if(Art==null)return;
  var g=e.Graphics;g.InterpolationMode=Width>=Art.Width?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(Art,new Rectangle(0,0,Width,Height));
  float w=(float)Width/Columns,h=(float)Height/Rows;
  if(Columns*Rows>1)using(var pen=new Pen(Color.FromArgb(70,255,255,255))){
   for(int x=1;x<Columns;x++)g.DrawLine(pen,x*w,0,x*w,Height);
   for(int y=1;y<Rows;y++)g.DrawLine(pen,0,y*h,Width,y*h);
  }
  if(Mark==null)return;
  using(var gold=new Pen(Color.Gold,2))using(var back=new SolidBrush(Color.FromArgb(210,24,25,32)))
  for(int y=0;y<Rows;y++)for(int x=0;x<Columns;x++){
   string text=Mark(x,y);if(text==null)continue;
   g.DrawRectangle(gold,x*w+1,y*h+1,w-2,h-2);
   if(text!=""){var size=g.MeasureString(text,Font);g.FillRectangle(back,x*w+2,y*h+2,size.Width,size.Height);g.DrawString(text,Font,Brushes.Gold,x*w+2,y*h+2);}
  }
 }
 protected override void OnMouseDown(MouseEventArgs e){
  base.OnMouseDown(e);if(Picked==null||e.X<0||e.Y<0||e.X>=Width||e.Y>=Height)return;
  Picked(Math.Min(Columns-1,e.X*Columns/Width),Math.Min(Rows-1,e.Y*Rows/Height),e.Button);
 }
}
partial class Studio {
 Label Hint(Control d,string text,int x,int y,int w,int h){var label=Put(d,new Label{Text=text},x,y,w,h);label.ForeColor=dim;return label;}
 NumericUpDown Field(Control d,string text,int x,int y,int labelWidth,int value,int min,int max,int width=76){
  var label=Title(d,text,x,y,labelWidth);label.Font=Face(9);
  return Put(d,new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value)),BackColor=ink},x+labelWidth,y+1,width,26);
 }
 SheetPicker Sheet(Control d,int x,int y,int w,int h){
  var host=Put(d,new Panel{AutoScroll=true},x,y,w,h);host.BackColor=ink;
  var picker=new SheetPicker{Font=Font,Cursor=Cursors.Hand,BackColor=ink};host.Controls.Add(picker);return picker;
 }
 Asset AssetById(string id){return p.Assets.Find(a=>!a.Audio&&a.ResourceId==id);}
 static string UniqueText(string basis,IEnumerable<string> used){
  var set=new HashSet<string>(used,StringComparer.OrdinalIgnoreCase);string name=basis;for(int n=2;set.Contains(name);n++)name=basis+" "+n;return name;
 }
 void DrawFrame(Graphics g,SpriteFrame frame,RectangleF box,bool tight=false){
  var asset=frame==null?null:AssetById(frame.AssetId);if(asset==null)return;
  var region=frame.Region(asset.Image);if(region.Width<1||region.Height<1)return;
  if(tight)region=TightRegion(asset.Image,region);
  float k=Math.Min(box.Width/region.Width,box.Height/region.Height),w=region.Width*k,h=region.Height*k;
  g.InterpolationMode=k>=1?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(asset.Image,new RectangleF(box.X+(box.Width-w)/2,box.Y+(box.Height-h)/2,w,h),region,GraphicsUnit.Pixel);
 }

 // New object ---------------------------------------------------------
 Prefab NewObjectDialog(string group,Asset image){
  Prefab made=null;int template=image==null?0:1;
  using(var d=Config(BF("New object","Novo objeto"),430)){
   d.ClientSize=new Size(640,430);
   Title(d,BF("Name","Nome"),20,16,200).ForeColor=mint;
   var name=Put(d,new TextBox{Text=FreeObjectName(image==null?BF("Object","Objeto"):System.IO.Path.GetFileNameWithoutExtension(image.Name),"")},26,50,222,24);StyleField(name);
   Title(d,BF("Image","Imagem"),20,88,200).ForeColor=mint;
   var strip=Put(d,new CheckBox(),20,360,250,28);
   var box=Put(d,new Surface{Cursor=Cursors.Hand},20,118,234,196);box.BackColor=ink;
   box.Paint+=(s,e)=>{
    if(image!=null)DrawFrame(e.Graphics,new SpriteFrame{AssetId=image.ResourceId,Columns=strip.Checked?StripFrames(image.Image):1},new RectangleF(8,8,box.Width-16,box.Height-16),strip.Checked);
    else TextRenderer.DrawText(e.Graphics,BF("Click to choose\n(optional)","Clique para escolher\n(opcional)"),Font,box.ClientRectangle,dim,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak);
   };
   strip.CheckedChanged+=delegate{box.Invalidate();};
   Action look=()=>{int n=image==null||AseFile.IsArt(image.Name)?1:StripFrames(image.Image);strip.Visible=n>1;strip.Checked=n>1;strip.Text=BF("Animation with "+n+" frames","Animação com "+n+" quadros");};look();
   bool typed=false;name.KeyPress+=delegate{typed=true;};
   Action choose=()=>{
    var picked=BrowseImage(image,d);if(picked==null)return;image=picked;look();
    if(!typed)name.Text=FreeObjectName(System.IO.Path.GetFileNameWithoutExtension(image.Name),"");box.Invalidate();
   };
   box.Click+=delegate{Safe(choose);};
   Btn(d,BF("Choose image…","Escolher imagem…"),20,322,234,choose);
   Title(d,BF("Start as","Começar como"),284,16,320).ForeColor=mint;
   string[] titles={BF("Empty","Vazio"),BF("Scenery to paint","Cenário para pintar"),BF("Terrain","Terreno"),BF("Character","Personagem")};
   string[] notes={BF("Add everything yourself.","Você adiciona tudo depois."),BF("Trees, rocks, flowers. Comes with a brush.","Árvores, pedras, flores. Já vem com pincel."),
    BF("Ground that joins by itself. Opens autotiling.","Chão que se encaixa sozinho. Abre o autotiling."),BF("Collider, keyboard movement and camera.","Colisor, movimento no teclado e câmera.")};
   var rows=new Surface[4];
   for(int i=0;i<4;i++){
    int n=i;var row=rows[i]=Put(d,new Surface{Cursor=Cursors.Hand},284,48+i*70,336,64);
    row.Paint+=(s,e)=>{
     EditorShape.Fill(e.Graphics,new Rectangle(0,0,row.Width,row.Height),n==template?active:tile,9);
     using(var f=Face(10,true))TextRenderer.DrawText(e.Graphics,titles[n],f,new Rectangle(14,8,310,24),n==template?mint:Color.WhiteSmoke,TextFormatFlags.Left|TextFormatFlags.NoPrefix);
     TextRenderer.DrawText(e.Graphics,notes[n],Font,new Rectangle(14,33,316,24),n==template?Color.White:dim,TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    };
    row.Click+=delegate{template=n;foreach(var r in rows)r.Invalidate();};
   }
   var warning=Put(d,new Label(),284,332,336,24);warning.ForeColor=Color.LightSalmon;
   d.CancelButton=Btn(d,Ui.T("Cancel"),370,380,116,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Create"),496,380,124,()=>{
    string text=name.Text.Trim();
    try{p.UniqueName(text,"");}catch(System.IO.InvalidDataException){warning.Text=BF("Empty or repeated name. Choose another.","Nome vazio ou repetido. Escolha outro.");name.Focus();return;}
    if(template>0&&image==null){warning.Text=BF("Choose an image for this type.","Escolha uma imagem para este tipo.");return;}
    BeginBatch(BF("New object","Novo objeto"));
    try{made=NewObject(group,image,text);if(strip.Visible&&strip.Checked&&template!=2)CutStrip(made,image);}finally{EndBatch();}
    d.DialogResult=DialogResult.OK;
   },true);
   d.Shown+=delegate{name.Focus();name.SelectAll();};
   PrepareTestDialog(d);if(d.ShowDialog(this)!=DialogResult.OK||made==null)return made;
  }
  ApplyTemplate(made,template);return made;
 }
 // The first frame becomes the content and the whole strip becomes its animation.
 void CutStrip(Prefab model,Asset image){
  var d=model.Blueprint.Copy();var sprite=d.Sprites[0];sprite.Frame.Columns=StripFrames(image.Image);sprite.Frame.Column=0;
  var clip=StripClip(image,BF("Animation","Animação"));d.Clips.Add(clip);FitToContents(d);ApplyClipStart(d,clip,true);CommitObject(model,d);
 }
 void ApplyTemplate(Prefab model,int template){
  if(template==1)SaveObjectBrush(model,DefaultObjectBrush(model));
  if(template==2)AutoTileDialog(model);
  if(template==3){
   var d=model.Blueprint.Copy();FitCollider(d);d.KeyboardControl=true;d.CameraTarget=true;CommitObject(model,d);
  }
 }

 // One content --------------------------------------------------------
 void ContentDialog(Prefab model,string id){
  var d0=model.Blueprint.Copy();var sprite=d0.Sprites.Find(s=>s.Id==id);bool fresh=sprite==null;
  if(fresh){
   if(!HaveImages())return;
   var image=BrowseImage(null,this);if(image==null)return;
   bool first=d0.Sprites.Count==0;sprite=AddObjectSprite(d0,image);if(sprite.Animation=="")sprite.Frame.Columns=StripFrames(image.Image);
   if(first){d0.ObjectSpriteId=sprite.Id;FitToContents(d0);}
  }
  var frame=sprite.Frame;bool loading=false,principal=d0.ObjectSpriteId==sprite.Id;
  using(var d=Config((fresh?BF("New content","Novo conteúdo"):BF("Content","Conteúdo"))+" • "+model.Name,520)){
   d.ClientSize=new Size(820,520);
   Title(d,BF("Click the piece you want","Clique no pedaço que você quer"),20,12,480).ForeColor=mint;
   var sheet=Sheet(d,20,44,500,410);
   var note=Hint(d,"",20,462,500,24);
   Title(d,BF("Name","Nome"),544,12,200).ForeColor=mint;
   var name=Put(d,new TextBox{Text=sprite.Name},550,46,246,24);StyleField(name);
   var change=Btn(d,BF("Change image…","Trocar imagem…"),544,82,258,()=>{
    var image=BrowseImage(AssetById(frame.AssetId),d);if(image==null)return;
    frame.AssetId=image.ResourceId;frame.Columns=StripFrames(image.Image);frame.Rows=1;frame.Column=frame.Row=0;sheet.Art=image.Image;loading=true;d.Tag=null;loading=false;RefreshContent(d);
   });
   Title(d,BF("Cut the image","Cortar a imagem"),544,126,250).ForeColor=mint;
   var cols=Field(d,Ui.T("Columns"),544,156,176,frame.Columns,1,1024);
   var rows=Field(d,Ui.T("Rows"),544,190,176,frame.Rows,1,1024);
   var pixels=Field(d,BF("or piece size (px)","ou tamanho do pedaço (px)"),544,224,176,0,0,4096);
   Title(d,BF("In the object","No objeto"),544,268,250).ForeColor=mint;
   var weight=Field(d,BF("Chance in the brush","Chance no pincel"),544,298,176,sprite.Weight,0,10000);
   var chance=Hint(d,"",544,326,258,22);
   var main=Put(d,new CheckBox{Text=BF("Main image of the object","Imagem principal do objeto"),Checked=principal,Enabled=!principal},544,350,258,28);
   Title(d,BF("Animation","Animação"),544,386,84).Font=Face(9);
   var clip=Put(d,new GraphiteCombo(),630,386,172,28);InitList(clip);
   clip.Items.Add(BF("None","Nenhuma"));clip.Items.AddRange(d0.Clips.Select(c=>(object)c.Name).ToArray());clip.SelectedIndex=Math.Max(0,clip.Items.IndexOf(sprite.Animation));
   Action refresh=()=>{
    var image=AssetById(frame.AssetId).Image;loading=true;
    cols.Value=frame.Columns;rows.Value=frame.Rows;
    pixels.Value=Math.Max(0,Math.Min(4096,image.Width/frame.Columns));loading=false;
    sheet.Art=image;sheet.Columns=frame.Columns;sheet.Rows=frame.Rows;sheet.Fit();
    var r=frame.Region(image);note.Text=image.Width+" × "+image.Height+" px   •   "+BF("piece ","pedaço ")+r.Width+" × "+r.Height+" px";
    double total=d0.Sprites.Sum(s=>s==sprite?(double)weight.Value:s.Weight);
    chance.Text=total<=0?"":"≈ "+(100*(double)weight.Value/total).ToString("0.#")+"%  "+BF("of the draws","dos sorteios");
   };
   contentRefresh=refresh;
   Action cut=()=>{
    if(loading)return;var image=AssetById(frame.AssetId).Image;
    frame.Columns=Math.Min((int)cols.Value,image.Width);frame.Rows=Math.Min((int)rows.Value,image.Height);
    frame.Column=Math.Min(frame.Column,frame.Columns-1);frame.Row=Math.Min(frame.Row,frame.Rows-1);refresh();
   };
   cols.ValueChanged+=delegate{cut();};rows.ValueChanged+=delegate{cut();};
   pixels.ValueChanged+=delegate{
    if(loading||pixels.Value<1)return;var image=AssetById(frame.AssetId).Image;loading=true;
    cols.Value=Math.Max(1,Math.Min(1024,image.Width/(int)pixels.Value));rows.Value=Math.Max(1,Math.Min(1024,image.Height/(int)pixels.Value));loading=false;cut();
   };
   weight.ValueChanged+=delegate{refresh();};
   sheet.Mark=(x,y)=>x==frame.Column&&y==frame.Row?"":null;
   sheet.Picked=(x,y,b)=>{frame.Column=x;frame.Row=y;refresh();};
   d.CancelButton=Btn(d,Ui.T("Cancel"),544,470,116,d.Close);
   d.AcceptButton=Btn(d,fresh?BF("Add","Adicionar"):Ui.T("Apply"),670,470,132,()=>{
    string text=name.Text.Trim();
    if(text==""||d0.Sprites.Any(s=>s!=sprite&&String.Equals(s.Name,text,StringComparison.OrdinalIgnoreCase))){Message(BF("Empty or repeated name.","Nome vazio ou repetido."));name.Focus();return;}
    sprite.Name=text;sprite.Weight=(int)weight.Value;sprite.Animation=clip.SelectedIndex>0?(string)clip.SelectedItem:"";
    if(main.Checked&&!principal)d0.ObjectSpriteId=sprite.Id;
    if(d0.Sprites.Count==1||main.Checked&&(fresh||!principal))FitToContents(d0);
    if(CommitObject(model,d0,null,null,"content",sprite.Id))d.DialogResult=DialogResult.OK;
   },true);
   refresh();PrepareTestDialog(d);d.ShowDialog(this);contentRefresh=null;
  }
 }
 Action contentRefresh;
 void RefreshContent(Form d){if(contentRefresh!=null)contentRefresh();}

 // One animation ------------------------------------------------------
 void RenameClip(Item item,string from,string to){
  foreach(var s in item.Sprites)if(s.Animation==from)s.Animation=to;
  foreach(var s in item.Animator.States)if(s.Clip==from)s.Clip=to;
  if(item.DefaultClip==from)item.DefaultClip=to;
 }
 void ClipDialog(Prefab model,string id){
  if(!HaveImages())return;
  var item=model.Blueprint.Copy();var clip=item.Clips.Find(c=>c.Name==id);bool fresh=clip==null;
  var source=item.SelectedSprite!=null?AssetById(item.SelectedSprite.Frame.AssetId):IsPlaceholder(item.Art)?null:p.Assets[item.Art];
  if(!fresh&&clip.Frames.Count>0)source=AssetById(clip.Frames[0].AssetId)??source;
  if(source==null){source=BrowseImage(null,this);if(source==null)return;}
  if(fresh){clip=new SpriteClip{Name=UniqueText(BF("Animation","Animação"),item.Clips.Select(c=>c.Name))};item.Clips.Add(clip);}
  string original=clip.Name;int chosen=clip.Frames.Count>0?0:-1;bool loading=false;
  using(var d=Config((fresh?BF("New animation","Nova animação"):BF("Animation","Animação"))+" • "+model.Name,600))
  using(var timer=new Timer{Interval=30}){
   d.ClientSize=new Size(900,600);
   Title(d,BF("Click the frames in order","Clique nos quadros na ordem"),20,12,330).ForeColor=mint;
   var sheet=Sheet(d,20,44,560,320);
   Btn(d,BF("Change image…","Trocar imagem…"),20,372,150,()=>{var image=BrowseImage(source,d);if(image!=null){source=image;d.Text=d.Text;clipGuess();}});
   var cols=Field(d,Ui.T("Columns"),190,374,64,1,1,1024,60);var rows=Field(d,Ui.T("Rows"),330,374,54,1,1,1024,60);
   Title(d,BF("Frames","Quadros"),20,414,110).ForeColor=mint;
   var strip=Put(d,new Panel{AutoScroll=true},20,444,560,96);strip.BackColor=ink;
   var frames=new Surface{BackColor=ink,Cursor=Cursors.Hand,Size=new Size(10,72)};strip.Controls.Add(frames);
   Title(d,BF("Preview","Prévia"),604,12,200).ForeColor=mint;
   var preview=Put(d,new Surface(),604,44,276,206);preview.BackColor=ink;
   Title(d,BF("Name","Nome"),604,262,70).Font=Face(9);
   var name=Put(d,new TextBox{Text=clip.Name},684,266,190,22);StyleField(name);
   var speed=Field(d,BF("Frames per second","Quadros por segundo"),604,300,190,clip.Frames.Count==0?8:Math.Max(1,Math.Min(120,(int)Math.Round(1000.0/Math.Max(8,clip.Frames[0].Duration)))),1,120,86);
   var duration=Field(d,BF("Only this frame (ms)","Só este quadro (ms)"),604,334,190,100,8,60000,86);
   var loop=Put(d,new CheckBox{Text=BF("Repeat","Repetir"),Checked=clip.Loop},604,372,130,28);
   var bounce=Put(d,new CheckBox{Text=BF("Back and forth","Vai e volta"),Checked=clip.PingPong},740,372,140,28);
   bool starts=fresh?item.Clips.Count==1:item.DefaultClip==clip.Name;
   var start=Put(d,new CheckBox{Text=BF("Play when the object appears","Tocar quando o objeto aparece"),Checked=starts},604,402,276,28);
   Hint(d,BF("Right-click a frame in the sheet to take it out.","Botão direito em um quadro da imagem tira ele."),604,440,276,44);
   var actor=new Item();
   Action play=()=>{actor.Clips.Clear();actor.Clips.Add(clip);actor.StopAnimation();if(clip.Frames.Count>0)actor.PlayAnimation(clip.Name,true);preview.Invalidate();};
   Action refresh=()=>{
    chosen=Math.Max(-1,Math.Min(chosen,clip.Frames.Count-1));if(chosen<0&&clip.Frames.Count>0)chosen=0;
    frames.Size=new Size(Math.Max(10,clip.Frames.Count*70+6),72);frames.Invalidate();sheet.Invalidate();
    loading=true;duration.Enabled=chosen>=0;if(chosen>=0)duration.Value=Math.Max(8,Math.Min(60000,clip.Frames[chosen].Duration));loading=false;play();
   };
   Action split=()=>{if(loading)return;sheet.Art=source.Image;sheet.Columns=Math.Min((int)cols.Value,source.Image.Width);sheet.Rows=Math.Min((int)rows.Value,source.Image.Height);sheet.Fit();};
   clipGuess=()=>{
    int w=source.Image.Width,h=source.Image.Height,c=1,r=1;
    var known=clip.Frames.FirstOrDefault(f=>f.AssetId==source.ResourceId);
    if(known!=null){c=known.Columns;r=known.Rows;}
    else if(item.SelectedSprite!=null&&item.SelectedSprite.Frame.AssetId==source.ResourceId&&item.SelectedSprite.Frame.Columns*item.SelectedSprite.Frame.Rows>1){c=item.SelectedSprite.Frame.Columns;r=item.SelectedSprite.Frame.Rows;}
    else if(StripFrames(source.Image)>1)c=StripFrames(source.Image);
    else if(w>h&&w%h==0)c=w/h;
    loading=true;cols.Value=Math.Min(1024,c);rows.Value=Math.Min(1024,r);loading=false;split();
   };
   cols.ValueChanged+=delegate{split();};rows.ValueChanged+=delegate{split();};
   Func<SpriteFrame,int,int,bool> same=(f,x,y)=>f.AssetId==source.ResourceId&&f.Columns==sheet.Columns&&f.Rows==sheet.Rows&&f.Column==x&&f.Row==y;
   sheet.Mark=(x,y)=>{var hits=Enumerable.Range(0,clip.Frames.Count).Where(i=>same(clip.Frames[i],x,y)).Take(3).Select(i=>(i+1).ToString()).ToArray();return hits.Length==0?null:String.Join(",",hits);};
   Action<int,int> append=(x,y)=>{if(clip.Frames.Count<4096)clip.Frames.Add(new SpriteFrame{AssetId=source.ResourceId,Columns=sheet.Columns,Rows=sheet.Rows,Column=x,Row=y,Duration=Math.Max(8,(int)Math.Round(1000m/speed.Value))});};
   sheet.Picked=(x,y,b)=>{
    if(b==MouseButtons.Right){int i=clip.Frames.FindLastIndex(f=>same(f,x,y));if(i>=0)clip.Frames.RemoveAt(i);}else{append(x,y);chosen=clip.Frames.Count-1;}
    refresh();
   };
   Btn(d,BF("+ Whole sheet","+ Folha inteira"),462,372,118,()=>{for(int y=0;y<sheet.Rows;y++)for(int x=0;x<sheet.Columns;x++)append(x,y);refresh();});
   frames.Paint+=(s,e)=>{
    for(int i=0;i<clip.Frames.Count;i++){
     var box=new Rectangle(4+i*70,3,66,66);EditorShape.Fill(e.Graphics,box,i==chosen?active:tile,7);
     DrawFrame(e.Graphics,clip.Frames[i],new RectangleF(box.X+5,box.Y+5,56,56));
     TextRenderer.DrawText(e.Graphics,(i+1).ToString(),objectInfo.Font,new Point(box.X+3,box.Y+2),i==chosen?mint:dim);
    }
   };
   frames.MouseDown+=(s,e)=>{int i=(e.X-4)/70;if(i>=0&&i<clip.Frames.Count){chosen=i;refresh();}};
   Action<int> shift=step=>{if(chosen<0||chosen+step<0||chosen+step>=clip.Frames.Count)return;var f=clip.Frames[chosen];clip.Frames.RemoveAt(chosen);chosen+=step;clip.Frames.Insert(chosen,f);refresh();};
   Btn(d,"◀",20,552,44,()=>shift(-1));Btn(d,"▶",70,552,44,()=>shift(1));
   Btn(d,BF("Remove frame","Tirar quadro"),122,552,130,()=>{if(chosen>=0){clip.Frames.RemoveAt(chosen);refresh();}});
   Btn(d,Ui.T("Clear"),260,552,90,()=>{clip.Frames.Clear();refresh();});
   speed.ValueChanged+=delegate{foreach(var f in clip.Frames)f.Duration=Math.Max(8,(int)Math.Round(1000m/speed.Value));refresh();};
   duration.ValueChanged+=delegate{if(!loading&&chosen>=0){clip.Frames[chosen].Duration=(int)duration.Value;play();}};
   loop.CheckedChanged+=delegate{clip.Loop=loop.Checked;play();};bounce.CheckedChanged+=delegate{clip.PingPong=bounce.Checked;play();};
   preview.Paint+=(s,e)=>{if(clip.Frames.Count>0)DrawFrame(e.Graphics,clip.Frames[Math.Min(actor.FrameIndex,clip.Frames.Count-1)],new RectangleF(8,8,preview.Width-16,preview.Height-16));};
   var watch=System.Diagnostics.Stopwatch.StartNew();
   timer.Tick+=delegate{double dt=watch.Elapsed.TotalSeconds;watch.Restart();actor.AdvanceAnimation(dt);preview.Invalidate();};
   d.CancelButton=Btn(d,Ui.T("Cancel"),624,552,116,d.Close);
   Btn(d,fresh?BF("Add","Adicionar"):Ui.T("Apply"),750,552,130,()=>{
    string text=name.Text.Trim();
    if(text==""||item.Clips.Any(c=>c!=clip&&String.Equals(c.Name,text,StringComparison.OrdinalIgnoreCase)))throw new Exception(BF("Empty or repeated name.","Nome vazio ou repetido."));
    if(clip.Frames.Count==0)throw new Exception(BF("Click at least one frame in the image.","Clique em pelo menos um quadro da imagem."));
    if(!fresh)RenameClip(item,original,text);clip.Name=text;ApplyClipStart(item,clip,start.Checked);
    if(CommitObject(model,item,null,null,"animation",text))d.DialogResult=DialogResult.OK;
   },true);
   clipGuess();refresh();timer.Start();PrepareTestDialog(d);d.ShowDialog(this);clipGuess=null;
  }
 }
 Action clipGuess;
 void ApplyClipStart(Item item,SpriteClip clip,bool start){
  var main=item.SelectedSprite;
  if(start){item.DefaultClip=clip.Name;if(main!=null)main.Animation=clip.Name;}
  else{if(item.DefaultClip==clip.Name)item.DefaultClip="";if(main!=null&&main.Animation==clip.Name)main.Animation="";}
  if(IsPlaceholder(item.Art)&&clip.Frames.Count>0){
   var frame=clip.Frames[0];var art=AssetById(frame.AssetId);var size=frame.Region(art.Image);
   item.Art=p.Assets.IndexOf(art);item.Width=Math.Max(1,Math.Min(8192,size.Width));item.Height=Math.Max(1,Math.Min(8192,size.Height));
  }
 }

 // Collider -----------------------------------------------------------
 void FitCollider(Item item){
  var box=VisibleBox(item);item.Collidable=true;
  item.ColliderWidth=Math.Max(1,(int)box.Width);item.ColliderHeight=Math.Max(1,(int)box.Height);item.OffsetX=(int)(box.X+box.Width/2);item.OffsetY=(int)(box.Y+box.Height/2);
 }
 bool ColliderDialog(Item item,string title){
  bool ok=false;
  using(var d=Config(BF("Collider","Colisor")+" • "+title,470)){
   d.ClientSize=new Size(760,470);
   Title(d,BF("Drag over the image to draw the solid part","Arraste sobre a imagem para desenhar a parte sólida"),20,12,480).ForeColor=mint;
   var pad=Put(d,new Surface{Cursor=Cursors.Cross},20,44,460,400);pad.BackColor=ink;
   float k=Math.Min(400f/Math.Max(1,item.Width),340f/Math.Max(1,item.Height));
   Title(d,BF("Shape","Forma"),504,12,200).ForeColor=mint;
   var shape=Put(d,new GraphiteCombo(),504,44,236,28);InitList(shape);shape.Items.AddRange(new object[]{Ui.T("Box"),Ui.T("Circle")});shape.SelectedIndex=(int)item.Body.Shape;
   var w=Field(d,Ui.T("Width"),504,84,150,item.BoxWidth,1,8192,86);var h=Field(d,Ui.T("Height"),504,118,150,item.BoxHeight,1,8192,86);
   var x=Field(d,BF("Move sideways","Mover para o lado"),504,152,150,item.OffsetX,-8192,8192,86);var y=Field(d,BF("Move up or down","Mover na vertical"),504,186,150,item.OffsetY,-8192,8192,86);
   bool loading=false;var seen=VisibleBox(item);
   Action<double,double,double,double> set=(ww,hh,xx,yy)=>{loading=true;w.Value=(decimal)Math.Max(1,Math.Min(8192,Math.Round(ww)));h.Value=(decimal)Math.Max(1,Math.Min(8192,Math.Round(hh)));x.Value=(decimal)Math.Round(xx);y.Value=(decimal)Math.Round(yy);loading=false;pad.Invalidate();};
   Btn(d,BF("Whole image","Imagem inteira"),504,226,114,()=>set(seen.Width,seen.Height,seen.X+seen.Width/2,seen.Y+seen.Height/2));
   Btn(d,BF("Only the base","Só a base"),626,226,114,()=>set(seen.Width*.45,seen.Height*.16,seen.X+seen.Width/2,seen.Bottom-seen.Height*.1));
   var trigger=Put(d,new CheckBox{Text=BF("Only detects, does not block","Só detecta, não bloqueia"),Checked=item.IsTrigger},504,270,236,28);
   Hint(d,BF("Only the base suits trees and houses: the player walks behind them.","Só a base combina com árvores e casas: o jogador passa por trás delas."),504,306,236,64);
   foreach(var n in new[]{w,h,x,y})n.ValueChanged+=delegate{if(!loading)pad.Invalidate();};
   shape.SelectedIndexChanged+=delegate{pad.Invalidate();};
   pad.Paint+=(s,e)=>{
    var g=e.Graphics;var frame=item.CurrentFrame??new SpriteFrame{AssetId=p.Assets[item.Art].ResourceId};var asset=AssetById(frame.AssetId);
    g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    if(asset!=null)g.DrawImage(asset.Image,new RectangleF(230-item.Width*k/2,200-item.Height*k/2,item.Width*k,item.Height*k),frame.Region(asset.Image),GraphicsUnit.Pixel);
    var box=new RectangleF(230+((float)x.Value-(float)w.Value/2)*k,200+((float)y.Value-(float)h.Value/2)*k,(float)w.Value*k,(float)h.Value*k);
    g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var fill=new SolidBrush(Color.FromArgb(80,Color.SpringGreen)))using(var pen=new Pen(Color.SpringGreen,2)){
     if(shape.SelectedIndex==1){g.FillEllipse(fill,box);g.DrawEllipse(pen,box);}else{g.FillRectangle(fill,box);g.DrawRectangle(pen,box.X,box.Y,box.Width,box.Height);}
    }
   };
   Point? from=null;
   pad.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)from=e.Location;};
   pad.MouseMove+=(s,e)=>{
    if(!from.HasValue||Math.Abs(e.X-from.Value.X)<3&&Math.Abs(e.Y-from.Value.Y)<3)return;
    set(Math.Abs(e.X-from.Value.X)/k,Math.Abs(e.Y-from.Value.Y)/k,((e.X+from.Value.X)/2.0-230)/k,((e.Y+from.Value.Y)/2.0-200)/k);
   };
   pad.MouseUp+=delegate{from=null;};
   d.CancelButton=Btn(d,Ui.T("Cancel"),504,412,106,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),620,412,120,()=>{
    item.Collidable=true;item.IsTrigger=trigger.Checked;item.Body.Shape=(Asteria.ColliderKind)shape.SelectedIndex;
    bool full=w.Value==item.Width&&h.Value==item.Height&&x.Value==0&&y.Value==0;
    item.ColliderWidth=full?0:(int)w.Value;item.ColliderHeight=full?0:(int)h.Value;item.OffsetX=(int)x.Value;item.OffsetY=(int)y.Value;
    ok=true;d.DialogResult=DialogResult.OK;
   },true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
  return ok;
 }

 // Rigid body ---------------------------------------------------------
 bool BodyDialog(Item item,string title){
  bool ok=false;var b=item.Body;
  using(var d=Config(BF("Rigid body","Corpo rígido")+" • "+title,480)){
   d.ClientSize=new Size(620,480);
   Title(d,BF("Start from","Começar de"),20,12,200).ForeColor=mint;
   Title(d,BF("How it moves","Como se move"),20,96,270).ForeColor=mint;
   var mode=Put(d,new GraphiteCombo(),20,126,270,28);InitList(mode);mode.Items.AddRange(new object[]{BF("By physics (falls, pushes)","Pela física (cai, empurra)"),BF("At its own speed","Na própria velocidade")});
   mode.SelectedIndex=b.Mode==Asteria.BodyMode.Kinematic?1:0;
   var gravity=Field(d,BF("Gravity (%)","Gravidade (%)"),20,166,180,b.GravityScale,-2000,2000,90);var mass=Field(d,BF("Weight (100 = normal)","Peso (100 = normal)"),20,200,180,b.Mass,1,100000,90);
   var drag=Field(d,BF("Slows down","Freia sozinho"),20,234,180,b.Drag,0,10000,90);var bounce=Field(d,BF("Bounce (%)","Quica (%)"),20,268,180,b.Bounce,0,100,90);
   Title(d,BF("Speed when it appears (px/s)","Velocidade ao aparecer (px/s)"),326,96,274).ForeColor=mint;
   var vx=Field(d,BF("Sideways","Para o lado"),326,126,180,b.InitialX,-100000,100000,90);var vy=Field(d,BF("Down (+) or up (−)","Para baixo (+) ou cima (−)"),326,160,180,b.InitialY,-100000,100000,90);
   var inside=Put(d,new CheckBox{Text=BF("Cannot leave the scene","Não sai da cena"),Checked=b.ClampCollider},326,200,274,28);
   var ghost=Put(d,new CheckBox{Text=BF("Goes through solid tiles","Atravessa tiles sólidos"),Checked=b.IgnoreTiles},326,230,274,28);
   Title(d,BF("Advanced","Avançado"),20,314,200).ForeColor=mint;
   var group=Field(d,BF("Collision group (0 to 15)","Grupo de colisão (0 a 15)"),20,344,180,b.Group,0,15,90);var mask=Field(d,BF("Hits groups (mask)","Bate nos grupos (máscara)"),326,344,180,b.Mask,0,65535,90);
   Hint(d,BF("Add a Collider too, or it will pass through everything.","Adicione também um Colisor, senão ele atravessa tudo."),20,386,580,26).ForeColor=item.Collidable?dim:Color.LightSalmon;
   Action refresh=()=>gravity.Enabled=mass.Enabled=drag.Enabled=mode.SelectedIndex==0;
   mode.SelectedIndexChanged+=delegate{refresh();};
   Action<int,int,int,int> preset=(m,g,f,q)=>{mode.SelectedIndex=m;gravity.Value=g;drag.Value=f;bounce.Value=q;refresh();};
   Btn(d,BF("Falls and lands","Cai no chão"),20,44,184,()=>preset(0,100,0,0));
   Btn(d,BF("Seen from above","Visto de cima"),218,44,184,()=>preset(0,0,600,0));
   Btn(d,BF("Bouncing ball","Bola que quica"),416,44,184,()=>preset(0,100,0,80));
   d.CancelButton=Btn(d,Ui.T("Cancel"),354,428,116,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),480,428,120,()=>{
    b.Mode=mode.SelectedIndex==1?Asteria.BodyMode.Kinematic:Asteria.BodyMode.Dynamic;b.GravityScale=(int)gravity.Value;b.Mass=(int)mass.Value;b.Drag=(int)drag.Value;b.Bounce=(int)bounce.Value;
    b.InitialX=(int)vx.Value;b.InitialY=(int)vy.Value;b.ClampCollider=inside.Checked;b.IgnoreTiles=ghost.Checked;b.Group=(int)group.Value;b.Mask=(int)mask.Value;ok=true;d.DialogResult=DialogResult.OK;
   },true);
   refresh();PrepareTestDialog(d);d.ShowDialog(this);
  }
  return ok;
 }

 // Properties ---------------------------------------------------------
 void ObjectProperties(Prefab model){
  if(run!=null||model==null)return;
  var item=model.Blueprint.Copy();bool brushed=p.ObjectBrush(model)!=null;
  using(var d=Config(BF("Properties","Propriedades")+" • "+model.Name,400)){
   d.ClientSize=new Size(420,400);
   Title(d,BF("Name","Nome"),20,14,120).ForeColor=mint;
   var name=Put(d,new TextBox{Text=model.Name},26,48,368,24);StyleField(name);
   var w=Field(d,Ui.T("Width"),20,90,220,item.Width,1,8192,160);var h=Field(d,Ui.T("Height"),20,124,220,item.Height,1,8192,160);
   var layer=Field(d,Ui.T("Layer")+(brushed?BF(" (set in the brush)"," (mude no pincel)"):""),20,158,220,item.Layer,-9999,9999,160);layer.Enabled=!brushed;
   Title(d,"Tag",20,194,120).Font=Face(9);var tag=Put(d,new TextBox{Text=item.Tag},246,198,148,22);StyleField(tag);
   var keyboard=Put(d,new CheckBox{Text=Ui.T("Keyboard movement"),Checked=item.KeyboardControl},20,236,380,28);
   var camera=Put(d,new CheckBox{Text=Ui.T("Camera target"),Checked=item.CameraTarget},20,266,380,28);
   Hint(d,"ID  "+model.Id,20,304,380,24);
   d.CancelButton=Btn(d,Ui.T("Cancel"),154,348,116,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),280,348,120,()=>{
    if(name.Text.Trim()!=model.Name)RenameObject(model,name.Text.Trim());
    item.Name=model.Name;item.Width=(int)w.Value;item.Height=(int)h.Value;item.Layer=(int)layer.Value;item.Tag=tag.Text.Trim();item.KeyboardControl=keyboard.Checked;item.CameraTarget=camera.Checked;
    if(CommitObject(model,item))d.DialogResult=DialogResult.OK;
   },true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
