using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 // Standard sheets, starting at the chosen cell.
 static void FillAutoTile(AutoTile tile,int preset,int x0,int y0){
  const int N=AutoTile.N,E=AutoTile.E,S=AutoTile.S,W=AutoTile.W;
  int size=preset==0?3:4;
  int[] across={E,E|W,W,0},down={S,N|S,N,0};
  tile.Rules.Clear();
  for(int y=0;y<size&&y0+y<tile.Rows;y++)for(int x=0;x<size&&x0+x<tile.Columns;x++){
   int mask=across[x]|down[y];
   tile.Rules.Add(new AutoTileRule{Column=x0+x,Row=y0+y,Mask=AutoTile.Reduce(mask|240,true)});
  }
  tile.Touch();
 }
 // A sheet with slanted pieces is always read in the same order, 8 cells per row.
 static void FillLinks(AutoTile tile,int x0,int y0){
  tile.Rules.Clear();var masks=AutoTile.LinkMasks();
  for(int i=0;i<masks.Count;i++)if(x0+i%8<tile.Columns&&y0+i/8<tile.Rows)tile.Rules.Add(new AutoTileRule{Column=x0+i%8,Row=y0+i/8,Mask=masks[i]});
  tile.Touch();
 }
 // Reads which sides reach the edge of each cell. Needs a transparent background.
 static int DetectAutoTile(AutoTile tile,Bitmap image){
  tile.Rules.Clear();
  for(int row=0;row<tile.Rows;row++)for(int column=0;column<tile.Columns;column++){
   var r=new TileCell{Columns=tile.Columns,Rows=tile.Rows,Column=column,Row=row}.Region(image);if(r.Width<3||r.Height<3)continue;
   Func<int,int,bool> solid=(x,y)=>image.GetPixel(r.X+Math.Max(0,Math.Min(r.Width-1,x)),r.Y+Math.Max(0,Math.Min(r.Height-1,y))).A>40;
   int filled=0;for(int i=0;i<5;i++)for(int j=0;j<5;j++)if(solid(r.Width*(2*i+1)/10,r.Height*(2*j+1)/10))filled++;
   if(filled==0)continue;
   Func<bool,int,bool> side=(horizontal,edge)=>{
    int span=horizontal?r.Width:r.Height,open=0,from=span/5,to=span-span/5;for(int i=from;i<to;i++)if(!(horizontal?solid(i,edge):solid(edge,i)))open++;return open*100<=(to-from)*3;
   };
   int mask=0,w=r.Width-1,h=r.Height-1;
   if(side(true,0))mask|=AutoTile.N;if(side(false,w))mask|=AutoTile.E;if(side(true,h))mask|=AutoTile.S;if(side(false,0))mask|=AutoTile.W;
   if(solid(w,0))mask|=AutoTile.NE;if(solid(w,h))mask|=AutoTile.SE;if(solid(0,h))mask|=AutoTile.SW;if(solid(0,0))mask|=AutoTile.NW;
   tile.Rules.Add(new AutoTileRule{Column=column,Row=row,Mask=AutoTile.Reduce(mask,true)});
  }
  tile.Touch();return tile.Rules.Count;
 }
 // Looks for a standard block by its transparent outline, from the biggest tile to the smallest.
 static bool FindAutoTile(Bitmap image,out int size,out Point origin,out int preset){
  for(int kind=1;kind>=0;kind--)foreach(int s in new[]{128,96,64,48,32,24,16,8}){
   if(image.Width%s!=0||image.Height%s!=0||image.Width/s<3||image.Height/s<3||(long)(image.Width/s)*(image.Height/s)>1600)continue;
   var probe=new AutoTile{Columns=image.Width/s,Rows=image.Height/s};DetectAutoTile(probe,image);
   var masks=probe.Rules.ToDictionary(r=>new Point(r.Column,r.Row),r=>r.Mask&15);
   int side=kind==1?4:3;
   for(int y=0;y+side<=probe.Rows;y++)for(int x=0;x+side<=probe.Columns;x++){
    var wanted=new AutoTile{Columns=probe.Columns,Rows=probe.Rows};FillAutoTile(wanted,kind,x,y);
    if(wanted.Rules.All(r=>{int mask;return masks.TryGetValue(new Point(r.Column,r.Row),out mask)&&mask==(r.Mask&15);})){size=s;origin=new Point(x,y);preset=kind;return true;}
   }
  }
  size=0;origin=Point.Empty;preset=0;return false;
 }
 // How much of a cell border is filled, from 0 to 100. The corners do not count.
 static int SideFill(Bitmap image,AutoTile tile,int column,int row,int side){
  if(column<0||row<0||column>=tile.Columns||row>=tile.Rows)return 0;
  var r=new TileCell{Columns=tile.Columns,Rows=tile.Rows,Column=column,Row=row}.Region(image);if(r.Width<3||r.Height<3)return 0;
  bool flat=side==AutoTile.N||side==AutoTile.S;int span=flat?r.Width:r.Height,from=span/5,to=span-span/5,full=0;
  for(int i=from;i<to;i++)if(image.GetPixel(flat?r.X+i:side==AutoTile.W?r.X:r.Right-1,flat?side==AutoTile.N?r.Y:r.Bottom-1:r.Y+i).A>40)full++;
  return full*100/Math.Max(1,to-from);
 }
 // Finds a 4 x 4 block whose lower rows continue into a cliff, plus the pair of ramps.
 static HighGround FindHigh(Bitmap image,AutoTile tile){
  const int N=AutoTile.N,E=AutoTile.E,S=AutoTile.S,W=AutoTile.W;
  Func<int,int,int,bool> full=(x,y,side)=>SideFill(image,tile,x,y,side)>=97,open=(x,y,side)=>SideFill(image,tile,x,y,side)<=30;
  Func<int,int,bool> cliff=(x,y)=>y<tile.Rows&&Enumerable.Range(0,4).All(i=>full(x+i,y,N)&&open(x+i,y,S))&&
   open(x,y,W)&&full(x,y,E)&&full(x+1,y,W)&&full(x+1,y,E)&&full(x+2,y,W)&&open(x+2,y,E)&&open(x+3,y,W)&&open(x+3,y,E);
  for(int y=0;y+4<tile.Rows;y++)for(int x=0;x+4<=tile.Columns;x++){
   if(!cliff(x,y+4))continue;
   bool block=true;
   for(int i=0;i<4&&block;i++)block=open(x+i,y,N)&&full(x+i,y,S)&&full(x+i,y+1,N)&&full(x+i,y+1,S)&&full(x+i,y+2,N)&&full(x+i,y+2,S)&&open(x+i,y+3,N)&&full(x+i,y+3,S);
   for(int j=0;j<4&&block;j++)block=full(x,y+j,E)&&full(x+1,y+j,W)&&full(x+1,y+j,E)&&full(x+2,y+j,W);
   if(!block)continue;
   var high=new HighGround{Column=x,Row=y,Wall=y+4};if(cliff(x,y+5))high.WaterWall=y+5;
   for(int ry=0;ry+1<tile.Rows;ry++)for(int rx=0;rx<tile.Columns;rx++){
    if(high.Covers(rx,ry)||high.Covers(rx,ry+1)||!open(rx,ry,N)||!full(rx,ry,S)||!full(rx,ry+1,N)||!open(rx,ry+1,S))continue;
    if(high.LeftColumn<0&&full(rx,ry,E)&&open(rx,ry,W)&&full(rx,ry+1,E)&&open(rx,ry+1,W)){high.LeftColumn=rx;high.LeftRow=ry;}
    else if(high.RightColumn<0&&full(rx,ry,W)&&open(rx,ry,E)&&full(rx,ry+1,W)&&open(rx,ry+1,E)){high.RightColumn=rx;high.RightRow=ry;}
   }
   return high;
  }
  return null;
 }
 static bool MixedStoreys(AutoTile tile,Bitmap image){
  var high=FindHigh(image,tile);return high!=null&&tile.Rules.Any(r=>high.Covers(r.Column,r.Row))&&tile.Rules.Any(r=>!high.Covers(r.Column,r.Row));
 }
 static readonly int[] zoneBits={AutoTile.NW,AutoTile.N,AutoTile.NE,AutoTile.W,0,AutoTile.E,AutoTile.SW,AutoTile.S,AutoTile.SE};
 bool SaveAutoTile(Prefab model,Item item,AutoTile tile){
  tile.Check(p,model.Name);
  if(tile.Rules.Count==0)throw new InvalidOperationException(BF("Mark at least one tile.","Marque pelo menos um tile."));
  return CommitObject(model,item,null,answer=>{
   bool other=tile.UnderId!=(model.AutoTile==null?"":model.AutoTile.UnderId);
   model.AutoTile=tile;
   if(other&&answer>=2)foreach(var level in p.Scenes)foreach(var map in level.Maps.Where(m=>!m.High).ToArray())foreach(var c in map.Cells.Where(c=>AutoTile.Owns(c,model.Id)).ToArray())p.LayUnder(level,map,model,c.X,c.Y);
   if(p.ObjectBrush(model)==null)p.SceneBrushes.Add(DefaultObjectBrush(model));
   p.SyncObjectBrush(model);
  },"autotile");
 }
 void AutoTileDialog(Prefab model){
  if(!HaveImages())return;
  var item=model.Blueprint.Copy();var tile=model.AutoTile==null?new AutoTile{CellSize=scene.TileSize}:model.AutoTile.Copy();
  if(item.Sprites.Count==0){
   var image=BrowseImage(null,this);if(image==null)return;
   AddObjectSprite(item,image);if(IsPlaceholder(item.Art))FitToContents(item);
  }
  Func<string,Asset> find=id=>p.Assets.Find(a=>a.ResourceId==id&&!a.Audio);
  bool fresh=model.AutoTile==null;
  using(var d=Config("Autotiling • "+model.Name,690)){
   d.ClientSize=new Size(1010,690);
   Title(d,PartName("content"),16,10,190).ForeColor=mint;
   var source=Put(d,new GraphiteCombo(),16,40,176,28);InitList(source);
   Title(d,BF("Tile in the image (px)","Tile na imagem (px)"),16,80,150);
   Func<int,int,int,int,int,NumericUpDown> number=(x,y,value,min,max)=>Put(d,new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value)),BackColor=ink},x,y,66,26);
   var pixels=number(168,80,16,1,1024);
   Title(d,Ui.T("Columns"),16,114,80);var columns=number(168,114,tile.Columns,1,1024);
   Title(d,Ui.T("Rows"),16,148,80);var rows=number(168,148,tile.Rows,1,1024);
   Title(d,BF("Size in scene (px)","Tamanho na cena (px)"),16,182,150);var cell=number(168,182,tile.CellSize,4,1024);
   Title(d,BF("Connections","Conexões"),16,222,190).ForeColor=mint;
   var kind=Put(d,new GraphiteCombo(),16,252,218,28);InitList(kind);
   kind.Items.AddRange(new object[]{BF("4 sides (up to 16 tiles)","4 lados (até 16 tiles)"),BF("Sides + corners (up to 47)","Lados + cantos (até 47)"),BF("8 directions, for fences","8 direções, para cercas")});
   kind.SelectedIndex=tile.Links?2:tile.Corners?1:0;
   var solid=Put(d,new CheckBox{Text=BF("Solid (collider)","Sólido (colisor)"),Checked=item.Collidable},16,290,218,27);
   var border=Put(d,new CheckBox{Text=BF("Connect to scene border","Conectar na borda da cena"),Checked=tile.JoinBorder},16,318,218,27);
   Title(d,BF("Fill for me","Preencher sozinho"),16,356,218).ForeColor=mint;
   var status=Put(d,new Label(),16,528,218,90);status.ForeColor=dim;
   Title(d,BF("Paint below it","Pintar por baixo"),16,622,218).ForeColor=mint;
   var under=Put(d,new GraphiteCombo(),16,648,218,28);InitList(under);under.Items.Add(BF("Nothing","Nada"));
   foreach(var m in p.Prefabs.Where(m=>m!=model&&m.AutoTile!=null&&m.AutoTile.UnderId!=model.Id))under.Items.Add(m);
   under.SelectedIndex=Math.Max(0,under.Items.IndexOf(p.Prefabs.Find(m=>m.Id==tile.UnderId)??(object)""));
   hints.SetToolTip(under,BF("Painting this object also lays the chosen one under it, so two paths blend. Both need the same size in the scene.","Pintar este objeto também coloca o escolhido por baixo, e os dois caminhos se misturam. Os dois precisam do mesmo tamanho na cena."));
   Title(d,BF("Click what connects in each tile","Clique no que conecta em cada tile"),254,10,480).ForeColor=mint;
   var frame=Put(d,new Panel{AutoScroll=true},254,40,480,600);frame.BackColor=ink;
   var sheet=Put(frame,new Surface(),0,0,100,100);sheet.BackColor=ink;
   var zoom=Put(d,new TrackBar{Minimum=24,Maximum=120,Value=54,TickStyle=TickStyle.None,AutoSize=false},574,646,160,28);
   Put(d,new Label{Text=BF("Left marks • Right clears • Center turns the tile on or off","Esquerdo marca • Direito limpa • Centro liga ou desliga o tile")},254,650,318,34).ForeColor=dim;
   Title(d,BF("Try it","Testar"),750,10,240).ForeColor=mint;
   var trial=Put(d,new Surface(),750,40,244,244);trial.BackColor=ink;
   Put(d,new Label{Text=BF("Left paints • Right erases","Esquerdo pinta • Direito apaga")},750,322,244,22).ForeColor=dim;
   Title(d,BF("Chance of this tile","Chance deste tile"),750,352,160);var weight=number(928,352,1,0,10000);
   Put(d,new Label{Text=BF("Two tiles with the same connections become variations. A higher chance shows up more.","Dois tiles com as mesmas conexões viram variações. Chance maior aparece mais.")},750,384,244,60).ForeColor=dim;
   Title(d,BF("High ground","Terreno alto"),750,452,240).ForeColor=mint;
   var useHigh=Put(d,new CheckBox{Text=BF("Cliff and ramps","Paredão e rampas"),Checked=tile.High!=null},750,480,150,27);
   var stops=Put(d,new CheckBox{Text=BF("Blocks","Bloqueia"),Checked=tile.High==null||tile.High.Block},904,480,92,27);
   hints.SetToolTip(stops,BF("The cliff and the borders stop whoever walks. Ramps stay open.","O paredão e as bordas seguram quem anda. A rampa fica livre."));
   var highInfo=Put(d,new Label(),750,508,244,36);highInfo.ForeColor=dim;
   var level=0;var levels=new Button[3];var marks=new List<Button>();var spare=tile.High;
   Point chosen=new Point(0,0);bool loading=false;const int cells=8;int trialStep=30;
   var map=new TilePlane{Size=32};
   var tops=new TilePlane{Size=32,High=true};var place=new Scene{InfiniteWorld=true};place.Maps.Clear();place.Maps.Add(map);place.Maps.Add(tops);
   foreach(var pt in new[]{new Point(1,1),new Point(2,1),new Point(3,1),new Point(1,2),new Point(2,2),new Point(3,2),new Point(4,2),new Point(1,3),new Point(2,3),new Point(3,3),new Point(4,3),new Point(5,3),new Point(6,3),new Point(3,4),new Point(3,5),new Point(6,6)}.Where(q=>!tile.Links).Concat(new[]{new Point(1,1),new Point(2,1),new Point(3,1),new Point(4,2),new Point(5,3),new Point(5,4),new Point(4,5),new Point(3,6),new Point(2,6),new Point(1,5),new Point(1,4),new Point(1,3),new Point(1,2)}.Where(q=>tile.Links)))map.Set(pt.X,pt.Y,new TileCell{Template="t"});
   Func<Bitmap> art=()=>{var a=find(tile.ImageId);return a==null?null:a.Image;};
   string offered=null;bool offers=false;
   Func<bool> offer=()=>{string key=tile.ImageId+tile.Columns+"x"+tile.Rows;if(key!=offered){offered=key;var image=art();offers=image!=null&&FindHigh(image,tile)!=null;}return offers;};
   Action repaint=()=>{
    tile.Touch();
    var image=art();status.Text=image==null?"":image.Width+" × "+image.Height+" px\n"+tile.Rules.Count+BF(" tiles marked"," tiles marcados");
    loading=true;var rule=tile.Rule(chosen.X,chosen.Y);weight.Enabled=rule!=null;weight.Value=rule==null?1:Math.Min(10000,rule.Weight);loading=false;
    if(tile.High!=null){
     if(tops.Cells.Count==0){foreach(var pt in new[]{new Point(3,1),new Point(4,1),new Point(5,1),new Point(3,2),new Point(4,2),new Point(5,2)})tile.Raise(place,tops,"t",pt.X,pt.Y);tile.PlaceRamp(place,tops,"t",2,2);}
     foreach(var c in tops.Cells.ToArray()){tile.Structure(place,tops,"t",c.X,c.Y);}foreach(var c in tops.Cells.ToArray())tile.Look(place,tops,"t",c.X,c.Y);
    }
    highInfo.Text=tile.High==null?offer()?BF("This image has high ground. Tick the box to use it.","Esta imagem tem terreno alto. Marque a caixa para usar."):BF("For sheets that also have a cliff.","Para imagens que também têm paredão."):BF("Click a tile, then say what starts there:","Clique num tile e diga o que começa nele:");
    for(int i=0;i<3;i++){levels[i].Enabled=i==0||tile.High!=null&&(i==1||tile.High.HasRamps);if(!levels[i].Enabled&&level==i)level=0;}
    for(int i=0;i<3;i++){levels[i].BackColor=i==level?active:panel;levels[i].ForeColor=i==level?Color.White:dim;}
    foreach(var b in marks)b.Enabled=tile.High!=null;stops.Enabled=tile.High!=null;
    sheet.Invalidate();trial.Invalidate();
   };
   Action seekHigh=()=>{
    var image=art();if(image==null)return;
    var found=FindHigh(image,tile);
    if(found!=null){if(tile.High!=null)found.RampImage=tile.High.RampImage;else if(spare!=null)found.RampImage=spare.RampImage;tile.High=found;}
    else if(spare!=null&&spare.Fits(tile.Columns,tile.Rows))tile.High=spare;
    else{
     var guessed=new HighGround{Column=Math.Max(0,Math.Min(tile.Columns-4,chosen.X)),Row=Math.Max(0,Math.Min(tile.Rows-5,chosen.Y))};guessed.Wall=guessed.Row+4;tile.High=guessed.Fits(tile.Columns,tile.Rows)?guessed:null;
     if(tile.High==null)status.Text=BF("High ground needs at least 4 × 5 tiles.","O terreno alto precisa de pelo menos 4 × 5 tiles.");
    }
    if(tile.High!=null){tile.High.Block=stops.Checked;var h=tile.High;tile.Rules.RemoveAll(r=>h.Covers(r.Column,r.Row));}
   };
   Action layout=()=>{
    var image=art();if(image==null)return;
    double ratio=((double)image.Height/tile.Rows)/((double)image.Width/tile.Columns);
    sheet.Size=new Size(Math.Min(30000,zoom.Value*tile.Columns+1),Math.Min(30000,(int)Math.Max(8,zoom.Value*ratio)*tile.Rows+1));repaint();
   };
   Action split=()=>{
    if(loading)return;
    var image=art();if(image==null)return;
    tile.Columns=Math.Min((int)columns.Value,image.Width);tile.Rows=Math.Min((int)rows.Value,image.Height);
    tile.Rules.RemoveAll(r=>r.Column>=tile.Columns||r.Row>=tile.Rows);
    if(tile.High!=null&&!tile.High.Fits(tile.Columns,tile.Rows)){tile.High=null;loading=true;useHigh.Checked=false;loading=false;}
    if(tile.Low!=null&&!tile.Low.Fits(tile.Columns,tile.Rows))tile.Low=null;
    if(chosen.X>=tile.Columns||chosen.Y>=tile.Rows)chosen=Point.Empty;
    loading=true;columns.Value=tile.Columns;rows.Value=tile.Rows;loading=false;layout();
   };
   Action byPixels=()=>{
    var image=art();if(image==null||loading)return;
    loading=true;columns.Value=Math.Max(1,Math.Min(1024,image.Width/(int)pixels.Value));rows.Value=Math.Max(1,Math.Min(1024,image.Height/(int)pixels.Value));loading=false;split();
   };
   Action guess=()=>{
    var image=art();if(image==null)return;
    int match,block;Point corner;
    if(FindAutoTile(image,out match,out corner,out block)){
     loading=true;pixels.Value=match;loading=false;byPixels();chosen=corner;FillAutoTile(tile,block,corner.X,corner.Y);if(fresh)cell.Value=Math.Min(1024,match);
     if(FindHigh(image,tile)!=null){seekHigh();loading=true;useHigh.Checked=true;loading=false;}repaint();return;
    }
    int size=new[]{32,16,48,64,24,8}.FirstOrDefault(s=>image.Width%s==0&&image.Height%s==0&&image.Width/s>=3&&image.Height/s>=3);
    loading=true;pixels.Value=size==0?Math.Max(1,Math.Min(1024,Math.Min(image.Width,image.Height)/3)):size;loading=false;byPixels();
   };
   foreach(var sprite in item.Sprites)source.Items.Add(sprite);
   Func<int> selectedSource=()=>Math.Max(0,item.Sprites.FindIndex(s=>s.Frame.AssetId==tile.ImageId));
   source.SelectedIndexChanged+=delegate{
    if(loading)return;var sprite=source.SelectedItem as ObjectSprite;if(sprite==null||sprite.Frame.AssetId==tile.ImageId)return;
    tile.ImageId=sprite.Frame.AssetId;tile.Rules.Clear();tile.High=spare=tile.Low=null;loading=true;useHigh.Checked=false;loading=false;tops.Cells.Clear();chosen=Point.Empty;guess();
   };
   Btn(d,"+",200,38,34,()=>{
    var image=BrowseImage(null,d);if(image==null)return;
    source.Items.Add(AddObjectSprite(item,image));source.SelectedIndex=source.Items.Count-1;
   });
   pixels.ValueChanged+=delegate{byPixels();};columns.ValueChanged+=delegate{split();};rows.ValueChanged+=delegate{split();};
   zoom.ValueChanged+=delegate{layout();};
   cell.ValueChanged+=delegate{tile.CellSize=(int)cell.Value;};
   kind.SelectedIndexChanged+=delegate{tile.Corners=kind.SelectedIndex==1;tile.Links=kind.SelectedIndex==2;if(tile.Links&&tile.Columns==8&&tile.Rows==8&&!tile.Rules.Any(r=>(r.Mask&AutoTile.Beside)!=0))FillLinks(tile,0,0);repaint();};
   weight.ValueChanged+=delegate{if(loading)return;var rule=tile.Rule(chosen.X,chosen.Y);if(rule!=null){rule.Weight=(int)weight.Value;trial.Invalidate();}};
   Func<Action,Action> replace=fill=>()=>{fill();repaint();};
   var three=Btn(d,"3 × 3",16,386,70,replace(()=>FillAutoTile(tile,0,chosen.X,chosen.Y)));
   var four=Btn(d,"4 × 4",90,386,70,replace(()=>FillAutoTile(tile,1,chosen.X,chosen.Y)));
   Btn(d,BF("Clear","Limpar"),164,386,70,replace(()=>tile.Rules.Clear()));
   Btn(d,BF("Detect by transparency","Detectar pela transparência"),16,424,218,replace(()=>{
    var copy=tile.Copy();int n=DetectAutoTile(copy,art());tile.Rules=copy.Rules;if(tile.High!=null)tile.Rules.RemoveAll(r=>tile.High.Covers(r.Column,r.Row));
    if(copy.Rules.Any(r=>r.Mask!=255)){kind.SelectedIndex=copy.Rules.Count>16?1:0;}
    else if(n>0)MessageBox.Show(d,BF("This image has no transparent edges, so nothing could be told apart. Use 3 × 3, 4 × 4 or mark by hand.","Esta imagem não tem bordas transparentes, então não dá para diferenciar os tiles. Use 3 × 3, 4 × 4 ou marque à mão."),"Autotiling");
   }));
   hints.SetToolTip(three,BF("Block with borders and center, starting at the selected tile","Bloco com bordas e centro, a partir do tile selecionado"));
   hints.SetToolTip(four,BF("Block plus thin strips and a single tile, starting at the selected tile","Bloco com faixas finas e tile isolado, a partir do tile selecionado"));
   Put(d,new Label{Text=BF("3 × 3 and 4 × 4 start at the tile with the gold outline.","3 × 3 e 4 × 4 começam no tile com contorno dourado.")},16,466,218,54).ForeColor=dim;
   useHigh.CheckedChanged+=delegate{if(loading)return;if(useHigh.Checked){seekHigh();if(tile.High==null){loading=true;useHigh.Checked=false;loading=false;return;}}else{spare=tile.High;tile.High=null;}repaint();};
   stops.CheckedChanged+=delegate{if(tile.High!=null)tile.High.Block=stops.Checked;};
   string[] levelNames={BF("Ground","Chão"),BF("High","Alto"),BF("Ramp","Rampa")};
   for(int i=0;i<3;i++){int n=i;levels[i]=Btn(d,levelNames[i],750+i*82,290,78,()=>{level=n;repaint();});}
   Action<string,int,int,int,Action<HighGround>> start=(text,x,y,w,set)=>marks.Add(Btn(d,text,x,y,w,()=>{
    if(tile.High==null)return;var next=tile.High.Copy();set(next);
    if(!next.Fits(tile.Columns,tile.Rows)){MessageBox.Show(d,BF("It does not fit from this tile. Choose another one.","Não cabe a partir deste tile. Escolha outro."),"Autotiling");return;}
    tile.High=next;tile.Rules.RemoveAll(r=>next.Covers(r.Column,r.Row));repaint();
   }));
   start(BF("Top","Topo"),750,548,78,h=>{h.Column=chosen.X;h.Row=chosen.Y;});
   start(BF("Cliff","Paredão"),832,548,78,h=>h.Wall=chosen.Y);
   start(BF("In water","Na água"),914,548,80,h=>h.WaterWall=chosen.Y);
   start(BF("Left ramp","Rampa esq."),750,584,119,h=>{h.LeftColumn=chosen.X;h.LeftRow=chosen.Y;});
   start(BF("Right ramp","Rampa dir."),875,584,119,h=>{h.RightColumn=chosen.X;h.RightRow=chosen.Y;});
   sheet.Paint+=(s,e)=>{
    var image=art();if(image==null)return;var g=e.Graphics;
    g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    float w=(sheet.Width-1f)/tile.Columns,h=(sheet.Height-1f)/tile.Rows;
    int x0=Math.Max(0,(int)(e.ClipRectangle.Left/w)),x1=Math.Min(tile.Columns-1,(int)(e.ClipRectangle.Right/w));
    int y0=Math.Max(0,(int)(e.ClipRectangle.Top/h)),y1=Math.Min(tile.Rows-1,(int)(e.ClipRectangle.Bottom/h));
    using(var off=new SolidBrush(Color.FromArgb(150,ink)))using(var on=new SolidBrush(Color.FromArgb(150,120,90,255)))using(var gap=new SolidBrush(Color.FromArgb(170,90,200,255)))using(var grid=new Pen(Color.FromArgb(70,255,255,255)))using(var pen=new Pen(mint))
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
     var box=new RectangleF(x*w,y*h,w,h);
     g.DrawImage(image,box,new TileCell{Columns=tile.Columns,Rows=tile.Rows,Column=x,Row=y}.Region(image),GraphicsUnit.Pixel);
     var rule=tile.Rule(x,y);
     if(rule==null){if(tile.High==null||!tile.High.Covers(x,y))g.FillRectangle(off,box);}
     else for(int z=0;z<9;z++){
      if(z!=4&&(!tile.Corners&&!tile.Links&&zoneBits[z]>15||(tile.Key(rule.Mask)&zoneBits[z])==0))continue;
      g.FillRectangle(tile.Links&&(rule.Mask&AutoTile.Beside)!=0?gap:on,box.X+z%3*w/3,box.Y+z/3*h/3,w/3,h/3);
     }
     g.DrawRectangle(grid,box.X,box.Y,box.Width,box.Height);
    }
    if(tile.High!=null)using(var line=new Pen(Color.FromArgb(120,220,255),2))using(var back=new SolidBrush(Color.FromArgb(205,24,25,32)))using(var ink2=new SolidBrush(Color.FromArgb(150,228,255))){
     var q=tile.High;
     Action<int,int,int,int,string> area=(x,y,cw,ch,text)=>{
      if(x<0||y<0)return;g.DrawRectangle(line,x*w+1,y*h+1,cw*w-2,ch*h-2);var size=g.MeasureString(text,d.Font);
      g.FillRectangle(back,x*w+2,y*h+2,Math.Min(size.Width,cw*w-4),size.Height);g.DrawString(text,d.Font,ink2,x*w+2,y*h+2);
     };
     area(q.Column,q.Row,4,4,BF("High: top","Alto: topo"));area(q.Column,q.Wall,4,1,BF("Cliff","Paredão"));area(q.Column,q.WaterWall,4,1,BF("Cliff in water","Paredão na água"));
     area(q.LeftColumn,q.LeftRow,1,2,BF("Ramp","Rampa"));area(q.RightColumn,q.RightRow,1,2,BF("Ramp","Rampa"));
    }
    using(var gold=new Pen(Color.Gold,2))g.DrawRectangle(gold,chosen.X*w+1,chosen.Y*h+1,w-2,h-2);
   };
   Point held=new Point(-1,-1);
   Action<MouseEventArgs,bool> mark=(e,first)=>{
    float w=(sheet.Width-1f)/tile.Columns,h=(sheet.Height-1f)/tile.Rows;
    if(e.X<0||e.Y<0||e.X>=sheet.Width-1||e.Y>=sheet.Height-1||e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
    int x=Math.Min(tile.Columns-1,(int)(e.X/w)),y=Math.Min(tile.Rows-1,(int)(e.Y/h));
    int zx=Math.Min(2,(int)((e.X/w-x)*3)),zy=Math.Min(2,(int)((e.Y/h-y)*3));var spot=new Point(x*3+zx,y*3+zy);
    if(!first&&spot==held)return;held=spot;chosen=new Point(x,y);
    var rule=tile.Rule(x,y);int bit=zoneBits[zy*3+zx];
    if(bit==0){
     if(e.Button==MouseButtons.Right){if(rule!=null)tile.Rules.Remove(rule);}
     else if(rule==null)tile.Rules.Add(new AutoTileRule{Column=x,Row=y});else if(first){if(tile.Links&&(rule.Mask&AutoTile.Beside)==0)rule.Mask=AutoTile.Beside;else tile.Rules.Remove(rule);}
    }else if(bit<16||tile.Corners||tile.Links){
     if(e.Button==MouseButtons.Right){if(rule!=null)rule.Mask&=~bit;}
     else{if(rule==null)tile.Rules.Add(rule=new AutoTileRule{Column=x,Row=y});rule.Mask|=bit;}
    }
    repaint();
   };
   sheet.MouseDown+=(s,e)=>mark(e,true);sheet.MouseMove+=(s,e)=>{if(e.Button!=MouseButtons.None)mark(e,false);};
   trial.Paint+=(s,e)=>{
    var image=art();var g=e.Graphics;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
    if(image!=null)foreach(var c in map.Cells){
     var tileCell=tile.Resolve(null,map,"t",c.X,c.Y,false);
     if(tileCell!=null)g.DrawImage(image,new Rectangle(2+c.X*trialStep,2+c.Y*trialStep,trialStep,trialStep),tileCell.Region(image),GraphicsUnit.Pixel);
    }
    if(image!=null&&tile.Links)for(int y=0;y<cells;y++)for(int x=0;x<cells;x++){
     var gapCell=map.Get(x,y)==null?tile.BesideCell(map,"t",x,y):null;
     if(gapCell!=null)g.DrawImage(image,new Rectangle(2+x*trialStep,2+y*trialStep,trialStep,trialStep),gapCell.Region(image),GraphicsUnit.Pixel);
    }
    if(image!=null&&tile.High!=null)foreach(var c in tops.Cells)g.DrawImage(image,new Rectangle(2+c.X*trialStep,2+c.Y*trialStep,trialStep,trialStep),c.Region(image),GraphicsUnit.Pixel);
    using(var grid=new Pen(Color.FromArgb(34,255,255,255)))for(int i=0;i<=cells;i++){g.DrawLine(grid,2+i*trialStep,2,2+i*trialStep,2+cells*trialStep);g.DrawLine(grid,2,2+i*trialStep,2+cells*trialStep,2+i*trialStep);}
   };
   MouseEventHandler test=(s,e)=>{
    int x=(e.X-2)/trialStep,y=(e.Y-2)/trialStep;if(e.X<2||e.Y<2||x>=cells||y>=cells||e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return;
    bool put=e.Button==MouseButtons.Left;
    if(level==0){map.Set(x,y,put?new TileCell{Template="t"}:null);foreach(var c in tops.Cells.ToArray())tile.Look(place,tops,"t",c.X,c.Y);}
    else if(!put)tile.Lower(place,tops,"t",x,y);else if(level==1)tile.Raise(place,tops,"t",x,y);else tile.PlaceRamp(place,tops,"t",x,y);
    trial.Invalidate();
   };
   trial.MouseDown+=test;trial.MouseMove+=(s,e)=>{if(e.Button!=MouseButtons.None)test(s,e);};
   d.CancelButton=Btn(d,Ui.T("Cancel"),750,640,112,d.Close);
   Btn(d,Ui.T("Apply"),870,640,124,()=>{
    item.Collidable=solid.Checked;tile.JoinBorder=border.Checked;tile.CellSize=(int)cell.Value;var low=under.SelectedItem as Prefab;tile.UnderId=low==null?"":low.Id;
    if(SaveAutoTile(model,item,tile))d.DialogResult=DialogResult.OK;
   },true);
   if(find(tile.ImageId)==null){tile.ImageId=item.Sprites[0].Frame.AssetId;guess();}
   else{loading=true;var image=art();pixels.Value=Math.Max(1,Math.Min(1024,image.Width/tile.Columns));loading=false;
    // Older objects may have both storeys marked as variations of the same ground.
    if(tile.High==null&&MixedStoreys(tile,image)){seekHigh();loading=true;useHigh.Checked=true;loading=false;}
    layout();}
   loading=true;source.SelectedIndex=selectedSource();loading=false;
   if(fresh&&tile.Rules.Count==0&&tile.Columns>=3&&tile.Rows>=3)FillAutoTile(tile,tile.Columns==4&&tile.Rows==4?1:0,0,0);
   zoom.Value=Math.Max(24,Math.Min(54,477/tile.Columns));repaint();PrepareTestDialog(d);
   if(d.ShowDialog(this)!=DialogResult.OK)return;
  }
  ArmObject(model);
 }
}
