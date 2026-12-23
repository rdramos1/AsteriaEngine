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
 [XmlIgnore] public bool HasRamps{get{return LeftColumn>=0||RightColumn>=0;}}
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
   if(other==map||other.Number>map.Number||other.Cells.Count==0)continue;
   var cell=other.Get((int)Math.Floor(cx/other.Size),(int)Math.Floor(cy/other.Size));
   if(cell!=null&&cell.Part!=HighGround.Cliff)return true;
  }
  return false;
 }
 internal TileCell HighCell(Scene scene,TilePlane map,string owner,int x,int y,int part){
  var h=High;if(h==null)return null;
  int column=0,row=0,edges=0;bool solid=false;
  if(part==HighGround.Top){
   Func<int,int,bool> joined=(nx,ny)=>IsTop(map,owner,nx,ny)||JoinBorder&&scene!=null&&!scene.InfiniteWorld&&!Fits(scene,map,nx,ny);
   bool n=joined(x,y-1),s=joined(x,y+1),e=joined(x+1,y)||PartAt(map,owner,x+1,y)==HighGround.RightTop,w=joined(x-1,y)||PartAt(map,owner,x-1,y)==HighGround.LeftTop;
   column=h.Column+(e?w?1:0:w?2:3);row=h.Row+(s?n?1:0:n?2:3);
   if(h.Block)edges=(n?0:N)|(e?0:E)|(w?0:W);
  }else if(part==HighGround.Cliff){
   int right=PartAt(map,owner,x+1,y),left=PartAt(map,owner,x-1,y);
   bool e=right==HighGround.Cliff||right==HighGround.Top||right==HighGround.RightBase,w=left==HighGround.Cliff||left==HighGround.Top||left==HighGround.LeftBase;
   column=h.Column+(e?w?1:0:w?2:3);row=h.WaterWall<0||Land(scene,map,x,y)?h.Wall:h.WaterWall;solid=h.Block;
  }else{
   bool left=part==HighGround.LeftTop||part==HighGround.LeftBase,top=part==HighGround.LeftTop||part==HighGround.RightTop;
   column=left?h.LeftColumn:h.RightColumn;row=(left?h.LeftRow:h.RightRow)+(top?0:1);
   if(column<0)return null;
   if(top&&h.Block)edges=N|(left?W:E);
  }
  return new TileCell{Image=ImageId,Columns=Columns,Rows=Rows,Column=column,Row=row,Solid=solid,Edges=edges,Part=part,Template=owner};
 }
 // Adds or removes cliffs, and drops ramps that lost their high ground.
 internal bool Structure(Scene scene,TilePlane map,string owner,int x,int y){
  var cell=map.Get(x,y);if(cell!=null&&!Owns(cell,owner))return false;
  int part=cell==null?-1:cell.Part;bool changed=false;
  if(part==HighGround.Top)return false;
  if(part>HighGround.Cliff){
   bool left=part<=HighGround.LeftBase;int side=left?1:-1,ty=part==HighGround.LeftTop||part==HighGround.RightTop?y:y-1;
   if((left?High.LeftColumn:High.RightColumn)>=0&&IsTop(map,owner,x+side,ty)&&!IsTop(map,owner,x+side,ty+1)&&
      PartAt(map,owner,x,ty)==(left?HighGround.LeftTop:HighGround.RightTop)&&PartAt(map,owner,x,ty+1)==(left?HighGround.LeftBase:HighGround.RightBase))return false;
   map.Set(x,y,null);cell=null;part=-1;changed=true;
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
  for(int dy=-1;dy<=2;dy++)for(int dx=-1;dx<=1;dx++)Structure(scene,map,owner,x+dx,y+dy);
  for(int dy=-2;dy<=3;dy++)for(int dx=-2;dx<=2;dx++)Look(scene,map,owner,x+dx,y+dy);
 }
 internal bool Raise(Scene scene,TilePlane map,string owner,int x,int y){
  if(High==null||IsTop(map,owner,x,y))return false;
  map.Set(x,y,HighCell(scene,map,owner,x,y,HighGround.Top));Settle(scene,map,owner,x,y);return true;
 }
 // The cliff follows the ground above it, so erasing the cliff alone does nothing.
 internal bool Lower(Scene scene,TilePlane map,string owner,int x,int y){
  int part=PartAt(map,owner,x,y);if(High==null||part<1||part==HighGround.Cliff)return false;
  map.Set(x,y,null);
  if(part>HighGround.Cliff){int other=part==HighGround.LeftTop||part==HighGround.RightTop?y+1:y-1;if(PartAt(map,owner,x,other)>HighGround.Cliff)map.Set(x,other,null);Settle(scene,map,owner,x,other);}
  Settle(scene,map,owner,x,y);return true;
 }
 // Finds where a ramp fits near a cell: beside the lowest row of a high ground.
 internal bool RampSpot(Scene scene,TilePlane map,string owner,int x,int y,out Point top,out bool left){
  top=Point.Empty;left=false;if(High==null)return false;
  int here=PartAt(map,owner,x,y);
  foreach(int dx in here==HighGround.Top||here==HighGround.Cliff?new[]{-1,1}:new[]{0})foreach(int dy in new[]{0,-1})foreach(bool l in new[]{true,false}){
   int cx=x+dx,ty=y+dy,side=l?1:-1;
   if(dx!=0&&side!=-dx||(l?High.LeftColumn:High.RightColumn)<0)continue;
   if(!IsTop(map,owner,cx+side,ty)||IsTop(map,owner,cx+side,ty+1))continue;
   if(!Fits(scene,map,cx,ty)||!Fits(scene,map,cx,ty+1)||map.Get(cx,ty)!=null||map.Get(cx,ty+1)!=null)continue;
   top=new Point(cx,ty);left=l;return true;
  }
  return false;
 }
 internal bool PlaceRamp(Scene scene,TilePlane map,string owner,int x,int y){
  Point top;bool left;if(!RampSpot(scene,map,owner,x,y,out top,out left))return false;
  map.Set(top.X,top.Y,HighCell(scene,map,owner,top.X,top.Y,left?HighGround.LeftTop:HighGround.RightTop));
  map.Set(top.X,top.Y+1,HighCell(scene,map,owner,top.X,top.Y+1,left?HighGround.LeftBase:HighGround.RightBase));
  Settle(scene,map,owner,top.X,top.Y);return true;
 }
}
public partial class Scene {
 internal TilePlane TerrainPlane(int number,int size,bool high){return Maps.FirstOrDefault(m=>m.Number==number&&m.Size==size&&m.High==high);}
 // Ground is always drawn before the high ground of the same layer.
 internal void AddPlane(TilePlane map){
  if(Maps.Contains(map))return;
  int at=map.High?-1:Maps.FindIndex(m=>m.High&&m.Number==map.Number);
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
