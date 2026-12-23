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
 [XmlAttribute] public string Template;
 [XmlAttribute] public string TemplateSprite;
 [XmlAttribute,System.ComponentModel.DefaultValue(-1)] public int TemplateSolid=-1;
 // Part of a high ground, and which borders block on their own.
 [XmlAttribute,System.ComponentModel.DefaultValue(0)] public int Part,Edges;
 internal bool Blocks(int piece){return piece==0?Solid:(Edges&1<<piece-1)!=0;}
 [XmlIgnore] internal int Slot;
 public TileCell Copy(){return (TileCell)MemberwiseClone();}
 internal bool Same(TileCell other){
  return other!=null&&other.Image==Image&&other.Solid==Solid&&other.Column==Column&&other.Row==Row&&other.Columns==Columns&&other.Rows==Rows&&other.Turns==Turns&&other.Template==Template&&other.TemplateSprite==TemplateSprite&&other.TemplateSolid==TemplateSolid&&other.Part==Part&&other.Edges==Edges;
 }
 public Rectangle Region(Image sheet){
  return Rectangle.FromLTRB(Column*sheet.Width/Columns,Row*sheet.Height/Rows,(Column+1)*sheet.Width/Columns,(Row+1)*sheet.Height/Rows);
 }
}

public class TilePreset {
 public string MaterialId=Guid.NewGuid().ToString("N");
 public string Name;
 public TileCell Brush;
 public override string ToString(){return Name;}
}
public class TilePlane {
 public string Family;
 public string GroupKey(){return String.IsNullOrEmpty(Family)?Id:Family;}
 public string Id=Guid.NewGuid().ToString("N");
 public string Name="Terrain";
 public int Number,Size=32;
 [System.ComponentModel.DefaultValue(false)] public bool High;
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
   if(index.ContainsKey(k))throw new InvalidDataException("Duplicate cell in "+Name);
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
  foreach(var model in Prefabs)if(model.AutoTile!=null&&model.AutoTile.ImageId==a.ResourceId)uses.Add("Autotile / "+model.Name);
  foreach(var preset in Palette)if(preset.Brush.Image==a.ResourceId)uses.Add("Palette / "+preset.Name);
  foreach(var scene in Scenes)foreach(var map in scene.Maps)
   if(map.Cells.Any(c=>c.Image==a.ResourceId))uses.Add(scene.Name+" / Tilemap / "+map.Name);
  AdditionalUses(a,uses);
 }
 partial void AdditionalUses(Asset a,List<string> uses);
 partial void ValidateMedia(){
  var images=new HashSet<string>(Assets.Where(a=>!a.Audio).Select(a=>a.ResourceId));
  foreach(var model in Prefabs)if(model.AutoTile!=null)model.AutoTile.Check(this,model.Name);
  foreach(var preset in Palette){
   var c=preset.Brush;
   if(c==null||!images.Contains(c.Image)||c.Columns<1||c.Columns>1024||c.Rows<1||c.Rows>1024||c.Column<0||c.Column>=c.Columns||c.Row<0||c.Row>=c.Rows||c.Turns<0||c.Turns>3)throw new InvalidDataException("Invalid palette brush.");
  }
  foreach(var scene in Scenes){
   var ids=new HashSet<string>();
   foreach(var map in scene.Maps){
    if(map==null||map.Size<4||map.Size>1024||!ids.Add(map.Id)||map.Cells.Count>(scene.InfiniteWorld?4000000:65536))
     throw new InvalidDataException("Invalid tilemap in "+scene.Name);
    foreach(var cell in map.Cells){
     if(cell==null||(scene.InfiniteWorld?Math.Abs((long)cell.X*map.Size)>8388608||Math.Abs((long)cell.Y*map.Size)>8388608:cell.X<0||cell.Y<0||cell.X>2048||cell.Y>2048)||!images.Contains(cell.Image)||
      cell.Columns<1||cell.Columns>1024||cell.Rows<1||cell.Rows>1024||cell.Row<0||cell.Row>=cell.Rows||cell.Column<0||cell.Column>=cell.Columns||cell.Turns<0||cell.Turns>3)
      throw new InvalidDataException("Invalid tile in "+map.Name);
    }
    map.Index();
   }
  }
  ValidateGameSettings();
 }
 partial void ValidateGameSettings();
}
