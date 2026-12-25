using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// Button that paints its own icon, so it looks the same with any font.
sealed class ToolButton:Button {
 internal string Glyph,Caption;internal bool Chosen;internal Image Art;internal Rectangle Region;
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.Clear(Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
  bool hover=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
  if(Chosen||hover)EditorShape.Fill(g,new Rectangle(1,1,Width-2,Height-2),Chosen?Color.FromArgb(84,72,124):Color.FromArgb(58,60,74),7);
  if(Caption!=null){
   if(Art!=null){g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;g.DrawImage(Art,new Rectangle(7,4,22,22),Region,GraphicsUnit.Pixel);}
   TextRenderer.DrawText(g,Caption,Font,new Rectangle(34,0,Width-36,Height),Chosen?Color.White:Color.FromArgb(200,202,214),TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);return;
  }
  var color=Chosen?Color.White:Color.FromArgb(200,202,214);int x=Width/2-8,y=Height/2-8;
  using(var pen=new Pen(color,1.8f))using(var fill=new SolidBrush(color)){
   switch(Glyph){
    case "one":g.FillEllipse(fill,x+5,y+5,6,6);break;
    case "area":pen.DashStyle=DashStyle.Dot;g.DrawEllipse(pen,x,y,16,16);g.FillEllipse(fill,x+3,y+6,4,4);g.FillEllipse(fill,x+9,y+3,4,4);g.FillEllipse(fill,x+8,y+10,4,4);break;
    case "disk":g.FillEllipse(fill,x+1,y+1,14,14);break;
    case "rect":g.FillRectangle(fill,x+1,y+3,14,10);break;
    case "circle":g.DrawEllipse(pen,x+1,y+1,14,14);g.FillEllipse(fill,x+6,y+6,4,4);break;
    case "bucket":g.DrawPolygon(pen,new[]{new Point(x+2,y+7),new Point(x+8,y+1),new Point(x+14,y+7),new Point(x+8,y+13)});g.FillEllipse(fill,x+12,y+10,4,6);break;
    case "grid":for(int i=0;i<3;i++){g.DrawLine(pen,x+1+i*7,y+1,x+1+i*7,y+15);g.DrawLine(pen,x+1,y+1+i*7,x+15,y+1+i*7);}break;
    case "move":g.FillPolygon(fill,new[]{new Point(x+3,y),new Point(x+3,y+14),new Point(x+7,y+10),new Point(x+10,y+16),new Point(x+12,y+15),new Point(x+9,y+9),new Point(x+14,y+9)});break;
    case "box":pen.DashStyle=DashStyle.Dash;g.DrawRectangle(pen,x+1,y+2,14,12);break;
    case "lasso":pen.DashStyle=DashStyle.Dash;g.DrawEllipse(pen,x,y,16,16);g.FillPolygon(fill,new[]{new Point(x+5,y+3),new Point(x+5,y+12),new Point(x+8,y+9),new Point(x+12,y+9)});break;
   }
  }
 }
}
partial class Studio {
 enum SceneTool{Move,Box,Brush}
 SceneTool sceneTool;
 readonly ToolButton[] sceneButtons=new ToolButton[3];
 readonly Panel paintBar=new Panel();
 readonly List<ToolButton> paintButtons=new List<ToolButton>();
 readonly NumericUpDown paintSize=new NumericUpDown(),paintAmount=new NumericUpDown();
 readonly Label paintSizeLabel=new Label(),paintAmountLabel=new Label(),paintName=new Label();
 readonly ToolButton[] levelButtons=new ToolButton[4];readonly Label storeyLabel=new Label();readonly NumericUpDown storeyBox=new NumericUpDown();
 ToolButton paintGrid;Button paintSetup,paintStop;
 bool syncingBar;const int RadiusLimit=1536;
 ToolButton Tool(Control parent,string glyph,int x,int y,Action action){
  var b=Put(parent,new ToolButton{Glyph=glyph,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,TabStop=false},x,y,34,30);
  b.FlatAppearance.BorderSize=0;b.Click+=delegate{Safe(action);};return b;
 }
 void InitSceneTools(){
  if(bundle!=null)return;
  for(int i=0;i<3;i++){int n=i;sceneButtons[i]=Tool(bar,new[]{"move","box","lasso"}[i],292+i*36,5,()=>SetSceneTool((SceneTool)n));}
  view.Controls.Add(paintBar);paintBar.Visible=false;paintBar.Cursor=Cursors.Default;paintBar.BackColor=panel;paintBar.SetBounds(8,8,520,40);
  for(int i=0;i<5;i++){int n=i;paintButtons.Add(Tool(paintBar,"one",6+i*36,5,()=>SetPaintTool(n)));}
  for(int i=0;i<4;i++){int n=i;levelButtons[i]=Tool(paintBar,"",6+i*92,41,()=>SetAutoLevel(n));levelButtons[i].Width=88;levelButtons[i].Caption="";}
  Put(paintBar,storeyLabel,374,45,60,22);Put(paintBar,storeyBox,438,44,48,24);storeyLabel.TextAlign=ContentAlignment.MiddleRight;storeyLabel.ForeColor=dim;storeyBox.BackColor=ink;storeyBox.Minimum=1;storeyBox.Maximum=MostStoreys;
  storeyBox.ValueChanged+=delegate{if(!syncingBar)Safe(()=>SetAutoStorey((int)storeyBox.Value-1));};
  paintGrid=Tool(paintBar,"grid",0,5,()=>{var b=p.ObjectBrush(armedObject);if(b==null)return;b.Snap=!b.Snap;ClearMarks();SyncPaintBar();});
  Put(paintBar,paintSizeLabel,0,9,70,22);Put(paintBar,paintSize,0,8,58,24);Put(paintBar,paintAmountLabel,0,9,60,22);Put(paintBar,paintAmount,0,8,48,24);
  paintSizeLabel.TextAlign=paintAmountLabel.TextAlign=ContentAlignment.MiddleRight;paintSizeLabel.ForeColor=paintAmountLabel.ForeColor=dim;paintSize.BackColor=paintAmount.BackColor=ink;
  paintSize.ValueChanged+=delegate{if(syncingBar||armedObject==null)return;if(autoPaint!=null){tileRadius.Value=paintSize.Value;p.ObjectBrush(armedObject).ToolRadius=(int)paintSize.Value;}else{activeBrush.Radius=(int)paintSize.Value;ClearMarks();}};
  paintAmount.ValueChanged+=delegate{if(!syncingBar&&armedObject!=null&&autoPaint==null){if(activeBrush.Natural)activeBrush.Fill=(int)paintAmount.Value;else activeBrush.Amount=(int)paintAmount.Value;ClearMarks();}};
  tileRadius.Maximum=32;tileRadius.ValueChanged+=delegate{SyncPaintBar();};radiusControl.ValueChanged+=delegate{SyncPaintBar();};
  paintSetup=Btn(paintBar,"",0,4,84,()=>ObjectBrushDialog(armedObject));paintStop=Btn(paintBar,"",0,4,62,ExitPaint);
  InitMix();InitSeed();SceneToolTexts();
 }
 void SceneToolTexts(){
  if(paintSetup==null)return;paintMix.Text=BF("Contents","Conteúdos");SeedTexts();hints.SetToolTip(paintMix,BF("Choose what this brush paints","Escolher o que este pincel pinta"));
  paintSetup.Text=BF("Settings","Ajustes");paintStop.Text=BF("Stop","Parar");
  hints.SetToolTip(sceneButtons[0],BF("Select and move (V)","Selecionar e mover (V)"));
  hints.SetToolTip(sceneButtons[1],BF("Select with a box (M). Shift adds, Ctrl takes out.","Selecionar com caixa (M). Shift soma, Ctrl tira."));
  hints.SetToolTip(sceneButtons[2],BF("Select by painting (N). Right button takes out, wheel changes the size.","Selecionar pintando (N). Botão direito tira, a rodinha muda o tamanho."));
  hints.SetToolTip(paintGrid,BF("Snap to the grid","Encaixar na grade"));SyncPaintBar();ShowSceneTool();
 }
 void ShowSceneTool(){
  for(int i=0;i<3;i++)if(sceneButtons[i]!=null){sceneButtons[i].Chosen=i==(int)sceneTool&&armedObject==null&&!Painting&&!freeMode;sceneButtons[i].Visible=bar.Width>=520;sceneButtons[i].Invalidate();}
 }
 void SetSceneTool(SceneTool tool){
  EndDrag();ExitLayout();ExitPaint();sceneTool=tool;boxActive=false;view.Cursor=tool==SceneTool.Move?Cursors.Default:Cursors.Cross;ShowSceneTool();view.Invalidate();
  if(tool==SceneTool.Box)Message(BF("Drag a box around the items. Shift adds, Ctrl takes out, Esc goes back.","Arraste uma caixa em volta dos itens. Shift soma, Ctrl tira, Esc volta."));
  if(tool==SceneTool.Brush)Message(BF("Paint over the items to select them. Right button takes out, Esc goes back.","Pinte por cima dos itens para selecionar. Botão direito tira, Esc volta."));
 }

