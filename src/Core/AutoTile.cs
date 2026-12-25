using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Xml.Serialization;

public sealed class AutoTileRule {
 [XmlAttribute] public int Column,Row,Mask;
 [XmlAttribute,DefaultValue(1)] public int Weight=1;
 public AutoTileRule Copy(){return (AutoTileRule)MemberwiseClone();}
}
// Each rule says which neighbours a sheet cell connects to.
public sealed partial class AutoTile {
 public const int N=1,E=2,S=4,W=8,NE=16,SE=32,SW=64,NW=128;
 public string ImageId="";
 public int Columns=1,Rows=1,CellSize=32;
 public bool Corners,JoinBorder;
 // Fences and walls: a cell also connects to the one across its corner, when both cells beside that corner are empty.
 [DefaultValue(false)] public bool Links;
 // A slanted piece also covers a corner of the two empty cells beside it. Those get a cell of their own, with this Part, that never blocks.
 internal const int Between=100;
 internal const int Beside=256;
 // Object painted below this one, such as dirt under loose stones. It makes two paths blend.
 [DefaultValue("")] public string UnderId="";
 public List<AutoTileRule> Rules=new List<AutoTileRule>();
 Dictionary<int,AutoTileRule[]> cache;
 internal void Touch(){cache=null;}
 public AutoTile Copy(){
  var copy=(AutoTile)MemberwiseClone();
  copy.Rules=Rules.Select(r=>r.Copy()).ToList();copy.cache=null;if(High!=null)copy.High=High.Copy();if(Low!=null)copy.Low=Low.Copy();return copy;
 }
 internal AutoTileRule Rule(int column,int row){return Rules.Find(r=>r.Column==column&&r.Row==row);}
 // A corner only matters when both sides that touch it are connected.
 public static int Reduce(int mask,bool corners){
  if(!corners)return mask&15;
  if((mask&N)==0||(mask&E)==0)mask&=~NE;
  if((mask&S)==0||(mask&E)==0)mask&=~SE;
  if((mask&S)==0||(mask&W)==0)mask&=~SW;
  if((mask&N)==0||(mask&W)==0)mask&=~NW;
  return mask&255;
 }
 internal int Key(int mask){
  if(!Links)return Reduce(mask,Corners);
  if((mask&Beside)!=0)return mask&(Beside|240);
  if((mask&(N|E))!=0)mask&=~NE;
  if((mask&(S|E))!=0)mask&=~SE;
  if((mask&(S|W))!=0)mask&=~SW;
  if((mask&(N|W))!=0)mask&=~NW;
  return mask&255;
 }
 // Every different cell of a sheet with links, in order: 47 pieces and then the 15 that go between them.
 internal static List<int> LinkMasks(){
  var probe=new AutoTile{Links=true};var list=new List<int>();
  for(int m=0;m<256;m++)if(probe.Key(m)==m)list.Add(m);
  for(int m=1;m<16;m++)list.Add(Beside|m<<4);
  return list;
 }
 static int Bits(int n){int count=0;for(;n!=0;n&=n-1)count++;return count;}
 static int Distance(int a,int b){int d=a^b;return Bits(d&15)*8+Bits(d>>4);}
 AutoTileRule[] Candidates(int mask){
  if(cache==null)cache=new Dictionary<int,AutoTileRule[]>();
  AutoTileRule[] found;
  if(cache.TryGetValue(mask,out found))return found;
  found=Rules.Where(r=>Key(r.Mask)==mask).ToArray();
  if(found.Length==0&&(mask&Beside)==0){
   AutoTileRule nearest=null;
   foreach(var rule in Rules)if((Key(rule.Mask)&Beside)==0&&(nearest==null||Distance(Key(rule.Mask),mask)<Distance(Key(nearest.Mask),mask)))nearest=rule;
   if(nearest!=null)found=new[]{nearest};
  }
  cache[mask]=found;return found;
 }
 // Variations depend on the position, so repainting never reshuffles the map.
 internal AutoTileRule Match(int mask,int x,int y){
  var options=Candidates(Key(mask));
  if(options.Length<2)return options.Length==0?null:options[0];
  int total=options.Sum(r=>Math.Max(0,r.Weight));if(total==0)return options[0];
  uint hash;unchecked{hash=(uint)x*73856093u^(uint)y*19349663u;hash^=hash>>13;hash*=1274126177u;hash^=hash>>16;}
  int slot=(int)(hash%(uint)total);
  foreach(var rule in options){slot-=Math.Max(0,rule.Weight);if(slot<0)return rule;}
  return options[0];
 }
 internal static bool Owns(TileCell cell,string owner){
  return cell!=null&&cell.Template==owner&&cell.Part!=Between&&String.IsNullOrEmpty(cell.TemplateSprite);
 }
 // The cells between slanted pieces belong to the object too, but do not count as painted.
 internal static bool Uses(TileCell cell,string owner){
  return cell!=null&&cell.Template==owner&&String.IsNullOrEmpty(cell.TemplateSprite);
 }
 internal static bool IsAuto(TileCell cell){
  return cell!=null&&!String.IsNullOrEmpty(cell.Template)&&String.IsNullOrEmpty(cell.TemplateSprite);
 }
 static readonly int[] stepX={0,1,0,-1,1,1,-1,-1},stepY={-1,0,1,0,-1,1,1,-1};
 internal int MaskAt(Scene scene,TilePlane map,string owner,int x,int y){
  int mask=0;
  for(int i=0;i<8;i++){
   int nx=x+stepX[i],ny=y+stepY[i];
   bool outside=JoinBorder&&scene!=null&&!scene.InfiniteWorld&&(nx<0||ny<0||(long)nx*map.Size>=scene.Width||(long)ny*map.Size>=scene.Height);
   if(outside||Owns(map.Get(nx,ny),owner))mask|=1<<i;
  }
  return mask;
 }
 // Corners of an empty cell crossed by a slanted piece.
 internal int BesideAt(TilePlane map,string owner,int x,int y){
  if(!Links)return 0;int mask=MaskAt(null,map,owner,x,y),cross=0;
  if((mask&(N|E|NE))==(N|E))cross|=NE;
  if((mask&(S|E|SE))==(S|E))cross|=SE;
  if((mask&(S|W|SW))==(S|W))cross|=SW;
  if((mask&(N|W|NW))==(N|W))cross|=NW;
  return cross;
 }
 internal TileCell BesideCell(TilePlane map,string owner,int x,int y){
  int cross=BesideAt(map,owner,x,y);var rule=cross==0?null:Match(Beside|cross,x,y);if(rule==null)return null;
  return new TileCell{Image=ImageId,Columns=Columns,Rows=Rows,Column=rule.Column,Row=rule.Row,Template=owner,Part=Between};
 }
 internal TileCell Resolve(Scene scene,TilePlane map,string owner,int x,int y,bool solid){
  var rule=Match(MaskAt(scene,map,owner,x,y),x,y);if(rule==null)return null;
  return new TileCell{Image=ImageId,Columns=Columns,Rows=Rows,Column=rule.Column,Row=rule.Row,Solid=solid,Template=owner};
 }
 internal void Check(Project project,string name){
  var image=project.Assets.Find(a=>a.ResourceId==ImageId&&!a.Audio);
  if(image==null||Columns<1||Rows<1||Columns>1024||Rows>1024||CellSize<4||CellSize>1024||Rules==null||
     Rules.Any(r=>r==null||r.Column<0||r.Row<0||r.Column>=Columns||r.Row>=Rows)||Storeys().Any(h=>!h.Fits(Columns,Rows)))
   throw new InvalidDataException("Invalid autotile in "+name);
 }
}
public partial class Prefab {
 public AutoTile AutoTile;
 public bool ShouldSerializeAutoTile(){return AutoTile!=null;}
 // Folder of the Objects panel. Folder only says where the file is stored.
 public string Group="";
 public bool ShouldSerializeGroup(){return !String.IsNullOrEmpty(Group);}
 [DefaultValue(false)] public bool InObjects;
}
public sealed partial class SceneBrush {
 [Browsable(false)] public string OwnerId="";
 public bool ShouldSerializeOwnerId(){return !String.IsNullOrEmpty(OwnerId);}
 [Browsable(false),DefaultValue(false)] public bool Snap{get;set;}
 [Browsable(false),DefaultValue(0)] public int Tool{get;set;}
 int toolRadius=2;
 [Browsable(false),DefaultValue(2)] public int ToolRadius{get{return toolRadius;}set{toolRadius=Math.Max(1,Math.Min(32,value));}}
}
public partial class Project {
 public List<string> ObjectFolders=new List<string>();
 public bool ShouldSerializeObjectFolders(){return ObjectFolders.Count>0;}
 // Importing an Aseprite file also stores a ready model. It belongs to the Library until someone uses it as an object.
 internal bool IsObject(Prefab m){
  return m.InObjects||m.Revision>0||m.AutoTile!=null||String.IsNullOrEmpty(m.Blueprint.AseResource)||ObjectBrush(m)!=null;
 }
 public SceneBrush ObjectBrush(Prefab model){return model==null?null:SceneBrushes.Find(b=>b.OwnerId==model.Id);}
 // Contents keep their own proportions, scaled like the default one.
 internal Size SpriteSize(Item item,ObjectSprite sprite){
  var normal=new Size(item.Width,item.Height);
  var first=item.SelectedSprite??item.Sprites.FirstOrDefault();
  if(sprite==null||first==null||sprite==first)return normal;
  var a=Assets.Find(k=>k.ResourceId==first.Frame.AssetId);var b=Assets.Find(k=>k.ResourceId==sprite.Frame.AssetId);
  if(a==null||b==null||a.Image==null||b.Image==null)return normal;
  var from=first.Frame.Region(a.Image);var to=sprite.Frame.Region(b.Image);
  if(from.Width<1||from.Height<1||to.Width<1||to.Height<1)return normal;
  return new Size(Math.Max(1,Math.Min(8192,(int)Math.Round((double)item.Width*to.Width/from.Width))),
   Math.Max(1,Math.Min(8192,(int)Math.Round((double)item.Height*to.Height/from.Height))));
 }
 // The variants of an object brush always mirror the contents of its object.
 internal void SyncObjectBrush(Prefab model){
  var brush=ObjectBrush(model);if(brush==null){SyncMixes(model);return;}
  var item=model.Blueprint;var style=brush.Variants.FirstOrDefault()??new BrushVariant();
  brush.Name=model.Name;brush.Folder="";bool was=brush.Grid;brush.Grid=model.AutoTile!=null;
  if(brush.Grid){if(!was)brush.Tool=4;brush.CellSize=model.AutoTile.CellSize;brush.Area=brush.Snap=false;}
  else if(was)brush.Tool=0;
  var list=new List<BrushVariant>();
  if(brush.Grid||brush.Parts.Count==0)AddVariants(list,model,style);
  else foreach(var part in brush.Parts){
   var from=part.ObjectId==""?model:Prefabs.Find(m=>m.Id==part.ObjectId);if(from==null||from.AutoTile!=null)continue;
   var look=style.Copy();look.OccupancyRadius=part.Keep;int first=list.Count;AddVariants(list,from,look);
   // One click picks each kind as often as the pattern would.
   double sum=list.Skip(first).Sum(v=>(double)v.Weight),share=1e6*part.Amount/((double)part.Gap*part.Gap);
   if(part.Size!=100)foreach(var v in list.Skip(first)){v.Width=Math.Max(1,Math.Min(8192,(int)Math.Round(v.Width*part.Size/100.0)));v.Height=Math.Max(1,Math.Min(8192,(int)Math.Round(v.Height*part.Size/100.0)));}
   foreach(var v in list.Skip(first))v.Weight=v.Weight<=0||share<=0?0:Math.Max(1,(int)Math.Round(v.Weight/sum*share));
  }
  foreach(var v in list)if(brush.IsOff(v))v.Weight=0;
  brush.Variants=list;SyncMixes(model);
 }
 void AddVariants(List<BrushVariant> list,Prefab model,BrushVariant style){
  var item=model.Blueprint;
  foreach(var sprite in item.Sprites.Count>0?item.Sprites:new List<ObjectSprite>{null}){
   var v=style.Copy();var size=SpriteSize(item,sprite);
   v.PrefabId=model.Id;v.ScriptId="";v.OverrideCollider=false;v.Width=size.Width;v.Height=size.Height;
   v.Solid=item.Collidable;v.OffsetX=item.OffsetX;v.OffsetY=item.OffsetY;v.BoxWidth=item.ColliderWidth;v.BoxHeight=item.ColliderHeight;
   if(sprite==null){
    v.Name=model.Name;v.ObjectSpriteId="";v.ImageId=Assets[item.Art].ResourceId;v.Weight=1;v.Columns=v.Rows=1;v.Column=v.Row=0;
   }else{
    var f=sprite.Frame;v.Name=sprite.Name;v.ObjectSpriteId=sprite.Id;v.ImageId=f.AssetId;v.Weight=sprite.Weight;
    v.Columns=f.Columns;v.Rows=f.Rows;v.Column=f.Column;v.Row=f.Row;
   }
   list.Add(v);
  }
 }
 // Lays the object below on its own map, always under this one. What is already there stays.
 internal bool LayUnder(Scene scene,TilePlane map,Prefab model,int x,int y){
  if(model.AutoTile==null||String.IsNullOrEmpty(model.AutoTile.UnderId)||model.AutoTile.UnderId==model.Id)return false;
  var below=Prefabs.Find(m=>m.Id==model.AutoTile.UnderId);if(below==null||below.AutoTile==null||below.AutoTile.CellSize!=map.Size)return false;
  var brush=ObjectBrush(below);int number=brush==null?map.Number-1:Math.Min(brush.Layer,map.Number-1);
  var plane=scene.TerrainPlane(number,map.Size,false);
  if(plane!=null&&plane.Get(x,y)!=null&&!AutoTile.IsAuto(plane.Get(x,y))||plane!=null&&AutoTile.Owns(plane.Get(x,y),below.Id))return false;
  if(plane==null){string name=below.Name;for(int n=2;scene.Maps.Any(m=>m.Name==name);n++)name=below.Name+" "+n;plane=new TilePlane{Number=number,Size=map.Size,Name=name};}
  scene.AddPlane(plane);
  if(!plane.Set(x,y,below.AutoTile.Resolve(scene,plane,below.Id,x,y,below.Blueprint.Collidable)))return false;
  RetileAround(scene,plane,x,y);return true;
 }
 internal bool Retile(Scene scene,TilePlane map,int x,int y){
  var cell=map.Get(x,y);if(cell==null||cell.Part==AutoTile.Between)return RetileBeside(scene,map,x,y,cell);if(!AutoTile.IsAuto(cell))return false;
  var model=Prefabs.Find(m=>m.Id==cell.Template);if(model==null||model.AutoTile==null)return false;
  if(cell.Part>0)return model.AutoTile.Kind(map)!=null&&model.AutoTile.Look(scene,map,model.Id,x,y);
  var next=model.AutoTile.Resolve(scene,map,model.Id,x,y,model.Blueprint.Collidable);
  return next!=null&&map.Set(x,y,next);
 }
 // An empty cell only gets a piece when it sits in the corner of two painted ones.
 bool RetileBeside(Scene scene,TilePlane map,int x,int y,TileCell cell){
  if(map.High)return false;TileCell next=null;
  for(int i=0;i<4&&next==null;i++){
   var side=map.Get(i==0?x+1:i==1?x-1:x,i==2?y+1:i==3?y-1:y);if(!AutoTile.IsAuto(side)||side.Part==AutoTile.Between)continue;
   var model=Prefabs.Find(m=>m.Id==side.Template);if(model!=null&&model.AutoTile!=null&&model.AutoTile.Links)next=model.AutoTile.BesideCell(map,model.Id,x,y);
  }
  return next==null?cell!=null&&map.Set(x,y,null):map.Set(x,y,next);
 }
 internal void RetileAround(Scene scene,TilePlane map,int x,int y){
  for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)Retile(scene,map,x+dx,y+dy);
  RetileFeet(scene,map,x,y);
 }
 internal int RefreshAutoTiles(Prefab model){
  if(model.AutoTile==null)return 0;
  int count=0;
  foreach(var scene in Scenes)foreach(var map in scene.Maps.OrderBy(m=>m.High).ToArray()){
   foreach(var cell in map.Cells.Where(c=>c.Part==AutoTile.Between&&c.Template==model.Id).ToArray())map.Set(cell.X,cell.Y,null);
   var own=map.Cells.Where(c=>AutoTile.Owns(c,model.Id)).ToArray();if(own.Length==0)continue;
   if(own.Length==map.Cells.Count)map.Size=model.AutoTile.CellSize;
   if(map.High){
    if(model.AutoTile.Kind(map)==null){foreach(var cell in own)map.Set(cell.X,cell.Y,null);continue;}
    foreach(var cell in own)model.AutoTile.Structure(scene,map,model.Id,cell.X,cell.Y);
   }
   foreach(var cell in own)Retile(scene,map,cell.X,cell.Y);
   if(model.AutoTile.Links)foreach(var cell in own){Retile(scene,map,cell.X-1,cell.Y);Retile(scene,map,cell.X+1,cell.Y);}
   count+=own.Length;
  }
  return count;
 }
}
