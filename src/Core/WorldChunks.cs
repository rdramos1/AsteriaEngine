using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Xml;
using System.IO;

public partial class Scene {
 public bool InfiniteWorld;
 public int TileSize=32,ChunkTiles=32,ActiveRadius=1,PreloadRadius=2;
 public int ChunkPixels{get{return TileSize*ChunkTiles;}}
 public Point ChunkAt(int x,int y){return new Point((int)Math.Floor((double)x/ChunkPixels),(int)Math.Floor((double)y/ChunkPixels));}
 internal Scene WindowCopy(){
  var s=(Scene)MemberwiseClone();s.Items=new List<Item>();
  s.Maps=Maps.Select(m=>new TilePlane{Id=m.Id,Number=m.Number,Name=m.Name,Family=m.Family,Size=m.Size,High=m.High,Low=m.Low,Storey=m.Storey}).ToList();return s;
 }
 internal void CheckChunks(){
  if(TileSize<4||TileSize>1024||ChunkTiles<4||ChunkTiles>256||ActiveRadius<1||ActiveRadius>8||PreloadRadius<ActiveRadius||PreloadRadius>12)
   throw new InvalidDataException("Invalid world streaming settings.");
 }
}

public partial class Item {
 // Position in the scene list while a world is streamed, counted from 1. Zero for what is created during the game.
 internal int StreamRank;
}

