using System;
using System.Linq;
using System.Drawing;
using System.Xml.Serialization;
using System.Collections.Generic;

public partial class Asset {
 internal Bitmap decodedImage;
 internal ImageBudget pool;
 [XmlIgnore]public Bitmap Image{
  get{
   if(pool!=null&&!Audio){
    if(decodedImage==null)Decode();
    pool.Touch(this);
   }
   return decodedImage;
  }
  set{decodedImage=value;}
 }
}
internal sealed class ImageBudget {
 readonly LinkedList<Asset> recent=new LinkedList<Asset>();
 readonly Dictionary<Asset,LinkedListNode<Asset>> handles=new Dictionary<Asset,LinkedListNode<Asset>>();
 internal long used,limit;
 static long Size(Asset a){return 4L*a.decodedImage.Width*a.decodedImage.Height;}
 internal void Touch(Asset a){
  LinkedListNode<Asset> node;
  if(handles.TryGetValue(a,out node)){
   if(node==recent.First)return;
   recent.Remove(node);recent.AddFirst(node);return;
  }
  used+=Size(a);handles[a]=recent.AddFirst(a);
  while(used>limit&&recent.Count>1){
   var victim=recent.Last.Value;recent.RemoveLast();handles.Remove(victim);
   used-=Size(victim);victim.decodedImage.Dispose();victim.decodedImage=null;
  }
 }
}
public partial class Project {
 ImageBudget budget;
 [XmlIgnore]public long ResidentImageBytes{get{return budget==null?Assets.Where(a=>a.decodedImage!=null).Sum(a=>4L*a.decodedImage.Width*a.decodedImage.Height):budget.used;}}
 public void StreamImages(int megabytes=64){
  if(megabytes<1||megabytes>4096)throw new ArgumentOutOfRangeException("megabytes");
  Check();budget=new ImageBudget{limit=megabytes*1048576L};
  foreach(var asset in Assets){
   if(asset.Audio){asset.Decode();continue;}
   if(asset.decodedImage!=null)asset.decodedImage.Dispose();
   asset.decodedImage=null;asset.pool=budget;
  }
 }
 public static Project LoadForPlay(string file,int megabytes=64){
  Project project;
  if(FolderProject.IsFolder(file))FolderProject.OpenForPlay(file,out project,megabytes);
  else{
   using(var stream=System.IO.File.OpenRead(file))project=Deserialize(stream);
   project.StreamImages(megabytes);
  }
  return project;
 }
}

// Stable draw indices keep layer order when a sprite crosses a bucket boundary.
internal sealed class ViewIndex {
 const int Cell=256;
 struct Entry {
  internal int x0,y0,x1,y1,x,y,width,height;
  internal bool parallax;
  internal bool large;
  internal bool Same(Entry other){return x0==other.x0&&y0==other.y0&&x1==other.x1&&y1==other.y1&&large==other.large;}
 }
 readonly Dictionary<long,HashSet<int>> cells=new Dictionary<long,HashSet<int>>(CellHash.Instance);
 readonly HashSet<int> global=new HashSet<int>();
 readonly List<int> found=new List<int>();
 int[] seen=new int[0];
 Entry[] entries=new Entry[0];
 Item[] prior;
 int stamp;
 static long Key(int x,int y){return ((long)x<<32)|(uint)y;}
 static int Bin(double coordinate){return (int)Math.Floor(coordinate/Cell);}
 void Change(int index,Entry b,bool add){
  if(b.large){if(add)global.Add(index);else global.Remove(index);return;}
  for(int y=b.y0;y<=b.y1;y++)for(int x=b.x0;x<=b.x1;x++){
   var key=Key(x,y);HashSet<int> bucket;
   if(!cells.TryGetValue(key,out bucket))cells[key]=bucket=new HashSet<int>();
   if(add)bucket.Add(index);else{bucket.Remove(index);if(bucket.Count==0)cells.Remove(key);}
  }
 }
 void Include(int i){if(seen[i]!=stamp){seen[i]=stamp;found.Add(i);}}
 internal List<int> Query(Item[] objects,RectangleF clip,Scene scene){
  bool rebuild=prior!=objects;
  if(rebuild){cells.Clear();global.Clear();prior=objects;entries=new Entry[objects.Length];seen=new int[objects.Length];}
  int last=0;bool parallax=false;
  for(int i=0;i<objects.Length;i++){
   var o=objects[i];
   if(i==0||o.Layer!=last){last=o.Layer;var layer=scene.Layer(last);parallax=layer!=null&&(layer.ParallaxX!=100||layer.ParallaxY!=100);}
   int x=o.X,y=o.Y;var priorEntry=entries[i];
   if(!rebuild&&priorEntry.x==x&&priorEntry.y==y&&priorEntry.width==o.Width&&priorEntry.height==o.Height&&priorEntry.parallax==parallax)continue;
   double radius=(o.Width+o.Height)*.5;
   var b=new Entry{x=x,y=y,width=o.Width,height=o.Height,parallax=parallax,x0=Bin(x-radius),x1=Bin(x+radius),y0=Bin(y-radius),y1=Bin(y+radius),large=parallax||radius>512};
   if(!rebuild&&entries[i].Same(b)){entries[i]=b;continue;}
   if(!rebuild)Change(i,entries[i],false);
   entries[i]=b;Change(i,b,true);
  }
  found.Clear();stamp++;
  foreach(int i in global)Include(i);
  for(int y=Bin(clip.Top);y<=Bin(clip.Bottom);y++)for(int x=Bin(clip.Left);x<=Bin(clip.Right);x++){
   HashSet<int> bucket;if(cells.TryGetValue(Key(x,y),out bucket))foreach(int i in bucket)Include(i);
  }
  found.Sort();return found;
 }
}
internal sealed partial class SceneRenderer {
 readonly ViewIndex visible=new ViewIndex();
 internal bool IndexEnabled=true;
 internal int Candidates;
 internal IEnumerable<Item> Visible(Projection v){
  var input=CandidatesInLayerOrder(v);
  return current.Layers.Any(l=>l.YSorting)?current.SortByLayer(input):input;
 }
 IEnumerable<Item> CandidatesInLayerOrder(Projection v){
  var ordered=OrderForDisplay(run??current.Items);
  if(!IndexEnabled||ordered.Length<384||v.Clip.Width>16384||v.Clip.Height>16384){
   Candidates=ordered.Length;foreach(var o in ordered)yield return o;yield break;
  }
  var subset=visible.Query(ordered,v.Clip,current);
  Candidates=subset.Count;culledCount+=ordered.Length-subset.Count;
  foreach(var i in subset)yield return ordered[i];
 }
}
namespace Asteria {
 public sealed partial class Game2D {
  public int DrawnSprites{get{return renderer.drawnCount;}}
  public int CulledSprites{get{return renderer.culledCount;}}
  public int RenderCandidates{get{return renderer.Candidates;}}
  public bool SpatialCulling{get{return renderer.IndexEnabled;}set{renderer.IndexEnabled=value;}}
 }
}
