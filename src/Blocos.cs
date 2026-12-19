using System;
using System.Linq;
using System.IO;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public class TileCell {
 [XmlAttribute] public int X,Y;
 [XmlAttribute] public string Image;
 [XmlAttribute] public bool Solid;
 [XmlAttribute] public int Column,Row,Columns=1,Rows=1;
 [XmlAttribute] public int Turns;
 [XmlIgnore] internal int Slot;
 public TileCell Copy(){return (TileCell)MemberwiseClone();}
 internal bool Same(TileCell other){
  return other!=null&&other.Image==Image&&other.Solid==Solid&&other.Column==Column&&other.Row==Row&&other.Columns==Columns&&other.Rows==Rows&&other.Turns==Turns;
 }
 public Rectangle Region(Image sheet){
  return Rectangle.FromLTRB(Column*sheet.Width/Columns,Row*sheet.Height/Rows,(Column+1)*sheet.Width/Columns,(Row+1)*sheet.Height/Rows);
 }
}

public class TilePreset {
 public string Name;
 public TileCell Brush;
 public override string ToString(){return Name;}
}
public class TilePlane {
 public string Family;
 public string GroupKey(){return String.IsNullOrEmpty(Family)?Id:Family;}
 public string Id=Guid.NewGuid().ToString("N");
 public string Name="Terreno";
 public int Number,Size=32;
 [XmlArrayItem("Cell")] public List<TileCell> Cells=new List<TileCell>();
 Dictionary<long,TileCell> index;
 static long Key(int x,int y){return ((long)x<<32)|(uint)y;}
 public override string ToString(){return Name+"   •   "+Number+"   /   "+Size+" px";}
 internal void Index(){
  if(index!=null&&index.Count==Cells.Count)return;
  index=new Dictionary<long,TileCell>(Cells.Count);
  for(int i=0;i<Cells.Count;i++){
   var cell=Cells[i];cell.Slot=i;
   var k=Key(cell.X,cell.Y);
   if(index.ContainsKey(k))throw new InvalidDataException("Célula repetida em "+Name);
   index.Add(k,cell);
  }
 }
 internal TileCell Get(int x,int y){
  Index();TileCell value;
  return index.TryGetValue(Key(x,y),out value)?value:null;
 }
 internal bool Set(int x,int y,TileCell brush){
  var before=Get(x,y);var key=Key(x,y);
  if(brush==null){
   if(before==null)return false;
   int i=before.Slot;var last=Cells[Cells.Count-1];
   last.Slot=i;Cells[i]=last;Cells.RemoveAt(Cells.Count-1);
   index.Remove(key);return true;
  }
  if(brush.Same(before))return false;
  var value=brush.Copy();value.X=x;value.Y=y;
  if(before!=null){value.Slot=before.Slot;Cells[value.Slot]=value;}
  else {value.Slot=Cells.Count;Cells.Add(value);}
  index[key]=value;return true;
 }
 internal IEnumerable<TileCell> Area(float left,float top,float right,float bottom){
  int x0=(int)Math.Floor(left/Size),y0=(int)Math.Floor(top/Size);
  int x1=(int)Math.Floor(right/Size),y1=(int)Math.Floor(bottom/Size);
  if((long)(x1-x0+1)*(y1-y0+1)>Cells.Count*2L){
   foreach(var cell in Cells)if(cell.X>=x0&&cell.Y>=y0&&cell.X<=x1&&cell.Y<=y1)yield return cell;
   yield break;
  }
  Index();
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   TileCell value;
   if(index.TryGetValue(Key(x,y),out value))yield return value;
  }
 }
 public bool SolidAt(float x,float y){
  var c=Get((int)Math.Floor(x/Size),(int)Math.Floor(y/Size));return c!=null&&c.Solid;
 }
}
public partial class Scene {
 public List<TilePlane> Maps=new List<TilePlane>();
 internal TilePlane PlaneFor(TilePlane source,int number){
  if(source.Number==number)return source;
  var found=Maps.FirstOrDefault(m=>m.GroupKey()==source.GroupKey()&&m.Number==number);
  if(found!=null)return found;
  var plane=new TilePlane{Family=source.GroupKey(),Name=source.Name,Number=number,Size=source.Size};
  Maps.Add(plane);return plane;
 }
}
public partial class Project {
 public List<TilePreset> Palette=new List<TilePreset>();
 partial void ExtraMapUses(Asset a,List<string> uses){
  foreach(var preset in Palette)if(preset.Brush.Image==a.ResourceId)uses.Add("Paleta / "+preset.Name);
  foreach(var scene in Scenes)foreach(var map in scene.Maps)
   if(map.Cells.Any(c=>c.Image==a.ResourceId))uses.Add(scene.Name+" / Mapa / "+map.Name);
  AdditionalUses(a,uses);
 }
 partial void AdditionalUses(Asset a,List<string> uses);
 partial void ValidateMedia(){
  var images=new HashSet<string>(Assets.Where(a=>!a.Audio).Select(a=>a.ResourceId));
  foreach(var preset in Palette){
   var c=preset.Brush;
   if(c==null||!images.Contains(c.Image)||c.Columns<1||c.Columns>1024||c.Rows<1||c.Rows>1024||c.Column<0||c.Column>=c.Columns||c.Row<0||c.Row>=c.Rows||c.Turns<0||c.Turns>3)throw new InvalidDataException("Pincel inválido na paleta.");
  }
  foreach(var scene in Scenes){
   var ids=new HashSet<string>();
   foreach(var map in scene.Maps){
    if(map==null||map.Size<4||map.Size>1024||!ids.Add(map.Id)||map.Cells.Count>65536)
     throw new InvalidDataException("Mapa inválido em "+scene.Name);
    foreach(var cell in map.Cells){
     if(cell==null||cell.X<0||cell.Y<0||cell.X>2048||cell.Y>2048||!images.Contains(cell.Image)||
      cell.Columns<1||cell.Columns>1024||cell.Rows<1||cell.Rows>1024||cell.Row<0||cell.Row>=cell.Rows||cell.Column<0||cell.Column>=cell.Columns||cell.Turns<0||cell.Turns>3)
      throw new InvalidDataException("Bloco inválido em "+map.Name);
    }
    map.Index();
   }
  }
  ValidateGameSettings();
 }
 partial void ValidateGameSettings();
}

