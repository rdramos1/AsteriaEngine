using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Xml.Serialization;

public class SpriteFrame {
 public string AssetId="";
 public int Column,Row,Columns=1,Rows=1,Duration=100;
 public Rectangle Region(Image image){
  int x=Column*image.Width/Columns,y=Row*image.Height/Rows;
  return Rectangle.FromLTRB(x,y,(Column+1)*image.Width/Columns,(Row+1)*image.Height/Rows);
 }
 public SpriteFrame Copy(){return (SpriteFrame)MemberwiseClone();}
}

public sealed class SpriteClip {
 public string Name="Default";
 public bool Loop=true,PingPong;
 public List<SpriteFrame> Frames=new List<SpriteFrame>();
 internal SpriteClip Copy(){return new SpriteClip{Name=Name,Loop=Loop,PingPong=PingPong,Frames=Frames.Select(f=>f.Copy()).ToList()};}
 public override string ToString(){return Name;}
}

public partial class Item {
 public List<SpriteClip> Clips=new List<SpriteClip>();
 public string DefaultClip="";
 [XmlIgnore]public bool Animated{get;private set;}
 [XmlIgnore]public int FrameIndex{get;private set;}
 [XmlIgnore]public float AnimationSpeed=1;
 [XmlIgnore]public SpriteClip Playing{get;private set;}
 [XmlIgnore]public bool FlipX,FlipY;
 double frameTime;
 int direction;
 public bool PlayAnimation(string name,bool restart=false){
  var clip=Clips.FirstOrDefault(c=>String.Equals(c.Name,name,StringComparison.OrdinalIgnoreCase));
  if(clip==null||clip.Frames.Count==0)return false;
  if(clip==Playing&&!restart)return true;
  Playing=clip;Animated=true;FrameIndex=0;frameTime=0;direction=1;return true;
 }
 public void PauseAnimation(bool paused=true){Animated=Playing!=null&&!paused;}
 public void StopAnimation(){Playing=null;Animated=false;frameTime=0;FrameIndex=0;direction=1;}
 internal SpriteFrame CurrentFrame{
  get{
   if(Playing==null&&SelectedSprite!=null)return SelectedSprite.Frame;
   if(Playing==null&&Clips.Count==0)return null;
   var clip=Playing??Clips.FirstOrDefault(c=>c.Name==DefaultClip);
   return clip==null||clip.Frames.Count==0?null:clip.Frames[Math.Min(FrameIndex,clip.Frames.Count-1)];
  }
 }
 // Every object advances alone, so a scene with thousands of them uses all the cores.
 // Objects with an animator can call scripts and stay on the main thread. The ones that ended come in scene order.
 static readonly Item[] none=new Item[0];
 internal static Item[] AdvanceAll(List<Item> items,double dt){
  var ended=new List<Item>();int total=items.Count,parts=Math.Min(8,Environment.ProcessorCount);
  if(total<3000||parts<2){foreach(var o in items)if(o.AdvanceAnimation(dt))ended.Add(o);return ended.Count==0?none:ended.ToArray();}
  var late=new List<int>[parts];
  System.Threading.Tasks.Parallel.For(0,parts,part=>{
   for(int i=(int)((long)total*part/parts),stop=(int)((long)total*(part+1)/parts);i<stop;i++){
    var o=items[i];if(o.Animator.States.Count==0&&!o.AdvanceAnimation(dt))continue;
    if(late[part]==null)late[part]=new List<int>();late[part].Add(i);
   }
  });
  foreach(var list in late)if(list!=null)foreach(int i in list){var o=items[i];if(o.Animator.States.Count==0||o.AdvanceAnimation(dt))ended.Add(o);}
  return ended.Count==0?none:ended.ToArray();
 }
 internal bool AdvanceAnimation(double dt){
  if(!Animated&&Animator.States.Count==0)return false;
  if(!ActiveInHierarchy)return false;
  Animator.Tick(this,dt);
  if(!Animated||Playing==null||Playing.Frames.Count==0||dt<=0)return false;
  frameTime+=Math.Min(1,dt)*Math.Max(0,Math.Min(16,AnimationSpeed))*1000;
  int count=Playing.Frames.Count;
  if(FrameIndex>=count)FrameIndex=0;
  while(frameTime>=Math.Max(8,Playing.Frames[FrameIndex].Duration)){
   frameTime-=Math.Max(8,Playing.Frames[FrameIndex].Duration);
   int next=FrameIndex+direction;
   if(next>=count&&Playing.PingPong&&count>1){direction=-1;next=count-2;}
   if(next<0||next>=count){
    if(!Playing.Loop){Animated=false;return true;}
    next=next<0&&count>1?1:0;direction=1;
   }
   FrameIndex=next;
  }
  return false;
 }
}

