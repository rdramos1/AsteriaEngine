using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

// Natural painting: woods, clearings, choosing what is active and how dense it is.
partial class Studio {
 bool NaturalMode{get{return freeMode&&activeBrush!=null&&activeBrush.Natural&&!activeBrush.Grid&&!activeBrush.Snap;}}
 sealed class NaturePlan {
  internal Scene Level;internal string Ground="";internal SceneBrush Brush;internal int Count;
  internal List<BrushPart> Parts;internal List<BrushVariant>[] Variants;internal string[] Ids;
  internal readonly Dictionary<string,int> Rank=new Dictionary<string,int>();
  internal readonly Dictionary<Point,List<Item>> Bins=new Dictionary<Point,List<Item>>();
  internal readonly List<Item> Floors=new List<Item>();internal List<TilePlane> Planes;internal int Reach,Salt;internal Dictionary<long,NatureField.Spot>[] Known;internal Dictionary<long,sbyte> Solid=new Dictionary<long,sbyte>();
  // For another thread: the same scene with its own notes.
  internal NaturePlan Alone(){var q=(NaturePlan)MemberwiseClone();q.Known=Parts.Select(k=>new Dictionary<long,NatureField.Spot>()).ToArray();q.Solid=new Dictionary<long,sbyte>();return q;}
  internal static Point Bin(float x,float y){return new Point((int)Math.Floor(x/128f),(int)Math.Floor(y/128f));}
  internal void Record(Item o){
   if(o.OccupancyRadius<=0&&!Rank.ContainsKey(o.PrefabId??""))return;
   var q=o.PlacementPoint;var key=Bin(q.X,q.Y);List<Item> list;if(!Bins.TryGetValue(key,out list))Bins.Add(key,list=new List<Item>());
   list.Add(o);Reach=Math.Max(Reach,Math.Min(1024,o.OccupancyRadius));
  }
 }
 NaturePlan nature;bool natureTold;string fieldKey;Dictionary<long,NatureField.Spot>[] fieldNotes;
 NaturePlan Nature(){
  if(nature!=null&&nature.Level==scene&&nature.Brush==activeBrush&&nature.Count==scene.Items.Count)return nature;
  var b=activeBrush;var plan=new NaturePlan{Level=scene,Brush=b,Count=scene.Items.Count,Parts=b.LiveParts()};
  plan.Salt=NatureField.Salt(b.Seed);string field=b.Seed+" "+b.Fill+" "+String.Join(" ",plan.Parts.Select(q=>b.PartObject(q)+","+q.Gap+","+q.Amount+","+q.Keep+","+(int)q.Habit));
  if(fieldKey!=field||fieldNotes.Sum(k=>k.Count)>400000){fieldKey=field;fieldNotes=plan.Parts.Select(q=>new Dictionary<long,NatureField.Spot>()).ToArray();}plan.Known=fieldNotes;
  plan.Ids=plan.Parts.Select(q=>b.PartObject(q)).ToArray();plan.Variants=plan.Ids.Select(id=>b.Variants.Where(v=>v.PrefabId==id).ToList()).ToArray();
  for(int i=0;i<plan.Ids.Length;i++)if(!plan.Rank.ContainsKey(plan.Ids[i]))plan.Rank.Add(plan.Ids[i],i);
  if(p.Prefabs.Any(m=>m.Id==b.GroundId&&m.AutoTile!=null)){
   plan.Ground=b.GroundId;
   plan.Planes=scene.Maps.OrderByDescending(m=>m.Number).ThenByDescending(m=>scene.Maps.IndexOf(m)).ToList();
   var snapped=new HashSet<string>(p.SceneBrushes.Where(k=>k.Snap).Select(k=>k.Id));int low=scene.Maps.Where(m=>m.Cells.Any(c=>AutoTile.Owns(c,b.GroundId))).Select(m=>m.Number).DefaultIfEmpty(int.MaxValue).Min();
   plan.Floors.AddRange(scene.Items.Where(o=>o.Layer>low&&snapped.Contains(o.PaintedBy??"")));
  }
  foreach(var o in scene.Items)if(o.Layer==b.Layer)plan.Record(o);
  return nature=plan;
 }
 // 0 is not ground, 1 is the flat ground and 2 the top of a high ground.
 static int Floor(NaturePlan plan,int x,int y){
  int level=0;
  foreach(var map in plan.Planes){
   var cell=map.Get((int)Math.Floor((double)x/map.Size),(int)Math.Floor((double)y/map.Size));if(cell==null)continue;
   if(!AutoTile.Owns(cell,plan.Ground)||cell.Part>HighGround.Top)return 0;level=cell.Part==HighGround.Top?2+Math.Abs(map.Number)*64+map.Rank:1;break;
  }
  if(level!=0)foreach(var o in plan.Floors)if(Math.Abs(o.X-x)*2<=o.Width&&Math.Abs(o.Y-y)*2<=o.Height)return 0;
  return level;
 }
 // The whole base stands on one level, with a small margin for the drawn edge of water, paths and cliffs.
 static bool OnGround(NaturePlan plan,Point q,int keep){
  if(plan.Ground=="")return true;
  long key=((long)(q.X&0xFFFFFFF)<<36)|((long)(q.Y&0xFFFFFFF)<<8)|(uint)Math.Min(255,keep);sbyte known;if(plan.Solid.TryGetValue(key,out known))return known>0;
  bool good=Footing(plan,q,keep);plan.Solid[key]=(sbyte)(good?1:0);return good;
 }
 static bool Footing(NaturePlan plan,Point q,int keep){
  int level=Floor(plan,q.X,q.Y);if(level==0)return false;
  int r=keep<12?24:keep+8,d=(int)(r*.75);
  for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++)if((x!=0||y!=0)&&Floor(plan,q.X+x*(x*y==0?r:d),q.Y+y*(x*y==0?r:d))!=level)return false;
  return true;
 }
 bool Growing(NaturePlan plan,int i){return plan.Parts[i].Amount>0&&plan.Variants[i].Any(v=>v.Weight>0);}
 bool NatureFits(NaturePlan plan,int i,NatureField.Spot spot,double pitch){
  var part=plan.Parts[i];var b=activeBrush;var q=spot.At;
  int own=(int)Math.Max(pitch*.45,2*part.Keep);
  // Bigger kinds come first. Smaller ones leave their places free even before they are painted.
  for(int j=0;j<=i;j++){
   if(!Growing(plan,j))continue;int r=j==i?own:part.Keep+plan.Parts[j].Keep;
   foreach(var other in NatureField.Around(plan.Parts[j],plan.Ids[j],b.Fill,new Rectangle(q.X-r,q.Y-r,2*r,2*r),plan.Salt,plan.Known[j]))if(Separation(other.At,q)<(double)r*r&&(j<i?OnGround(plan,other.At,plan.Parts[j].Keep):other.Rank>spot.Rank))return false;
  }
  int reach=Math.Max(own,part.Keep+plan.Reach);var a=NaturePlan.Bin(q.X-reach,q.Y-reach);var z=NaturePlan.Bin(q.X+reach,q.Y+reach);
  for(int y=a.Y;y<=z.Y;y++)for(int x=a.X;x<=z.X;x++){
   List<Item> list;if(!plan.Bins.TryGetValue(new Point(x,y),out list))continue;
   foreach(var o in list){
    int rank;bool known=plan.Rank.TryGetValue(o.PrefabId??"",out rank);if(known&&rank>i&&(plan.Parts[rank].Keep<12||part.Keep<12))continue;
    double need=known&&rank==i?own-2:part.Keep+Math.Min(1024,o.OccupancyRadius)-2;var at=o.PlacementPoint;double dx=at.X-q.X,dy=at.Y-q.Y;if(dx*dx+dy*dy<need*need)return false;
   }
  }
  return true;
 }
 IEnumerable<AreaMark> NatureSpots(Rectangle box,Func<Point,bool> inside){return NatureSpots(Nature(),box,inside);}
 IEnumerable<AreaMark> NatureSpots(NaturePlan plan,Rectangle box,Func<Point,bool> inside){
  var b=activeBrush;
  for(int i=0;i<plan.Parts.Count;i++){
   if(!Growing(plan,i))continue;double pitch=NatureField.Pitch(plan.Parts[i],b.Fill);
   foreach(var spot in NatureField.Around(plan.Parts[i],plan.Ids[i],b.Fill,box,plan.Salt,plan.Known[i])){
    if(!inside(spot.At)||!InWorld(spot.At)||!OnGround(plan,spot.At,plan.Parts[i].Keep)||!NatureFits(plan,i,spot,pitch))continue;
    yield return new AreaMark{Position=spot.At,Valid=true,Variant=NatureField.Pick(plan.Parts[i],plan.Variants[i],spot)};
   }
  }
 }
 IEnumerable<AreaMark> NatureSpots(Rectangle box,bool round){return NatureSpots(box,q=>InRegion(box,q,round));}
 // Everything the brush passed over, so a fast mouse gives the same result as a slow one.
 static bool Near(Point q,Point a,Point b,double r){
  double x=b.X-a.X,y=b.Y-a.Y,l=x*x+y*y,t=l==0?0:Math.Max(0,Math.Min(1,((q.X-a.X)*x+(q.Y-a.Y)*y)/l)),dx=q.X-a.X-t*x,dy=q.Y-a.Y-t*y;return dx*dx+dy*dy<=r*r;
 }
 void NatureSweep(Point a,Point b){
  int r=activeBrush.Radius;var box=Rectangle.FromLTRB(Math.Min(a.X,b.X)-r,Math.Min(a.Y,b.Y)-r,Math.Max(a.X,b.X)+r,Math.Max(a.Y,b.Y)+r);
  if(!BrushAllowed())return;
  if(freeErase)TakeAway(scene.Items.Where(i=>i.Layer==activeBrush.Layer&&i.PaintedBy==activeBrush.Id&&Erasable(i)&&Near(Point.Round(i.PlacementPoint),a,b,r)));
  // The circle where this movement starts was already painted by the one before.
  else{bool first=a==b;foreach(var mark in NatureSpots(box,q=>Near(q,a,b,r)&&(first||!Near(q,a,a,r-1))).ToArray())CommitMark(mark);}
  sequence++;previewValid=false;
 }
 void TakeAway(IEnumerable<Item> list){
  var gone=new HashSet<Item>(list);if(gone.Count==0)return;
  foreach(var child in scene.Items)if(child.Parent!=null&&gone.Contains(child.Parent)&&!gone.Contains(child))child.SetParent(null);
  scene.Items.RemoveAll(gone.Contains);occupied=null;nature=null;takenSpots=null;strokeModified=true;
 }
 void NatureCommit(Item item){
  if(nature!=null&&nature.Count==scene.Items.Count-1){nature.Record(item);nature.Count++;}
  if(!activeBrush.Natural)return;
  var layer=scene.Layer(activeBrush.Layer);bool sorted=layer!=null&&layer.YSorting;
  if(!sorted)scene.SetYSorting(activeBrush.Layer,true);
  if(natureTold)return;natureTold=true;
  var hero=scene.Items.FirstOrDefault(o=>o.Id==scene.Camera.TargetId)??scene.Items.FirstOrDefault(o=>o.CameraTarget||o.KeyboardControl||o.Components.Any(c=>{var s=Lookup(c.Id);return s!=null&&(s.Text??"").Contains("Camera.Follow(Self)");}));
  var own=hero==null?null:scene.Layer(hero.Layer);
  // A character already on a sorted layer was put there on purpose.
  if(hero!=null&&hero.Layer!=activeBrush.Layer&&(own==null||!own.YSorting))Message(hero.Name+BF(" is on layer "+hero.Layer+". Put it on layer "+activeBrush.Layer+" to walk behind and in front of the trees."," está na camada "+hero.Layer+". Ponha na camada "+activeBrush.Layer+" para passar atrás e na frente das árvores."));
 }
 // Seed ----------------------------------------------------------------
 readonly NumericUpDown seedBox=new NumericUpDown{Minimum=0,Maximum=999999};readonly CheckBox seedLuck=new CheckBox{FlatStyle=FlatStyle.Flat,TabStop=false};readonly Label seedLabel=new Label();
 Button seedNew,wholeMap;ContextMenuStrip mapMenu;
 void InitSeed(){
  Put(paintBar,seedLabel,6,45,40,22);seedLabel.ForeColor=dim;seedLabel.TextAlign=ContentAlignment.MiddleLeft;Put(paintBar,seedBox,46,44,76,24);seedBox.BackColor=ink;
  seedNew=Btn(paintBar,"",128,40,58,()=>{RollSeed();TrackLater();});Put(paintBar,seedLuck,196,44,136,24);seedLuck.ForeColor=Color.WhiteSmoke;
  mapMenu=ExtraMenu();wholeMap=Btn(paintBar,"",336,40,110,()=>mapMenu.Show(wholeMap,0,wholeMap.Height+2));
  seedBox.ValueChanged+=delegate{if(syncingBar||activeBrush==null)return;activeBrush.Seed=(int)seedBox.Value;nature=null;ClearMarks();TrackLater();};
  seedLuck.CheckedChanged+=delegate{if(syncingBar||activeBrush==null)return;activeBrush.RandomSeed=seedLuck.Checked;if(seedLuck.Checked)RollSeed();TrackLater();};
 }
 void SeedTexts(){
  seedLabel.Text="Seed";seedNew.Text=BF("New","Nova");seedLuck.Text=BF("Always random","Sempre aleatória");wholeMap.Text=BF("Whole map ▾","Mapa todo ▾");
  hints.SetToolTip(seedBox,BF("The same seed always gives the same places. 0 is the original pattern.","A mesma seed sempre dá os mesmos lugares. 0 é o padrão original."));
  hints.SetToolTip(seedNew,BF("Draw another seed","Sortear outra seed"));hints.SetToolTip(seedLuck,BF("Draws a new seed after every stroke","Sorteia uma seed nova a cada pincelada"));
  mapMenu.Items.Clear();
  Command(mapMenu,BF("Paint the whole map","Pintar o mapa todo"),()=>FillMap(false));
  Command(mapMenu,BF("Start over: erase and paint the whole map","Refazer: apagar e pintar o mapa todo"),()=>FillMap(true));
  Command(mapMenu,BF("Erase everything from this brush","Apagar tudo deste pincel"),EraseMap);
 }
 void SyncSeed(SceneBrush b,bool show){
  seedLabel.Visible=seedBox.Visible=seedNew.Visible=seedLuck.Visible=wholeMap.Visible=show;if(!show)return;
  seedBox.Value=Math.Max(0,Math.Min(999999,b.Seed));seedLuck.Checked=b.RandomSeed;
 }
 void RollSeed(){if(activeBrush==null)return;int next;do next=1+randomBrush.Next(999999);while(next==activeBrush.Seed);activeBrush.Seed=next;nature=null;ClearMarks();SyncPaintBar();}
 // Everywhere the brush can grow: its ground, the scene, or whatever is painted in an endless one.
 Rectangle MapBounds(){
  var b=activeBrush;bool any=false;long l=long.MaxValue,t=long.MaxValue,r=long.MinValue,d=long.MinValue;
  bool own=b.GroundId!=""&&p.Prefabs.Any(m=>m.Id==b.GroundId&&m.AutoTile!=null);if(!own&&!scene.InfiniteWorld)return new Rectangle(0,0,W,H);
  foreach(var map in scene.Maps)foreach(var c in map.Cells){if(own&&!AutoTile.Owns(c,b.GroundId))continue;any=true;long s=map.Size;l=Math.Min(l,c.X*s);t=Math.Min(t,c.Y*s);r=Math.Max(r,c.X*s+s);d=Math.Max(d,c.Y*s+s);}
  if(!any)return Rectangle.Empty;var box=Rectangle.FromLTRB((int)l,(int)t,(int)r,(int)d);return scene.InfiniteWorld?box:Rectangle.Intersect(box,new Rectangle(0,0,W,H));
 }
 const int MapLimit=150000,MapPart=768;
 void FillMap(bool again){
  if(!NaturalMode||run!=null)return;EndDrag();
  if(!BrushAllowed()){Message(BF("Its layer is locked or hidden.","A camada dele está trancada ou escondida."));return;}
  var box=MapBounds();if(box.Width<1||box.Height<1){Message(BF("Paint some ground first.","Pinte um chão primeiro."));return;}
  Cursor=Cursors.WaitCursor;note.Text="    "+BF("Painting the whole map…","Pintando o mapa todo…");note.Refresh();
  try{
   if(again){TakeAway(scene.Items.Where(i=>i.Layer==activeBrush.Layer&&i.PaintedBy==activeBrush.Id&&Erasable(i)).ToArray());if(activeBrush.RandomSeed)RollSeed();}
   var marks=MapMarks(box);int planted=0;occupied=null;scene.Items.Capacity=Math.Max(scene.Items.Capacity,scene.Items.Count+Math.Min(MapLimit,marks.Count)+16);
   foreach(var mark in marks){if(planted==MapLimit)break;CommitMark(mark);planted++;}
   int used=activeBrush.Seed;string more=planted<marks.Count?BF(" • stopped at the limit. Paint again to continue."," • parei no limite. Pinte de novo para continuar."):"";
   PaintDone(BF("Whole map","Mapa todo"));Message(planted+BF(" items planted • seed "," itens plantados • seed ")+used+more);
  }finally{Cursor=Cursors.Default;}
 }
 void EraseMap(){
  if(!NaturalMode||run!=null||!BrushAllowed())return;EndDrag();int before=scene.Items.Count;
  TakeAway(scene.Items.Where(i=>i.Layer==activeBrush.Layer&&i.PaintedBy==activeBrush.Id&&Erasable(i)).ToArray());
  freeErase=true;PaintDone(BF("Erase brush","Apagar pincel"));freeErase=false;Message((before-scene.Items.Count)+BF(" items erased"," itens apagados"));
 }
 // Each core takes a part of the map. The pattern does not depend on the order.
 List<AreaMark> MapMarks(Rectangle box){
  var plan=Nature();var parts=new List<Rectangle>();HashSet<Point> land=null;
  if(plan.Ground!=""){
   land=new HashSet<Point>();foreach(var map in scene.Maps){map.Index();foreach(var c in map.Cells)if(AutoTile.Owns(c,plan.Ground))for(int y=(int)Math.Floor((double)c.Y*map.Size/MapPart);y<=(int)Math.Floor(((double)c.Y+1)*map.Size/MapPart);y++)for(int x=(int)Math.Floor((double)c.X*map.Size/MapPart);x<=(int)Math.Floor(((double)c.X+1)*map.Size/MapPart);x++)land.Add(new Point(x,y));}
  }
  for(int y=(int)Math.Floor(box.Top/(double)MapPart);y*(long)MapPart<=box.Bottom;y++)for(int x=(int)Math.Floor(box.Left/(double)MapPart);x*(long)MapPart<=box.Right;x++)if(land==null||land.Contains(new Point(x,y)))parts.Add(new Rectangle(x*MapPart,y*MapPart,MapPart,MapPart));
  var found=new AreaMark[parts.Count][];
  System.Threading.Tasks.Parallel.For(0,parts.Count,i=>{var part=parts[i];found[i]=NatureSpots(plan.Alone(),Rectangle.Inflate(part,1,1),q=>q.X>=part.X&&q.Y>=part.Y&&q.X<part.Right&&q.Y<part.Bottom&&q.X>=box.Left&&q.Y>=box.Top&&q.X<=box.Right&&q.Y<=box.Bottom).ToArray();});
  return found.SelectMany(f=>f).ToList();
 }

 // The eraser only takes what is turned on.
 bool Erasable(Item o){
  if(activeBrush.Off.Count==0)return true;
  var kinds=activeBrush.Variants.Where(v=>v.PrefabId==(o.PrefabId??"")).ToArray();if(kinds.Length==0)return true;
  var own=kinds.FirstOrDefault(v=>v.ObjectSpriteId==(o.ObjectSpriteId??""));return own==null||!activeBrush.IsOff(own);
 }
 static int FirstOn(SceneBrush b){return Math.Max(0,b.Variants.FindIndex(v=>v.Weight>0));}

 // Choosing what the brush paints --------------------------------------
 sealed class MixRow {internal BrushPart Part;internal string Id;internal BrushVariant Variant;}
 readonly Surface mixPanel=new Surface();readonly HashSet<string> mixOpen=new HashSet<string>();
 Button paintMix;bool mixWanted;int mixTop;
 const int MixLine=28;
 bool Mixable(SceneBrush b){return b!=null&&!b.Grid&&b.Variants.Count>1;}
 void InitMix(){
  view.Controls.Add(mixPanel);mixPanel.Visible=false;mixPanel.BackColor=panel;mixPanel.Cursor=Cursors.Hand;
  paintMix=Btn(paintBar,"",0,4,104,()=>{mixWanted=!mixWanted;SyncPaintBar();});
  mixPanel.Paint+=(s,e)=>DrawMix(e.Graphics);mixPanel.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left)Safe(()=>ClickMix(e.Location));};
  mixPanel.MouseWheel+=(s,e)=>{mixTop-=Math.Sign(e.Delta)*MixLine*2;SyncMix();};mixPanel.MouseEnter+=delegate{if(!mixPanel.Focused&&!testing)mixPanel.Focus();};
 }
 List<MixRow> MixRows(){
  var rows=new List<MixRow>();var b=p.ObjectBrush(armedObject);if(b==null)return rows;
  bool groups=b.Parts.Any(q=>q.ObjectId!="");
  foreach(var part in groups?b.Parts:new List<BrushPart>{null}){
   string id=part==null?b.OwnerId:b.PartObject(part);if(p.Prefabs.All(m=>m.Id!=id))continue;
   if(groups){rows.Add(new MixRow{Part=part,Id=id});if(!mixOpen.Contains(id))continue;}
   foreach(var v in b.Variants.Where(v=>v.PrefabId==id))rows.Add(new MixRow{Part=part,Id=id,Variant=v});
  }
  return rows;
 }
 void SyncMix(){
  var b=armedObject==null?null:p.ObjectBrush(armedObject);bool show=mixWanted&&paintBar.Visible&&Mixable(b);
  if(show){
   int all=MixRows().Count*MixLine+8,height=Math.Min(all,Math.Max(MixLine*3,view.Height-paintBar.Bottom-16));mixTop=Math.Max(0,Math.Min(mixTop,all-height));
   mixPanel.SetBounds(paintBar.Left,paintBar.Bottom+4,b.Parts.Any(q=>q.ObjectId!="")?320:236,height);mixPanel.BringToFront();mixPanel.Invalidate();
  }
  if(mixPanel.Visible!=show)mixPanel.Visible=show;
 }
 void DrawMix(Graphics g){
  var b=armedObject==null?null:p.ObjectBrush(armedObject);if(b==null)return;
  g.SmoothingMode=SmoothingMode.AntiAlias;int y=4-mixTop;bool groups=b.Parts.Any(q=>q.ObjectId!="");
  foreach(var row in MixRows()){
   if(y>-MixLine&&y<mixPanel.Height){
    bool head=row.Variant==null;var set=b.Variants.Where(v=>v.PrefabId==row.Id).ToArray();int on=set.Count(v=>!b.IsOff(v));
    int x=head||!groups?8:34;var box=new Rectangle(x,y+6,16,16);bool full=head?on==set.Length:!b.IsOff(row.Variant),part=head&&on>0&&!full;
    EditorShape.Fill(g,box,full||part?mint:tile,4);
    using(var pen=new Pen(ink,2.2f)){if(part)g.DrawLine(pen,x+4,y+14,x+12,y+14);else if(full)g.DrawLines(pen,new[]{new Point(x+4,y+14),new Point(x+7,y+17),new Point(x+12,y+11)});}
    var shown=head?set.FirstOrDefault(v=>!b.IsOff(v))??set.FirstOrDefault():row.Variant;Asset art;
    if(shown!=null&&mediaById.TryGetValue(shown.ImageId,out art)&&art.Image!=null){
     var cell=TightRegion(art.Image,shown.Cell().Region(art.Image));float k=Math.Min(24f/Math.Max(1,cell.Width),24f/Math.Max(1,cell.Height));float w=cell.Width*k,h=cell.Height*k;
     DrawFit(g,art.Image,cell,new RectangleF(x+22+(24-w)/2,y+2+(24-h)/2,w,h));
    }
    var model=p.Prefabs.Find(m=>m.Id==row.Id);string name=head?model.Name:row.Variant.Name;var color=full||part?Color.WhiteSmoke:dim;
    TextRenderer.DrawText(g,name,Font,new Rectangle(x+52,y,head?126:mixPanel.Width-x-58,MixLine),color,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    if(head){
     TextRenderer.DrawText(g,mixOpen.Contains(row.Id)?"▾":"▸",Font,new Rectangle(188,y,22,MixLine),dim,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
     foreach(int side in new[]{0,1}){var r=new Rectangle(214+side*76,y+4,22,20);EditorShape.Fill(g,r,tile,5);TextRenderer.DrawText(g,side==0?"–":"+",Font,r,Color.WhiteSmoke,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);}
     TextRenderer.DrawText(g,row.Part.Amount+"%",Font,new Rectangle(236,y,54,MixLine),color,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);
    }
   }
   y+=MixLine;
  }
 }
 static void DrawFit(Graphics g,Image image,Rectangle cell,RectangleF box){
  var mode=g.InterpolationMode;var offset=g.PixelOffsetMode;g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
  g.DrawImage(image,box,cell,GraphicsUnit.Pixel);g.InterpolationMode=mode;g.PixelOffsetMode=offset;
 }
 void ClickMix(Point at){
  var rows=MixRows();int n=(at.Y-4+mixTop)/MixLine;if(at.Y-4+mixTop<0||n>=rows.Count)return;
  var row=rows[n];var b=p.ObjectBrush(armedObject);bool head=row.Variant==null;
  if(head&&at.X>=188){
   if(at.X<212){if(!mixOpen.Remove(row.Id))mixOpen.Add(row.Id);SyncMix();return;}
   row.Part.Amount+=at.X<240?-25:at.X>=288?25:0;
  }else if(head){
   var set=b.Variants.Where(v=>v.PrefabId==row.Id).Select(SceneBrush.Key).ToArray();bool any=set.Any(k=>!b.Off.Contains(k));b.Off.RemoveAll(set.Contains);if(any)b.Off.AddRange(set);
  }else{string key=SceneBrush.Key(row.Variant);if(!b.Off.Remove(key))b.Off.Add(key);}
  MixChanged(b);
 }
 void MixChanged(SceneBrush b){
  p.SyncObjectBrush(armedObject);nature=null;activeVariant=b.Variants.ElementAtOrDefault(FirstOn(b));
  Changed();ClearMarks();SyncMix();
 }
}