partial class Studio {
 TilePlane paintMap;
 TileCell brush;
 string lastPlane;
 bool stroking,erase,rectangleStroke,mapTouched;
 Point mouseCell,strokeOrigin,lastCell;
 bool Painting{get{return paintMap!=null&&run==null;}}
 Button paintButton;
 int cellsDrawn;
 void PrepareMaps(ContextMenuStrip world){
  Command(world,"Pintar mapa de blocos…",PaintDialog,"B");
  Command(world,"Encerrar pintura",ExitPaint,"Esc",()=>Painting);
  paintButton=Btn(bar,"Blocos",380,7,78,PaintDialog);
  hints.SetToolTip(paintButton,"Escolher pincel e mapa (B). Esc encerra a pintura.");
 }
 void LayoutMaps(){
  paintButton.Visible=bar.Width>=621;
  paintButton.Left=385;
  scaleInfo.Visible=bar.Width>750;
 }
 void ExitPaint(){
  EndStroke();
  paintMap=null;view.Cursor=Cursors.Default;
  if(paintButton!=null){paintButton.Text="Blocos";paintButton.BackColor=tile;paintButton.ForeColor=Color.WhiteSmoke;}
  view.Invalidate();
 }
 void StartPaint(TilePlane map,TileCell style){
  EndDrag();
  paintMap=map;brush=style.Copy();lastPlane=map.Id;
  paintButton.BackColor=mint;paintButton.ForeColor=ink;paintButton.Text="Pincel";
  view.Cursor=Cursors.Cross;view.Focus();
  Message("Pincel • "+map.Name+" • Camada "+map.Number+"  /  Esquerdo pinta • Direito apaga • Shift retângulo • Ctrl amostra • R gira • Esc sai");
  view.Invalidate();
 }
 Point Cell(Point pt){
  var world=Viewport().World(pt);
  return new Point((int)Math.Floor(world.X/paintMap.Size),(int)Math.Floor(world.Y/paintMap.Size));
 }
 bool Inside(Point pos){
  return pos.X>=0&&pos.Y>=0&&pos.X*paintMap.Size<W&&pos.Y*paintMap.Size<H;
 }
 void Stamp(int x,int y){
  if(!Inside(new Point(x,y)))return;
  if(!erase&&paintMap.Cells.Count>=65536&&paintMap.Get(x,y)==null){note.Text="   Limite de 65.536 blocos neste mapa.";return;}
  if(paintMap.Set(x,y,erase?null:brush))mapTouched=true;
 }
 void StrokeLine(Point a,Point b){
  int dx=Math.Abs(b.X-a.X),dy=-Math.Abs(b.Y-a.Y);
  int sx=a.X<b.X?1:-1,sy=a.Y<b.Y?1:-1,err=dx+dy;
  for(;;){
   Stamp(a.X,a.Y);
   if(a==b)break;
   int e=2*err;
   if(e>=dy){err+=dy;a.X+=sx;}
   if(e<=dx){err+=dx;a.Y+=sy;}
  }
 }
 bool PaintStart(MouseEventArgs e){
  if(!Painting)return false;
  if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return true;
  var layer=scene.Layer(paintMap.Number);
  if(layer!=null&&(!layer.Visible||layer.Locked||layer.Opacity==0)){Message("Camada oculta ou bloqueada. Ajuste em Cena → Camadas.");return true;}
  mouseCell=Cell(e.Location);
  if(!Inside(mouseCell))return true;
  if(((testing?Keys.None:ModifierKeys)&Keys.Control)!=0){
   var value=paintMap.Get(mouseCell.X,mouseCell.Y);
   if(value!=null){brush=value.Copy();Message("Amostra copiada • "+mediaById[brush.Image].Name);}
   return true;
  }
  erase=e.Button==MouseButtons.Right;
  rectangleStroke=((testing?Keys.None:ModifierKeys)&Keys.Shift)!=0;
  stroking=true;mapTouched=false;
  strokeOrigin=lastCell=mouseCell;
  if(!testing)view.Capture=true;
  if(!rectangleStroke)Stamp(mouseCell.X,mouseCell.Y);
  view.Invalidate();return true;
 }
 bool PaintMove(MouseEventArgs e){
  if(!Painting)return false;
  mouseCell=Cell(e.Location);
  if(stroking){
   var end=new Point(Math.Max(0,Math.Min((W-1)/paintMap.Size,mouseCell.X)),Math.Max(0,Math.Min((H-1)/paintMap.Size,mouseCell.Y)));
   if(!rectangleStroke)StrokeLine(lastCell,end);
   lastCell=end;
  }
  view.Cursor=Cursors.Cross;view.Invalidate();return true;
 }
 void EndStroke(){
  if(!stroking)return;
  stroking=false;
  if(rectangleStroke&&paintMap!=null){
   int x0=Math.Min(lastCell.X,strokeOrigin.X),x1=Math.Max(lastCell.X,strokeOrigin.X);
   int y0=Math.Min(lastCell.Y,strokeOrigin.Y),y1=Math.Max(lastCell.Y,strokeOrigin.Y);
   if((long)(x1-x0+1)*(y1-y0+1)>65536)Message("Seleção muito grande. Pinte até 65.536 blocos de cada vez.");
   else for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)Stamp(x,y);
  }
  rectangleStroke=false;
  if(mapTouched){mapTouched=false;Track(erase?"Apagar blocos":"Pintar blocos");}
  view.Invalidate();
 }
 void PaintOverlay(Graphics g){
  if(!Painting)return;
  int s=paintMap.Size;
  var clip=Viewport().Clip;
  int minX=Math.Max(0,(int)(clip.Left/s)),minY=Math.Max(0,(int)(clip.Top/s));
  if(s*Zoom>5)using(var pen=new Pen(Color.FromArgb(64,226,228,247),1/Zoom)){
   for(int x=minX*s;x<W&&x<clip.Right;x+=s)g.DrawLine(pen,x,0,x,H);
   for(int y=minY*s;y<H&&y<clip.Bottom;y+=s)g.DrawLine(pen,0,y,W,y);
  }
  using(var fill=new SolidBrush(Color.FromArgb(70,Color.OrangeRed))){
   foreach(var t in paintMap.Area(clip.Left,clip.Top,clip.Right,clip.Bottom))
    if(t.Solid)g.FillRectangle(fill,t.X*s,t.Y*s,s,s);
  }
  var a=rectangleStroke?strokeOrigin:mouseCell;var b=rectangleStroke?lastCell:mouseCell;
  int x0=Math.Min(a.X,b.X)*s,y0=Math.Min(a.Y,b.Y)*s;
  int width=(Math.Abs(a.X-b.X)+1)*s,height=(Math.Abs(a.Y-b.Y)+1)*s;
  using(var fill=new SolidBrush(Color.FromArgb(62,erase&&stroking?Color.Red:mint)))g.FillRectangle(fill,x0,y0,width,height);
  using(var outline=new Pen(mint,2/Zoom))g.DrawRectangle(outline,x0,y0,width,height);
 }
 void RenderMap(Graphics g,TilePlane map,Projection projection){
  var layer=current.Layer(map.Number);
  if(layer!=null&&(!layer.Visible||layer.Opacity==0))return;
  var state=g.Save();var shift=LayerShift(layer,projection);
  g.ResetTransform();
  g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
  var rect=projection.Clip;
  int n=map.Size;
  var alpha=layer==null||layer.Opacity==100?null:Alpha(layer.Opacity);
  foreach(var t in map.Area(rect.Left-shift.X,rect.Top-shift.Y,rect.Right-shift.X,rect.Bottom-shift.Y)){
   var image=mediaById[t.Image].Image;
   var src=t.Region(image);
   if(src.Width<1||src.Height<1)continue;
   // Um único arredondamento por borda compartilhada impede frestas com zoom fracionário.
   var a=projection.Screen(new PointF(t.X*n+shift.X,t.Y*n+shift.Y));
   var b=projection.Screen(new PointF((t.X+1)*n+shift.X,(t.Y+1)*n+shift.Y));
   var target=Rectangle.FromLTRB((int)Math.Round(a.X),(int)Math.Round(a.Y),(int)Math.Round(b.X),(int)Math.Round(b.Y));
   if(target.Width<=0||target.Height<=0)continue;
   GraphicsState rotation=null;
   if(t.Turns!=0){
    rotation=g.Save();
    g.TranslateTransform(t.Turns==3?target.Left:target.Right,t.Turns==1?target.Top:target.Bottom);
    g.RotateTransform(t.Turns*90);
    if(t.Turns%2==1)target=new Rectangle(0,0,target.Height,target.Width);
    else target.Location=Point.Empty;
   }
   g.DrawImage(image,target,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,alpha);
   if(rotation!=null)g.Restore(rotation);cellsDrawn++;
  }
  g.Restore(state);
 }
 // Ordem estável para objetos de uma mesma camada. Scripts podem mudar a camada a qualquer momento.
 Item[] renderInput=new Item[0],renderOrder=new Item[0];
 int[] renderKeys=new int[0];
 Item[] OrderForDisplay(List<Item> objects){
  bool invalid=objects.Count!=renderInput.Length;
  if(!invalid)for(int i=0;i<objects.Count;i++){
   if(objects[i]!=renderInput[i]||objects[i].Camada!=renderKeys[i]){invalid=true;break;}
  }
  if(invalid){
   renderInput=objects.ToArray();renderKeys=objects.Select(o=>o.Camada).ToArray();
   renderOrder=objects.OrderBy(o=>o.Camada).ToArray();
  }
  return renderOrder;
 }
 void RenderLayers(Graphics g,Projection projection){
  cellsDrawn=0;
  var maps=current.Maps.Count<2?current.Maps:current.Maps.OrderBy(m=>m.Number).ToList();
  int index=0;Layer2D layer=null;int number=0;bool first=true;
  foreach(var o in OrderForDisplay(run??scene.Items)){
   if(first||number!=o.Camada){
    first=false;number=o.Camada;
    while(index<maps.Count&&maps[index].Number<=number)RenderMap(g,maps[index++],projection);
    layer=current.Layer(number);
   }
   DrawSprite(g,o,layer,projection);
  }
  while(index<maps.Count)RenderMap(g,maps[index++],projection);
 }
 }
