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
  internal readonly List<Item> Floors=new List<Item>();internal List<TilePlane> Planes;internal int Reach;
  internal static Point Bin(float x,float y){return new Point((int)Math.Floor(x/128f),(int)Math.Floor(y/128f));}
  internal void Record(Item o){
   if(o.OccupancyRadius<=0&&!Rank.ContainsKey(o.PrefabId??""))return;
   var q=o.PlacementPoint;var key=Bin(q.X,q.Y);List<Item> list;if(!Bins.TryGetValue(key,out list))Bins.Add(key,list=new List<Item>());
   list.Add(o);Reach=Math.Max(Reach,Math.Min(1024,o.OccupancyRadius));
  }
 }
 NaturePlan nature;bool natureTold;
 NaturePlan Nature(){
  if(nature!=null&&nature.Level==scene&&nature.Brush==activeBrush&&nature.Count==scene.Items.Count)return nature;
  var b=activeBrush;var plan=new NaturePlan{Level=scene,Brush=b,Count=scene.Items.Count,Parts=b.LiveParts()};
  plan.Ids=plan.Parts.Select(q=>b.PartObject(q)).ToArray();plan.Variants=plan.Ids.Select(id=>b.Variants.Where(v=>v.PrefabId==id).ToList()).ToArray();
  for(int i=0;i<plan.Ids.Length;i++)if(!plan.Rank.ContainsKey(plan.Ids[i]))plan.Rank.Add(plan.Ids[i],i);
  if(p.Prefabs.Any(m=>m.Id==b.GroundId&&m.AutoTile!=null)){
   plan.Ground=b.GroundId;
   plan.Planes=scene.Maps.OrderByDescending(m=>m.Number).ToList();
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
   if(!AutoTile.Owns(cell,plan.Ground)||cell.Part>HighGround.Top)return 0;level=cell.Part==HighGround.Top?2:1;break;
  }
  if(level!=0)foreach(var o in plan.Floors)if(Math.Abs(o.X-x)*2<=o.Width&&Math.Abs(o.Y-y)*2<=o.Height)return 0;
  return level;
 }
 // The whole base stands on one level, with a small margin for the drawn edge of water, paths and cliffs.
 static bool OnGround(NaturePlan plan,Point q,int keep){
  if(plan.Ground=="")return true;int level=Floor(plan,q.X,q.Y);if(level==0)return false;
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
   foreach(var other in NatureField.Around(plan.Parts[j],plan.Ids[j],b.Fill,new Rectangle(q.X-r,q.Y-r,2*r,2*r)))if(Separation(other.At,q)<(double)r*r&&(j<i?OnGround(plan,other.At,plan.Parts[j].Keep):other.Rank>spot.Rank))return false;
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
 IEnumerable<AreaMark> NatureSpots(Rectangle box,Func<Point,bool> inside){
  var plan=Nature();var b=activeBrush;
  for(int i=0;i<plan.Parts.Count;i++){
   if(!Growing(plan,i))continue;double pitch=NatureField.Pitch(plan.Parts[i],b.Fill);
   foreach(var spot in NatureField.Around(plan.Parts[i],plan.Ids[i],b.Fill,box)){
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
  else foreach(var mark in NatureSpots(box,q=>Near(q,a,b,r)).ToArray())CommitMark(mark);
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
  if(hero!=null&&hero.Layer!=activeBrush.Layer)Message(hero.Name+BF(" is on layer "+hero.Layer+". Put it on layer "+activeBrush.Layer+" to walk behind and in front of the trees."," está na camada "+hero.Layer+". Ponha na camada "+activeBrush.Layer+" para passar atrás e na frente das árvores."));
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
