using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Xml.Serialization;

public partial class Item {
 public string ParentId="",Tag="",Groups="";
 public bool Enabled=true;
 [XmlIgnore] public Item Parent{get;private set;}
 [XmlIgnore] public bool ActiveInHierarchy{get{return Enabled&&(Parent==null||Parent.ActiveInHierarchy);}}
 public bool InGroup(string name){return !string.IsNullOrWhiteSpace(name)&&(Groups??"").Split(',').Any(g=>g.Trim()==name);}
 public bool DescendsFrom(Item ancestor){for(var t=Parent;t!=null;t=t.Parent)if(t==ancestor)return true;return false;}
 int lx,ly,lr;
 [XmlIgnore]public int LocalX{get{return lx;}set{lx=value;}}
 [XmlIgnore]public int LocalY{get{return ly;}set{ly=value;}}
 [XmlIgnore]public int LocalRotation{get{return lr;}set{lr=value;}}
 static int Turn(int x,int y,int angle){
  double a=angle*Math.PI/180;return (int)Math.Round(x*Math.Cos(a)-y*Math.Sin(a));
 }
 public int X{get{return Parent==null?lx:Parent.X+Turn(lx,ly,Parent.Rotation);}set{if(Parent==null)lx=value;else SetWorld(value,Y);}}
 public int Y{get{return Parent==null?ly:Parent.Y+Turn(ly,-lx,Parent.Rotation);}set{if(Parent==null)ly=value;else SetWorld(X,value);}}
 public void SetWorld(int x,int y){
  if(Parent==null){lx=x;ly=y;return;}
  x-=Parent.X;y-=Parent.Y;
  int angle=-Parent.Rotation;lx=Turn(x,y,angle);ly=Turn(y,-x,angle);
 }
 public void SetParent(Item next,bool keepWorld=true){
  if(next==this||next!=null&&next.DescendsFrom(this))throw new InvalidOperationException("Circular hierarchy.");
  int depth=0;for(var t=next;t!=null;t=t.Parent)if(++depth>64)throw new InvalidOperationException("Hierarchy exceeds 64 levels.");
  int x=X,y=Y,r=Rotation;Parent=next;ParentId=next==null?"":next.Id;
  if(keepWorld){SetWorld(x,y);Rotation=r;}
 }
 internal void DetachCopy(Item copy){
  copy.Parent=null;copy.SetWorld(X,Y);copy.Rotation=Rotation;
 }
 public static void BindHierarchy(IEnumerable<Item> items){
  var all=items.ToDictionary(o=>o.Id);
  foreach(var obj in all.Values){
   Item target=null;
   if(!string.IsNullOrEmpty(obj.ParentId)&&!all.TryGetValue(obj.ParentId,out target))throw new InvalidDataException("Missing parent: "+obj.Name);
   if(obj.Parent!=target)obj.SetParent(target);
  }
 }
}
namespace Asteria {
 public abstract partial class Behaviour {
  internal Func<IEnumerable<Item>> entities;
  public IEnumerable<Item> WithTag(string tag){return entities().Where(o=>o.Tag==tag);}
  public IEnumerable<Item> InGroup(string group){return entities().Where(o=>o.InGroup(group));}
 }
}