partial class Studio {
 int RunTileSweep(Item item,int target){
  run=new List<Item>{item};PhysicsReset();BeforeMotion();item.X=target;ResolveMotion(.016f);
  run=null;return item.X;
 }
void PaintDialog(){ShowPaintDialog(null);}
 void ShowPaintDialog(string capture){
  if(!p.Assets.Any(a=>!a.Audio))throw new InvalidOperationException("Importe primeiro uma imagem para pintar.");
  using(var f=Config("Mapa de blocos",492)){
   f.ClientSize=new Size(960,492);
   Title(f,"Mapa",16,12,185).ForeColor=mint;
   var selector=Put(f,new GraphiteCombo(),16,42,318,28);InitList(selector);
   selector.Items.Add("+ Novo mapa");
   foreach(var m in scene.Maps)selector.Items.Add(m);
   var mapName=Put(f,new TextBox(),16,82,318,28);mapName.BackColor=ink;
   var size=NumberBox(f,"Tamanho da célula (px)",122,32,4,1024);
   var layer=NumberBox(f,"Camada ativa",162,0,Int32.MinValue,Int32.MaxValue);
   Title(f,"Imagem do pincel",16,208,222).ForeColor=mint;
   var assets=Put(f,new GraphiteCombo(),16,240,318,28);InitList(assets);
   foreach(var a in p.Assets.Where(a=>!a.Audio))assets.Items.Add(a);
   var chosen=Resource() as Asset;
   assets.SelectedItem=chosen!=null&&!chosen.Audio?chosen:assets.Items[0];
   var columns=NumberBox(f,"Colunas da folha",280,1,1,1024);
   var rows=NumberBox(f,"Linhas da folha",318,1,1,1024);
   var solid=Put(f,new CheckBox{Text="Bloco sólido"},16,361,170,28);
   var turns=Put(f,new GraphiteCombo(),192,362,150,28);InitList(turns);
   turns.Items.AddRange(new string[]{"0°","90°","180°","270°"});turns.SelectedIndex=0;
   Title(f,"Escolha uma célula da imagem",365,12,305).ForeColor=mint;
   var palette=Put(f,new Surface(),365,42,304,287);palette.BackColor=ink;
   var status=Title(f,"",365,339,305);status.ForeColor=dim;
   int cx=0,cy=0;
   Action changeImage=()=>{cx=cy=0;palette.Invalidate();};
   selector.SelectedIndexChanged+=(s,e)=>{
    var map=selector.SelectedItem as TilePlane;
    mapName.Text=map==null?"Terreno "+(scene.Maps.Count+1):map.Name;
    size.Value=map==null?32:map.Size;
    layer.Value=map==null?0:map.Number;
   };
   selector.SelectedIndex=Math.Max(0,scene.Maps.FindIndex(m=>m.Id==lastPlane)+1);
   assets.SelectedIndexChanged+=(s,e)=>changeImage();
   columns.ValueChanged+=(s,e)=>changeImage();rows.ValueChanged+=(s,e)=>changeImage();
   if(brush!=null&&mediaById.ContainsKey(brush.Image)&&!(chosen!=null&&!chosen.Audio&&chosen.ResourceId!=brush.Image)){
    assets.SelectedItem=mediaById[brush.Image];columns.Value=brush.Columns;rows.Value=brush.Rows;
    cx=brush.Column;cy=brush.Row;solid.Checked=brush.Solid;turns.SelectedIndex=brush.Turns;
   }
   Func<Rectangle> dest=()=>{
    var img=((Asset)assets.SelectedItem).Image;
    float z=Math.Min(288f/img.Width,271f/img.Height);
    int w=Math.Max(1,(int)(img.Width*z)),h=Math.Max(1,(int)(img.Height*z));
    return new Rectangle((304-w)/2,(287-h)/2,w,h);
   };
   palette.Paint+=(s,e)=>{
    var img=((Asset)assets.SelectedItem).Image;
    var rect=dest();e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;
    e.Graphics.DrawImage(img,rect);
    float w=rect.Width/(float)columns.Value,h=rect.Height/(float)rows.Value;
    using(var pen=new Pen(Color.FromArgb(150,255,255,255))){
     if(w>4)for(int i=1;i<columns.Value;i++)e.Graphics.DrawLine(pen,rect.Left+i*w,rect.Top,rect.Left+i*w,rect.Bottom);
     if(h>4)for(int j=1;j<rows.Value;j++)e.Graphics.DrawLine(pen,rect.Left,rect.Top+j*h,rect.Right,rect.Top+j*h);
    }
    using(var border=new Pen(Color.Gold,2))e.Graphics.DrawRectangle(border,rect.Left+cx*w,rect.Top+cy*h,w,h);
    status.Text=String.Format("Coluna {0}   •   Linha {1}",cx+1,cy+1);
   };
   palette.MouseDown+=(s,e)=>{
    var rect=dest();if(!rect.Contains(e.Location))return;
    cx=(e.X-rect.Left)*(int)columns.Value/rect.Width;cy=(e.Y-rect.Top)*(int)rows.Value/rect.Height;palette.Invalidate();
   };
   Put(f,new Label{Text="Arraste para pintar ou use o botão direito para apagar. Shift cria um retângulo. Ctrl copia um bloco. Esc encerra."},365,370,308,60).ForeColor=dim;
   Title(f,"Paleta do projeto",695,12,242).ForeColor=mint;
   var list=Put(f,new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=46,IntegralHeight=false,BackColor=ink,ForeColor=Color.WhiteSmoke,BorderStyle=BorderStyle.None},695,42,248,279);
   var title=Put(f,new TextBox{BackColor=ink,MaxLength=50},695,336,248,28);
   title.Text=Path.GetFileNameWithoutExtension(((Asset)assets.SelectedItem).Name);
   foreach(var preset in p.Palette)list.Items.Add(preset);
   list.DrawItem+=(s,e)=>{
    if(e.Index<0)return;
    var entry=(TilePreset)list.Items[e.Index];var c=entry.Brush;
    using(var bg=new SolidBrush(e.Index==list.SelectedIndex?Color.FromArgb(50,85,91):ink))e.Graphics.FillRectangle(bg,e.Bounds);
    var img=mediaById[c.Image].Image;var save=e.Graphics.Save();
    e.Graphics.TranslateTransform(23,e.Bounds.Y+23);e.Graphics.RotateTransform(90*c.Turns);
    e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
    e.Graphics.DrawImage(img,new Rectangle(-18,-18,36,36),c.Region(img),GraphicsUnit.Pixel);e.Graphics.Restore(save);
    TextRenderer.DrawText(e.Graphics,entry.Name,list.Font,new Rectangle(47,e.Bounds.Y+2,178,21),Color.WhiteSmoke,TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    TextRenderer.DrawText(e.Graphics,c.Solid?"Sólido":"Sem colisão",list.Font,new Point(47,e.Bounds.Y+22),mint);
   };
   list.SelectedIndexChanged+=(s,e)=>{
    var entry=list.SelectedItem as TilePreset;if(entry==null)return;
    var c=entry.Brush;title.Text=entry.Name;assets.SelectedItem=mediaById[c.Image];
    columns.Value=c.Columns;rows.Value=c.Rows;cx=c.Column;cy=c.Row;
    solid.Checked=c.Solid;turns.SelectedIndex=c.Turns;palette.Invalidate();
   };
   Func<TileCell> readBrush=()=>{
    var image=(Asset)assets.SelectedItem;
    if(columns.Value>image.Image.Width||rows.Value>image.Image.Height)throw new Exception("A grade excede a imagem.");
    return new TileCell{Image=image.ResourceId,Column=cx,Row=cy,Columns=(int)columns.Value,Rows=(int)rows.Value,Solid=solid.Checked,Turns=turns.SelectedIndex};
   };
   Btn(f,"Salvar pincel",695,375,147,()=>{
    string label=title.Text.Trim();if(label=="")throw new Exception("Dê um nome ao pincel.");
    var style=readBrush();
    var item=p.Palette.FirstOrDefault(v=>String.Equals(v.Name,label,StringComparison.OrdinalIgnoreCase));
    if(item!=null&&MessageBox.Show(f,"Atualizar o pincel "+label+"? Os blocos pintados serão preservados.","Paleta",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    if(item==null){item=new TilePreset{Name=label,Brush=style};p.Palette.Add(item);list.Items.Add(item);}
    item.Brush=style;list.SelectedItem=item;list.Invalidate();Changed();
   });
   Btn(f,"Remover",849,375,94,()=>{
    var item=list.SelectedItem as TilePreset;if(item==null)return;
    if(MessageBox.Show(f,"Remover "+item.Name+" da paleta?","Paleta",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
    list.Items.Remove(item);p.Palette.Remove(item);Changed();
   });
   Put(f,new Label{Text="Duplo clique para pintar. A colisão é copiada para cada bloco."},695,421,249,63).ForeColor=dim;
   Put(f,new Label{Text="Outra camada mantém os blocos anteriores."},16,400,330,38).ForeColor=mint;
   Btn(f,"Excluir camada",16,443,156,()=>{
    var map=selector.SelectedItem as TilePlane;if(map==null)return;
    var target=scene.Maps.FirstOrDefault(m=>m.GroupKey()==map.GroupKey()&&m.Number==(int)layer.Value);
    if(target==null)throw new Exception("A camada ainda está vazia.");
    if(MessageBox.Show(f,"Excluir "+target.Name+" apenas na camada "+target.Number+"?","Excluir camada de blocos",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    ExitPaint();scene.Maps.Remove(target);Changed();f.Close();
   });
   Btn(f,"Cancelar",388,443,120,()=>f.Close());
   var paintNow=Btn(f,"Pintar",515,443,154,()=>{
    string name=mapName.Text.Trim();var selected=selector.SelectedItem as TilePlane;
    if(name==""||scene.Maps.Any(m=>(selected==null||m.GroupKey()!=selected.GroupKey())&&m.Name==name))throw new Exception("Use um nome único para o mapa.");
    var style=readBrush();
    if(selected==null){selected=new TilePlane{Number=(int)layer.Value};scene.Maps.Add(selected);}
    selected=scene.PlaneFor(selected,(int)layer.Value);
    foreach(var plane in scene.Maps.Where(m=>m.GroupKey()==selected.GroupKey())){plane.Size=(int)size.Value;plane.Name=name;}
    Changed();StartPaint(selected,style);f.Close();
   },true);
   f.AcceptButton=paintNow;
   list.DoubleClick+=(s,e)=>{if(list.SelectedIndex>=0)paintNow.PerformClick();};
   if(testing&&capture!=null){
    f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();
    selector.SelectedIndex=1;layer.Value=1;list.SelectedIndex=1;
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));bmp.Save(capture);}
    paintNow.PerformClick();
    Expect(paintMap==scene.Maps[1]&&brush.Same(p.Palette[1].Brush)&&scene.Maps.Count==2,"Paleta visual aplica recorte e camada selecionada sem criar cópia");
    ExitPaint();
   }else f.ShowDialog(this);
  }
 }
 void CheckWater(string dir,string kind){
  using(var bmp=new Bitmap(960,540))using(var g=Graphics.FromImage(bmp)){
   g.Clear(Color.Black);
   RenderLayers(g,new Projection(bmp.Size,new RectangleF(0,0,960,540),1,PointF.Empty,0,true));
   bmp.Save(Path.Combine(dir,kind+".png"),System.Drawing.Imaging.ImageFormat.Png);
   Expect(bmp.GetPixel(98,98).ToArgb()==Color.DodgerBlue.ToArgb()&&bmp.GetPixel(112,112).ToArgb()==Color.Gold.ToArgb(),"Transparência e ordem por pixel • "+kind);
  }
 }
 void VerifyWater(string dir){
  var project=Project.ClassicFixture();var level=project.Scenes[0];level.Items.Clear();level.Maps.Clear();level.Layers.Clear();
  for(int i=0;i<2;i++){
   using(var img=new Bitmap(64,32))using(var g=Graphics.FromImage(img))using(var data=new MemoryStream()){
    g.Clear(i==0?Color.DodgerBlue:Color.Transparent);
    if(i==1){g.FillRectangle(Brushes.Red,0,0,32,32);g.FillEllipse(Brushes.Gold,39,7,18,18);}
    img.Save(data,System.Drawing.Imaging.ImageFormat.Png);
    var asset=project.Assets[i];asset.Data=data.ToArray();asset.Image=new Bitmap(img);asset.Name=i==0?"Mar.png":"Boia.png";
   }
  }
  var low=new TilePlane{Size=32,Name="Oceano"};level.Maps.Add(low);
  var water=new TileCell{Image=project.Assets[0].ResourceId,Solid=true};
  var top=new TileCell{Image=project.Assets[1].ResourceId,Columns=2,Column=1};
  project.Palette.Add(new TilePreset{Name="Mar",Brush=water});
  project.Palette.Add(new TilePreset{Name="Boia",Brush=top});
  SetProject(project,null);
  StartPaint(low,water);erase=false;strokeOrigin=new Point(3,3);lastCell=new Point(6,5);stroking=rectangleStroke=true;EndStroke();
  var high=scene.PlaneFor(low,1);Changed();StartPaint(high,top);
  strokeOrigin=new Point(3,3);lastCell=new Point(4,4);stroking=rectangleStroke=true;EndStroke();
  Expect(low.Cells.Count==12&&high.Cells.Count==4&&scene.PlaneFor(high,0)==low&&high.Get(3,3).Same(top)&&low.Get(3,3).Same(water),"Dois retângulos e amostras independentes na mesma célula");
  erase=true;stroking=true;Stamp(3,3);EndStroke();
  Expect(high.Get(3,3)==null&&low.Get(3,3).Solid,"Borracha só na camada ativa");Jump(-1);
  Expect(scene.Maps[1].Cells.Count==4&&scene.Maps[0].Cells.Count==12,"Desfazer restaura sobreposição");
  var file=Path.Combine(dir,"Mar-em-camadas.ely");p.Save(file);SetProject(Project.Load(file),file);
  low=scene.Maps[0];high=scene.Maps[1];
  Expect(p.Palette.Count==2&&p.Palette[1].Brush.Same(top)&&scene.PlaneFor(high,0)==low&&scene.Maps.Count==2,"Reabertura da paleta e planos associados");
  ShowPaintDialog(Path.Combine(dir,"paleta.png"));
  CheckWater(dir,"mar-editor");
  Func<int> sweep=()=>RunTileSweep(new Item{X=16,Y=112,Largura=16,Altura=16,Collidable=true},150);
  Expect(sweep()==88,"Mar sólido sob bloco decorativo");
  low.Get(3,3).Solid=false;low.Get(4,3).Solid=false;Expect(sweep()==150,"Dois blocos sem colisão");
  high.Get(3,3).Solid=true;Expect(sweep()==88,"Bloco sólido sobre mar decorativo");
  SetProject(Project.Load(file),file);
  var exe=Path.Combine(dir,"Mar-em-camadas.exe");Package(exe);CheckPlayer(exe);
  bundle=System.Reflection.Assembly.Load(File.ReadAllBytes(exe));built.Clear();
  SetProject(GameProject(bundle),null);EnterScene(scene);CheckWater(dir,"mar-exportado");
  StopScripts();ClearControls();StopAudio();running=pending=null;run=null;bundle=null;built.Clear();
  SetProject(Project.ClassicFixture(),null);
 }
 void VerifyTiles(string dir){
  VerifyWater(dir);
  SetProject(Project.ClassicFixture(),null);
  var map=new TilePlane{Size=32,Number=4};scene.Maps.Add(map);Changed();
  var style=new TileCell{Image=p.Assets[1].ResourceId,Solid=true};
  StartPaint(map,style);
  int countBefore=history.Count;
  var from=ScreenPoint(new PointF(48,48));var to=ScreenPoint(new PointF(496,48));
  Down(view,new MouseEventArgs(MouseButtons.Left,1,from.X,from.Y,0));
  MoveObject(view,new MouseEventArgs(MouseButtons.Left,1,to.X,to.Y,0));
  EndDrag();
  Evidence("Pincel • células "+map.Cells.Count+" histórico "+history.Count+" anterior "+countBefore+" tamanho "+view.ClientSize);
  Expect(map.Cells.Count==15&&map.SolidAt(160,50)&&history.Count==countBefore+1,"Pintura contínua sem lacunas em uma única ação");
  Jump(-1);Expect(scene.Maps.Single().Cells.Count==0,"Desfazer pincelada de mapa");Jump(1);
  map=scene.Maps.Single();StartPaint(map,style);
  strokeOrigin=new Point(6,3);lastCell=new Point(7,5);stroking=rectangleStroke=true;erase=false;EndStroke();
  Expect(map.Cells.Count==21,"Pintura retangular preenche seis células");
  erase=true;strokeOrigin=new Point(6,3);lastCell=new Point(6,4);stroking=rectangleStroke=true;EndStroke();
  Expect(map.Cells.Count==19&&map.Get(6,3)==null&&map.Get(7,5)!=null,"Borracha preserva índice das células restantes");
  var mover=new Item{X=10,Y=112,Largura=16,Altura=16,Collidable=true};
  Expect(RunTileSweep(mover,900)==216,"Bloco sólido bloqueia avanço mesmo com deslocamento grande");
  mover.X=10;map.Set(7,3,new TileCell{Image=p.Assets[1].ResourceId,Solid=false});
  Expect(RunTileSweep(mover,900)==900,"Bloco decorativo permite movimento");
  CaptureView(dir,"mapa");ExitPaint();
  string pathMap=Path.Combine(dir,"mapa.ely");
  p.Save(pathMap);SetProject(Project.Load(pathMap),pathMap);
  Expect(scene.Maps[0].Cells.Count==19&&p.Uses(p.Assets[1]).Any(u=>u.Contains("Mapa")),"Persistência do mapa e proteção da folha");
  SetProject(Project.ClassicFixture(),null);
 }
}





partial class Studio {
 void VerifyTileSeams(){
  var sample=Project.Gardens();sample.Scenes[0].Items.Clear();
  var map=sample.Scenes[0].Maps[0];map.Cells.Clear();map=new TilePlane{Size=32};
  sample.Scenes[0].Maps[0]=map;
  var image=sample.Assets[2];
  using(var art=Graphics.FromImage(image.Image)){
   art.Clear(Color.Fuchsia);art.FillRectangle(Brushes.Lime,32,0,32,32);
  }
  for(int y=0;y<18;y++)for(int x=0;x<64;x++)
   map.Set(x,y,new TileCell{Image=image.ResourceId,Columns=4,Column=1,Turns=(x+y)%4});
  SetProject(sample,null);
  foreach(int w in new[]{201,333,639,802,921}){
   using(var bmp=new Bitmap(w,251))using(var g=Graphics.FromImage(bmp)){
    var projection=new Projection(bmp.Size,new RectangleF(153.5f,130.1f,682f,281f),1,PointF.Empty,1,true);
    g.Clear(Color.Blue);RenderMap(g,map,projection);
    var tl=projection.Screen(new PointF(153.5f,130.1f));var br=projection.Screen(new PointF(835.5f,411.1f));
    for(int y=(int)tl.Y+2;y<br.Y-2;y+=3)for(int x=(int)tl.X+2;x<br.X-2;x+=2)
     if(bmp.GetPixel(x,y).ToArgb()!=Color.Lime.ToArgb())throw new Exception("Falha de cobertura no mapa "+w+" em "+x+","+y);
   }
  }
  Expect(true,"Sem frestas ou contaminação da folha em quatro giros e cinco escalas fracionárias");
  SetProject(Project.ClassicFixture(),null);
 }
}





