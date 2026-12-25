using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;

// Where each kind likes to grow. Woods and clearings are the same for the whole brush.
public enum BrushHabit { Anywhere,Woods,Edge,Clusters }
// One kind of thing inside a natural brush. An empty ObjectId is the object that owns the brush.
public sealed class BrushPart {
 public string ObjectId="";
 int amount=100,gap=64,keep=12,size=100;
 public BrushHabit Habit{get;set;}
 // How much of it appears, compared with the brush as a whole.
 public int Amount{get{return amount;}set{amount=Math.Max(0,Math.Min(400,value));}}
 // Usual distance between two of the same kind where it grows thick.
 public int Gap{get{return gap;}set{gap=Math.Max(8,Math.Min(4096,value));}}
 // Free radius around the base. Nothing else starts inside it.
 public int Keep{get{return keep;}set{keep=Math.Max(0,Math.Min(1024,value));}}
 // Drawn size, compared with the object.
 [DefaultValue(100)] public int Size{get{return size;}set{size=Math.Max(10,Math.Min(400,value));}}
 // Contents that prefer the outside of the woods, like young trees.
 public List<string> Outer=new List<string>();
 public bool ShouldSerializeOuter(){return Outer.Count>0;}
 internal BrushPart Copy(){var q=(BrushPart)MemberwiseClone();q.Outer=Outer.ToList();return q;}
}
public sealed partial class SceneBrush {
 // Natural brushes reveal a pattern that is always the same for each place, so painting twice never piles up.
 [Browsable(false),DefaultValue(false)] public bool Natural{get;set;}
 int fill=100;
 [Browsable(false),DefaultValue(100)] public int Fill{get{return fill;}set{fill=Math.Max(10,Math.Min(400,value));}}
 // Changes where everything grows. Zero is the first pattern.
 [Browsable(false),DefaultValue(0)] public int Seed{get;set;}
 // A new seed for every stroke.
 [Browsable(false),DefaultValue(false)] public bool RandomSeed{get;set;}
 // The autotile object it grows on. Empty grows anywhere.
 [Browsable(false),DefaultValue("")] public string GroundId="";
 [Browsable(false)] public List<BrushPart> Parts=new List<BrushPart>();
 public bool ShouldSerializeParts(){return Parts.Count>0;}
 // Contents turned off in this brush: "object/content".
 [Browsable(false)] public List<string> Off=new List<string>();
 public bool ShouldSerializeOff(){return Off.Count>0;}
 internal static string Key(BrushVariant v){return v.PrefabId+"/"+v.ObjectSpriteId;}
 internal bool IsOff(BrushVariant v){return Off.Contains(Key(v));}
 internal bool Uses(string id){return OwnerId!=id&&Parts.Any(q=>q.ObjectId==id);}
 internal string PartObject(BrushPart part){return part.ObjectId==""?OwnerId:part.ObjectId;}
 internal List<BrushPart> LiveParts(){
  if(Parts.Count>0)return Parts;
  var style=Variants.FirstOrDefault();return new List<BrushPart>{new BrushPart{Gap=Math.Max(8,Spacing),Keep=style==null?12:style.OccupancyRadius,Habit=BrushHabit.Woods}};
 }
}
public partial class Project {
 readonly HashSet<string> syncing=new HashSet<string>();
 // Brushes that mix this object with others follow its changes.
 void SyncMixes(Prefab model){
  if(!syncing.Add(model.Id))return;
  try{foreach(var brush in SceneBrushes.Where(b=>b.Uses(model.Id)).ToArray()){var owner=Prefabs.Find(m=>m.Id==brush.OwnerId);if(owner!=null)SyncObjectBrush(owner);}}
  finally{syncing.Remove(model.Id);}
 }
 internal void DropFromMixes(string id){
  foreach(var brush in SceneBrushes.Where(b=>b.Uses(id)).ToArray()){
   brush.Parts.RemoveAll(q=>q.ObjectId==id);brush.Variants.RemoveAll(v=>v.PrefabId==id);brush.Off.RemoveAll(k=>k.StartsWith(id+"/",StringComparison.Ordinal));
  }
 }
}

