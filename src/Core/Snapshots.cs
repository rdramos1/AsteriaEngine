using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Threading.Tasks;

// Compares every stored field of two objects of the same kind. Built once per type, so a new field is never forgotten.
static class Twin<T> where T:class {
 static Func<T,T,bool> test;
 internal static bool Same(T a,T b){
  if(ReferenceEquals(a,b))return true;if(a==null||b==null||a.GetType()!=b.GetType())return false;
  if(test==null)test=Build();return test(a,b);
 }
 static Func<T,T,bool> Build(){
  var x=Expression.Parameter(typeof(T),"x");var y=Expression.Parameter(typeof(T),"y");Expression all=null;
  var fields=new List<FieldInfo>();for(var t=typeof(T);t!=null&&t!=typeof(object);t=t.BaseType)fields.AddRange(t.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly));
  // What an animation is doing right now is not part of the project.
  var passing=new[]{"Slot","direction","frameTime","inputs"};
  // Simple values first: they are cheap and change more.
  foreach(var f in fields.Where(f=>!passing.Contains(f.Name)).OrderBy(f=>Twin.Plain(f.FieldType)?0:1)){
   var one=Twin.Test(f.FieldType,Expression.Field(x,f),Expression.Field(y,f));all=all==null?one:Expression.AndAlso(all,one);
  }
  return Expression.Lambda<Func<T,T,bool>>(all??Expression.Constant(true),x,y).Compile();
 }
}
static class Twin {
 internal static bool Plain(Type t){return t.IsPrimitive||t.IsEnum||t==typeof(string)||t.IsValueType;}
 internal static bool List<T>(List<T> a,List<T> b) where T:class {
  if(ReferenceEquals(a,b))return true;if(a==null||b==null||a.Count!=b.Count)return false;
  for(int i=0;i<a.Count;i++)if(!Twin<T>.Same(a[i],b[i]))return false;return true;
 }
 internal static Expression Test(Type t,Expression a,Expression b){
  if(t.IsPrimitive||t.IsEnum||t==typeof(string))return Expression.Equal(a,b);
  if(t.IsValueType)return Expression.Call(typeof(object).GetMethod("Equals",BindingFlags.Static|BindingFlags.Public),Expression.Convert(a,typeof(object)),Expression.Convert(b,typeof(object)));
  if(t.IsGenericType&&t.GetGenericTypeDefinition()==typeof(List<>)&&t.GetGenericArguments()[0].IsClass){
   var item=t.GetGenericArguments()[0];
   if(item!=typeof(string)&&Data(item))return Expression.Call(typeof(Twin).GetMethod("List",BindingFlags.Static|BindingFlags.NonPublic).MakeGenericMethod(item),a,b);
   return Expression.Call(typeof(Twin).GetMethod("Series",BindingFlags.Static|BindingFlags.NonPublic),Expression.Convert(a,typeof(IList)),Expression.Convert(b,typeof(IList)));
  }
  if(t.IsClass&&Data(t))return Expression.Call(typeof(Twin<>).MakeGenericType(t).GetMethod("Same",BindingFlags.Static|BindingFlags.NonPublic),a,b);
  return Expression.ReferenceEqual(Expression.Convert(a,typeof(object)),Expression.Convert(b,typeof(object)));
 }
 internal static bool Series(IList a,IList b){
  if(ReferenceEquals(a,b))return true;if(a==null||b==null||a.Count!=b.Count)return false;
  for(int i=0;i<a.Count;i++)if(!Equals(a[i],b[i]))return false;return true;
 }
 // Plain data of the project. Objects of the scene and images are compared by reference.
 static bool Data(Type t){return t.Assembly==typeof(Item).Assembly&&!t.IsAbstract&&!typeof(Delegate).IsAssignableFrom(t)&&t!=typeof(Item)&&t!=typeof(Asset)&&t!=typeof(Scene)&&t!=typeof(Project)&&t!=typeof(Prefab);}
}
public partial class Scene {
 internal Scene Shell(List<Item> items){
  var s=(Scene)MemberwiseClone();s.Items=items;s.Maps=Maps.Select(m=>m.Shell()).ToList();return s;
 }
 internal Scene WithItems(List<Item> items){var s=(Scene)MemberwiseClone();s.Items=items;return s;}
}
// Painted copies repeat the same contents and animations. Copies that never change can share them.
sealed class SharedParts {
 readonly Dictionary<string,List<Item>> samples=new Dictionary<string,List<Item>>();
 List<Item> For(Item o){string key=o.PrefabId??"";List<Item> list;if(!samples.TryGetValue(key,out list))samples.Add(key,list=new List<Item>());return list;}
 internal void Join(Item copy){
  var list=For(copy);bool clips=false,sprites=false,animator=false,body=false,parts=false;
  foreach(var s in list){
   if(!clips&&Twin.List(s.Clips,copy.Clips)){copy.Clips=s.Clips;clips=true;}
   if(!sprites&&Twin.List(s.Sprites,copy.Sprites)){copy.Sprites=s.Sprites;sprites=true;}
   if(!animator&&Twin<Asteria.Animator2D>.Same(s.Animator,copy.Animator)){copy.Animator=s.Animator;animator=true;}
   if(!body&&Twin<Asteria.RigidBody2D>.Same(s.Body,copy.Body)){copy.Body=s.Body;body=true;}
   if(!parts&&Twin.List(s.Components,copy.Components)){copy.Components=s.Components;parts=true;}
   if(clips&&sprites&&animator&&body&&parts)return;
  }
  if(list.Count<8)list.Add(copy);
 }
}
// The heavy part of one undo step. Whatever did not change since the step before is the same object.
sealed class SceneSnapshot {
 const int Block=2048;
 internal Item[] Items;           // null: a linked object, kept in the text of the step
 internal TileCell[][][] Cells;   // map, block, cell
 internal long Weight;
 Dictionary<string,Item> byId;
 Dictionary<string,Item> Ids(){
  if(byId==null){byId=new Dictionary<string,Item>(Items.Length);foreach(var o in Items)if(o!=null)byId[o.Id]=o;}
  return byId;
 }
 internal static bool Linked(Item o,HashSet<Item> parents){return o.Parent!=null||!String.IsNullOrEmpty(o.ParentId);}
 internal SceneSnapshot(Scene scene,SceneSnapshot prior,SharedParts parts,List<Item> rest){
  var live=scene.Items;int total=live.Count;Items=new Item[total];var found=new Item[total];
  if(prior!=null){
   // Objects keep their order, so the old one is almost always at the same place or a little further on.
   var before=prior.Items;int shift=0;
   for(int i=0;i<total;i++){
    var o=live[i];if(o==null||o.Id==null||Linked(o,null))continue;int at=i+shift,stop=Math.Min(before.Length,at+24);
    while(at<stop&&(before[at]==null||before[at].Id!=o.Id))at++;
    if(at<stop){found[i]=before[at];shift=at-i;}
    else if(i+shift<before.Length)prior.Ids().TryGetValue(o.Id,out found[i]);
   }
   // Comparing is the slow part and only reads.
   Slices(total,(from,to)=>{for(int i=from;i<to;i++)if(found[i]!=null&&!Twin<Item>.Same(found[i],live[i]))found[i]=null;});
  }
  for(int i=0;i<total;i++){
   var o=live[i];if(o==null||Linked(o,null)){rest.Add(o);continue;}
   if(found[i]!=null){Items[i]=found[i];continue;}
   var copy=o.Copy();parts.Join(copy);Items[i]=copy;Weight+=900;
  }
  Cells=new TileCell[scene.Maps.Count][][];
  for(int m=0;m<Cells.Length;m++){
   var cells=scene.Maps[m].Cells;var blocks=Cells[m]=new TileCell[(cells.Count+Block-1)/Block][];
   var before=prior!=null&&m<prior.Cells.Length?prior.Cells[m]:null;
   Slices(blocks.Length,(first,last)=>{for(int b=first;b<last;b++){
    int from=b*Block,count=Math.Min(Block,cells.Count-from);var old=before!=null&&b<before.Length?before[b]:null;
    bool same=old!=null&&old.Length==count;
    for(int i=0;same&&i<count;i++){var c=cells[from+i];same=c!=null&&c.X==old[i].X&&c.Y==old[i].Y&&c.Same(old[i]);}
    if(same){blocks[b]=old;continue;}
    var fresh=new TileCell[count];for(int i=0;i<count;i++)fresh[i]=cells[from+i].Copy();blocks[b]=fresh;
   }},8);
   for(int b=0;b<blocks.Length;b++)if(before==null||b>=before.Length||blocks[b]!=before[b])Weight+=blocks[b].Length*110L;
  }
 }
 // The same work divided by the cores of the machine.
 internal static void Slices(int count,Action<int,int> work,int least=1024){
  int parts=Math.Min(Environment.ProcessorCount,(count+least-1)/least);if(parts<2){work(0,count);return;}
  Parallel.For(0,parts,k=>work((int)((long)count*k/parts),(int)((long)count*(k+1)/parts)));
 }
 internal bool Same(SceneSnapshot other){
  if(other==null||other.Items.Length!=Items.Length||other.Cells.Length!=Cells.Length)return false;
  for(int i=0;i<Items.Length;i++)if(!Twin<Item>.Same(Items[i],other.Items[i]))return false;
  for(int m=0;m<Cells.Length;m++){
   if(Cells[m].Length!=other.Cells[m].Length)return false;
   for(int b=0;b<Cells[m].Length;b++){
    var a=Cells[m][b];var c=other.Cells[m][b];if(ReferenceEquals(a,c))continue;if(a.Length!=c.Length)return false;
    for(int i=0;i<a.Length;i++)if(a[i].X!=c[i].X||a[i].Y!=c[i].Y||!a[i].Same(c[i]))return false;
   }
  }
  return true;
 }
 // Own copies for editing, or the stored ones when they are only going to be written to disk.
 // now and open: the step that is on screen and its scene. What is equal in both steps stays where it is.
 internal void Fill(Scene scene,bool own,SceneSnapshot now=null,Scene open=null){
  Dictionary<Item,Item> ready=null;
  if(own&&now!=null&&open!=null&&open.Items.Count==now.Items.Length){
   ready=new Dictionary<Item,Item>(now.Items.Length);for(int i=0;i<now.Items.Length;i++)if(now.Items[i]!=null&&open.Items[i]!=null&&open.Items[i].Id==now.Items[i].Id)ready[now.Items[i]]=open.Items[i];
  }
  var rest=scene.Items;int next=0;var items=new List<Item>(Items.Length);Item alive;
  foreach(var o in Items)items.Add(o==null?rest[next++]:!own?o:ready!=null&&ready.TryGetValue(o,out alive)?alive:o.Copy());
  scene.Items=items;
  for(int m=0;m<Cells.Length;m++){
   if(own&&now!=null&&open!=null&&m<now.Cells.Length&&m<open.Maps.Count&&Cells[m].SequenceEqual(now.Cells[m])&&open.Maps[m].Cells.Count==Cells[m].Sum(b=>b.Length)){scene.Maps[m].Adopt(open.Maps[m]);continue;}
   var cells=new List<TileCell>(Cells[m].Sum(b=>b.Length));foreach(var block in Cells[m])foreach(var c in block)cells.Add(c.Copy());
   scene.Maps[m].Cells=cells;
  }
 }
}
