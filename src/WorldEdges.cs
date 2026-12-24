using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// Many scripts keep the character between 0 and SceneWidth. In an endless world that is an invisible wall.
// The compiled copy uses the real edges of the world. The stored source is never edited.
internal static class WorldEdges {
 static readonly Regex quiet=new Regex(@"//[^\n]*|/\*[\s\S]*?\*/|@""(?:[^""]|"""")*""|""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])*'"),call=new Regex(@"\bMath\s*\.\s*(Max|Min)\s*\("),size=new Regex(@"\bScene(Width|Height)\b"),number=new Regex(@"^\s*[0-9]+(?:\.[0-9]+)?[fFdD]?\s*$");
 static readonly Regex past=new Regex(@"\bif\s*\(\s*([\w.]+)\s*>=?\s*((?:\w+\s*\.\s*)*Scene(Width|Height))\s*\)\s*(\{?)\s*\1\s*=\s*((?:\w+\s*\.\s*)*Scene(?:Width|Height))\s*;");
 sealed class Part{internal int Start,End;}
 // Comments and texts become spaces, so positions stay the same.
 static string Mask(string source){return quiet.Replace(source,m=>new string(m.Value.Select(c=>c=='\n'||c=='\r'?c:' ').ToArray()));}
 static List<Part> Arguments(string text,int open){
  var list=new List<Part>();int depth=0,from=open+1;
  for(int i=open;i<text.Length;i++){
   char c=text[i];if(c=='('||c=='['||c=='{')depth++;
   else if(c==')'||c==']'||c=='}'){if(--depth==0){list.Add(new Part{Start=from,End=i});return list;}}
   else if(c==','&&depth==1){list.Add(new Part{Start=from,End=i});from=i+1;}
   else if(c==';'&&depth==1)return null;
  }
  return null;
 }
 static string Cut(string text,Part p){return text.Substring(p.Start,p.End-p.Start);}
 internal static string Open(string source){
  if(!size.IsMatch(source))return source;
  var text=Mask(source);if(Regex.IsMatch(text,@"\b(?:int|float|double|var|const)\s+Scene(?:Width|Height)\b"))return source;
  var edits=new SortedDictionary<int,Tuple<int,string>>();
  // The size used as a limit becomes the far edge.
  Func<int,int,string> far=(start,end)=>{var m=size.Match(text.Substring(start,end-start));if(!m.Success)return null;edits[start+m.Index]=Tuple.Create(m.Length,m.Groups[1].Value=="Width"?"WorldRight":"WorldBottom");return m.Groups[1].Value=="Width"?"WorldLeft":"WorldTop";};
  foreach(Match outer in call.Matches(text)){
   var a=Arguments(text,outer.Index+outer.Length-1);if(a==null||a.Count!=2)continue;
   for(int side=0;side<2;side++){
    var body=a[1-side];var inner=call.Match(text,body.Start,body.End-body.Start);
    if(!inner.Success||inner.Groups[1].Value==outer.Groups[1].Value||text.Substring(body.Start,inner.Index-body.Start).Trim()!="")continue;
    var b=Arguments(text,inner.Index+inner.Length-1);if(b==null||b.Count!=2||text.Substring(b[1].End+1,body.End-b[1].End-1).Trim()!="")continue;
    bool max=outer.Groups[1].Value=="Max";
    // Max(low, Min(high, value)) or Min(high, Max(low, value)), with the arguments in any order.
    Part low=max?a[side]:b.FirstOrDefault(q=>number.IsMatch(Cut(text,q))),high=max?b.FirstOrDefault(q=>size.IsMatch(Cut(text,q))):a[side];
    if(low==null||high==null||!number.IsMatch(Cut(text,low))||!size.IsMatch(Cut(text,high))||max&&b.Count(q=>size.IsMatch(Cut(text,q)))!=1)continue;
    if(Regex.IsMatch(Cut(text,high),@"\?|\bScene(?:Width|Height)\s*[*/%]|[*/%-]\s*(?:\w+\s*\.\s*)*Scene(?:Width|Height)"))continue;
    int at=low.Start+Cut(text,low).TakeWhile(Char.IsWhiteSpace).Count();
    string near=far(high.Start,high.End);edits[at]=Tuple.Create(0,near+"+");break;
   }
  }
  // if (x > SceneWidth) x = SceneWidth; together with if (x < 0) x = 0;
  foreach(Match m in past.Matches(text)){
   var before=new Regex(@"\bif\s*\(\s*"+Regex.Escape(m.Groups[1].Value)+@"\s*<=?\s*(0(?:\.0)?[fF]?)\s*\)\s*\{?\s*"+Regex.Escape(m.Groups[1].Value)+@"\s*=\s*(0(?:\.0)?[fF]?)\s*;");
   var low=before.Matches(text);if(low.Count!=1)continue;
   string near=far(m.Groups[2].Index,m.Groups[2].Index+m.Groups[2].Length);far(m.Groups[5].Index,m.Groups[5].Index+m.Groups[5].Length);
   foreach(int g in new[]{1,2})edits[low[0].Groups[g].Index]=Tuple.Create(low[0].Groups[g].Length,near);
  }
  var result=new StringBuilder(source);foreach(var e in edits.Reverse()){result.Remove(e.Key,e.Value.Item1);result.Insert(e.Key,e.Value.Item2);}
  return result.ToString();
 }
 // Still looks at the scene size and never asks whether the world ends.
 internal static bool Suspicious(string source){var text=Mask(Open(source));return size.IsMatch(text)&&!Regex.IsMatch(text,@"\bInfiniteWorld\b");}
}

partial class Studio {
 void WarnAboutEdges(Scene target){
  if(!target.InfiniteWorld||bundle!=null)return;
  foreach(var id in ScriptScope(target).SelectMany(o=>o.Components).Where(c=>!c.Disabled).Select(c=>c.Id).Distinct()){
   var source=Lookup(id);if(source==null||!WorldEdges.Suspicious(source.Text))continue;
   Message(source.Name+BF(" uses SceneWidth or SceneHeight. In an infinite world use WorldLeft, WorldRight, WorldTop and WorldBottom for the edges."," usa SceneWidth ou SceneHeight. No mundo infinito, use WorldLeft, WorldRight, WorldTop e WorldBottom como bordas."));
  }
 }
 void VerifyWorldEdges(){
  string head="using System;\nusing Asteria;\npublic class Walk:Behaviour{\n float x,y;\n public override void Start(){x=Self.X;y=Self.Y;}\n public override void Update(float dt){\n  x+=Go(\"Right\")*4000*dt;y+=Go(\"Down\")*4000*dt;\n",tail="\n  Self.X=(int)Math.Round(x);Self.Y=(int)Math.Round(y);\n }\n float Go(string way){return Self.Name.StartsWith(\"Back\")?-1:1;}\n}";
  var kinds=new Dictionary<string,string>{
   {"nested limits","  x = Math.Max(0, Math.Min(\n   SceneWidth, x + 0 * dt\n  ));\n  y = Math.Max(0, Math.Min(SceneHeight, y));"},
   {"other order","  x=Math.Min(SceneWidth,Math.Max(0f,x));y=Math.Min(Math.Max(y,0),this.SceneHeight);"},
   {"limits with a margin","  x=Math.Max(16,Math.Min(SceneWidth-16,x));y=Math.Max(16f,Math.Min(y,SceneHeight-Self.Height/2));"},
   {"separate conditions","  if(x<0)x=0;if (x > SceneWidth) x = SceneWidth;\n  if (y < 0) { y = 0; }\n  if (y > SceneHeight) { y = SceneHeight; }"}};
  foreach(var kind in kinds){
   string source=head+kind.Value+tail;
   Expect(!WorldEdges.Suspicious(source)&&WorldEdges.Open(source).Split('\n').Length==source.Split('\n').Length,"Scene limits are recognized • "+kind.Key);
   foreach(bool endless in new[]{true,false})foreach(string name in new[]{"Ahead","Back"}){
    var project=Project.ClassicFixture();var place=project.Scenes[0];place.InfiniteWorld=endless;place.Width=900;place.Height=700;
    var script=new Source{Name="Walk.cs",Text=source};project.Sources.Clear();project.Sources.Add(script);
    foreach(var o in place.Items)o.Components.Clear();var hero=place.Items[0];hero.Name=name;hero.X=450;hero.Y=350;hero.Collidable=false;hero.Components.Add(new Link{Id=script.Id});place.Camera.TargetId=hero.Id;place.Camera.FollowPlayer=true;
    SetProject(project,null);EnterScene(scene);for(int i=0;i<60;i++)Motion(.05f);
    var end=run.First(o=>o.Id==hero.Id);bool ok=endless?(name=="Ahead"?end.X>12000&&end.Y>12000:end.X<-11000&&end.Y<-11000):end.X>=0&&end.Y>=0&&end.X<=900&&end.Y<=700;
    bool follow=!endless||Math.Abs(gameCamera.X-end.X)<2&&Math.Abs(gameCamera.Y-end.Y)<2;string where=end.X+", "+end.Y;
    StopScripts();StopAudio();ClearControls();run=null;running=null;
    Expect(ok&&follow,(endless?"Endless world has no wall":"Fixed scene keeps its wall")+" • "+kind.Key+" • "+name+" • "+where);
   }
   Expect(p.Sources[0].Text==source,"Stored script stays as written • "+kind.Key);
  }
  string other="int half=SceneWidth/2; // Math.Max(0,Math.Min(SceneWidth,x))\nstring s=\"Math.Max(0,Math.Min(SceneWidth,1))\";x=Math.Max(0,Math.Min(100,x));";
  Expect(WorldEdges.Open(other)==other&&WorldEdges.Suspicious(other),"Other uses of the scene size are not changed");
  SetProject(Project.ClassicFixture(),null);
 }
}