// Immutable authoring data is the backing store. Only the active window enters physics.
// A cold page owns no simulation clones until requested by the preload ring.
internal sealed class WorldChunks {
 sealed class Page {
  internal readonly List<Item> objects=new List<Item>();
  internal readonly List<Tuple<int,TileCell>> tiles=new List<Tuple<int,TileCell>>();
  internal Task<byte[]> saved;
 }
 static readonly System.Xml.Serialization.XmlSerializer codec=new System.Xml.Serialization.XmlSerializer(typeof(List<Item>));
 static byte[] Pack(List<Item> snapshot){
  using(var output=new MemoryStream()){
   using(var zip=new System.IO.Compression.GZipStream(output,System.IO.Compression.CompressionLevel.Fastest,true))codec.Serialize(zip,snapshot);
   return output.ToArray();
  }
 }
 static List<Item> Unpack(byte[] bytes){
  using(var input=new MemoryStream(bytes,false))
  using(var zip=new System.IO.Compression.GZipStream(input,System.IO.Compression.CompressionMode.Decompress))
   return (List<Item>)codec.Deserialize(zip);
 }
 sealed class Buffer {
  internal readonly List<Item> items=new List<Item>();
  internal readonly List<Tuple<int,TileCell>> cells=new List<Tuple<int,TileCell>>();
 }
 readonly Dictionary<Point,Page> pages=new Dictionary<Point,Page>();
 readonly Dictionary<Point,Task<Buffer>> warm=new Dictionary<Point,Task<Buffer>>();
 readonly HashSet<Point> visited=new HashSet<Point>();
 readonly HashSet<Point> active=new HashSet<Point>();
 readonly Stack<Buffer> pool=new Stack<Buffer>();
 readonly Dictionary<string,int> rank=new Dictionary<string,int>();
 internal readonly Scene source;
 internal readonly Scene window;
 Point last=new Point(int.MinValue,int.MinValue);
 int spanX,spanY;
 readonly int halo;
 internal int Resident{get{return warm.Count;}}
 internal int Active{get{return active.Count;}}
 internal int Reused;
 Page At(Point key){Page p;if(!pages.TryGetValue(key,out p))pages.Add(key,p=new Page());return p;}
 internal WorldChunks(Scene s,List<Item> run,Func<Item,bool> pinned){
  s.CheckChunks();source=s;
  halo=Math.Max(s.ChunkPixels/2,s.Maps.Select(m=>m.Size).DefaultIfEmpty(0).Max());window=s.WindowCopy();window.Items=run;
  var parents=new HashSet<string>(s.Items.Select(i=>i.ParentId));
  int n=0;
  foreach(var i in s.Items){
   rank[i.Id]=n++;
   if(i.IsPlayer||i.KeyboardControl||i.PlayAtStart||i.Components.Count!=0||!String.IsNullOrEmpty(i.Script)||
    !String.IsNullOrEmpty(i.ParentId)||parents.Contains(i.Id)||i.Body.Mode!=Asteria.BodyMode.Manual||
    i.Clips.Count!=0||i.Legacy("Pickup")||i.Legacy("Hazard")||i.Id==s.Camera.TargetId||pinned(i)||
    i.Width>s.ChunkPixels||i.Height>s.ChunkPixels||i.BoxWidth+Math.Abs((long)i.OffsetX)*2>s.ChunkPixels||i.BoxHeight+Math.Abs((long)i.OffsetY)*2>s.ChunkPixels)
    {var copy=i.Copy();copy.StreamRank=n;run.Add(copy);}
   else At(s.ChunkAt(i.X,i.Y)).objects.Add(i);
  }
  for(int m=0;m<s.Maps.Count;m++){
   var map=s.Maps[m];foreach(var c in map.Cells)At(s.ChunkAt(c.X*map.Size,c.Y*map.Size)).tiles.Add(Tuple.Create(m,c));
  }
 }
 static int Rank(Item item){return item.StreamRank==0?int.MaxValue:item.StreamRank;}
 // Both lists are already in order, so they are joined in one pass. Equal places keep the older object first.
 static void Join(List<Item> list,List<Item> arriving){
  var added=arriving.OrderBy(Rank).ToArray();var kept=list.ToArray();
  for(int k=1;k<kept.Length;k++)if(Rank(kept[k-1])>Rank(kept[k])){kept=kept.OrderBy(Rank).ToArray();break;}
  list.Clear();int i=0,j=0;
  while(i<kept.Length||j<added.Length)list.Add(j==added.Length||i<kept.Length&&Rank(kept[i])<=Rank(added[j])?kept[i++]:added[j++]);
 }
 void Queue(Point key){
  Page page;if(warm.ContainsKey(key)||!pages.TryGetValue(key,out page))return;
  var b=pool.Count>0?pool.Pop():new Buffer();if(b.items.Capacity+b.cells.Capacity>0)Reused++;
  var saved=page.saved;
  warm[key]=Task.Run(()=>{
   if(saved==null)foreach(var item in page.objects)b.items.Add(item.Copy());
   else b.items.AddRange(Unpack(saved.GetAwaiter().GetResult()));
   foreach(var item in b.items){int place;item.StreamRank=rank.TryGetValue(item.Id,out place)?place+1:0;}
   foreach(var pair in page.tiles)b.cells.Add(Tuple.Create(pair.Item1,pair.Item2.Copy()));
   return b;
  });
 }
 internal void Update(Asteria.Camera2D camera,PhysicsWorld world){
  var center=source.ChunkAt((int)Math.Floor(camera.X),(int)Math.Floor(camera.Y));
  int x=Math.Max(source.ActiveRadius,(int)Math.Ceiling((camera.Width*.5+halo)/source.ChunkPixels));
  int y=Math.Max(source.ActiveRadius,(int)Math.Ceiling((camera.Height*.5+halo)/source.ChunkPixels));
  if(center==last&&x==spanX&&y==spanY)return;
  last=center;spanX=x;spanY=y;
  int extra=source.PreloadRadius-source.ActiveRadius;
  Func<Point,int,bool> inside=(q,k)=>Math.Abs(q.X-center.X)<=x+k&&Math.Abs(q.Y-center.Y)<=y+k;
  var list=window.Items;
  HashSet<Item> existing=null;
  var leaving=new HashSet<Item>();
  foreach(var q in active.Where(q=>!inside(q,0)).ToArray()){
   var b=warm[q].Result;if(existing==null)existing=new HashSet<Item>(list);
   // A script can start following a formerly static item after the world was partitioned.
   // Promote it out of the page before eviction. The saved page must not resurrect a duplicate.
   b.items.RemoveAll(i=>!existing.Contains(i)||i==camera.Target||i.KeyboardControl||i.Body.Mode!=Asteria.BodyMode.Manual);
   
   foreach(var i in b.items){leaving.Add(i);world.physics.Remove(i);}
   foreach(var t in b.cells)window.Maps[t.Item1].Set(t.Item2.X,t.Item2.Y,null);
   active.Remove(q);
  }
  if(leaving.Count>0)list.RemoveAll(leaving.Contains);
  foreach(var q in warm.Keys.Where(q=>!inside(q,extra)).ToArray()){
   var task=warm[q];warm.Remove(q);
   if(visited.Remove(q)&&pages[q].objects.Count!=0){
    var snapshot=task.Result.items.Select(i=>i.Copy()).ToList();
    pages[q].saved=Task.Run(()=>Pack(snapshot));
   }
   if(task.Status==TaskStatus.RanToCompletion&&pool.Count<64){
    var b=task.Result;b.items.Clear();b.cells.Clear();pool.Push(b);
   }
  }
  int rx=x+extra,ry=y+extra;
  if((long)(2*rx+1)*(2*ry+1)>pages.Count){
   foreach(var k in pages.Keys)if(inside(k,extra))Queue(k);
  }else for(int i=-rx;i<=rx;i++)for(int j=-ry;j<=ry;j++)Queue(new Point(center.X+i,center.Y+j));
  var arriving=new List<Item>();
  foreach(var pair in warm){
   if(!inside(pair.Key,0)||!active.Add(pair.Key))continue;
   // Never let a teleport expose a missing collider.
   visited.Add(pair.Key);
   var b=pair.Value.GetAwaiter().GetResult();
   arriving.AddRange(b.items);
   foreach(var t in b.cells)window.Maps[t.Item1].Set(t.Item2.X,t.Item2.Y,t.Item2);
  }
  if(arriving.Count!=0)Join(list,arriving);
 }
}