 // Paint bar ------------------------------------------------------------
 static int ObjectTool(SceneBrush b){return b.Grid?b.Tool:b.Area?1:b.Tool==1?0:Math.Min(3,b.Tool);}
 bool RegionTool{get{return freeMode&&activeBrush!=null&&activeBrush.OwnerId!=""&&ObjectTool(activeBrush)>=2;}}
 void SetPaintTool(int n){
  var b=p.ObjectBrush(armedObject);if(b==null)return;
  EndDrag();b.Tool=n;
  if(autoPaint!=null)tileTool.SelectedIndex=n;else{b.Area=n==1;ClearMarks();SyncGallery();}
  SyncPaintBar();view.Focus();
 }
 void SyncPaintBar(){
  if(paintSetup==null)return;
  var b=armedObject==null?null:p.ObjectBrush(armedObject);paintBar.Visible=b!=null;ShowSceneTool();if(b==null){SyncMix();return;}
  galleryTools.Visible=false;syncingBar=true;
  bool tiles=autoPaint!=null,ramp=tiles&&autoLevel==2;int tool=tiles?tileTool.SelectedIndex:ObjectTool(b);
  string[] glyphs=tiles?new[]{"one","rect","circle","bucket","disk"}:new[]{"one","area","rect","circle",""};
  string[] names=tiles?new[]{BF("One tile at a time","Um tile por vez"),BF("Fill a rectangle","Preencher um retângulo"),BF("Fill a circle","Preencher um círculo"),BF("Bucket","Balde"),BF("Big brush","Pincel grande")}
   :new[]{BF("One per click","Um por clique"),BF("Scatter in an area","Espalhar em área"),BF("Fill a rectangle","Preencher um retângulo"),BF("Fill a circle","Preencher um círculo"),""};
  int[] order=tiles?new[]{0,4,1,2,3}:new[]{0,1,2,3,4};int x=6;
  foreach(int i in order){
   var button=paintButtons[i];button.Glyph=glyphs[i];button.Visible=glyphs[i]!="";button.Enabled=!ramp;button.Chosen=i==tool&&!ramp;hints.SetToolTip(button,names[i]);
   if(glyphs[i]!=""){button.Left=x;x+=36;}button.Invalidate();
  }
  paintGrid.Visible=!tiles;paintGrid.Chosen=b.Snap;if(!tiles){paintGrid.Left=x+6;x+=42;}paintGrid.Invalidate();
  bool sized=tiles?tool==4:tool==1;
  paintSizeLabel.Visible=paintSize.Visible=sized;
  if(sized){
   paintSizeLabel.Text=BF("Size","Tamanho");paintSize.Minimum=1;paintSize.Maximum=tiles?32:RadiusLimit;if(!tiles)paintSize.Minimum=8;
   paintSize.Value=Math.Max(paintSize.Minimum,Math.Min(paintSize.Maximum,tiles?tileRadius.Value:b.Radius));
   paintSizeLabel.Left=x;paintSize.Left=x+74;x+=138;
  }
  bool dense=!tiles&&b.Natural&&!b.Snap,counted=!tiles&&!b.Snap&&(tool==1||dense&&tool>1);paintAmountLabel.Visible=paintAmount.Visible=counted;
  if(counted){
   paintAmountLabel.Text=dense?BF("Density %","Densidade %"):BF("Count","Quantos");paintAmountLabel.Width=dense?80:60;paintAmount.Width=dense?54:48;
   paintAmount.Minimum=dense?10:1;paintAmount.Maximum=dense?400:32;paintAmount.Increment=dense?10:1;paintAmount.Value=dense?b.Fill:b.Amount;paintAmountLabel.Left=x;paintAmount.Left=x+(dense?84:64);x+=dense?144:118;
  }
  paintMix.Visible=!tiles&&Mixable(b);if(paintMix.Visible){paintMix.Left=x+8;x+=112;}
  var high=tiles?autoPaint.AutoTile.High:null;var step=tiles?autoPaint.AutoTile.Low:null;bool tall=high!=null||step!=null;paintBar.Height=!tall&&!dense?40:76;SyncSeed(b,dense);
  int spot=6;
  foreach(int i in new[]{0,1,3,2}){
   var button=levelButtons[i];button.Visible=tall&&(i==0||i==1&&high!=null||i==2&&high!=null&&high.HasRamps||i==3&&step!=null);if(!button.Visible)continue;button.Left=spot;spot+=92;
   var kind=i==3?step:high;Asset sheet;mediaById.TryGetValue(kind!=null&&kind.Image!=""?kind.Image:autoPaint.AutoTile.ImageId,out sheet);
   button.Caption=i==3?BF("Low","Baixo"):i==0?BF("Ground","Chão"):i==1?BF("High","Alto"):BF("Ramp","Rampa");button.Chosen=i==autoLevel;button.Art=sheet==null?null:sheet.Image;
   if(sheet!=null){
    var t=autoPaint.AutoTile;var rule=i==0?t.Match(0,0,0):null;var c=new TileCell{Columns=t.Columns,Rows=t.Rows,Column=i==0?rule.Column:i!=2?kind.Column+3:high.LeftColumn>=0?high.LeftColumn:high.RightColumn,Row=i==0?rule.Row:i==3?kind.Row+3:i==1?high.Wall:high.LeftColumn>=0?high.LeftRow:high.RightRow};
    button.Region=c.Region(sheet.Image);
   }
   hints.SetToolTip(button,i==3?BF("Paint a low step. Anybody walks over it.","Pintar um degrau baixo. Dá para passar por cima andando."):i==0?BF("Paint the flat ground","Pintar o chão plano"):i==1?BF("Paint high ground. The cliff comes by itself.","Pintar o terreno alto. O paredão vem sozinho."):high.AllWays?BF("Click on any side or corner of the high ground to place a ramp","Clique em qualquer lado ou canto do terreno alto para pôr uma rampa"):BF("Click beside the high ground to place a ramp","Clique ao lado do terreno alto para pôr uma rampa"));button.Invalidate();
  }
  storeyLabel.Visible=storeyBox.Visible=tall;storeyLabel.Left=spot;storeyBox.Left=spot+64;storeyLabel.Text=BF("Storey","Andar");storeyBox.Enabled=autoLevel>0;storeyBox.Value=autoLevel>0?Math.Min(MostStoreys,autoStorey+1):1;
  hints.SetToolTip(storeyBox,BF("1 stands on the ground. Paint with 2 on top of 1, 3 on top of 2.","O 1 fica no chão. Pinte com o 2 em cima do 1, com o 3 em cima do 2."));
  paintSetup.Left=x+8;paintStop.Left=x+96;paintBar.Width=Math.Max(x+164,tall?spot+120:dense?452:0);paintBar.BringToFront();syncingBar=false;SyncMix();
 }

