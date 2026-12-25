using System;
using System.Collections.Generic;
using System.Linq;
using System.ComponentModel;
using System.Xml.Serialization;

public partial class Item {
 public int Opacity=100;
 public string PaintedBy="";
}
public partial class Project {
 public List<string> BrushFolders=new List<string>();
 public List<SceneBrush> SceneBrushes=new List<SceneBrush>();
}
public enum BrushMode { Free, Area, Grid }
public sealed partial class SceneBrush {
 string folder="";
 [Browsable(false)] public string Folder{
  get{return folder;}
  set{folder=String.Join("/",(value??"").Replace('\\','/').Split('/').Select(x=>x.Trim()).Where(x=>x!=""&&x!="."&&x!=".."));}
 }
 public string Id=Guid.NewGuid().ToString("N");
 public string Name{get;set;}
 [Browsable(false)] public bool Grid{get;set;}
 [Browsable(false)] public bool Area{get;set;}
 [XmlIgnore]public BrushMode Mode{get{return Grid?BrushMode.Grid:Area?BrushMode.Area:BrushMode.Free;}set{Grid=value==BrushMode.Grid;Area=value==BrushMode.Area;}}
 public string Symbol{get;set;}
 int radius=80,amount=3;
 public int Radius{get{return radius;}set{radius=Math.Max(8,Math.Min(1536,value));}}
 public int Amount{get{return amount;}set{amount=Math.Max(1,Math.Min(32,value));}}
 public int Layer{get;set;}
 public int Spacing{get;set;}
 public int CellSize{get;set;}
 public int Scatter{get;set;}
 public bool Randomize{get;set;}
 public List<BrushVariant> Variants=new List<BrushVariant>();
 public SceneBrush Duplicate(){
  var result=(SceneBrush)MemberwiseClone();
  result.Id=Guid.NewGuid().ToString("N");
  result.Variants=Variants.Select(v=>v.Copy()).ToList();
  result.Parts=Parts.Select(q=>q.Copy()).ToList();result.Off=Off.ToList();
  return result;
 }
 public void AddSheet(Asset image,int columns,int rows){
  if(image==null||image.Audio||columns<1||rows<1||columns>256||rows>256||columns*rows>256)
   throw new ArgumentException("Choose an image and 1 to 256 cells.");
  var bitmap=image.Image;
  if(columns>bitmap.Width||rows>bitmap.Height)throw new ArgumentException("Each cell needs at least one pixel.");
  for(int y=0;y<rows;y++)for(int x=0;x<columns;x++){
   var v=new BrushVariant{Name=System.IO.Path.GetFileNameWithoutExtension(image.Name)+" "+(1+y*columns+x),
    ImageId=image.ResourceId,Columns=columns,Rows=rows,Column=x,Row=y};
   var rect=v.Cell().Region(bitmap);v.Width=rect.Width;v.Height=rect.Height;
   Variants.Add(v);
  }
 }
 public SceneBrush(){Spacing=48;CellSize=32;Randomize=true;Layer=1;}
 public override string ToString(){return Name;}
}
public sealed partial class BrushVariant {
 public string ImageId="",PrefabId="",ScriptId="",ObjectSpriteId="";
 public bool ShouldSerializeObjectSpriteId(){return !String.IsNullOrEmpty(ObjectSpriteId);}
 public string Name{get;set;}
 public int Weight{get;set;}
 public int Width{get;set;}public int Height{get;set;}
 public bool Solid{get;set;}
 public bool OverrideCollider{get;set;}
 public int OffsetX{get;set;}public int OffsetY{get;set;}
 public int BoxWidth{get;set;}public int BoxHeight{get;set;}
 public int Column{get;set;}public int Row{get;set;}
 public int Columns{get;set;}public int Rows{get;set;}
 public BrushVariant(){Weight=1;Width=Height=96;Columns=Rows=1;}
 public override string ToString(){return Name;}
 public BrushVariant Copy(){return (BrushVariant)MemberwiseClone();}
 public TileCell Cell(){
  var cols=Math.Max(1,Math.Min(1024,Columns));var rows=Math.Max(1,Math.Min(1024,Rows));
  return new TileCell{Image=ImageId,Solid=Solid,Template=String.IsNullOrEmpty(ObjectSpriteId)?null:PrefabId,TemplateSprite=String.IsNullOrEmpty(ObjectSpriteId)?null:ObjectSpriteId,TemplateSolid=String.IsNullOrEmpty(ObjectSpriteId)?-1:Solid?1:0,Columns=cols,Rows=rows,Column=Math.Max(0,Math.Min(cols-1,Column)),Row=Math.Max(0,Math.Min(rows-1,Row))};
 }
 public Item Create(Project p,SceneBrush brush,int x,int y){
  var prefab=p.Prefabs.Find(f=>f.Id==PrefabId);
  var item=prefab==null?new Item{Name=Name,Art=p.Assets.FindIndex(a=>a.ResourceId==ImageId),X=x,Y=y}:prefab.Spawn(x,y);
  if(prefab!=null&&!String.IsNullOrEmpty(ObjectSpriteId)&&item.Sprites.Any(s=>s.Id==ObjectSpriteId)){item.ObjectSpriteId=ObjectSpriteId;item.SpriteSelectionOverride=true;}
  if(item.Art<0)throw new InvalidOperationException("Missing brush image.");
  if(prefab==null&&(Columns>1||Rows>1)){
   var c=Cell();
   item.DefaultClip="Sheet";
   item.Clips.Add(new SpriteClip{Name="Sheet",Loop=false,Frames={new SpriteFrame{
    AssetId=ImageId,Column=c.Column,Row=c.Row,Columns=c.Columns,Rows=c.Rows}}});
  }
  item.PaintedBy=brush.Id;item.Layer=brush.Layer;
  item.Width=Math.Max(1,Math.Min(8192,Width));item.Height=Math.Max(1,Math.Min(8192,Height));
  ApplyPlacement(p,item,x,y);
  if(prefab==null||OverrideCollider){
   item.Collidable=Solid;item.Body.Shape=default(Asteria.ColliderKind);item.IsTrigger=false;
   item.ColliderWidth=BoxWidth;item.ColliderHeight=BoxHeight;item.OffsetX=OffsetX;item.OffsetY=OffsetY;
  }
  if(!string.IsNullOrEmpty(ScriptId)&&!item.Components.Any(l=>l.Id==ScriptId))item.Components.Add(new Link{Id=ScriptId});
  return item;
 }
}