public sealed partial class FolderProject {
 static readonly System.Text.RegularExpressions.Regex address=new System.Text.RegularExpressions.Regex(@"^-?[0-9]{1,10}_-?[0-9]{1,10}$");
 static void ChunkFiles(XmlElement node,string id,Scene model,Dictionary<string,byte[]> output,FolderProject input){
  string folder="Scenes/"+(input.readable?id:Key(id))+"/Chunks/";
  if(output!=null)WriteChunks(node,folder,model,output);
  else if(node.SelectSingleNode("Items/Part[not(@id)]|Maps/TilePlane/Cells/Part")!=null)ReadOldChunks(node,folder,input);
  else ReadChunks(node,folder,input);
 }
 // Each page says which map its tiles belong to, so pages edited by two people can be joined.
 static void WriteChunks(XmlElement node,string folder,Scene model,Dictionary<string,byte[]> output){
  var doc=node.OwnerDocument;var pages=new Dictionary<string,XmlElement>();
  Func<string,XmlElement> page=key=>{XmlElement e;if(!pages.TryGetValue(key,out e))pages.Add(key,e=doc.CreateElement("Chunk"));return e;};
  int i=0;var items=node["Items"];
  // Replacing children one by one walks the whole list every time, so the list is built again.
  var children=items==null?new XmlElement[0]:items.ChildNodes.OfType<XmlElement>().ToArray();if(items!=null)items.RemoveAll();
  foreach(var child in children){
   var o=model.Items[i++];var q=model.ChunkAt(o.X,o.Y);string key=q.X+"_"+q.Y;var group=page(key);if(group["Items"]==null)group.AppendChild(doc.CreateElement("Items"));
   var part=doc.CreateElement("Part");part.SetAttribute("chunk",key);part.SetAttribute("id",o.Id);items.AppendChild(part);group["Items"].AppendChild(child);
  }
  foreach(XmlElement plane in node.SelectNodes("Maps/TilePlane")){
   string id=Value(plane,"Id");var map=model.Maps.First(m=>m.Id==id);var cells=plane["Cells"];if(cells==null)continue;
   var sorted=cells.ChildNodes.OfType<XmlElement>().Select(c=>new{c,x=int.Parse(c.GetAttribute("X")),y=int.Parse(c.GetAttribute("Y"))}).OrderBy(c=>c.y).ThenBy(c=>c.x).ToArray();cells.RemoveAll();
   var groups=new Dictionary<string,XmlElement>();
   foreach(var c in sorted){
    var q=model.ChunkAt(c.x*map.Size,c.y*map.Size);string key=q.X+"_"+q.Y;XmlElement group;
    if(!groups.TryGetValue(key,out group)){group=doc.CreateElement("Cells");group.SetAttribute("plane",id);page(key).AppendChild(group);groups.Add(key,group);var mark=doc.CreateElement("Page");mark.SetAttribute("chunk",key);cells.AppendChild(mark);}
    group.AppendChild(c.c);
   }
  }
  foreach(var pair in pages)output.Add(folder+pair.Key+".xml",XmlMerge.Text(pair.Value));
 }
 static void ReadChunks(XmlElement node,string folder,FolderProject input){
  var doc=node.OwnerDocument;var pages=new List<XmlElement>();var seen=new HashSet<string>();
  foreach(XmlElement mark in node.SelectNodes("Items/Part|Maps/TilePlane/Cells/Page")){
   string key=mark.GetAttribute("chunk");if(!address.IsMatch(key))throw new InvalidDataException("Invalid chunk address");
   if(seen.Add(key)&&File.Exists(input.Resolve(folder+key+".xml")))pages.Add(Parse(input.Read(folder+key+".xml")).DocumentElement);
  }
  var found=new Dictionary<string,XmlElement>();foreach(var page in pages)foreach(XmlElement item in page.SelectNodes("Items/Item"))found[Value(item,"Id")]=item;
  var items=node["Items"];
  if(items!=null){
   var parts=items.ChildNodes.OfType<XmlElement>().ToArray();items.RemoveAll();
   foreach(var part in parts){
    if(part.Name!="Part"){items.AppendChild(part);continue;}
    XmlElement item;string id=part.GetAttribute("id");if(found.TryGetValue(id,out item)){items.AppendChild(doc.ImportNode(item,true));found.Remove(id);}
   }
   foreach(var item in found.Values)items.AppendChild(doc.ImportNode(item,true));
  }
  foreach(XmlElement plane in node.SelectNodes("Maps/TilePlane")){
   var cells=plane["Cells"];if(cells==null)continue;string id=Value(plane,"Id");var taken=new HashSet<string>();
   foreach(var mark in cells.ChildNodes.OfType<XmlElement>().Where(e=>e.Name=="Page").ToArray())cells.RemoveChild(mark);
   foreach(var page in pages)foreach(var group in page.ChildNodes.OfType<XmlElement>().Where(e=>e.Name=="Cells"&&e.GetAttribute("plane")==id))foreach(var cell in group.ChildNodes.OfType<XmlElement>())
    if(taken.Add(cell.GetAttribute("X")+","+cell.GetAttribute("Y")))cells.AppendChild(doc.ImportNode(cell,true));
  }
 }
 // Projects saved before 0.2: the page order depends on the index of the scene.
 static void ReadOldChunks(XmlElement node,string folder,FolderProject input){
  var groups=new Dictionary<string,XmlElement>();
  foreach(XmlElement collection in node.SelectNodes("Items|Maps/TilePlane/Cells"))foreach(var child in collection.ChildNodes.OfType<XmlElement>().ToArray()){
   if(child.Name!="Part")continue;
   string key=child.GetAttribute("chunk"),file=folder+key+".xml";if(!address.IsMatch(key))throw new InvalidDataException("Invalid chunk address");
   XmlElement group;if(!groups.TryGetValue(file,out group))groups.Add(file,group=Parse(input.Read(file)).DocumentElement);
   var entry=group.FirstChild;
   if(entry==null||entry.Name!=(collection.Name=="Items"?"Item":"Cell"))throw new InvalidDataException("Chunk order mismatch");
   collection.ReplaceChild(node.OwnerDocument.ImportNode(entry,true),child);group.RemoveChild(entry);
  }
  if(groups.Values.Any(g=>g.HasChildNodes))throw new InvalidDataException("Unreferenced chunk entries");
 }
}