 // Fill a whole rectangle or circle with objects ------------------------
 const int RegionLimit=4000;
 bool regionActive;Point regionFrom,regionTo;
 HashSet<Point> takenSpots;int takenCount=-1;string takenKey;
 bool SpotTaken(Point pt){
  string key=scene.SceneId+activeBrush.Id+activeBrush.Layer;
  if(takenSpots==null||takenCount!=scene.Items.Count||takenKey!=key){
   takenKey=key;takenCount=scene.Items.Count;takenSpots=new HashSet<Point>(scene.Items.Where(i=>i.PaintedBy==activeBrush.Id&&i.Layer==activeBrush.Layer).Select(i=>Point.Round(i.PlacementPoint)));
  }
  return takenSpots.Contains(pt);
 }
 Rectangle RegionBounds(){
  if(ObjectTool(activeBrush)==3){int r=(int)Math.Round(Math.Sqrt(Separation(regionFrom,regionTo)));return new Rectangle(regionFrom.X-r,regionFrom.Y-r,2*r,2*r);}
  return Rectangle.FromLTRB(Math.Min(regionFrom.X,regionTo.X),Math.Min(regionFrom.Y,regionTo.Y),Math.Max(regionFrom.X,regionTo.X),Math.Max(regionFrom.Y,regionTo.Y));
 }
 bool InRegion(Rectangle box,Point q,bool round){
  if(!round)return q.X>=box.Left&&q.Y>=box.Top&&q.X<=box.Right&&q.Y<=box.Bottom;
  double r=box.Width/2.0,dx=q.X-(box.Left+r),dy=q.Y-(box.Top+r);return dx*dx+dy*dy<=r*r;
 }
 int RegionStep(){
  if(activeBrush.Snap)return Math.Max(4,activeBrush.CellSize);
  int gap=activeVariant==null?0:Gap(activeBrush,activeVariant.OccupancyRadius,activeVariant.OccupancyRadius);
  return Math.Max(8,Math.Max(activeBrush.Spacing,gap));
 }
 IEnumerable<Point> RegionSpots(Rectangle box,bool round){
  int step=RegionStep();
  if(activeBrush.Snap){
   for(int y=(int)Math.Floor(box.Top/(double)step)*step;y<=box.Bottom;y+=step)for(int x=(int)Math.Floor(box.Left/(double)step)*step;x<=box.Right;x+=step){
    if(InRegion(box,new Point(x+step/2,y+step/2),round))yield return SnapPoint(new Point(x+step/2,y+step/2));
   }
   yield break;
  }
  var random=new Random(unchecked(sequence*7919+activeBrush.Id.GetHashCode()));int wiggle=(int)(step*.32);
  for(int y=box.Top+step/2;y<=box.Bottom;y+=step)for(int x=box.Left+step/2;x<=box.Right;x+=step){
   var q=new Point(x+random.Next(-wiggle,wiggle+1),y+random.Next(-wiggle,wiggle+1));
   if(random.Next(100)<activeBrush.Density&&InRegion(box,q,round))yield return q;
  }
 }
 void FillRegion(Rectangle box,bool round){
  if(NaturalMode){
   int grown=0;foreach(var mark in NatureSpots(box,round).ToArray()){
    if(grown==RegionLimit){Message(BF("Stopped at "+RegionLimit+" items. Paint again to continue.","Parei em "+RegionLimit+" itens. Pinte de novo para continuar."));break;}
    CommitMark(mark);grown++;
   }
   return;
  }
  bool limit=!activeBrush.Snap&&(activeBrush.PreventOverlap||activeBrush.MinimumDistance>0);
  if(limit)PrepareSpots();
  var random=new Random(unchecked(sequence*104729+activeBrush.Id.GetHashCode()));int placed=0;
  foreach(var q in RegionSpots(box,round).ToArray()){
   if(!InWorld(q)||activeBrush.Snap&&SpotTaken(q))continue;
   var variant=PickVariant(random);if(variant==null)break;
   if(limit&&!occupied.Fits(q,activeBrush,variant.OccupancyRadius))continue;
   if(placed==RegionLimit){Message(BF("Stopped at "+RegionLimit+" items. Paint again to continue.","Parei em "+RegionLimit+" itens. Pinte de novo para continuar."));break;}
   CommitMark(new AreaMark{Variant=variant,Position=q,Valid=true});placed++;
   if(activeBrush.Snap){takenSpots.Add(q);takenCount=scene.Items.Count;}
  }
  sequence++;
 }
 void EraseRegion(Rectangle box,bool round){
  var gone=new HashSet<Item>(scene.Items.Where(i=>i.PaintedBy==activeBrush.Id&&i.Layer==activeBrush.Layer&&InRegion(box,Point.Round(i.PlacementPoint),round)&&Erasable(i)));
  if(gone.Count==0)return;
  foreach(var child in scene.Items)if(child.Parent!=null&&gone.Contains(child.Parent)&&!gone.Contains(child))child.SetParent(null);
  scene.Items.RemoveAll(gone.Contains);occupied=null;takenSpots=null;strokeModified=true;
 }
 void FinishRegion(){
  if(!regionActive)return;regionActive=false;
  if(!freeMode||activeBrush==null)return;
  var box=RegionBounds();bool round=ObjectTool(activeBrush)==3;
  if(box.Width<4&&box.Height<4)return;
  if(freeErase)EraseRegion(box,round);else FillRegion(box,round);
  view.Invalidate();
 }
 void RegionOverlay(Graphics g){
  if(!regionActive||activeBrush==null)return;
  var box=RegionBounds();bool round=ObjectTool(activeBrush)==3;var color=freeErase?Color.Salmon:Color.FromArgb(129,246,214);
  if(NaturalMode){if(!freeErase&&box.Width>0&&box.Height>0&&(long)box.Width*box.Height<=1000000)foreach(var mark in NatureSpots(box,round).Take(160).ToArray()){var state=g.Save();g.ResetTransform();DrawGhost(g,mark.Variant,mark.Position);g.Restore(state);}}
  else if(!freeErase&&box.Width>0&&box.Height>0&&(long)box.Width*box.Height/((long)RegionStep()*RegionStep())<=600)
   foreach(var q in RegionSpots(box,round))if(InWorld(q)&&!(activeBrush.Snap&&SpotTaken(q))){var state=g.Save();g.ResetTransform();DrawGhost(g,activeVariant,q);g.Restore(state);}
  using(var fill=new SolidBrush(Color.FromArgb(36,color)))using(var pen=new Pen(color,2/Zoom)){
   if(round){g.FillEllipse(fill,box);g.DrawEllipse(pen,box);}else{g.FillRectangle(fill,box);g.DrawRectangle(pen,box);}
  }
 }