// The pattern. Every part has a loose grid of possible places; noise decides which ones are used.
internal static class NatureField {
 internal struct Spot{internal bool Used;internal Point At;internal double X,Y,Luck,Core;internal uint Rank;}
 static uint Mix(int a,int b,int c){
  unchecked{uint h=(uint)a*0x9E3779B1u^(uint)b*0x85EBCA77u^(uint)c*0xC2B2AE3Du;h^=h>>15;h*=0x2C1B3C6Du;h^=h>>12;h*=0x297A2D39u;h^=h>>15;return h;}
 }
 static double Unit(int a,int b,int c){return Mix(a,b,c)/4294967296.0;}
 static double Value(double x,double y,int seed){
  int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y);double fx=x-ix,fy=y-iy;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
  double a=Unit(ix,iy,seed),b=Unit(ix+1,iy,seed),c=Unit(ix,iy+1,seed),d=Unit(ix+1,iy+1,seed);
  return (a+(b-a)*fx)*(1-fy)+(c+(d-c)*fx)*fy;
 }
 static double Noise(double x,double y,int seed){return Value(x,y,seed)*.68+Value(x*2.3+17,y*2.3-9,seed+101)*.32;}
 static double Step(double a,double b,double t){t=Math.Max(0,Math.Min(1,(t-a)/(b-a)));return t*t*(3-2*t);}
 internal static int Seed(string id){unchecked{int h=17;foreach(char c in id??"")h=h*31+c;return h;}}
 internal static double Pitch(BrushPart part,int fill){return Math.Max(8,part.Gap/Math.Sqrt(Math.Max(1,part.Amount*fill)/10000.0));}
 // 0 in a clearing, about .5 at the edge and 1 deep in the woods.
 internal static double Woods(double x,double y,int salt=0){return Step(.34,.68,Noise(x/448,y/448,4021^salt));}
 internal static int Salt(int seed){return seed==0?0:(int)(Mix(seed,7,11)&0x3FFFFFFF)|1;}
 internal static double Chance(BrushHabit habit,int seed,double x,double y,double woods){
  if(habit==BrushHabit.Woods)return .015+.95*Step(.42,.8,woods);
  if(habit==BrushHabit.Clusters)return .97*Step(.66,.72,Noise(x/176,y/176,seed^991));
  double own=Step(.36,.6,Noise(x/192,y/192,seed^7177));
  if(habit==BrushHabit.Edge)return .03+.95*Step(.3,.52,Noise(x/192,y/192,seed^7177))*Step(.05,.4,woods)*(1-.65*Step(.6,.95,woods));
  return .05+.9*own;
 }
 internal static IEnumerable<Spot> Around(BrushPart part,string id,int fill,Rectangle box,int salt=0,Dictionary<long,Spot> known=null){
  if(part.Amount<=0)yield break;
  // Soft things may touch, so they get a looser grid.
  double s=Pitch(part,fill),loose=part.Keep<12?.95:.5;int seed=Seed(id)^salt;
  int y0=(int)Math.Floor(box.Top/s)-1,y1=(int)Math.Floor(box.Bottom/s)+1;
  int x0=(int)Math.Floor(box.Left/s)-1,x1=(int)Math.Floor(box.Right/s)+1;
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
   // The brush asks about the same places again and again.
   Spot ready;long key=((long)x<<32)|(uint)y;
   if(known!=null&&known.TryGetValue(key,out ready)){if(ready.Used&&ready.X>=box.Left&&ready.X<=box.Right&&ready.Y>=box.Top&&ready.Y<=box.Bottom)yield return ready;continue;}
   double px=(x+.5+((y&1)==0?0:.5)+(Unit(x,y,seed)-.5)*loose)*s,py=(y+.5+(Unit(x,y,seed+1)-.5)*loose)*s;
   bool here=px>=box.Left&&px<=box.Right&&py>=box.Top&&py<=box.Bottom;if(!here&&known==null)continue;
   double woods=Woods(px,py,salt);if(Unit(x,y,seed+2)>=Chance(part.Habit,seed,px,py,woods)){if(known!=null)known[key]=new Spot();continue;}
   var spot=new Spot{Used=true,X=px,Y=py,At=new Point((int)Math.Round(px),(int)Math.Round(py)),Luck=Unit(x,y,seed+3),Core=woods,Rank=Mix(x,y,seed+4)};
   if(known!=null)known[key]=spot;if(here)yield return spot;
  }
 }
 // Grown trees stay inside and young ones outside.
 internal static BrushVariant Pick(BrushPart part,IList<BrushVariant> list,Spot spot){
  double inside=Step(.55,.95,spot.Core);
  Func<BrushVariant,double> weight=v=>Math.Max(0,v.Weight)*(part.Outer.Count==0?1:part.Outer.Contains(v.ObjectSpriteId)?3-2.9*inside:.12+.88*inside);
  double total=list.Sum(weight);if(total<=0)return null;
  double luck=spot.Luck*total;foreach(var v in list){luck-=weight(v);if(luck<0)return v;}
  return list.Last(v=>v.Weight>0);
 }
}
