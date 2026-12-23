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
 internal void CheckFrames(Item item){
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var ids=new HashSet<string>(StringComparer.Ordinal);
  foreach(var sprite in item.Sprites){
   Guid entryId;
   if(sprite==null||!Guid.TryParseExact(sprite.Id,"N",out entryId)||!ids.Add(sprite.Id)||String.IsNullOrWhiteSpace(sprite.Name)||!names.Add(sprite.Name)||sprite.Weight<0||sprite.Weight>10000)
    throw new InvalidDataException("Missing or duplicate sprite entry in "+item.Name);
   var f=sprite.Frame;
   if(f==null||f.Columns<1||f.Rows<1||f.Columns>1024||f.Rows>1024||f.Column<0||f.Row<0||f.Column>=f.Columns||f.Row>=f.Rows||!Assets.Any(a=>a.ResourceId==f.AssetId&&!a.Audio))
    throw new InvalidDataException("Invalid sprite entry "+sprite.Name);
   if(sprite.Animation!=""&&!item.Clips.Any(c=>c.Name==sprite.Animation))throw new InvalidDataException("Missing animation for "+sprite.Name);
  }
  names.Clear();
  foreach(var c in item.Clips){
   if(String.IsNullOrWhiteSpace(c.Name)||!names.Add(c.Name)||c.Frames.Count<1||c.Frames.Count>4096)
    throw new InvalidDataException("Missing, duplicate or empty clip in "+item.Name);
   foreach(var f in c.Frames){
    if(f.Duration<8||f.Duration>60000||f.Columns<1||f.Rows<1||f.Columns>1024||f.Rows>1024||f.Column<0||f.Row<0||f.Column>=f.Columns||f.Row>=f.Rows||!Assets.Any(a=>a.ResourceId==f.AssetId&&!a.Audio))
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