 // Select in the scene --------------------------------------------------
 bool boxActive,lassoRemove;int boxMode;Point boxFrom,boxTo;int lassoRadius=28;
 HashSet<Item> boxBase=new HashSet<Item>(),boxHits=new HashSet<Item>();
 bool SelectStart(MouseEventArgs e,bool empty=false){
  if(run!=null||layoutMode||freeMode||Painting)return false;
  var q=Local(e.Location);var keys=testing?Keys.None:ModifierKeys;
  if(sceneTool==SceneTool.Brush){
   if(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right)return false;
   lassoRemove=e.Button==MouseButtons.Right;boxActive=true;boxBase=new HashSet<Item>(lassoRemove||(keys&Keys.Shift)!=0?groupItems:new List<Item>());boxHits=new HashSet<Item>(boxBase);
   boxFrom=boxTo=q;Lasso(q);
  }else if(sceneTool==SceneTool.Box||empty){
   if(e.Button!=MouseButtons.Left)return false;
   boxMode=(keys&Keys.Control)!=0?-1:(keys&Keys.Shift)!=0?1:0;
   if(!empty&&boxMode==0&&(RotateHit(e.Location)||HandleAt(e.Location)))return false;
   var top=TopAt(q);
   if(!empty&&boxMode==0&&top!=null&&groupItems.Contains(top))return false;
   boxActive=true;boxFrom=boxTo=q;boxBase=new HashSet<Item>(boxMode==0?new List<Item>():groupItems);boxHits=new HashSet<Item>(boxBase);
  }else return false;
  drag=false;if(!testing)view.Capture=true;view.Invalidate();return true;
 }
 bool SelectMove(MouseEventArgs e){
  if(sceneTool==SceneTool.Brush&&run==null&&!freeMode&&!Painting&&!panning&&!boxActive){boxTo=Local(e.Location);view.Cursor=Cursors.Cross;view.Invalidate();return true;}
  if(!boxActive)return false;
  var q=Local(e.Location);
  if(sceneTool==SceneTool.Brush){
   double radius=Math.Max(2,lassoRadius/Zoom/2);var from=boxTo;double length=Math.Sqrt(Separation(from,q));int steps=Math.Min(200,(int)Math.Ceiling(length/radius));
   for(int i=1;i<=steps;i++)Lasso(new Point(from.X+(int)((q.X-from.X)*(double)i/steps),from.Y+(int)((q.Y-from.Y)*(double)i/steps)));
   boxTo=q;
  }else{boxTo=q;UpdateBox();}
  view.Invalidate();return true;
 }
 static RectangleF ItemBounds(Item o){
  double a=o.Rotation*Math.PI/180,c=Math.Abs(Math.Cos(a)),s=Math.Abs(Math.Sin(a));float w=(float)(o.Width*c+o.Height*s),h=(float)(o.Height*c+o.Width*s);
  return new RectangleF(o.X-w/2,o.Y-h/2,w,h);
 }
 RectangleF BoxArea(){return RectangleF.FromLTRB(Math.Min(boxFrom.X,boxTo.X),Math.Min(boxFrom.Y,boxTo.Y),Math.Max(boxFrom.X,boxTo.X),Math.Max(boxFrom.Y,boxTo.Y));}
 void UpdateBox(){
  var area=BoxArea();boxHits=new HashSet<Item>(boxBase);
  foreach(var o in scene.Items){
   var bounds=ItemBounds(o);
   // A background that surrounds the whole box is not what the user is after.
   if(!bounds.IntersectsWith(area)||bounds.Contains(area)||!Selectable(o))continue;
   if(boxMode<0)boxHits.Remove(o);else boxHits.Add(o);
  }
 }
 void Lasso(Point at){
  double r=lassoRadius/Zoom;
  foreach(var o in scene.Items){
   double dx=o.X-at.X,dy=o.Y-at.Y;bool near=dx*dx+dy*dy<=r*r;
   if(!near){if(Math.Abs(dx)>r+o.Width||Math.Abs(dy)>r+o.Height||o.Width>8*r&&o.Height>8*r||!Hit(o,at))continue;}
   if(!Selectable(o))continue;
   if(lassoRemove)boxHits.Remove(o);else boxHits.Add(o);
  }
 }
 void FinishSelect(){
  if(!boxActive)return;boxActive=false;
  if(sceneTool!=SceneTool.Brush){
   var area=BoxArea();
   if(area.Width<3/Zoom&&area.Height<3/Zoom){
    var hit=TopAt(boxFrom);
    boxHits=new HashSet<Item>(boxBase);if(hit!=null&&!boxHits.Remove(hit)&&boxMode>=0)boxHits.Add(hit);
   }
  }
  var set=boxHits;boxHits=new HashSet<Item>();SetGroup(scene.Items.Where(set.Contains).ToArray());
  if(set.Count>1)Message(set.Count+BF(" selected • drag to move, Delete removes, Ctrl+D duplicates"," selecionados • arraste para mover, Delete exclui, Ctrl+D duplica"));
 }
 void SelectOverlay(Graphics g){
  if(sceneTool==SceneTool.Brush&&run==null){
   float r=lassoRadius/Zoom;using(var pen=new Pen(lassoRemove&&boxActive?Color.Salmon:mint,1.6f/Zoom))using(var fill=new SolidBrush(Color.FromArgb(30,mint))){g.FillEllipse(fill,boxTo.X-r,boxTo.Y-r,2*r,2*r);g.DrawEllipse(pen,boxTo.X-r,boxTo.Y-r,2*r,2*r);}
  }
  if(!boxActive)return;
  var clip=Viewport().Clip;
  if(boxHits.Count>48)Outlines(g,boxHits,Color.Gold);
  else using(var pen=new Pen(Color.Gold,2/Zoom))foreach(var o in boxHits){var b=ItemBounds(o);if(b.IntersectsWith(clip))g.DrawRectangle(pen,b.X,b.Y,b.Width,b.Height);}
  if(sceneTool==SceneTool.Brush)return;
  var area=BoxArea();using(var fill=new SolidBrush(Color.FromArgb(38,mint)))using(var pen=new Pen(mint,1.5f/Zoom)){pen.DashStyle=DashStyle.Dash;g.FillRectangle(fill,area);g.DrawRectangle(pen,area.X,area.Y,area.Width,area.Height);}
 }
}