public partial class Project {
 internal void CheckSheet(Asset resource){
  if(resource.Audio||resource.Missing||resource.Image==null)return;
  int width=resource.Image.Width,height=resource.Image.Height;
  foreach(var item in AllObjects())foreach(var clip in item.Clips)foreach(var frame in clip.Frames)
   if(frame.AssetId==resource.ResourceId&&(frame.Columns>width||frame.Rows>height))
    throw new InvalidDataException(resource.Name+" is too small for the grid of "+clip.Name+" in "+item.Name+".");
  foreach(var item in AllObjects())foreach(var sprite in item.Sprites)
   if(sprite.Frame.AssetId==resource.ResourceId&&(sprite.Frame.Columns>width||sprite.Frame.Rows>height))
    throw new InvalidDataException(resource.Name+" is too small for "+sprite.Name+".");
  foreach(var model in Prefabs)if(model.AutoTile!=null&&model.AutoTile.ImageId==resource.ResourceId&&(model.AutoTile.Columns>width||model.AutoTile.Rows>height))
   throw new InvalidDataException(resource.Name+" is too small for the autotile of "+model.Name+".");
  foreach(var preset in Palette)if(preset.Brush.Image==resource.ResourceId&&(preset.Brush.Columns>width||preset.Brush.Rows>height))throw new InvalidDataException("Image too small for "+preset.Name);
  foreach(var scene in Scenes)foreach(var plane in scene.Maps)foreach(var cell in plane.Cells)
   if(cell.Image==resource.ResourceId&&(cell.Columns>width||cell.Rows>height))
    throw new InvalidDataException(resource.Name+" is too small for the tilemap in "+scene.Name+".");
 }
 HashSet<string> pictureIds;
 HashSet<string> Pictures(){return new HashSet<string>(Assets.Where(a=>a!=null&&!a.Audio&&a.ResourceId!=null).Select(a=>a.ResourceId));}
 // The finest grid used on each picture. One pass over the project instead of one per picture.
 Dictionary<string,Size> Grids(){
  var grids=new Dictionary<string,Size>();
  Action<string,int,int> need=(id,columns,rows)=>{if(id==null)return;Size s;grids.TryGetValue(id,out s);if(columns>s.Width||rows>s.Height)grids[id]=new Size(Math.Max(columns,s.Width),Math.Max(rows,s.Height));};
  foreach(var o in AllObjects()){foreach(var c in o.Clips)foreach(var f in c.Frames)need(f.AssetId,f.Columns,f.Rows);foreach(var s in o.Sprites)need(s.Frame.AssetId,s.Frame.Columns,s.Frame.Rows);}
  foreach(var m in Prefabs)if(m.AutoTile!=null){need(m.AutoTile.ImageId,m.AutoTile.Columns,m.AutoTile.Rows);foreach(var h in m.AutoTile.Storeys()){if(h.RampImage!="")need(h.RampImage,HighGround.RampColumns,HighGround.RampRows);if(h.Image!="")need(h.Image,m.AutoTile.Columns,m.AutoTile.Rows);}}
  foreach(var t in Palette)need(t.Brush.Image,t.Brush.Columns,t.Brush.Rows);
  foreach(var s in Scenes)foreach(var m in s.Maps)foreach(var c in m.Cells)need(c.Image,c.Columns,c.Rows);
  return grids;
 }
 internal void CheckFrames(Item item){
  var pictures=pictureIds??Pictures();
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var ids=new HashSet<string>(StringComparer.Ordinal);
  foreach(var sprite in item.Sprites){
   Guid entryId;
   if(sprite==null||!Guid.TryParseExact(sprite.Id,"N",out entryId)||!ids.Add(sprite.Id)||String.IsNullOrWhiteSpace(sprite.Name)||!names.Add(sprite.Name)||sprite.Weight<0||sprite.Weight>10000)
    throw new InvalidDataException("Missing or duplicate sprite entry in "+item.Name);
   var f=sprite.Frame;
   if(f==null||f.Columns<1||f.Rows<1||f.Columns>1024||f.Rows>1024||f.Column<0||f.Row<0||f.Column>=f.Columns||f.Row>=f.Rows||!pictures.Contains(f.AssetId??""))
    throw new InvalidDataException("Invalid sprite entry "+sprite.Name);
   if(sprite.Animation!=""&&!item.Clips.Any(c=>c.Name==sprite.Animation))throw new InvalidDataException("Missing animation for "+sprite.Name);
  }
  names.Clear();
  foreach(var c in item.Clips){
   if(String.IsNullOrWhiteSpace(c.Name)||!names.Add(c.Name)||c.Frames.Count<1||c.Frames.Count>4096)
    throw new InvalidDataException("Missing, duplicate or empty clip in "+item.Name);
   foreach(var f in c.Frames){
    if(f.Duration<8||f.Duration>60000||f.Columns<1||f.Rows<1||f.Columns>1024||f.Rows>1024||f.Column<0||f.Row<0||f.Column>=f.Columns||f.Row>=f.Rows||!pictures.Contains(f.AssetId??""))
     throw new InvalidDataException("Invalid frame in "+c.Name);
   }
  }
 }
 partial void ExtraUses(object resource,List<string> list){
  var a=resource as Asset;
  if(a==null)return;
  foreach(var o in AllObjects())foreach(var c in o.Clips)
   if(c.Frames.Any(f=>f.AssetId==a.ResourceId))list.Add("Animation / "+o.Name+" / "+c.Name);
  foreach(var o in AllObjects())foreach(var sprite in o.Sprites)
   if(sprite.Frame.AssetId==a.ResourceId)list.Add("Sprite / "+o.Name+" / "+sprite.Name);
  ExtraMapUses(a,list);
 }
 partial void ExtraMapUses(Asset a,List<string> uses);
}
