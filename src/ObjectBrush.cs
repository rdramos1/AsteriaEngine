using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

// An object with a brush becomes the brush: click it, then paint in the scene.
partial class Studio {
 Prefab armedObject,autoPaint;
 // 0 paints the ground, 1 the high ground, 2 places ramps and 3 paints the low step. The storey starts at 0.
 int autoLevel,autoStorey;string autoLevelOwner="";
 void SetAutoLevel(int n){
  if(autoPaint==null||(n==3?autoPaint.AutoTile.Low:autoPaint.AutoTile.High)==null&&n!=0)return;
  autoLevel=n;ArmObject(autoPaint);
  Message(n==3?BF("Low step • anybody walks over it. Use Storey to put one on top of the other","Degrau baixo • dá para passar por cima andando. Use Andar para pôr um em cima do outro"):n==0?BF("Ground","Chão"):n==1?BF("High ground • the cliff appears by itself below it","Terreno alto • o paredão aparece sozinho embaixo dele"):autoPaint.AutoTile.High.AllWays?BF("Ramp • click on any side or corner of a high ground. Side by side they join. Right button removes","Rampa • clique em qualquer lado ou canto do terreno alto. Lado a lado elas se juntam. Botão direito tira"):BF("Ramp • click beside the lowest row of a high ground, right button removes","Rampa • clique ao lado da última linha do terreno alto, botão direito tira"));
 }
 void SetAutoStorey(int n){
  if(autoPaint==null||autoLevel==0||n==autoStorey)return;autoStorey=Math.Max(0,Math.Min(MostStoreys-1,n));ArmObject(autoPaint);
 }
 const int MostStoreys=8;
 // Goes to the high ground seen at a cell, whatever its kind and storey.
 bool FollowStorey(Point cell){
  foreach(var m in scene.Maps.Where(m=>m.High&&m.Size==paintMap.Size&&m.Number==paintMap.Number).Reverse()){
   var c=m.Get(cell.X,cell.Y);if(!AutoTile.Owns(c,autoPaint.Id))continue;
   autoStorey=Math.Min(MostStoreys-1,m.Storey);SetAutoLevel(m.Low?3:c.Part<=HighGround.Cliff?1:2);return true;
  }
  return false;
 }
 bool StampRamp(int x,int y){
  var tile=autoPaint.AutoTile;
  if(erase){var cell=paintMap.Get(x,y);return AutoTile.Owns(cell,autoPaint.Id)&&cell.Part>HighGround.Cliff&&tile.Lower(scene,paintMap,autoPaint.Id,x,y);}
  if(tile.PlaceRamp(scene,paintMap,autoPaint.Id,pointerCell.X,pointerCell.Y))return true;
  Message(tile.High!=null&&tile.High.AllWays?BF("No room for a ramp here. Click near the border of a high ground, with free cells around it.","Não cabe rampa aqui. Clique perto da borda do terreno alto, com espaço livre em volta."):BF("A ramp goes beside the lowest row of a high ground, with two free cells.","A rampa fica ao lado da última linha do terreno alto, com dois espaços livres."));return false;
 }
 void ClickObjectNode(object tag){
  var part=tag as ObjectPart;var model=ModelOf(tag);
  if(model==null||part!=null&&part.Kind!="brush"&&part.Kind!="autotile"){ExitPaint();return;}
  if(p.ObjectBrush(model)==null){
   ExitPaint();Message(model.Name+BF(" has no brush yet • right-click → Add → Brush to paint with it."," ainda não tem pincel • botão direito → Adicionar → Pincel para pintar com ele."));return;
  }
  ArmObject(model);
 }
 void ArmObject(Prefab model){
  if(run!=null||model==null||!p.Prefabs.Contains(model))return;
  var b=p.ObjectBrush(model);if(b==null)return;
  EndDrag();ExitLayout();ExitPaint();p.SyncObjectBrush(model);
  if(model.AutoTile!=null){
   int size=model.AutoTile.CellSize;var tops=model.AutoTile.High;
   if(autoLevelOwner!=model.Id)autoStorey=0;
   if(autoLevelOwner!=model.Id||(autoLevel==3?model.AutoTile.Low:tops)==null||autoLevel==2&&!tops.HasRamps)autoLevel=0;
   autoLevelOwner=model.Id;bool high=autoLevel>0,step=autoLevel==3;
   var map=scene.TerrainPlane(b.Layer,size,high,autoStorey,step)??new TilePlane{Number=b.Layer,Size=size,High=high,Low=step,Storey=high?autoStorey:0,Name=FreeMapName(model.Name+(step?BF(" low"," baixo"):high?BF(" high"," alto"):"")+(high&&autoStorey>0?" "+(autoStorey+1):""))};
   var rule=model.AutoTile.Match(255,0,0);if(rule==null)return;
   FillBrushes(p.SceneBrushes.IndexOf(b),0,false);
   StartPaint(map,new TileCell{Image=model.AutoTile.ImageId,Columns=model.AutoTile.Columns,Rows=model.AutoTile.Rows,Column=rule.Column,Row=rule.Row,Template=model.Id});
   autoPaint=model;tileTool.SelectedIndex=Math.Max(0,Math.Min(tileTool.Items.Count-1,b.Tool));tileRadius.Value=b.ToolRadius;
  }else{
   FillBrushes(p.SceneBrushes.IndexOf(b),FirstOn(b),false);natureTold=false;ArmBrush();SyncGallery();PaintTools(true);
  }
  armedObject=model;sceneTool=SceneTool.Move;objectTree.Invalidate();SyncPaintBar();
  Message(model.Name+BF("  •  Left paints, right erases, Esc stops","  •  Esquerdo pinta, direito apaga, Esc para"));
 }
 string FreeMapName(string basis){
  string name=basis;for(int n=2;scene.Maps.Any(m=>m.Name==name);n++)name=basis+" "+n;return name;
 }
 void StampAuto(int x,int y){
  if(autoLevel>0){
   var tile=autoPaint.AutoTile;bool done=erase?tile.Lower(scene,paintMap,autoPaint.Id,x,y):tile.Raise(scene,paintMap,autoPaint.Id,x,y);
   if(done){mapTouched=true;scene.AddPlane(paintMap);}
   return;
  }
  var before=paintMap.Get(x,y);
  if(erase){
   if(!AutoTile.Owns(before,autoPaint.Id)||!paintMap.Set(x,y,null))return;
  }else if(!AutoTile.Owns(before,autoPaint.Id)){
   scene.AddPlane(paintMap);
   if(!paintMap.Set(x,y,autoPaint.AutoTile.Resolve(scene,paintMap,autoPaint.Id,x,y,autoPaint.Blueprint.Collidable)))return;
  }
  mapTouched=true;p.RetileAround(scene,paintMap,x,y);if(!erase)p.LayUnder(scene,paintMap,autoPaint,x,y);
 }
 // Drawing a slanted line by hand goes through the cells beside it. The step in the middle is taken back, so the line stays thin.
 readonly List<Point> trail=new List<Point>();readonly HashSet<Point> trailNew=new HashSet<Point>();
 void StampLine(Point at){
  bool slim=!erase&&autoPaint!=null&&autoLevel==0&&autoPaint.AutoTile!=null&&autoPaint.AutoTile.Links;
  bool had=slim&&AutoTile.Owns(paintMap.Get(at.X,at.Y),autoPaint.Id);Stamp(at.X,at.Y);
  if(!slim||trail.Count>0&&trail[trail.Count-1]==at)return;
  if(!had&&AutoTile.Owns(paintMap.Get(at.X,at.Y),autoPaint.Id))trailNew.Add(at);
  trail.Add(at);int n=trail.Count;if(n<4)return;
  Point a=trail[n-4],b=trail[n-3],c=trail[n-2];int dx=b.X-a.X,dy=b.Y-a.Y;
  if(Math.Abs(dx)+Math.Abs(dy)!=1||at.X-c.X!=dx||at.Y-c.Y!=dy||Math.Abs(c.X-b.X)!=Math.Abs(dy)||Math.Abs(c.Y-b.Y)!=Math.Abs(dx)||!trailNew.Contains(b))return;
  trail.RemoveAt(n-3);if(trail.Contains(b))return;
  trailNew.Remove(b);if(paintMap.Set(b.X,b.Y,null))p.RetileAround(scene,paintMap,b.X,b.Y);
 }
 static bool SameGround(TileCell a,TileCell b){return AutoTile.IsAuto(a)&&AutoTile.IsAuto(b)?a.Template==b.Template&&a.Part==b.Part:a.Same(b);}
 Point SnapPoint(Point pt){
  int s=Math.Max(4,activeBrush.CellSize);
  int x=(int)Math.Floor(pt.X/(double)s)*s+s/2,y=(int)Math.Floor(pt.Y/(double)s)*s;
  var pivot=activeVariant==null?BrushPivot.Center:activeVariant.Pivot;
  return new Point(x,pivot==BrushPivot.BottomCenter?y+s:pivot==BrushPivot.TopCenter?y:y+s/2);
 }
 bool SnapTaken(Point pt){
  return SpotTaken(pt);
 }
 void DrawGhost(Graphics g,BrushVariant v,Point position){
  Asset asset;if(v==null||armedObject==null||!mediaById.TryGetValue(v.ImageId,out asset))return;
  var image=asset.Image;var region=v.Cell().Region(image);if(region.Width<1||region.Height<1)return;
  var viewport=Viewport();var pivot=v.NormalizedPivot(image);var at=viewport.Screen(position);
  float w=v.Width*viewport.K,h=v.Height*viewport.K;
  var box=Rectangle.Round(new RectangleF(at.X-w*pivot.X,at.Y-h*pivot.Y,w,h));if(box.Right<0||box.Bottom<0||box.Left>view.Width||box.Top>view.Height)return;
  if(box.Width>400||box.Height>400){DrawFaded(g,image,region,box);return;}
  // The faded copy is made once for each size.
  int wide=Math.Max(1,box.Width),high=Math.Max(1,box.Height);var key=Tuple.Create((Image)image,region,wide,high);Bitmap ghost;
  if(!ghosts.TryGetValue(key,out ghost)){
   if(ghosts.Count>300){foreach(var old in ghosts.Values)old.Dispose();ghosts.Clear();}
   ghost=new Bitmap(wide,high,PixelFormat.Format32bppPArgb);using(var canvas=Graphics.FromImage(ghost))DrawFaded(canvas,image,region,new RectangleF(0,0,wide,high));ghosts.Add(key,ghost);
  }
  g.DrawImageUnscaled(ghost,box.X,box.Y);
 }
 readonly Dictionary<Tuple<Image,Rectangle,int,int>,Bitmap> ghosts=new Dictionary<Tuple<Image,Rectangle,int,int>,Bitmap>();
 static void DrawFaded(Graphics g,Image image,Rectangle region,RectangleF box){
  using(var attributes=new ImageAttributes()){
   attributes.SetColorMatrix(new ColorMatrix{Matrix33=.55f});
   var mode=g.InterpolationMode;var offset=g.PixelOffsetMode;g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
   g.DrawImage(image,Rectangle.Round(box),region.X,region.Y,region.Width,region.Height,GraphicsUnit.Pixel,attributes);
   g.InterpolationMode=mode;g.PixelOffsetMode=offset;
  }
 }
 void DrawAutoGhost(Graphics g){
  if(autoPaint==null||stroking||!Inside(mouseCell))return;
  if(autoLevel>0){
   var tile=autoPaint.AutoTile;string id=autoPaint.Id;int x=mouseCell.X,y=mouseCell.Y;
   if(autoLevel==2){
    Point top;int way;if(!tile.FindRamp(scene,paintMap,id,pointerCell.X,pointerCell.Y,out top,out way))return;
    foreach(var piece in HighGround.Ramps[way])Faint(g,tile.HighCell(scene,paintMap,id,top.X+piece.X,top.Y+piece.Y,piece.Part),top.X+piece.X,top.Y+piece.Y);
    return;
   }
   var now=paintMap.Get(x,y);if(AutoTile.Owns(now,id)&&now.Part==HighGround.Top)return;
   Faint(g,tile.HighCell(scene,paintMap,id,x,y,HighGround.Top),x,y);
   if(paintMap.Get(x,y+1)==null)Faint(g,tile.HighCell(scene,paintMap,id,x,y+1,HighGround.Cliff),x,y+1);
   return;
  }
  if(AutoTile.Owns(paintMap.Get(mouseCell.X,mouseCell.Y),autoPaint.Id))return;
  var cell=autoPaint.AutoTile.Resolve(scene,paintMap,autoPaint.Id,mouseCell.X,mouseCell.Y,false);Faint(g,cell,mouseCell.X,mouseCell.Y);
 }
 void Faint(Graphics g,TileCell cell,int x,int y){
  Asset asset;if(cell==null||!mediaById.TryGetValue(cell.Image,out asset))return;
  int s=paintMap.Size;DrawFaded(g,asset.Image,cell.Region(asset.Image),new RectangleF(x*s,y*s,s,s));
 }
 // Visible part of the main image, in item pixels, relative to the item center.
 RectangleF VisibleBox(Item item){
  var frame=item.SelectedSprite!=null?item.SelectedSprite.Frame:item.CurrentFrame??new SpriteFrame{AssetId=p.Assets[item.Art].ResourceId};
  var asset=AssetById(frame.AssetId);var full=new RectangleF(-item.Width/2f,-item.Height/2f,item.Width,item.Height);if(asset==null)return full;
  var cell=frame.Region(asset.Image);if(cell.Width<1||cell.Height<1)return full;
  var tight=TightRegion(asset.Image,cell);float kx=(float)item.Width/cell.Width,ky=(float)item.Height/cell.Height;
  return new RectangleF(full.X+(tight.X-cell.X)*kx,full.Y+(tight.Y-cell.Y)*ky,tight.Width*kx,tight.Height*ky);
 }
 int NaturalSpacing(Item item){var box=VisibleBox(item);return Math.Max(8,Math.Min(4096,(int)(Math.Max(box.Width,box.Height*.6f))));}
 SceneBrush DefaultObjectBrush(Prefab model){
  return new SceneBrush{OwnerId=model.Id,Name=model.Name,Layer=model.Blueprint.Layer,CellSize=model.AutoTile!=null?model.AutoTile.CellSize:scene.TileSize,Spacing=NaturalSpacing(model.Blueprint),Tool=model.AutoTile!=null?4:0,Variants={new BrushVariant()}};
 }
 // Saves the brush and moves existing items when the layer changes for all of them.
 bool SaveObjectBrush(Prefab model,SceneBrush draft,bool arm=true){
  var old=p.ObjectBrush(model);int answer=1;
  if(old!=null&&old.Layer!=draft.Layer)answer=AskApply(model);
  if(answer==0)return false;
  ExitPaint();FlushEdit();BeginBatch(BF("Brush • ","Pincel • ")+model.Name);
  try{
   draft.OwnerId=model.Id;
   if(old==null)p.SceneBrushes.Add(draft);else{draft.Id=old.Id;p.SceneBrushes[p.SceneBrushes.IndexOf(old)]=draft;}
   model.Blueprint.Layer=draft.Layer;p.SyncObjectBrush(model);
   if(answer>=2)foreach(var level in p.Scenes){
    foreach(var item in level.Items)if(item.PrefabId==model.Id)item.Layer=draft.Layer;
    foreach(var map in level.Maps.Where(m=>m.Number!=draft.Layer).ToArray()){
     foreach(var cell in map.Cells.Where(c=>c.Part==AutoTile.Between&&c.Template==model.Id).ToArray())map.Set(cell.X,cell.Y,null);
     var own=map.Cells.Where(c=>AutoTile.Owns(c,model.Id)).ToArray();if(own.Length==0)continue;
     var target=level.TerrainPlane(draft.Layer,map.Size,map.High,map.Storey,map.Low);
     if(target==null){target=new TilePlane{Number=draft.Layer,Size=map.Size,High=map.High,Low=map.Low,Storey=map.Storey,Name=map.Name};level.AddPlane(target);}
     foreach(var cell in own){target.Set(cell.X,cell.Y,cell);map.Set(cell.X,cell.Y,null);}
     if(map.Cells.Count==0)level.Maps.Remove(map);
    }
   }
   if(answer>=2)p.RefreshAutoTiles(model);
   RefreshTree(model);RefreshScene(pick);Changed();
  }finally{EndBatch();}
  RevealObject(model,"brush");if(arm)ArmObject(model);
  return true;
 }
 void ObjectBrushDialog(Prefab model){
  if(run!=null||model==null)return;
  var current=p.ObjectBrush(model);var draft=current==null?DefaultObjectBrush(model):current.Duplicate();
  bool tiles=model.AutoTile!=null;var style=draft.Variants.FirstOrDefault()??new BrushVariant();
  using(var d=Config(BF("Brush • ","Pincel • ")+model.Name,tiles?270:632)){
   d.ClientSize=new Size(440,tiles?270:632);
   Func<string,int,int,int,int,NumericUpDown> number=(label,y,value,min,max)=>{
    Title(d,label,18,y,250);return Put(d,new NumericUpDown{Minimum=min,Maximum=max,Value=Math.Max(min,Math.Min(max,value)),BackColor=ink},300,y+1,122,26);
   };
   Title(d,tiles?BF("Tool","Ferramenta"):BF("How it paints","Como pinta"),18,14,140).ForeColor=mint;
   var mode=Put(d,new GraphiteCombo(),160,14,262,28);InitList(mode);
   if(tiles)mode.Items.AddRange(tileTool.Items.Cast<object>().ToArray());
   else mode.Items.AddRange(new object[]{BF("One per click","Um por clique"),BF("Scatter in an area","Espalhar em área"),BF("Fill a rectangle","Preencher um retângulo"),BF("Fill a circle","Preencher um círculo")});
   mode.SelectedIndex=tiles?Math.Max(0,Math.Min(mode.Items.Count-1,draft.Tool)):ObjectTool(draft);
   var layer=number(Ui.T("Layer"),54,draft.Layer,-999,999);
   if(tiles){
    var radius=number(BF("Area brush radius (tiles)","Tamanho do pincel grande (tiles)"),90,draft.ToolRadius,1,32);
    Put(d,new Label{Text=BF("Cell size: ","Tamanho da célula: ")+model.AutoTile.CellSize+" px. "+BF("Change it in Autotiling.","Mude em Autotiling.")},18,132,404,26).ForeColor=dim;
    Put(d,new Label{Text=BF("Hold Shift for a rectangle.","Segure Shift para fazer um retângulo.")},18,160,404,26).ForeColor=dim;
    d.CancelButton=Btn(d,Ui.T("Cancel"),160,222,120,d.Close);
    d.AcceptButton=Btn(d,Ui.T("Apply"),290,222,132,()=>{
     draft.Layer=(int)layer.Value;draft.Tool=mode.SelectedIndex;draft.ToolRadius=(int)radius.Value;
     if(SaveObjectBrush(model,draft))d.DialogResult=DialogResult.OK;
    },true);
    PrepareTestDialog(d);d.ShowDialog(this);return;
   }
   var spacing=number(BF("Distance between items (px)","Distância entre os itens (px)"),88,draft.Spacing,3,4096);
   var cell=number(BF("Grid cell (px)","Célula da grade (px)"),122,draft.CellSize,4,1024);
   var radiusArea=number(BF("Area radius (px)","Raio da área (px)"),156,draft.Radius,8,RadiusLimit);
   var amount=number(BF("How many per stroke","Quantos por aplicação"),190,draft.Amount,1,32);
   var density=number(Ui.T("Density (%)"),224,draft.Density,0,100);
   var scatter=number(BF("Random offset (px)","Desvio aleatório (px)"),258,draft.Scatter,0,1024);
   var occupancy=number(BF("Space each one takes (radius, px)","Espaço de cada um (raio, px)"),292,style.OccupancyRadius,0,2048);
   var minimum=number(BF("Minimum distance (px)","Distância mínima (px)"),326,draft.MinimumDistance,0,4096);
   var prevent=Put(d,new CheckBox{Text=Ui.T("Prevent overlap"),Checked=draft.PreventOverlap},18,362,196,28);
   var random=Put(d,new CheckBox{Text=BF("Pick contents at random","Sortear o conteúdo"),Checked=draft.Randomize},222,362,204,28);
   var trim=Put(d,new CheckBox{Text=BF("Ignore transparent edges","Ignorar borda transparente"),Checked=style.IgnoreTransparentMargins},18,392,200,28);
   var sorted=scene.Layer(draft.Layer);
   var ysort=Put(d,new CheckBox{Text=BF("Sort layer by Y","Ordenar camada por Y"),Checked=sorted!=null&&sorted.YSorting},222,392,204,28);
   Title(d,BF("Point placed under the mouse","Ponto que fica no mouse"),18,428,210);
   var pivot=Put(d,new GraphiteCombo(),240,428,182,28);InitList(pivot);
   pivot.Items.AddRange(new object[]{BF("Center","Centro"),BF("Base","Base"),BF("Top","Topo")});
   pivot.SelectedIndex=style.Pivot==BrushPivot.BottomCenter?1:style.Pivot==BrushPivot.TopCenter?2:0;
   var snapBox=Put(d,new CheckBox{Text=BF("Snap to the grid (one per cell)","Encaixar na grade (um por célula)"),Checked=draft.Snap},18,468,404,28);
   var natural=Put(d,new CheckBox{Text=BF("Natural (patches and clearings)","Natural (manchas e clareiras)"),Checked=draft.Natural},18,500,404,28);
   Title(d,BF("Grows only on","Só nasce em"),18,536,200);
   var ground=Put(d,new GraphiteCombo(),240,536,182,28);InitList(ground);ground.Items.Add(BF("Anywhere","Qualquer lugar"));var floors=p.Prefabs.Where(m=>m.AutoTile!=null).OrderBy(m=>m.Name).ToList();
   ground.Items.AddRange(floors.Select(m=>(object)m.Name).ToArray());ground.SelectedIndex=1+floors.FindIndex(m=>m.Id==draft.GroundId);
   Action refresh=()=>{
    int m=mode.SelectedIndex;bool snapped=snapBox.Checked,wild=natural.Checked&&!snapped;radiusArea.Enabled=m==1;amount.Enabled=m==1&&!snapped&&!wild;cell.Enabled=snapped;spacing.Enabled=!snapped&&(!wild||draft.Parts.Count==0);scatter.Enabled=m==0&&!snapped&&!wild;ground.Enabled=wild;natural.Enabled=!snapped;
    density.Enabled=minimum.Enabled=prevent.Enabled=!snapped&&!wild;occupancy.Enabled=!snapped&&(!wild||draft.Parts.Count==0);
   };
   mode.SelectedIndexChanged+=delegate{refresh();};snapBox.CheckedChanged+=delegate{refresh();};natural.CheckedChanged+=delegate{refresh();};refresh();
   d.CancelButton=Btn(d,Ui.T("Cancel"),160,586,120,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),290,586,132,()=>{
    draft.Tool=mode.SelectedIndex;draft.Area=mode.SelectedIndex==1;draft.Snap=snapBox.Checked;draft.Layer=(int)layer.Value;draft.Spacing=(int)spacing.Value;draft.CellSize=(int)cell.Value;
    draft.Radius=(int)radiusArea.Value;draft.Amount=(int)amount.Value;draft.Density=(int)density.Value;draft.Scatter=(int)scatter.Value;draft.MinimumDistance=(int)minimum.Value;
    draft.Natural=natural.Checked;draft.GroundId=ground.SelectedIndex>0?floors[ground.SelectedIndex-1].Id:"";
    draft.PreventOverlap=prevent.Checked;draft.Randomize=random.Checked;
    style.OccupancyRadius=(int)occupancy.Value;style.IgnoreTransparentMargins=trim.Checked;
    style.Pivot=pivot.SelectedIndex==1?BrushPivot.BottomCenter:pivot.SelectedIndex==2?BrushPivot.TopCenter:BrushPivot.Center;
    if(draft.Variants.Count==0)draft.Variants.Add(style);else draft.Variants[0]=style;
    BeginBatch(BF("Brush • ","Pincel • ")+model.Name);
    try{
     var l=scene.Layer(draft.Layer);if((l!=null&&l.YSorting)!=ysort.Checked)scene.SetYSorting(draft.Layer,ysort.Checked);
     if(SaveObjectBrush(model,draft))d.DialogResult=DialogResult.OK;
    }finally{EndBatch();}
   },true);
   PrepareTestDialog(d);d.ShowDialog(this);
  }
 }
}
