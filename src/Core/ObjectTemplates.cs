using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.ComponentModel;

public partial class Item {
 [DefaultValue(0),Browsable(false)] public int ObjectRevision;
}
public sealed class ObjectDefaults {
 public int Revision;
 public string Fingerprints;
}
public partial class Prefab {
 public int Revision;
 public List<ObjectDefaults> Previous=new List<ObjectDefaults>();
 public bool ShouldSerializePrevious(){return Previous.Count!=0;}
}
public partial class Project {
 static readonly XmlSerializer objectCodec=new XmlSerializer(typeof(Item));
 static XmlDocument ObjectXml(Item item){
  var xml=new XmlDocument{XmlResolver=null};
  using(var writer=xml.CreateNavigator().AppendChild())objectCodec.Serialize(writer,item);
  return xml;
 }
 static readonly HashSet<string> placementFields=new HashSet<string>{"Id","ParentId","PrefabId","ObjectRevision","Nome","X","Y","Grau","Camada","PaintedBy","SpriteSelectionOverride"};
 static string GroupName(string field){
  return field=="Clips"||field=="DefaultClip"||field=="Animator"?"AnimationGroup":field;
 }
 Dictionary<string,string> Signature(XmlDocument doc){
  var result=new Dictionary<string,string>();
  using(var hash=SHA256.Create()){
   foreach(var group in doc.DocumentElement.ChildNodes.OfType<XmlElement>().Where(e=>e.Name!="Sprites"&&!placementFields.Contains(e.Name)).GroupBy(e=>GroupName(e.Name))){
    var value=new StringBuilder();
    foreach(var node in group){
     int slot;
     if((node.Name=="Art"||node.Name=="Sound")&&int.TryParse(node.InnerText,out slot)&&slot>=0&&slot<Assets.Count)value.Append(Assets[slot].ResourceId);
     else value.Append(node.OuterXml);
    }
    result[group.Key]=Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(value.ToString())));
   }
   foreach(XmlElement entry in doc.SelectNodes("/Item/Sprites/ObjectSprite")){
    var id=entry["Id"].InnerText;
    result["Sprites/"+id]=Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(entry.OuterXml)));
   }
  }
  return result;
 }
 static string EncodeDefaults(Dictionary<string,string> fields){
  return String.Join(";",fields.Select(k=>k.Key+":"+k.Value));
 }
 static Dictionary<string,string> DecodeDefaults(string text){
  return text.Split(';').Select(x=>x.Split(':')).ToDictionary(a=>a[0],a=>a[1]);
 }
 // Structural edits are staged before touching live scenes. Collections merge as whole groups.
 internal int PublishObject(Prefab model,Item draft,bool sync,bool resetOverrides=false){
  var next=draft.Copy();next.SetParent(null);next.PrefabId="";next.Id=model.Blueprint.Id;next.ObjectRevision=0;
  next.X=next.Y=0;next.SpriteSelectionOverride=false;CheckItem(next);
  var linked=Scenes.SelectMany(s=>s.Items).Where(i=>i.PrefabId==model.Id).ToArray();
  var removedSprites=new HashSet<string>(model.Blueprint.Sprites.Select(s=>s.Id).Except(next.Sprites.Select(s=>s.Id)));
  if(removedSprites.Count>0){
   var brushes=SceneBrushes.Where(b=>b.OwnerId!=model.Id&&!b.Uses(model.Id)).SelectMany(b=>b.Variants);
   var tiles=Scenes.SelectMany(s=>s.Maps).SelectMany(m=>m.Cells).Concat(Palette.Select(t=>t.Brush));
   if(brushes.Any(v=>v.PrefabId==model.Id&&removedSprites.Contains(v.ObjectSpriteId))||
      tiles.Any(t=>t.Template==model.Id&&removedSprites.Contains(t.TemplateSprite)))
    throw new InvalidDataException("This sprite entry is still linked to a brush or tile.");
  }
  var old=Signature(ObjectXml(model.Blueprint));
  var prior=model.Previous.ToDictionary(x=>x.Revision,x=>DecodeDefaults(x.Fingerprints));
  prior[model.Revision]=old;
  int version=checked(model.Revision+1);
  var updates=new Dictionary<Item,Item>();
  if(sync){

   foreach(var obj in linked){
    Dictionary<string,string> basis;
    if(!prior.TryGetValue(obj.ObjectRevision,out basis))throw new InvalidDataException("Unknown object revision");
    var live=ObjectXml(obj);var values=Signature(live);
    var changed=new HashSet<string>(basis.Keys.Concat(values.Keys).Where(k=>!values.ContainsKey(k)||!basis.ContainsKey(k)||basis[k]!=values[k]));

    // Take overrides from an independent instance copy.
    var result=next.Copy();
    {
     var snapshot=obj.Copy();
     foreach(var member in typeof(Item).GetMembers(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public)){
      var field=member as System.Reflection.FieldInfo;var property=member as System.Reflection.PropertyInfo;
      if(field==null&&(property==null||!property.CanRead||property.GetSetMethod()==null))continue;
      if(Attribute.IsDefined(member,typeof(XmlIgnoreAttribute)))continue;
      var attr=Attribute.GetCustomAttribute(member,typeof(XmlElementAttribute)) as XmlElementAttribute;
      string key=attr==null||String.IsNullOrEmpty(attr.ElementName)?member.Name:attr.ElementName;
       bool preserveOverride=changed.Contains(GroupName(key))&&!resetOverrides;
      if(key=="ObjectSpriteId"&&obj.SpriteSelectionOverride)preserveOverride=true;
      if(!placementFields.Contains(key)&&!preserveOverride)continue;
      if(field!=null)field.SetValue(result,field.GetValue(snapshot));else property.SetValue(result,property.GetValue(snapshot,null),null);
     }
    }
    if(!resetOverrides){
     var perEntry=obj.Sprites.ToDictionary(s=>s.Id);
     result.Sprites=result.Sprites.Where(s=>!changed.Contains("Sprites/"+s.Id)||perEntry.ContainsKey(s.Id))
      .Select(s=>changed.Contains("Sprites/"+s.Id)?perEntry[s.Id].Copy():s).ToList();
     var nextKeys=new HashSet<string>(next.Sprites.Select(s=>s.Id));
     result.Sprites.AddRange(obj.Sprites.Where(s=>!nextKeys.Contains(s.Id)&&!basis.ContainsKey("Sprites/"+s.Id)).Select(s=>s.Copy()));
    }
    result.Id=obj.Id;result.PrefabId=model.Id;result.ParentId=obj.ParentId;result.Name=obj.Name;
    result.X=obj.X;result.Y=obj.Y;result.Layer=obj.Layer;result.Rotation=obj.Rotation;result.ObjectRevision=version;
    if(result.SelectedSprite==null&&result.ObjectSpriteId!=""){
     result.ObjectSpriteId=next.ObjectSpriteId;result.SpriteSelectionOverride=false;
    }
    var natural=SpriteSize(model.Blueprint,model.Blueprint.Sprites.Find(s=>s.Id==obj.ObjectSpriteId));
    if(obj.PaintedBy!=""&&obj.SelectedSprite!=null&&natural.Width==obj.Width&&natural.Height==obj.Height){
     var size=SpriteSize(next,next.Sprites.Find(s=>s.Id==result.ObjectSpriteId));result.Width=size.Width;result.Height=size.Height;
    }
    CheckItem(result);updates[obj]=result;
   }
  }
  if(sync||linked.Length==0)model.Previous.Clear();
  else{
   var retained=new HashSet<int>(linked.Select(o=>o.ObjectRevision));
   model.Previous.RemoveAll(v=>!retained.Contains(v.Revision));
   if(retained.Contains(model.Revision))model.Previous.Add(new ObjectDefaults{Revision=model.Revision,Fingerprints=EncodeDefaults(old)});
  }
  var oldSprites=model.Blueprint.Sprites.ToDictionary(s=>s.Id);
  if(sync){
   var tiles=Scenes.SelectMany(s=>s.Maps).SelectMany(m=>m.Cells).Concat(Palette.Select(entry=>entry.Brush));
   var variants=next.Sprites.ToDictionary(s=>s.Id);
   foreach(var cell in tiles){
    ObjectSprite sprite;
    if(cell.Template!=model.Id||String.IsNullOrEmpty(cell.TemplateSprite)||!variants.TryGetValue(cell.TemplateSprite,out sprite))continue;
    var frame=sprite.Frame;
    ObjectSprite previous;
    bool inherited=cell.TemplateSolid>=0?cell.Solid==(cell.TemplateSolid==1):oldSprites.TryGetValue(sprite.Id,out previous)&&cell.Solid==previous.Solid;
    if(resetOverrides||inherited)cell.Solid=sprite.Solid;
    cell.TemplateSolid=sprite.Solid?1:0;
    cell.Image=frame.AssetId;cell.Column=frame.Column;cell.Row=frame.Row;cell.Columns=frame.Columns;cell.Rows=frame.Rows;
   }
  }
  int oldWidth=model.Blueprint.Width,oldHeight=model.Blueprint.Height;
  model.Blueprint=next;model.Revision=version;
  foreach(var variant in SceneBrushes.SelectMany(b=>b.Variants).Where(v=>v.PrefabId==model.Id)){
   if(variant.Width==oldWidth)variant.Width=next.Width;
   if(variant.Height==oldHeight)variant.Height=next.Height;
   if(variant.ObjectSpriteId=="")continue;
   var sprite=next.Sprites.Find(s=>s.Id==variant.ObjectSpriteId);
   if(sprite==null)continue;
   ObjectSprite previous;
   if(oldSprites.TryGetValue(sprite.Id,out previous)){
    if(variant.Weight==previous.Weight)variant.Weight=sprite.Weight;
    if(variant.Solid==previous.Solid)variant.Solid=sprite.Solid;
    if(variant.Name==previous.Name)variant.Name=sprite.Name;
   }
   variant.ImageId=sprite.Frame.AssetId;variant.Columns=sprite.Frame.Columns;variant.Rows=sprite.Frame.Rows;
   variant.Column=sprite.Frame.Column;variant.Row=sprite.Frame.Row;
  }
  foreach(var level in Scenes){
   for(int i=0;i<level.Items.Count;i++){
    Item replacement;if(updates.TryGetValue(level.Items[i],out replacement))level.Items[i]=replacement;
   }
   if(updates.Count>0)Item.BindHierarchy(level.Items);
  }
  SyncObjectBrush(model);
  return updates.Count+(sync?RefreshAutoTiles(model):0);
 }
}