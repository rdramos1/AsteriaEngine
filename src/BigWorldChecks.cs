using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

partial class Studio {
 // How many pixels differ, and by how much at most.
 static Point PictureGap(Bitmap a,Bitmap b){
  int count=0,worst=0;
  for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++){var p=a.GetPixel(x,y);var q=b.GetPixel(x,y);int d=Math.Max(Math.Abs(p.R-q.R),Math.Max(Math.Abs(p.G-q.G),Math.Abs(p.B-q.B)));if(d>0){count++;worst=Math.Max(worst,d);}}
  return new Point(count,worst);
 }
 static double AreaGap(Bitmap a,Bitmap b){
  const int n=24;double sum=0;int count=0;
  for(int y=0;y+n<=a.Height;y+=n)for(int x=0;x+n<=a.Width;x+=n){int r=0,g=0,l=0;for(int j=0;j<n;j++)for(int i=0;i<n;i++){var p=a.GetPixel(x+i,y+j);var q=b.GetPixel(x+i,y+j);r+=p.R-q.R;g+=p.G-q.G;l+=p.B-q.B;}sum+=(Math.Abs(r)+Math.Abs(g)+Math.Abs(l))/(3.0*n*n);count++;}
  return sum/count;
 }
 Bitmap WorldPicture(bool blocks){
  drawing.BlocksEnabled=blocks;var image=new Bitmap(view.Width,view.Height);using(var g=Graphics.FromImage(image))DrawWorld(g);drawing.BlocksEnabled=true;return image;
 }
 Project CrowdedWorld(int count){
  var project=Project.ClassicFixture();var place=project.Scenes[0];place.InfiniteWorld=true;place.Items.Clear();
  var art=project.Assets.FindIndex(a=>!a.Audio);string id=project.Assets[art].ResourceId;
  var model=new Item{Name="Bush",Art=art,Width=30,Height=22,ComponentsOnly=true,Layer=3};
  foreach(var name in new[]{"A","B"}){
   var clip=new SpriteClip{Name=name};for(int i=0;i<4;i++)clip.Frames.Add(new SpriteFrame{AssetId=id,Column=i,Columns=4,Rows=1});model.Clips.Add(clip);
   model.Sprites.Add(new ObjectSprite{Name=name,Animation=name,Frame=new SpriteFrame{AssetId=id,Column=1,Columns=4,Rows=1}});
  }
  model.DefaultClip="A";var prefab=new Prefab{Name="Bush"};prefab.Update(model);project.Prefabs.Add(prefab);
  var random=new Random(5);
  for(int i=0;i<count;i++){var o=prefab.Blueprint.NewInstance();o.PrefabId=prefab.Id;o.X=random.Next(-900,1700);o.Y=random.Next(-700,1300);o.Layer=2+i%3;o.DefaultClip=i%2==0?"A":"B";o.Rotation=i%9==0?35:0;o.Opacity=i%7==0?60:100;place.Items.Add(o);}
  var map=new TilePlane{Name="Ground",Number=1,Size=32};for(int y=-20;y<40;y++)for(int x=-28;x<52;x++)if((x*7+y*3)%11!=0)map.Set(x,y,new TileCell{Image=id,Column=(x&3),Row=0,Columns=4,Rows=2,Turns=(x+y)&3});
  place.Maps.Add(map);place.SetYSorting(3,true);return project;
 }
 void VerifyBigWorld(string dir){
  // Every stored field counts as a change.
  SetProject(CrowdedWorld(900),null);var source=scene.Items[0];
  Expect(scene.Items.All(o=>Twin<Item>.Same(o,o.Copy())),"A copy is equal to its original");
  var missed=new List<string>();int tried=0;
  foreach(var member in typeof(Item).GetMembers(BindingFlags.Instance|BindingFlags.Public).Where(m=>!m.IsDefined(typeof(System.Xml.Serialization.XmlIgnoreAttribute),true))){
   var f=member as FieldInfo;var q=member as PropertyInfo;if(f==null&&(q==null||!q.CanWrite||q.GetIndexParameters().Length>0))continue;
   var type=f!=null?f.FieldType:q.PropertyType;var copy=source.Copy();object now=f!=null?f.GetValue(copy):q.GetValue(copy,null),next;
   if(type==typeof(string))next=now+"x";else if(type==typeof(int))next=(int)now+1;else if(type==typeof(float))next=(float)now+.25f;else if(type==typeof(bool))next=!(bool)now;else if(type.IsEnum)next=Enum.GetValues(type).Cast<object>().First(v=>!v.Equals(now));else continue;
   if(f!=null)f.SetValue(copy,next);else q.SetValue(copy,next,null);tried++;if(Twin<Item>.Same(source,copy))missed.Add(member.Name);
  }
  var deep=source.Copy();deep.Clips[1].Frames[2].Duration=77;var deep2=source.Copy();deep2.Body.Mass=7;var deep3=source.Copy();deep3.Components.Add(new Link{Id="x"});
  Expect(tried>25&&missed.Count==0&&!Twin<Item>.Same(source,deep)&&!Twin<Item>.Same(source,deep2)&&!Twin<Item>.Same(source,deep3),"Undo notices every field of an object • "+tried+" • "+String.Join(", ",missed));

  // Steps share what did not change.
  var parent=scene.Items[10];scene.Items[11].SetParent(parent);Changed();var plain=history.Current;var cells=scene.Maps[0].Cells;string text=XmlOf(p);
  scene.Items[5].X+=9;Changed();cells[3].Column=(cells[3].Column+1)%4;scene.Items.RemoveAt(40);Changed();string later=XmlOf(p);
  Expect(history.Current.Weight<600000&&history.Current!=plain,"A small change costs little • "+history.Current.Weight);
  Jump(-2);string back=XmlOf(p);Jump(2);string again=XmlOf(p);
  Expect(back==text&&again==later&&scene.Items[11].Parent==scene.Items[10],"Undo and redo bring back exactly the same project");
  int steps=history.Count;Changed();Expect(history.Count==steps,"Nothing changed, no new step");
  SaveRecovery();recovery.Join();var draft=Project.Load(recovery.Recent);Expect(recovery.LastError==null&&XmlOf(draft)==later,"Recovery copy is complete");draft.Release();

  // Blocks show the same picture.
  foreach(float zoom in new[]{.13f,.25f,.37f,.5f,1f,1.5f,2f}){
   // Whole pixels on screen, so both ways round the same.
   editorZoom=EditorScale(zoom);var half=Viewport();pan=new PointF(-W/2f+(half.HalfX+(int)(311*zoom)-(int)half.HalfX)/half.K,-H/2f+(half.HalfY+(int)(140*zoom)-(int)half.HalfY)/half.K);Dimensions();
   using(var a=WorldPicture(false))using(var b=WorldPicture(true)){var gap=PictureGap(a,b);int all=a.Width*a.Height;Evidence("Blocks • zoom "+zoom+" • different pixels "+gap.X+" of "+all+" • at most "+gap.Y);
    // Far away the new view averages the pixels, so whole areas are compared instead of single dots.
    if(zoom>1)Expect(gap.X<all*.1,"Blocks show the same picture • "+zoom+" • "+gap.X+" of "+all);else{double far=AreaGap(a,b);Expect(far<9,"The far view has the same colors in the same places • "+zoom+" • "+far.ToString("0.0"));}}
   var front=scene.Items.First(o=>Math.Abs(o.X-311)<40/zoom&&Math.Abs(o.Y-140)<40/zoom&&o.Opacity==100);int was=front.Layer;front.Layer=9;
   using(var b=WorldPicture(true)){
    drawing.BlocksDrawn=0;using(var c=WorldPicture(true))Expect(drawing.BlocksDrawn==0&&PictureGap(b,c).X==0,"Nothing is drawn again when nothing changed • "+zoom);
    var moved=front;moved.X+=(int)(24/zoom);
    using(var c=WorldPicture(true)){
     Expect(PictureGap(b,c).X>0,"A moved object is drawn again • "+zoom);int redone=drawing.BlocksDrawn;
     drawing.ClearBlocks();drawing.ClearFar();using(var d=WorldPicture(true))Expect(PictureGap(c,d).X==0&&redone<=4,"Partial drawing equals a complete one • "+zoom+" • "+redone);
    }
    moved.X-=(int)(24/zoom);moved.Layer=was;
   }
  }
  editorZoom=EditorScale(.25f);Dimensions();
  Action<string,Action> seen=(name,act)=>{using(var a=WorldPicture(true)){act();drawing.Doubt=true;using(var b=WorldPicture(true)){drawing.ClearBlocks();drawing.ClearFar();using(var c=WorldPicture(true))Expect(PictureGap(a,b).X>0&&PictureGap(b,c).X==0,"View follows the change • "+name);}}};
  seen("tile",()=>scene.Maps[0].Set(9,4,null));seen("layer hidden",()=>scene.Layers.Add(new Layer2D{Number=2,Visible=false}));seen("size",()=>{foreach(var o in scene.Items)o.Width+=6;});seen("content",()=>{foreach(var o in scene.Items)o.DefaultClip="B";foreach(var o in scene.Items)o.Clips[1].Frames[0].Column=3;});
  seen("picture",()=>{var a=p.Assets[scene.Items[0].Art];var bmp=new Bitmap(a.Image.Width,a.Image.Height);using(var g=Graphics.FromImage(bmp))g.Clear(Color.Orange);using(var m=new MemoryStream()){bmp.Save(m,ImageFormat.Png);p.Reload(a,m.ToArray());}drawing.ClearPreviews();});

  // A whole map in view, at the farthest zoom.
  var huge=CrowdedWorld(900);var wide=huge.Scenes[0].Maps[0];string paint=wide.Cells[0].Image;for(int y=-160;y<200;y++)for(int x=-160;x<300;x++)wide.Set(x,y,new TileCell{Image=paint,Column=x&3,Columns=4,Rows=2});
  var bush=huge.Prefabs.First(m=>m.Name=="Bush");var dice=new Random(9);for(int i=0;i<40000;i++){var o=bush.Blueprint.NewInstance();o.PrefabId=bush.Id;o.X=dice.Next(-5000,9500);o.Y=dice.Next(-5000,6300);huge.Scenes[0].Items.Add(o);}
  SetProject(huge,null);editorZoom=EditorScale(0);pan=new PointF(2000-W/2f,600-H/2f);Dimensions();var clock=System.Diagnostics.Stopwatch.StartNew();
  using(WorldPicture(true)){}long opening=clock.ElapsedMilliseconds;clock.Restart();for(int i=0;i<10;i++)using(WorldPicture(true)){}long still=clock.ElapsedMilliseconds/10;
  clock.Restart();for(int i=0;i<10;i++){pan.X+=300;using(WorldPicture(true)){}}long sliding=clock.ElapsedMilliseconds/10;clock.Restart();for(int i=0;i<10;i++){scene.Items[5].X+=200;using(WorldPicture(true)){}}long moving=clock.ElapsedMilliseconds/10;
  Expect(still<100&&sliding<100&&moving<200,"40,900 objects and "+wide.Cells.Count+" tiles at "+Zoom.ToString("0.000")+" • first "+opening+" ms • still "+still+" ms • sliding "+sliding+" ms • moving one "+moving+" ms");

  // Scripts can ask about the ground anywhere, also far from the loaded part.
  var asker=new Source{Name="Asker.cs",Text="using Asteria;public class Asker:Behaviour{public override void Start(){var t=TileAt(9000,6000);AddScore((t!=null&&TileAt(9000,60000)==null?1:0)+(SolidAt(-5000,-5000)&&!SolidAt(9000,6000)?10:0)+(TileName(-5000,-5000)==\"Bush\"&&TileName(9000,6000)==\"\"?100:0));t.Solid=true;AddScore(SolidAt(9000,6000)?0:1000);}}"};
  p.Sources.Add(asker);scene.Items[0].Components.Add(new Link{Id=asker.Id});scene.Maps[0].Set(-157,-157,new TileCell{Image=paint,Columns=4,Rows=2,Solid=true,Template=p.Prefabs.First(m=>m.Name=="Bush").Id});
  EnterScene(scene);int answers=score;StopScripts();chunks=null;run=null;running=pending=null;scene.Items[0].Components.Clear();p.Sources.Remove(asker);Expect(answers==1111,"Scripts read tiles outside the loaded regions • "+answers);

  // Many at the same time.
  SetGroup(scene.Items.Where(Selectable).Take(20000).ToArray());var held=groupItems[0];int from=held.X,steps2=history.Count;clock.Restart();GroupHit(held,new Point(held.X,held.Y),false);
  for(int i=1;i<=5;i++){DragGroup(new Point(from+i*200,held.Y));using(var shot=new Bitmap(view.Width,view.Height))using(var g=Graphics.FromImage(shot))Draw(g);}long carrying=clock.ElapsedMilliseconds/5;clock.Restart();EndDrag();long dropping=clock.ElapsedMilliseconds;
  using(var c=WorldPicture(true)){drawing.ClearFar();using(var d=WorldPicture(true))Expect(PictureGap(c,d).X==0,"20,000 dragged objects are drawn like a complete drawing");}
  clock.Restart();Jump(-1);long undoing=clock.ElapsedMilliseconds;using(var c=WorldPicture(true)){drawing.ClearFar();using(var d=WorldPicture(true))Expect(PictureGap(c,d).X==0,"Undo is drawn like a complete drawing");}
  Expect(history.Count==steps2+1&&scene.Items.First(o=>o.Id==held.Id).X==from&&this.objects.Items.Count==scene.Items.Count&&carrying<400&&dropping<900&&undoing<900,"Dragging 20,000 • each move "+carrying+" ms • release "+dropping+" ms • undo "+undoing+" ms");
  this.objects.SelectedIndex=30000;Expect(pick==this.objects.Items[30000]&&this.objects.TopIndex>29000&&this.objects.IndexFromPoint(new Point(40,5))==this.objects.TopIndex,"The list shows any row of a big scene");SelectItem(null);

  // Painted copies share the files of their animations.
  var big=CrowdedWorld(400);big.Scenes[0].Items[3].Clips[0].Frames[0].Duration=333;string root=Path.Combine(dir,"Shared"),file=Path.Combine(root,"Shared.ely");
  FolderProject.Create(file,big);int shared=Directory.GetFiles(Path.Combine(root,"Settings","Shared")).Length;
  Project loaded;var storage=FolderProject.Open(file,out loaded);
  // Tiles come back sorted by region, so objects and tiles are compared on their own.
  Func<Project,string> objects=q=>XmlOf(new Project{Assets=new List<Asset>(),Prefabs=q.Prefabs,Scenes=new List<Scene>{new Scene{SceneId="1",Items=q.Scenes[0].Items}}}),tiles=q=>String.Join(" ",q.Scenes[0].Maps[0].Cells.OrderBy(c=>c.Y).ThenBy(c=>c.X).Select(c=>c.X+","+c.Y+","+c.Column+","+c.Turns+","+c.Image));
  string one=objects(big),two=objects(loaded);int apart=Enumerable.Range(0,Math.Min(one.Length,two.Length)).FirstOrDefault(i=>one[i]!=two[i]);if(one!=two)Evidence("Apart • "+one.Substring(Math.Max(0,apart-80),160)+" /// "+two.Substring(Math.Max(0,apart-80),160));
  Expect(shared==2&&one==two&&tiles(big)==tiles(loaded),"400 animated objects, 2 shared files, same project • "+shared);
  Expect(!ReferenceEquals(loaded.Scenes[0].Items[0].Clips,loaded.Scenes[0].Items[2].Clips),"Loaded objects do not share lists");
  loaded.Scenes[0].Items[0].Clips[0].Frames[0].Duration=444;storage.Save(loaded);Project third;FolderProject.Open(file,out third);
  Expect(third.Scenes[0].Items[0].Clips[0].Frames[0].Duration==444&&third.Scenes[0].Items[2].Clips[0].Frames[0].Duration==100,"Changing one object does not touch the others");third.Release();

  // The disk is watched away from the window.
  Func<bool> look=()=>{for(int i=0;i<400;i++){if(storage.Glance())return true;Thread.Sleep(10);}return false;};
  Expect(look(),"First look");storage.Settled();Thread.Sleep(1300);storage.Glance();Thread.Sleep(300);Expect(!storage.Glance(),"Quiet while nothing changes");
  var picture=Directory.GetFiles(Path.Combine(root,"Assets"),"*.png",SearchOption.AllDirectories)[0];File.Copy(picture,Path.Combine(root,"Assets","New one.png"));Expect(look(),"New file is noticed");storage.Settled();
  File.SetLastWriteTimeUtc(Path.Combine(root,"Settings","Project.xml"),DateTime.UtcNow.AddMinutes(3));Expect(look(),"Changed settings are noticed");
  loaded.Release();big.Release();SetProject(Project.ClassicFixture(),null);
 }
 static string XmlOf(Project project){using(var m=new MemoryStream()){Project.Codec.Serialize(m,project);return System.Text.Encoding.UTF8.GetString(m.ToArray());}}
}
