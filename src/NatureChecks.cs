using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 string NatureState(){return String.Join("|",scene.Items.Where(i=>i.PaintedBy!="").Select(i=>i.PrefabId+i.ObjectSpriteId+i.X+","+i.Y).OrderBy(x=>x,StringComparer.Ordinal));}
 // Drags like the mouse does. A bigger step is a faster hand.
 void NatureDrag(MouseButtons button,int step,params Point[] path){
  Func<Point,MouseEventArgs> at=q=>{var s=ScreenPoint(q);return new MouseEventArgs(button,1,s.X,s.Y,0);};
  Down(view,at(path[0]));
  for(int i=1;i<path.Length;i++){
   double x=path[i].X-path[i-1].X,y=path[i].Y-path[i-1].Y,d=Math.Sqrt(x*x+y*y);
   for(double t=step;step>0&&t<d;t+=step)MoveObject(view,at(new Point(path[i-1].X+(int)Math.Round(x*t/d),path[i-1].Y+(int)Math.Round(y*t/d))));
   MoveObject(view,at(path[i]));
  }
  EndDrag();
 }
 void VerifyNature(string dir){
  SetProject(Project.ClassicFixture(),null);
  try{
   scene.Items.Clear();scene.Maps.Clear();scene.Width=1920;scene.Height=1280;
   Func<string,int,Prefab> make=(name,n)=>{
    var m=new Prefab{Id=(name+"0123456789abcdef0123456789abcdef").Substring(0,32),Name=name,InObjects=true};var o=new Item{Name=name,Art=1,Width=32,Height=32,ComponentsOnly=true};
    for(int i=0;i<n;i++)o.Sprites.Add(new ObjectSprite{Name=name+" "+(i+1),Frame=new SpriteFrame{AssetId=p.Assets[1+i%3].ResourceId}});
    o.ObjectSpriteId=o.Sprites[0].Id;m.Update(o);p.Prefabs.Add(m);return m;
   };
   var tree=make("Pine",3);var rock=make("Rock",1);var grass=make("Grass",2);var wild=make("Wild",1);
   var ground=make("Land",1);ground.AutoTile=new AutoTile{ImageId=p.Assets[1].ResourceId,CellSize=32};var road=make("Road",1);road.AutoTile=new AutoTile{ImageId=p.Assets[2].ResourceId,CellSize=32};var ramp=make("Ramp",1);
   var plane=new TilePlane{Number=0,Size=32,Name="Land"};var way=new TilePlane{Number=1,Size=32,Name="Road"};
   Func<Prefab,int,TileCell> cell=(m,part)=>new TileCell{Image=p.Assets[1].ResourceId,Template=m.Id,Part=part};
   // Water is where there is no ground. The right side has a high ground with its cliff.
   for(int y=0;y<40;y++)for(int x=0;x<60;x++){if(x>=10&&x<16&&y>=10&&y<16)continue;plane.Set(x,y,cell(ground,x>=44&&x<54&&y>=8&&y<24?HighGround.Top:x>=44&&x<54&&y==24?HighGround.Cliff:0));if(y>=28&&y<31)way.Set(x,y,cell(road,0));}
   scene.Maps.Add(plane);scene.Maps.Add(way);
   p.SceneBrushes.Add(new SceneBrush{OwnerId=ramp.Id,Name="Ramp",Layer=2,Snap=true,CellSize=32,Variants={new BrushVariant()}});p.SyncObjectBrush(ramp);
   scene.Items.Add(new Item{Name="Ramp",Art=1,X=800,Y=600,Width=128,Height=128,Layer=2,PrefabId=ramp.Id,PaintedBy=p.ObjectBrush(ramp).Id});
   var b=new SceneBrush{OwnerId=wild.Id,Name="Wild",Layer=3,Area=true,Tool=1,Radius=160,Natural=true,GroundId=ground.Id,Variants={new BrushVariant{Pivot=BrushPivot.BottomCenter}}};
   b.Parts.Add(new BrushPart{ObjectId=tree.Id,Gap=64,Keep=16,Habit=BrushHabit.Woods,Outer={tree.Blueprint.Sprites[2].Id}});b.Parts.Add(new BrushPart{ObjectId=rock.Id,Gap=64,Keep=16,Habit=BrushHabit.Clusters});b.Parts.Add(new BrushPart{ObjectId=grass.Id,Gap=40,Keep=5});
   p.SceneBrushes.Add(b);p.SyncObjectBrush(wild);
   Expect(b.Variants.Count==6&&b.Variants.Select(v=>v.PrefabId).Distinct().Count()==3,"Natural brush mixes contents of several objects");
   var path=new[]{new Point(100,150),new Point(1800,150),new Point(1800,420),new Point(100,420),new Point(100,690),new Point(1800,690),new Point(1800,960),new Point(100,960),new Point(100,1180),new Point(1800,1180)};
   Changed();ArmObject(wild);int steps=history.Count;NatureDrag(MouseButtons.Left,0,path);string fast=NatureState();var grown=scene.Items.Where(i=>i.PaintedBy==b.Id).ToArray();
   Expect(grown.Length>200&&history.Count==steps+1&&grown.Select(i=>i.PrefabId).Distinct().Count()==3,"One stroke grows everything and is one step • "+grown.Length);
   Jump(-1);Expect(!scene.Items.Any(i=>i.PaintedBy==b.Id),"Undo takes the whole stroke");
   wild=p.Prefabs.Find(m=>m.Id==wild.Id);b=p.ObjectBrush(wild);Action<int> hand=step=>{
    NatureDrag(MouseButtons.Right,0,path);ArmObject(wild);freeStroke=true;freeErase=false;var at=path[0];PlaceFree(at);
    for(int i=1;i<path.Length;i++){int dx=Math.Sign(path[i].X-at.X)*step,dy=Math.Sign(path[i].Y-at.Y)*step;while(step>0&&Math.Abs(path[i].X-at.X)+Math.Abs(path[i].Y-at.Y)>step){var next=new Point(at.X+dx,at.Y+dy);NatureSweep(at,next);at=next;}NatureSweep(at,path[i]);at=path[i];}
    FinishFree();
   };
   hand(0);fast=NatureState();hand(7);Expect(fast.Length>1000&&NatureState()==fast,"A slow mouse gives the same result as a fast one");
   NatureDrag(MouseButtons.Left,0,path);int full=scene.Items.Count;NatureDrag(MouseButtons.Left,0,path);Expect(scene.Items.Count==full,"Painting again adds nothing");
   // Spacing
   var hard=scene.Items.Where(i=>i.PrefabId==tree.Id||i.PrefabId==rock.Id).Select(i=>i.PlacementPoint).ToArray();double near=1e9;
   for(int i=0;i<hard.Length;i++)for(int j=0;j<i;j++)near=Math.Min(near,Math.Sqrt(Math.Pow(hard[i].X-hard[j].X,2)+Math.Pow(hard[i].Y-hard[j].Y,2)));
   Expect(near>=29,"Trunks and rocks keep one 32 px cell for each • "+near.ToString("0.0"));
   // Ground
   plane=scene.Maps.First(m=>m.Number==0);way=scene.Maps.First(m=>m.Number==1);int bad=0,top=0;
   foreach(var i in scene.Items.Where(i=>i.PaintedBy==b.Id)){
    var q=i.PlacementPoint;int cx=(int)Math.Floor(q.X/32),cy=(int)Math.Floor(q.Y/32);var c=plane.Get(cx,cy);
    if(c==null||c.Part>HighGround.Top||way.Get(cx,cy)!=null||q.X>736&&q.X<864&&q.Y>536&&q.Y<664)bad++;
    else{if(c.Part==HighGround.Top)top++;foreach(int dx in new[]{-15,15})foreach(int dy in new[]{-15,15}){var n=plane.Get((int)Math.Floor((q.X+dx)/32),(int)Math.Floor((q.Y+dy)/32));if(n==null||n.Part!=c.Part)bad++;}}
   }
   Expect(bad==0&&top>3,"Never on water, paths, ramps or the edge of a cliff • "+top+" on the high ground");
   // Shape
   Func<Item,double> woods=i=>NatureField.Woods(i.PlacementPoint.X,i.PlacementPoint.Y);
   var pines=scene.Items.Where(i=>i.PrefabId==tree.Id).ToArray();var young=pines.Where(i=>i.ObjectSpriteId==tree.Blueprint.Sprites[2].Id).ToArray();var old=pines.Except(young).ToArray();
   Expect(young.Length>2&&old.Length>5&&young.Average(woods)+.1<old.Average(woods),"Young trees stay at the edge and grown ones inside");
   int empty=0,thick=0;for(int y=0;y<1280;y+=160)for(int x=0;x<1920;x+=160){int n=pines.Count(i=>i.X>=x&&i.X<x+160&&i.Y>=y&&i.Y<y+160);if(n==0)empty++;if(n>=4)thick++;}
   Expect(empty>=10&&thick>=3,"Woods and clearings instead of an even spread • "+empty+" empty and "+thick+" thick");
   Expect(scene.Layer(3)!=null&&scene.Layer(3).YSorting,"Its layer sorts by height");
   // Turning things off
   int trees=pines.Length;NatureDrag(MouseButtons.Right,0,path);Expect(!scene.Items.Any(i=>i.PaintedBy==b.Id),"Erasing takes everything");
   foreach(var v in b.Variants.Where(v=>v.PrefabId==tree.Id).ToArray())b.Off.Add(SceneBrush.Key(v));MixChanged(b);
   NatureDrag(MouseButtons.Left,0,path);int alone=scene.Items.Count(i=>i.PrefabId==grass.Id);
   Expect(!scene.Items.Any(i=>i.PrefabId==tree.Id)&&alone>grown.Count(i=>i.PrefabId==grass.Id),"What is off does not grow and leaves no holes");
   b.Off.Clear();MixChanged(b);NatureDrag(MouseButtons.Left,0,path);Expect(scene.Items.Count(i=>i.PrefabId==tree.Id)>=trees*.8,"Turning it on again completes the woods • "+scene.Items.Count(i=>i.PrefabId==tree.Id)+" of "+trees);
   foreach(var v in b.Variants.Where(v=>v.PrefabId==grass.Id).ToArray())b.Off.Add(SceneBrush.Key(v));MixChanged(b);NatureDrag(MouseButtons.Right,0,path);
   Expect(scene.Items.Count(i=>i.PrefabId==grass.Id)==alone&&!scene.Items.Any(i=>i.PrefabId==tree.Id),"The eraser only takes what is on");
   // Density
   b.Off.Clear();MixChanged(b);NatureDrag(MouseButtons.Left,0,path);int normal=scene.Items.Count;b.Fill=200;NatureDrag(MouseButtons.Left,0,path);int dense=scene.Items.Count;NatureDrag(MouseButtons.Left,0,path);
   Expect(dense>normal*1.2&&scene.Items.Count==dense,"More density fills the gaps and then stops • "+normal+" to "+dense);
   NatureDrag(MouseButtons.Right,0,path);b.Fill=50;NatureDrag(MouseButtons.Left,0,path);Expect(scene.Items.Count<normal*.8,"Less density is thinner");
   // Regions
   NatureDrag(MouseButtons.Right,0,path);b.Fill=100;SetPaintTool(2);PointerStroke(MouseButtons.Left,new PointF(20,20),new PointF(1900,1260));int region=scene.Items.Count;PointerStroke(MouseButtons.Left,new PointF(20,20),new PointF(1900,1260));
   Expect(region>200&&scene.Items.Count==region,"Rectangle uses the same pattern");SetPaintTool(1);
   // Seed
   b.Fill=100;b.Seed=0;NatureDrag(MouseButtons.Right,0,path);NatureDrag(MouseButtons.Left,0,path);string first=NatureState();int clean=scene.Items.Count;NatureDrag(MouseButtons.Right,0,path);b.Seed=77;nature=null;NatureDrag(MouseButtons.Left,0,path);string second=NatureState();
   NatureDrag(MouseButtons.Right,0,path);b.Seed=0;nature=null;NatureDrag(MouseButtons.Left,0,path);Expect(first.Length>1000&&second.Length>1000&&second!=first&&NatureState()==first,"Another seed gives other places and the same seed the same ones");
   int stepsNow=history.Count;FillMap(true);string whole=NatureState();int filled=scene.Items.Count;Expect(filled>=clean*.95&&history.Count==stepsNow+1,"The whole map is one step • "+filled+" and "+clean+" by hand");
   FillMap(false);Expect(NatureState()==whole,"Painting the whole map again adds nothing");NatureDrag(MouseButtons.Left,0,path);Expect(NatureState()==whole,"The whole map has everything the brush would paint");
   EraseMap();Expect(!scene.Items.Any(i=>i.PaintedBy==b.Id),"Erase everything from the brush");NatureDrag(MouseButtons.Left,0,path);SyncPaintBar();Expect(paintBar.Height==76&&seedBox.Visible&&seedBox.Value==0,"Seed is in the paint bar");
   seedLuck.Checked=true;int luck=b.Seed;Expect(luck!=0&&b.RandomSeed&&seedBox.Value==luck,"Always random draws a seed");NatureDrag(MouseButtons.Right,0,path);Expect(b.Seed==luck,"Erasing keeps the seed");NatureDrag(MouseButtons.Left,0,path);Expect(b.Seed!=luck&&b.Seed!=0,"Each stroke draws another seed");
   Jump(-1);wild=p.Prefabs.Find(m=>m.Id==wild.Id);b=p.ObjectBrush(wild);tree=p.Prefabs.Find(m=>m.Id==tree.Id);rock=p.Prefabs.Find(m=>m.Id==rock.Id);grass=p.Prefabs.Find(m=>m.Id==grass.Id);Expect(b.Seed==luck,"Undo brings the seed back");
   seedLuck.Checked=false;seedBox.Value=0;Expect(b.Seed==0&&!b.RandomSeed,"A typed seed stays");NatureDrag(MouseButtons.Left,0,path);
   // Panel
   mixWanted=true;SyncPaintBar();Expect(mixPanel.Visible&&paintMix.Visible&&MixRows().Count==3&&paintAmount.Value==100,"Contents panel lists the kinds");
   ClickMix(new Point(195,10));Expect(MixRows().Count==6,"A kind opens its contents");ClickMix(new Point(40,4+MixLine+8));Expect(b.Off.Count==1&&b.Variants[0].Weight==0,"One content turns off");
   ClickMix(new Point(12,10));Expect(b.Off.Count==3,"The whole kind turns off");ClickMix(new Point(12,10));Expect(b.Off.Count==0,"And on");ClickMix(new Point(300,10));Expect(b.Parts[0].Amount==125,"Amount of one kind");ClickMix(new Point(220,10));mixWanted=false;SyncPaintBar();
   // Files, packs and links
   b.Off.Add(SceneBrush.Key(b.Variants[1]));p.SyncObjectBrush(wild);var file=Path.Combine(dir,"Nature.ely");p.Save(file);var copy=Project.Load(file);var kept=copy.SceneBrushes.Single(k=>k.OwnerId==wild.Id);
   Expect(kept.Natural&&kept.Parts.Count==3&&kept.Parts[0].Outer.Count==1&&kept.Parts[0].Habit==BrushHabit.Woods&&kept.Off.Count==1&&kept.GroundId==ground.Id,"Natural brush persists");
   var pack=p.MakePack("objects","",new object[]{wild},new string[0],new Item[0],"");Expect(pack.Prefabs.Count==4,"A copy brings the objects it mixes");
   var twin=copy.Unpack(pack,"","").Objects.Single();var other=copy.ObjectBrush(twin);Expect(twin.Id!=wild.Id&&other.Parts.Count==3&&other.Variants.Count==6&&other.Variants.All(v=>copy.Prefabs.Any(m=>m.Id==v.PrefabId)),"Pasted brush works beside the original");copy.Release();
   applyAnswer=m=>1;var draft=tree.Blueprint.Copy();tree=p.Prefabs.Find(m=>m.Id==tree.Id);draft.Sprites.RemoveAt(2);bool put=CommitObject(tree,draft);Expect(put&&b.Variants.Count==5,"The mix follows changes in its objects • "+put+" "+b.Variants.Count+" "+tree.Blueprint.Sprites.Count);
   DeleteObject(p.Prefabs.Find(m=>m.Id==rock.Id),2);b=p.ObjectBrush(p.Prefabs.Find(m=>m.Id==wild.Id));Expect(b.Parts.Count==2&&b.Variants.All(v=>v.PrefabId!=rock.Id),"Deleting an object leaves the mix");
  }finally{applyAnswer=null;mixWanted=false;ExitPaint();SetProject(Project.ClassicFixture(),null);}
 }
}
