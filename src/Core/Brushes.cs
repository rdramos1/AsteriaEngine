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
 public List<SceneBrush> SceneBrushes=new List<SceneBrush>();
}
public enum BrushMode { Free, Area, Grid }
public sealed class SceneBrush {
 public string Id=Guid.NewGuid().ToString("N");
 public string Name{get;set;}
 [Browsable(false)] public bool Grid{get;set;}
 [Browsable(false)] public bool Area{get;set;}
 [XmlIgnore]public BrushMode Mode{get{return Grid?BrushMode.Grid:Area?BrushMode.Area:BrushMode.Free;}set{Grid=value==BrushMode.Grid;Area=value==BrushMode.Area;}}
 public string Symbol{get;set;}
 int radius=80,amount=3;
 public int Radius{get{return radius;}set{radius=Math.Max(8,Math.Min(512,value));}}
 public int Amount{get{return amount;}set{amount=Math.Max(1,Math.Min(32,value));}}
 public int Layer{get;set;}
 public int Spacing{get;set;}
 public int CellSize{get;set;}
 public int Scatter{get;set;}
 public bool Randomize{get;set;}
 public List<BrushVariant> Variants=new List<BrushVariant>();
 public SceneBrush(){Spacing=48;CellSize=32;Randomize=true;Layer=1;}
 public override string ToString(){return Name;}
}
public sealed class BrushVariant {
 public string ImageId="",PrefabId="",ScriptId="";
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
 public TileCell Cell(){
  var cols=Math.Max(1,Math.Min(1024,Columns));var rows=Math.Max(1,Math.Min(1024,Rows));
  return new TileCell{Image=ImageId,Solid=Solid,Columns=cols,Rows=rows,Column=Math.Max(0,Math.Min(cols-1,Column)),Row=Math.Max(0,Math.Min(rows-1,Row))};
 }
 public Item Create(Project p,SceneBrush brush,int x,int y){
  var prefab=p.Prefabs.Find(f=>f.Id==PrefabId);
  var item=prefab==null?new Item{Name=Name,Art=p.Assets.FindIndex(a=>a.ResourceId==ImageId),X=x,Y=y}:prefab.Spawn(x,y);
  if(item.Art<0)throw new InvalidOperationException("Missing brush image.");
  item.PaintedBy=brush.Id;item.Layer=brush.Layer;
  item.Width=Math.Max(1,Math.Min(8192,Width));item.Height=Math.Max(1,Math.Min(8192,Height));
  if(prefab==null||OverrideCollider){
   item.Collidable=Solid;item.Body.Shape=default(Asteria.ColliderKind);item.IsTrigger=false;
   item.ColliderWidth=BoxWidth;item.ColliderHeight=BoxHeight;item.OffsetX=OffsetX;item.OffsetY=OffsetY;
  }
  if(!string.IsNullOrEmpty(ScriptId)&&!item.Components.Any(l=>l.Id==ScriptId))item.Components.Add(new Link{Id=ScriptId});
  return item;
 }
}
