using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Serialization;
using System.ComponentModel;

public sealed class ObjectSprite {
 public string Id=Guid.NewGuid().ToString("N");
 public string Name="";
 public SpriteFrame Frame=new SpriteFrame();
 public string Animation="";
 public int Weight=1;
 public bool Solid;
 public ObjectSprite Copy(){
  var copy=(ObjectSprite)MemberwiseClone();
  copy.Frame=Frame.Copy();
  return copy;
 }
 public TileCell CreateTile(){
  return new TileCell{Image=Frame.AssetId,Columns=Frame.Columns,Rows=Frame.Rows,Column=Frame.Column,Row=Frame.Row,Solid=Solid};
 }
 public override string ToString(){return Name;}
}

public partial class Item {
 [Browsable(false)] public List<ObjectSprite> Sprites=new List<ObjectSprite>();
 [Browsable(false)] public string ObjectSpriteId="";
 [DefaultValue(false),Browsable(false)] public bool SpriteSelectionOverride;
 internal Item Slim(List<SpriteClip> clips,List<ObjectSprite> sprites){var o=(Item)MemberwiseClone();o.Clips=clips;o.Sprites=sprites;return o;}
 public bool ShouldSerializeSprites(){return Sprites.Count>0;}
 public bool ShouldSerializeObjectSpriteId(){return !String.IsNullOrEmpty(ObjectSpriteId);}
 [XmlIgnore,Browsable(false)] public ObjectSprite SelectedSprite{
  get{return String.IsNullOrEmpty(ObjectSpriteId)?null:Sprites.Find(s=>s.Id==ObjectSpriteId);}
 }
 public bool UseSprite(string name){
  var sprite=Sprites.FirstOrDefault(s=>String.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase));
  if(sprite==null)return false;
  ObjectSpriteId=sprite.Id;SpriteSelectionOverride=true;
  StartDefaultAnimation();
  return true;
 }
 internal void StartDefaultAnimation(){
  StopAnimation();
  var selected=SelectedSprite;
  var clip=selected==null?DefaultClip:selected.Animation;
  if(!String.IsNullOrEmpty(clip))PlayAnimation(clip);
 }
}
namespace Asteria {
 public abstract partial class Behaviour {
  public virtual void ConfigureBrush(SceneBrush brush) { }
 }
}

public partial class Prefab {
 public SceneBrush CreateBrush(Project project,string name,bool tilemap=false){
  if(project==null)throw new ArgumentNullException("project");
  if(Blueprint==null||Blueprint.Sprites.Count==0)throw new InvalidOperationException("Add sprites to the object first.");
  project.CheckFrames(Blueprint);
  var brush=new SceneBrush{Name=name,Folder=Folder,Grid=tilemap,Area=!tilemap,Layer=Blueprint.Layer};
  foreach(var sprite in Blueprint.Sprites){
   var cell=sprite.CreateTile();
   brush.Variants.Add(new BrushVariant{
    Name=sprite.Name,PrefabId=Id,ObjectSpriteId=sprite.Id,ImageId=cell.Image,Columns=cell.Columns,Rows=cell.Rows,
    Column=cell.Column,Row=cell.Row,Solid=cell.Solid,Weight=sprite.Weight,Width=Blueprint.Width,Height=Blueprint.Height,
    Pivot=Blueprint.HasBrushPivot?BrushPivot.Custom:BrushPivot.Legacy,PivotX=Blueprint.BrushPivotX,PivotY=Blueprint.BrushPivotY
   });
  }
  return brush;
 }
}
