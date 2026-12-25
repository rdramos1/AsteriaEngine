using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

// Second storey of a terrain sheet: a 4 x 4 block of tops, the cliff under it and two ramps.
public sealed class HighGround {
 [XmlAttribute] public int Column,Row,Wall;
 [XmlAttribute,DefaultValue(-1)] public int WaterWall=-1,LeftColumn=-1,LeftRow=-1,RightColumn=-1,RightRow=-1;
 [XmlAttribute,DefaultValue(true)] public bool Block=true;
 internal const int Top=1,Cliff=2,LeftTop=3,LeftBase=4,RightTop=5,RightBase=6;
 // Optional second image with ramps for the front, the back and the four corners, always 8 x 5 cells.
 [XmlAttribute,DefaultValue("")] public string RampImage="";
 internal const int RampColumns=8,RampRows=5;
 // Optional image of its own, with the same number of columns and rows as the ground.
 [XmlAttribute,DefaultValue("")] public string Image="";
 [XmlIgnore] public bool AllWays{get{return !String.IsNullOrEmpty(RampImage)&&LeftColumn>=0&&RightColumn>=0;}}
 [XmlIgnore] public bool HasRamps{get{return LeftColumn>=0||RightColumn>=0;}}
 // A ramp is a group of cells around the high cell it leads to. Each cell keeps its number in Part.
 internal const int West=0,East=1,South=2,North=3,SouthWest=4,SouthEast=5,NorthWest=6,NorthEast=7;
 internal const int SouthTop=7,SouthBase=8,NorthSlope=9,SW=10,SE=15,NW=20,NE=24,LastPart=27;
 internal struct Piece { internal int X,Y,Part; }
 static Piece[] Group(params int[] v){var list=new Piece[v.Length/3];for(int i=0;i<list.Length;i++)list[i]=new Piece{X=v[i*3],Y=v[i*3+1],Part=v[i*3+2]};return list;}
 internal static readonly Piece[][] Ramps={
  Group(-1,0,3,-1,1,4),Group(1,0,5,1,1,6),Group(0,1,7,0,2,8),Group(0,-1,9),
  Group(-1,0,10,-1,1,11,-1,2,12,0,1,13,0,2,14),Group(1,0,15,1,1,16,1,2,17,0,1,18,0,2,19),
  Group(0,-1,20,-1,-1,21,-1,0,22,-1,1,23),Group(0,-1,24,1,-1,25,1,0,26,1,1,27)};
 internal static int WayOf(int part){return part<3||part>LastPart?-1:part<5?West:part<7?East:part<9?South:part<10?North:part<15?SouthWest:part<20?SouthEast:part<24?NorthWest:NorthEast;}
 // Up on the right is 1, up on the left is -1. Whoever walks sideways there also goes up or down.
 internal static double Slope(int part){return part==3||part==4||part==10||part==11||part==22||part==23?1:part==5||part==6||part==15||part==16||part==26||part==27?-1:part==12?.5:part==17?-.5:0;}
 public HighGround Copy(){return (HighGround)MemberwiseClone();}
 internal bool Covers(int x,int y){
  return x>=Column&&x<Column+4&&(y>=Row&&y<Row+4||y==Wall||y==WaterWall)||LeftColumn>=0&&x==LeftColumn&&(y==LeftRow||y==LeftRow+1)||RightColumn>=0&&x==RightColumn&&(y==RightRow||y==RightRow+1);
 }
 internal bool Fits(int columns,int rows){
  return Column>=0&&Row>=0&&Column+4<=columns&&Row+4<=rows&&Wall>=0&&Wall<rows&&WaterWall>=-1&&WaterWall<rows&&
   (LeftColumn<0||LeftColumn<columns&&LeftRow>=0&&LeftRow+2<=rows)&&(RightColumn<0||RightColumn<columns&&RightRow>=0&&RightRow+2<=rows);
 }
}
public sealed partial class AutoTile {
 public HighGround High;
 public bool ShouldSerializeHigh(){return High!=null;}
 // A short step, next to the tall cliff. Both can stand on each other.
 public HighGround Low;
 public bool ShouldSerializeLow(){return Low!=null;}
 internal HighGround Kind(TilePlane map){return map!=null&&map.Low?Low:High;}
 internal IEnumerable<HighGround> Storeys(){if(High!=null)yield return High;if(Low!=null)yield return Low;}
 static int PartAt(TilePlane map,string owner,int x,int y){var c=map.Get(x,y);return Owns(c,owner)?c.Part:-1;}
 static bool IsTop(TilePlane map,string owner,int x,int y){return PartAt(map,owner,x,y)==HighGround.Top;}
 static bool Fits(Scene scene,TilePlane map,int x,int y){
  if(scene==null)return true;long px=(long)x*map.Size,py=(long)y*map.Size;
  return scene.InfiniteWorld?Math.Abs(px)<=8388608&&Math.Abs(py)<=8388608:px>=0&&py>=0&&px<scene.Width&&py<scene.Height;
 }
 // The cliff stands on grass when any lower map has a tile there. Otherwise it stands in water.
 static bool Land(Scene scene,TilePlane map,int x,int y){
  if(scene==null)return false;double cx=(x+.5)*map.Size,cy=(y+.5)*map.Size;
  foreach(var other in scene.Maps){
   if(other==map||other.Number>map.Number||other.Number==map.Number&&other.Rank>map.Rank||other.Cells.Count==0)continue;
   var cell=other.Get((int)Math.Floor(cx/other.Size),(int)Math.Floor(cy/other.Size));
   if(cell!=null&&cell.Part!=HighGround.Cliff)return true;
  }
  return false;
 }
 static bool Any(int part,int a,int b){return part==a||part==b;}
 static bool Any(int part,int a,int b,int c){return part==a||part==b||part==c;}
 internal TileCell HighCell(Scene scene,TilePlane map,string owner,int x,int y,int part){
  var h=Kind(map);if(h==null)return null;
  int column=0,row=0,edges=0;bool solid=false,sheet=false;
  if(part==HighGround.Top){
   Func<int,int,bool> joined=(nx,ny)=>IsTop(map,owner,nx,ny)||JoinBorder&&scene!=null&&!scene.InfiniteWorld&&!Fits(scene,map,nx,ny);
   int up=PartAt(map,owner,x,y-1),down=PartAt(map,owner,x,y+1),right=PartAt(map,owner,x+1,y),left=PartAt(map,owner,x-1,y);
   bool n=joined(x,y-1)||Any(up,HighGround.NorthSlope,HighGround.NW,HighGround.NE),s=joined(x,y+1)||Any(down,HighGround.SouthTop,HighGround.SW+3,HighGround.SE+3),
    e=joined(x+1,y)||Any(right,HighGround.RightTop,HighGround.SE,HighGround.NE+2),w=joined(x-1,y)||Any(left,HighGround.LeftTop,HighGround.SW,HighGround.NW+2);
   column=h.Column+(e?w?1:0:w?2:3);row=h.Row+(s?n?1:0:n?2:3);
   if(h.Block)edges=(n?0:N)|(e?0:E)|(w?0:W);
  }else if(part==HighGround.Cliff){
   int right=PartAt(map,owner,x+1,y),left=PartAt(map,owner,x-1,y);
   bool e=right==HighGround.Cliff||right==HighGround.Top||right==HighGround.RightBase||right>HighGround.RightBase,w=left==HighGround.Cliff||left==HighGround.Top||left==HighGround.LeftBase||left>HighGround.RightBase;
   column=h.Column+(e?w?1:0:w?2:3);row=h.WaterWall<0||Land(scene,map,x,y)?h.Wall:h.WaterWall;solid=h.Block;
  }else{
   int right=PartAt(map,owner,x+1,y),left=PartAt(map,owner,x-1,y),up=PartAt(map,owner,x,y-1);sheet=true;
   if(part==HighGround.LeftTop||part==HighGround.SW){
    if(up==HighGround.LeftTop){column=4;row=1;}
    else{edges=N|W;if(part==HighGround.SW)row=2;else{sheet=false;column=h.LeftColumn;row=h.LeftRow;}}
   }else if(part==HighGround.RightTop||part==HighGround.SE){
    if(up==HighGround.RightTop){column=5;row=1;}
    else{edges=N|E;if(part==HighGround.SE)row=3;else{sheet=false;column=h.RightColumn;row=h.RightRow;}}
   }else if(part==HighGround.LeftBase||part==HighGround.NW+3){sheet=false;column=h.LeftColumn;row=h.LeftRow+1;}
   else if(part==HighGround.RightBase||part==HighGround.NE+3){sheet=false;column=h.RightColumn;row=h.RightRow+1;}
   else if(part==HighGround.SouthTop||part==HighGround.SouthBase){
    int lower=part-HighGround.SouthTop;bool e=Any(right,part,HighGround.SE+3+lower),w=Any(left,part,HighGround.SW+3+lower);
    column=e?w?2:1:w?3:0;row=lower;edges=(e?0:E)|(w?0:W);
   }else if(part==HighGround.NorthSlope){
    bool e=Any(right,part,HighGround.NE),w=Any(left,part,HighGround.NW);column=4+(e?w?2:1:w?3:0);edges=(e?0:E)|(w?0:W);
   }else if(part>=HighGround.SW&&part<HighGround.SE){
    int k=part-HighGround.SW;bool e=k>=3&&Any(right,HighGround.SouthTop+k-3,HighGround.SE+k);column=e?k+2:k;row=2;if(k>=3&&!e)edges=E;
   }else if(part>=HighGround.SE&&part<HighGround.NW){
    int k=part-HighGround.SE;bool w=k>=3&&Any(left,HighGround.SouthTop+k-3,HighGround.SW+k);column=w?k+2:k;row=3;if(k>=3&&!w)edges=W;
   }else if(part==HighGround.NW){bool e=Any(right,HighGround.NorthSlope,HighGround.NE);column=e?1:0;row=4;if(!e)edges=E;}
   else if(part==HighGround.NE){bool w=Any(left,HighGround.NorthSlope,HighGround.NW);column=w?5:4;row=4;if(!w)edges=W;}
   else if(part<HighGround.NE){column=part-HighGround.NW+1;row=4;}
   else{column=part-HighGround.NE+5;row=4;}
   if(column<0||sheet&&!h.AllWays)return null;if(!h.Block)edges=0;
  }
  return new TileCell{Image=sheet?h.RampImage:h.Image!=""?h.Image:ImageId,Columns=sheet?HighGround.RampColumns:Columns,Rows=sheet?HighGround.RampRows:Rows,Column=column,Row=row,Solid=solid,Edges=edges,Part=part,Template=owner};
 }
 // The foot of a side ramp can be shared with the ramp right below it.
 static bool Holds(int part,int found){
  return found==part||part==HighGround.LeftBase&&Any(found,HighGround.LeftTop,HighGround.SW)||part==HighGround.RightBase&&Any(found,HighGround.RightTop,HighGround.SE);
 }
 static bool Whole(TilePlane map,string owner,int x,int y,int way){
  if(!IsTop(map,owner,x,y))return false;
  foreach(var piece in HighGround.Ramps[way])if(!Holds(piece.Part,PartAt(map,owner,x+piece.X,y+piece.Y)))return false;
  return true;
 }
 static Point Anchor(int part,int x,int y){
  foreach(var piece in HighGround.Ramps[HighGround.WayOf(part)])if(piece.Part==part)return new Point(x-piece.X,y-piece.Y);
  return new Point(x,y);
 }
 // What stays when a ramp piece goes away: the foot of the ramp above it, or nothing.
 static int Remains(TilePlane map,string owner,int x,int y,int part){
  if(Any(part,HighGround.LeftTop,HighGround.SW)&&PartAt(map,owner,x,y-1)==HighGround.LeftTop&&IsTop(map,owner,x+1,y-1))return HighGround.LeftBase;
  if(Any(part,HighGround.RightTop,HighGround.SE)&&PartAt(map,owner,x,y-1)==HighGround.RightTop&&IsTop(map,owner,x-1,y-1))return HighGround.RightBase;
  return -1;
 }
 // Adds or removes cliffs, and drops ramps that lost their high ground.
 internal bool Structure(Scene scene,TilePlane map,string owner,int x,int y){
  var cell=map.Get(x,y);if(cell!=null&&!Owns(cell,owner))return false;
  int part=cell==null?-1:cell.Part;bool changed=false;
  if(part==HighGround.Top)return false;
  if(part>HighGround.Cliff){
   int way=HighGround.WayOf(part);var top=Anchor(part,x,y);
   var kind=Kind(map);bool offered=way>=0&&(way==HighGround.West?kind.LeftColumn>=0:way==HighGround.East?kind.RightColumn>=0:kind.AllWays);
   if(offered&&Whole(map,owner,top.X,top.Y,way)&&(kind.AllWays||!IsTop(map,owner,top.X,top.Y+1)))return false;
   int rest=Remains(map,owner,x,y,part);map.Set(x,y,rest<0?null:HighCell(scene,map,owner,x,y,rest));if(rest>=0)return true;
   cell=null;part=-1;changed=true;
  }
  bool wall=IsTop(map,owner,x,y-1)&&Fits(scene,map,x,y);
  if(wall&&cell==null)return map.Set(x,y,HighCell(scene,map,owner,x,y,HighGround.Cliff))||changed;
  if(!wall&&part==HighGround.Cliff)return map.Set(x,y,null)||changed;
  return changed;
 }
 internal bool Look(Scene scene,TilePlane map,string owner,int x,int y){
  int part=PartAt(map,owner,x,y);if(part<1)return false;
  var next=HighCell(scene,map,owner,x,y,part);return next!=null&&map.Set(x,y,next);
 }
 void Settle(Scene scene,TilePlane map,string owner,int x,int y){
  bool again=true;for(int turn=0;again&&turn<8;turn++){again=false;for(int dy=-3;dy<=4;dy++)for(int dx=-2;dx<=2;dx++)again|=Structure(scene,map,owner,x+dx,y+dy);}
  for(int dy=-4;dy<=5;dy++)for(int dx=-3;dx<=3;dx++)Look(scene,map,owner,x+dx,y+dy);
 }
 internal bool Raise(Scene scene,TilePlane map,string owner,int x,int y){
  if(Kind(map)==null||IsTop(map,owner,x,y))return false;
  map.Set(x,y,HighCell(scene,map,owner,x,y,HighGround.Top));Settle(scene,map,owner,x,y);return true;
 }
 // The cliff follows the ground above it, so erasing the cliff alone does nothing.
 internal bool Lower(Scene scene,TilePlane map,string owner,int x,int y){
  int part=PartAt(map,owner,x,y);if(Kind(map)==null||part<1||part==HighGround.Cliff)return false;
  if(part>HighGround.Cliff){
   var top=Anchor(part,x,y);var pieces=HighGround.Ramps[HighGround.WayOf(part)];
   foreach(var piece in pieces){
    int px=top.X+piece.X,py=top.Y+piece.Y;if(PartAt(map,owner,px,py)!=piece.Part)continue;
    int rest=Remains(map,owner,px,py,piece.Part);map.Set(px,py,rest<0?null:HighCell(scene,map,owner,px,py,rest));
   }
   Settle(scene,map,owner,top.X,top.Y);return true;
  }
  map.Set(x,y,null);Settle(scene,map,owner,x,y);return true;
 }
 bool RampFits(Scene scene,TilePlane map,string owner,int x,int y,int way){
  var kind=Kind(map);if(kind==null||!IsTop(map,owner,x,y))return false;
  if(!kind.AllWays&&(way>HighGround.East||(way==HighGround.West?kind.LeftColumn:kind.RightColumn)<0||IsTop(map,owner,x,y+1)))return false;
  if(Whole(map,owner,x,y,way))return false;
  foreach(var piece in HighGround.Ramps[way]){
   int px=x+piece.X,py=y+piece.Y;if(!Fits(scene,map,px,py))return false;
   if(map.Get(px,py)==null)continue;
   int now=PartAt(map,owner,px,py);
   if(now==HighGround.Cliff&&piece.X==0&&piece.Y==1||Holds(piece.Part,now))continue;
   if(Any(piece.Part,HighGround.LeftTop,HighGround.SW)&&now==HighGround.LeftBase||Any(piece.Part,HighGround.RightTop,HighGround.SE)&&now==HighGround.RightBase)continue;
   return false;
  }
  return true;
 }
 // Middle of each ramp, seen from the corner of its high cell. The nearest one to the pointer is used.
 static readonly double[] handleX={-.5,1.5,.5,.5,-.5,1.5,-.5,1.5},handleY={.8,.8,1.9,-.5,2.1,2.1,-.5,-.5};
 // The pointer is given in cells.
 internal bool FindRamp(Scene scene,TilePlane map,string owner,double px,double py,out Point top,out int way){
  top=Point.Empty;way=-1;if(Kind(map)==null)return false;
  int cx=(int)Math.Floor(px),cy=(int)Math.Floor(py);double best=1.25*1.25;
  for(int y=cy-3;y<=cy+2;y++)for(int x=cx-2;x<=cx+2;x++){
   if(!IsTop(map,owner,x,y))continue;
   for(int w=0;w<8;w++){
    double dx=px-x-handleX[w],dy=py-y-handleY[w],far=dx*dx+dy*dy;
    if(far<best-1e-9&&RampFits(scene,map,owner,x,y,w)){best=far;top=new Point(x,y);way=w;}
   }
  }
  return way>=0;
 }
 internal bool PlaceRamp(Scene scene,TilePlane map,string owner,int x,int y){return PlaceRamp(scene,map,owner,x+.5,y+.5);}
 internal bool PlaceRamp(Scene scene,TilePlane map,string owner,double px,double py){
  Point top;int way;if(!FindRamp(scene,map,owner,px,py,out top,out way))return false;
  foreach(var piece in HighGround.Ramps[way]){
   int x=top.X+piece.X,y=top.Y+piece.Y,now=PartAt(map,owner,x,y);if(now!=piece.Part&&Holds(piece.Part,now))continue;
   map.Set(x,y,HighCell(scene,map,owner,x,y,piece.Part));
  }
  Settle(scene,map,owner,top.X,top.Y);return true;
 }
}
public partial class Scene {
 internal TilePlane TerrainPlane(int number,int size,bool high,int storey=0,bool low=false){return Maps.FirstOrDefault(m=>m.Number==number&&m.Size==size&&m.High==high&&(!high||m.Storey==storey&&m.Low==low));}
 // Ground is always drawn before the high ground of the same layer, and lower storeys before the ones on top.
 internal void AddPlane(TilePlane map){
  if(Maps.Contains(map))return;
  int at=Maps.FindIndex(m=>m.Number==map.Number&&m.Rank>map.Rank);
  if(at<0)Maps.Add(map);else Maps.Insert(at,map);
 }
}
public partial class Project {
 // Painting or erasing what is under a cliff changes its foot.
 internal void RetileFeet(Scene scene,TilePlane map,int x,int y){
  if(map.High)return;
  foreach(var high in scene.Maps){
   if(!high.High||high.Cells.Count==0)continue;
   int s=map.Size,x0=(int)Math.Floor(x*(double)s/high.Size),x1=(int)Math.Floor(((x+1)*(double)s-1)/high.Size),y0=(int)Math.Floor(y*(double)s/high.Size),y1=(int)Math.Floor(((y+1)*(double)s-1)/high.Size);
   for(int cy=y0;cy<=y1;cy++)for(int cx=x0;cx<=x1;cx++){var cell=high.Get(cx,cy);if(cell!=null&&cell.Part==HighGround.Cliff)Retile(scene,high,cx,cy);}
  }
 }
}
