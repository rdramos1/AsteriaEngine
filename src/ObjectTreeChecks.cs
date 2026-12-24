using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 int ObjectTreeProbe(string dir){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
  Size=new Size(1366,768);Arrange();VerifyObjectTree(dir);return 0;
 }
 static Asset SheetFixture(Project project,int size){
  // 4 x 4 layout: opaque body, transparent gap on every open side.
  using(var bmp=new Bitmap(size*4,size*4))using(var g=Graphics.FromImage(bmp))using(var data=new MemoryStream()){
   g.Clear(Color.Transparent);
   int[] across={AutoTile.E,AutoTile.E|AutoTile.W,AutoTile.W,0},down={AutoTile.S,AutoTile.N|AutoTile.S,AutoTile.N,0};
   for(int y=0;y<4;y++)for(int x=0;x<4;x++){
    int m=across[x]|down[y],gap=size/8;
    int left=(m&AutoTile.W)!=0?0:gap,right=(m&AutoTile.E)!=0?size:size-gap,top=(m&AutoTile.N)!=0?0:gap,bottom=(m&AutoTile.S)!=0?size:size-gap;
    g.FillRectangle(Brushes.SeaGreen,x*size+left,y*size+top,right-left,bottom-top);
   }
   bmp.Save(data,System.Drawing.Imaging.ImageFormat.Png);
   return project.Add("Terrain "+size+".png",data.ToArray(),false);
  }
 }
 void PointerStroke(MouseButtons button,PointF from,PointF to){
  var a=ScreenPoint(from);var b=ScreenPoint(to);
  Down(view,new MouseEventArgs(button,1,a.X,a.Y,0));
  if(a!=b)MoveObject(view,new MouseEventArgs(button,1,b.X,b.Y,0));
  EndDrag();
 }
 TreeNode NodeOf(Prefab model,string kind){
  return AllObjectNodes().FirstOrDefault(n=>kind==null?n.Tag==model:n.Tag is ObjectPart&&((ObjectPart)n.Tag).Model==model&&((ObjectPart)n.Tag).Kind==kind);
 }
 void VerifyObjectTree(string dir){
  SetProject(Project.ClassicFixture(),null);
  try{
   // Create and add components
   var tree=NewObject("",null,"Tree");
   Expect(GroupOf('O').tabs.Contains("O")&&NodeOf(tree,null)!=null&&!Parts(tree).Any()&&IsPlaceholder(tree.Blueprint.Art),"New object starts empty in the Objects panel");
   var draft=tree.Blueprint.Copy();AddObjectSprite(draft,p.Assets[1]);AddObjectSprite(draft,p.Assets[3]).Weight=2;FitToContents(draft);
   Expect(CommitObject(tree,draft)&&NodeOf(tree,"content")!=null&&Parts(tree).Count(x=>x.Kind=="content")==2&&tree.Blueprint.Width==p.Assets[1].Image.Width,"Contents become a child node and set the size");
   ClickObjectNode(tree);Expect(!freeMode&&!Painting,"An object without a brush does not paint");
   var paint=DefaultObjectBrush(tree);paint.Layer=5;Expect(SaveObjectBrush(tree,paint)&&freeMode&&armedObject==tree&&NodeOf(tree,"brush")!=null,"Adding a brush turns the object into the brush");
   Expect(activeBrush.Variants.Count==2&&activeBrush.Variants[1].Weight==2&&activeBrush.Variants.All(v=>v.PrefabId==tree.Id),"Brush variants mirror object contents and chances");
   // Items keep the ID
   int before=scene.Items.Count,steps=history.Count;
   PointerStroke(MouseButtons.Left,new PointF(150,120),new PointF(150,120));PointerStroke(MouseButtons.Left,new PointF(420,120),new PointF(420,120));PointerStroke(MouseButtons.Left,new PointF(700,120),new PointF(700,120));
   var planted=scene.Items.Skip(before).ToArray();
   Expect(planted.Length==3&&planted.All(i=>i.PrefabId==tree.Id&&i.Layer==5)&&LinkedCount(tree)==3&&history.Count==steps+3,"Painted items carry the object ID");
   Jump(-1);tree=p.Prefabs.Single();Expect(LinkedCount(tree)==2&&freeMode&&armedObject==tree,"Undo keeps the object armed");Jump(1);tree=p.Prefabs.Single();
   // Later changes: object only, then everyone
   applyAnswer=m=>1;draft=tree.Blueprint.Copy();draft.Collidable=true;draft.ColliderWidth=20;CommitObject(tree,draft);
   Expect(tree.Blueprint.Collidable&&scene.Items.Where(i=>i.PrefabId==tree.Id).All(i=>!i.Collidable),"Object only leaves existing items alone");
   applyAnswer=m=>2;UpdateAllWithId(tree);
   Expect(scene.Items.Count(i=>i.PrefabId==tree.Id&&i.Collidable&&i.ColliderWidth==20)==3,"Update all reaches every item with the ID");
   applyAnswer=m=>0;draft=tree.Blueprint.Copy();draft.ColliderWidth=44;Expect(!CommitObject(tree,draft)&&tree.Blueprint.ColliderWidth==20,"Cancel changes nothing");
   scene.Items.Last().ColliderWidth=33;Changed();applyAnswer=m=>2;draft=tree.Blueprint.Copy();draft.ColliderWidth=60;CommitObject(tree,draft);
   Expect(scene.Items.Count(i=>i.ColliderWidth==60)==2&&scene.Items.Last().ColliderWidth==33,"Manual tweak survives update all");
   applyAnswer=m=>3;UpdateAllWithId(tree);Expect(scene.Items.Count(i=>i.ColliderWidth==60)==3,"Reset also overwrites manual tweaks");
   applyAnswer=m=>2;NewObjectScript(tree,"SwayTest");
   Expect(p.Sources.Any(s=>s.Name=="SwayTest.cs")&&scene.Items.Where(i=>i.PrefabId==tree.Id).All(i=>i.Components.Count==1)&&NodeOf(tree,"script")!=null,"Script added to the object reaches every item");
   RemovePart(tree,"script",tree.Blueprint.Components[0].Id);Expect(scene.Items.Where(i=>i.PrefabId==tree.Id).All(i=>i.Components.Count==0),"Removing a component reaches every item");
   draft=tree.Blueprint.Copy();draft.Sprites.RemoveAt(1);Expect(CommitObject(tree,draft)&&p.ObjectBrush(tree).Variants.Count==1,"Removing contents updates the brush");
   // Grid snapping
   var grid=p.ObjectBrush(tree).Duplicate();grid.Snap=true;grid.CellSize=64;SaveObjectBrush(tree,grid);before=scene.Items.Count;
   PointerStroke(MouseButtons.Left,new PointF(70,300),new PointF(310,300));
   var row=scene.Items.Skip(before).ToArray();
   Expect(row.Length==4&&row.All(i=>i.X%64==32&&i.Y==288),"Grid brush places one object per cell");
   PointerStroke(MouseButtons.Left,new PointF(70,300),new PointF(310,300));Expect(scene.Items.Count==before+4,"Grid brush does not stack on the same cell");
   ExitPaint();
   // Autotiling
   var ground=NewObject("",null,"Ground");var sheet=SheetFixture(p,16);CacheMedia();
   var item=ground.Blueprint.Copy();AddObjectSprite(item,sheet);FitToContents(item);item.Collidable=true;
   var auto=new AutoTile{ImageId=sheet.ResourceId,Columns=4,Rows=4,CellSize=32};
   Expect(DetectAutoTile(auto,sheet.Image)==16,"Transparent sheet is fully detected");
   var detected=auto.Rules.ToDictionary(r=>new Point(r.Column,r.Row),r=>AutoTile.Reduce(r.Mask,false));
   FillAutoTile(auto,1,0,0);Expect(auto.Rules.All(r=>detected[new Point(r.Column,r.Row)]==AutoTile.Reduce(r.Mask,false)),"4 x 4 preset matches detection");
   int found,block;Point at0;Expect(FindAutoTile(sheet.Image,out found,out at0,out block)&&found==16&&at0==Point.Empty&&block==1,"Tile size and block are recognized from the picture");
   Expect(SaveAutoTile(ground,item,auto)&&p.ObjectBrush(ground)!=null&&p.ObjectBrush(ground).Grid,"Autotiling brings its brush");
   int maps=scene.Maps.Count;Expect(p.ObjectBrush(ground).Tool==4,"Autotile brush starts with the big brush");ArmObject(ground);SetPaintTool(0);Expect(Painting&&autoPaint==ground&&scene.Maps.Count==maps,"Selecting an autotile does not touch the scene");
   PointerStroke(MouseButtons.Left,new PointF(112,400),new PointF(176,400));
   var map=scene.Maps.Last();
   Func<int,int,Point> at=(x,y)=>{var c=map.Get(x,y);return c==null?new Point(-1,-1):new Point(c.Column,c.Row);};
   Expect(map.Cells.Count==3&&at(3,12)==new Point(0,3)&&at(4,12)==new Point(1,3)&&at(5,12)==new Point(2,3),"Horizontal strip picks ends and middle");
   PointerStroke(MouseButtons.Left,new PointF(144,432),new PointF(144,432));
   Expect(at(4,12)==new Point(1,0)&&at(4,13)==new Point(3,2),"Painting below retiles the neighbour");
   Expect(map.Cells.All(c=>c.Solid&&c.Template==ground.Id)&&LinkedCount(ground)==4,"Tiles are solid and carry the object ID");
   PointerStroke(MouseButtons.Right,new PointF(112,400),new PointF(112,400));Expect(map.Cells.Count==3&&at(4,12)==new Point(0,0),"Erasing retiles the neighbours");
   Jump(-1);Expect(scene.Maps.Last().Cells.Count==4&&autoPaint!=null&&autoPaint.Id==ground.Id,"Undo restores tiles and keeps painting");
   ground=p.Prefabs.Find(m=>m.Id==ground.Id);map=scene.Maps.Last();
   applyAnswer=m=>2;item=ground.Blueprint.Copy();item.Collidable=false;auto=ground.AutoTile.Copy();auto.CellSize=48;SaveAutoTile(ground,item,auto);
   Expect(map.Size==48&&map.Cells.All(c=>!c.Solid),"Update all reaches painted tiles");
   var stack=new AutoTile{Columns=2,Rules={new AutoTileRule{Mask=0},new AutoTileRule{Column=1,Mask=0,Weight=0}}};
   Expect(Enumerable.Range(0,50).All(n=>stack.Match(0,n,3).Column==0),"Variation with zero chance never appears");
   var corner=new AutoTile{Corners=true,Columns=2,Rules={new AutoTileRule{Mask=255},new AutoTileRule{Column=1,Mask=255&~AutoTile.SE}}};
   Expect(corner.Match(255&~AutoTile.SE,1,1).Column==1&&corner.Match(255,1,1).Column==0&&AutoTile.Reduce(AutoTile.N|AutoTile.SE,true)==AutoTile.N,"Inner corners use their own tile");
   // Persist, duplicate, delete
   var file=Path.Combine(dir,"objects.ely");p.Save(file);var copy=Project.Load(file);
   Expect(copy.Prefabs.Single(m=>m.Name=="Ground").AutoTile.Rules.Count==16&&copy.SceneBrushes.Count==2&&copy.SceneBrushes.All(b=>b.OwnerId!="")&&copy.Scenes[0].Maps.Last().Cells.All(c=>c.Template==ground.Id),"Objects, brushes and IDs persist in a file");copy.Release();
   var folderFile=Path.Combine(dir,"ObjectsFolder","Game.ely");FolderProject.Create(folderFile,p);copy=Project.Load(folderFile);
   Expect(copy.Prefabs.Single(m=>m.Name=="Ground").AutoTile.CellSize==48&&copy.SceneBrushes.Count==2,"Objects persist in a folder project");copy.Release();
   var twin=DuplicateObject(ground);Expect(twin.Id!=ground.Id&&twin.AutoTile.Rules.Count==16&&p.ObjectBrush(twin)!=null&&p.ObjectBrush(twin)!=p.ObjectBrush(ground),"Duplicate has its own ID, autotile and brush");
   DeleteObject(twin,2);tree=p.Prefabs.Single(m=>m.Name=="Tree");int trees=scene.Items.Count(i=>i.PrefabId==tree.Id);int total=scene.Items.Count;
   DeleteObject(tree,1);Expect(p.Prefabs.Count==1&&scene.Items.Count==total&&!scene.Items.Any(i=>i.PrefabId!=""),"Delete can keep the items");Jump(-1);
   DeleteObject(p.Prefabs.Single(m=>m.Name=="Tree"),2);Expect(scene.Items.Count==total-trees,"Delete can remove every item with the ID");
   DeleteObject(p.Prefabs.Single(),2);Expect(p.SceneBrushes.Count==0&&scene.Maps.Last().Cells.Count==0,"Deleting an autotile object removes its tiles");
   var old=DecodeLayout("V19 H H V72 D62 S S LC L IA I");Expect(old.Leaves().First(g=>g.tabs.Contains("H")).tabs=="OH"&&DecodeLayout(old.Encode()).Encode()==old.Encode(),"Saved layouts gain the Objects panel");
   foreach(var name in new[]{"One","Two"})NewObject("",null,name);
   BuildObjectMenu();Expect(objectMenu.Items.Count>10,"Object menu lists its actions");
   VerifySceneTools();VerifyHighGround(dir);VerifyShare(dir);VerifyProjectFolder(dir);VerifySafeSave(dir);VerifyGit(dir);
  }finally{applyAnswer=null;SetProject(Project.ClassicFixture(),null);}
 }
 // Same layout as a sheet with ground, high ground, cliff and ramps: 9 x 6 cells.
 static Asset HighFixture(Project project,int size){
  using(var bmp=new Bitmap(size*9,size*6))using(var g=Graphics.FromImage(bmp))using(var data=new MemoryStream()){
   g.Clear(Color.Transparent);int gap=size/8;int[] across={AutoTile.E,AutoTile.E|AutoTile.W,AutoTile.W,0},down={AutoTile.S,AutoTile.N|AutoTile.S,AutoTile.N,0};
   Action<Brush,int,int,int> cell=(b,x,y,m)=>{
    int left=(m&AutoTile.W)!=0?0:gap,right=(m&AutoTile.E)!=0?size:size-gap,top=(m&AutoTile.N)!=0?0:gap,bottom=(m&AutoTile.S)!=0?size:size-gap;g.FillRectangle(b,x*size+left,y*size+top,right-left,bottom-top);
   };
   for(int y=0;y<4;y++)for(int x=0;x<4;x++){cell(Brushes.SeaGreen,x,y,across[x]|down[y]);cell(Brushes.YellowGreen,x+5,y,across[x]|down[y]|(y>1?AutoTile.S:0));}
   for(int x=0;x<4;x++){cell(Brushes.SlateGray,x+5,4,across[x]|AutoTile.N);cell(Brushes.SteelBlue,x+5,5,across[x]|AutoTile.N);}
   cell(Brushes.Olive,0,4,AutoTile.S|AutoTile.E);cell(Brushes.Olive,0,5,AutoTile.N|AutoTile.E);cell(Brushes.Olive,3,4,AutoTile.S|AutoTile.W);cell(Brushes.Olive,3,5,AutoTile.N|AutoTile.W);
   bmp.Save(data,System.Drawing.Imaging.ImageFormat.Png);return project.Add("High "+size+".png",data.ToArray(),false);
  }
 }
 void VerifyHighGround(string dir){
  SetProject(Project.ClassicFixture(),null);applyAnswer=m=>2;
  var land=NewObject("",null,"Land");var sheet=HighFixture(p,16);CacheMedia();var item=land.Blueprint.Copy();AddObjectSprite(item,sheet);FitToContents(item);
  int found,kind;Point at;Expect(FindAutoTile(sheet.Image,out found,out at,out kind)&&found==16&&at==Point.Empty&&kind==1,"Ground block is found on a sheet with two storeys");
  var tile=new AutoTile{ImageId=sheet.ResourceId,Columns=9,Rows=6,CellSize=32};FillAutoTile(tile,1,0,0);tile.High=FindHigh(sheet.Image,tile);var h=tile.High;
  Expect(h!=null&&h.Column==5&&h.Row==0&&h.Wall==4&&h.WaterWall==5&&h.LeftColumn==0&&h.LeftRow==4&&h.RightColumn==3&&h.RightRow==4,"High ground, both cliffs and both ramps are recognized");
  var mixed=new AutoTile{Columns=9,Rows=6};DetectAutoTile(mixed,sheet.Image);Expect(mixed.Rules.Count==44&&MixedStoreys(mixed,sheet.Image)&&!MixedStoreys(tile,sheet.Image),"Two storeys marked as one ground are noticed");
  var plain=SheetFixture(p,16);Expect(FindHigh(plain.Image,new AutoTile{Columns=4,Rows=4})==null,"A flat sheet has no high ground");CacheMedia();
  Expect(SaveAutoTile(land,item,tile),"Object keeps both storeys");ArmObject(land);SetPaintTool(0);
  Expect(autoLevel==0&&levelButtons.All(b=>b.Visible||!paintBar.Visible)&&paintBar.Height==76,"Paint bar offers the storeys");
  // High ground first, then the ground: the drawing order must not depend on it.
  int steps=history.Count;SetAutoLevel(1);SetPaintTool(1);PointerStroke(MouseButtons.Left,new PointF(144,144),new PointF(208,176));
  var high=scene.Maps.Single(m=>m.High);Func<int,int,string> look=(x,y)=>{var c=high.Get(x,y);return c==null?"-":c.Column+","+c.Row;};
  Expect(high.Cells.Count==9&&high.Cells.Count(c=>c.Part==HighGround.Cliff)==3&&look(4,4)=="5,0"&&look(5,5)=="6,2"&&look(4,6)=="5,5"&&look(5,6)=="6,5"&&look(6,6)=="7,5","Cliff grows below the high ground and stands in water");
  Expect(history.Count==steps+1&&LinkedCount(land)==6,"One stroke, one undo step. Cliffs are not counted as items");
  SetAutoLevel(0);SetPaintTool(1);PointerStroke(MouseButtons.Left,new PointF(80,144),new PointF(176,240));
  var ground=scene.Maps.Single(m=>!m.High&&m.Cells.Any(c=>c.Template==land.Id));high=scene.Maps.Single(m=>m.High);
  Expect(scene.Maps.IndexOf(ground)<scene.Maps.IndexOf(high)&&look(4,6)=="5,4"&&look(5,6)=="6,4"&&look(6,6)=="7,5","Cliff over the ground changes its foot by itself");
  Expect(ground.Cells.All(c=>c.Part==0&&!c.Solid),"Both storeys share cells without mixing");
  PointerStroke(MouseButtons.Right,new PointF(144,208),new PointF(144,208));Expect(look(4,6)=="5,5","Erasing the ground puts the foot back in water");Jump(-1);
  land=p.Prefabs.Find(m=>m.Id==land.Id);high=scene.Maps.Single(m=>m.High);Expect(look(4,6)=="5,4"&&autoPaint==land,"Undo restores the foot");
  // Ramps
  SetAutoLevel(2);PointerStroke(MouseButtons.Left,new PointF(16,16),new PointF(16,16));Expect(high.Cells.Count==9,"A ramp needs a high ground beside it");
  PointerStroke(MouseButtons.Left,new PointF(112,208),new PointF(112,208));PointerStroke(MouseButtons.Left,new PointF(240,176),new PointF(240,176));
  Expect(look(3,5)=="0,4"&&look(3,6)=="0,5"&&look(7,5)=="3,4"&&look(7,6)=="3,5"&&look(4,5)=="6,2"&&look(4,6)=="6,4","Ramps pick their side and join the high ground");
  // Collision: cliff and borders stop, ramps let through.
  Func<int,int,int,int> walk=(x,y,to)=>{var o=new Item{X=x,Y=y,Width=12,Height=12,Collidable=true};return RunTileSweep(o,to);};
  Expect(walk(80,208,300)==122,"The cliff stops");
  Expect(walk(112,176,170)==170,"A ramp leads to the top");Expect(walk(80,144,170)==122,"The border of the high ground stops");Expect(walk(170,144,300)==214,"Nobody falls from the top by walking");
  // Persistence, copies and settings
  var file=Path.Combine(dir,"high.ely");p.Save(file);var copy=Project.Load(file);var hm=copy.Scenes[0].Maps.Single(m=>m.High);
  Expect(hm.Cells.Count==13&&hm.Get(3,5).Part==HighGround.LeftTop&&hm.Get(4,4).Edges!=0&&copy.Prefabs.Single(m=>m.Name=="Land").AutoTile.High.RightColumn==3,"High ground persists");copy.Release();
  item=land.Blueprint.Copy();tile=land.AutoTile.Copy();tile.High.Block=false;SaveAutoTile(land,item,tile);high=scene.Maps.Single(m=>m.High);Expect(high.Cells.All(c=>!c.Solid&&c.Edges==0),"Collision change reaches painted cliffs");
  // Erasing
  ArmObject(land);SetAutoLevel(1);SetPaintTool(0);int now=high.Cells.Count;PointerStroke(MouseButtons.Right,new PointF(176,208),new PointF(176,208));Expect(high.Cells.Count==now,"The cliff follows the ground above it");
  PointerStroke(MouseButtons.Right,new PointF(144,176),new PointF(144,176));Expect(look(3,5)=="-"&&look(3,6)=="-"&&look(4,5)=="5,4"&&look(4,6)=="-"&&look(7,5)=="3,4","A ramp without support goes away and the cliff moves up");
  SetAutoLevel(2);PointerStroke(MouseButtons.Right,new PointF(240,208),new PointF(240,208));Expect(look(7,5)=="-"&&look(7,6)=="-","Right button removes the whole ramp");
  item=land.Blueprint.Copy();tile=land.AutoTile.Copy();tile.High=null;SaveAutoTile(land,item,tile);Expect(scene.Maps.Where(m=>m.High).All(m=>m.Cells.Count==0)&&scene.Maps.Any(m=>!m.High&&m.Cells.Count>0),"Turning high ground off keeps the ground");
  // A path that lays another one below it
  SetProject(Project.ClassicFixture(),null);Func<string,int,Prefab> path=(n,layer)=>{
   var made=NewObject("",null,n);var picture=SheetFixture(p,16);CacheMedia();var it=made.Blueprint.Copy();AddObjectSprite(it,picture);FitToContents(it);
   var t=new AutoTile{ImageId=picture.ResourceId,Columns=4,Rows=4,CellSize=32};FillAutoTile(t,1,0,0);SaveAutoTile(made,it,t);var b=p.ObjectBrush(made).Duplicate();b.Layer=layer;SaveObjectBrush(made,b,false);return p.Prefabs.Find(m=>m.Name==n);
  };
  var dirt=path("Dirt",2);var stone=path("Stone",3);item=stone.Blueprint.Copy();tile=stone.AutoTile.Copy();tile.UnderId=dirt.Id;SaveAutoTile(stone,item,tile);
  Func<string,TilePlane> of=id=>scene.Maps.FirstOrDefault(m=>m.Cells.Any(c=>c.Template==id));
  ArmObject(dirt);SetPaintTool(0);PointerStroke(MouseButtons.Left,new PointF(48,48),new PointF(80,48));steps=history.Count;ArmObject(stone);SetPaintTool(0);PointerStroke(MouseButtons.Left,new PointF(112,48),new PointF(144,48));
  Expect(of(stone.Id).Cells.Count==2&&of(dirt.Id).Cells.Count==4&&of(dirt.Id).Number<of(stone.Id).Number&&of(dirt.Id).Get(2,1).Column==1&&of(dirt.Id).Get(4,1).Column==2,"Painting one path continues the other below it");
  Expect(history.Count==steps+1,"Both paths undo in one step");Jump(-1);Expect(of(stone.Id)==null&&of(dirt.Id).Cells.Count==2,"Undo removes both");
  var both=p.MakePack("objects","",new object[]{p.Prefabs.Find(m=>m.Name=="Stone")},new string[0],new Item[0],"");Expect(both.Prefabs.Count==2,"Copying a path brings the one below it");both=null;ExitPaint();
  // Objects made before this had both storeys mixed.
  SetProject(Project.ClassicFixture(),null);land=NewObject("",null,"Old");sheet=HighFixture(p,16);CacheMedia();item=land.Blueprint.Copy();AddObjectSprite(item,sheet);FitToContents(item);
  tile=new AutoTile{ImageId=sheet.ResourceId,Columns=9,Rows=6,CellSize=32};FillAutoTile(tile,1,0,0);tile.High=FindHigh(sheet.Image,tile);
  mixed.ImageId=sheet.ResourceId;mixed.CellSize=32;SaveAutoTile(land,item,mixed);ArmObject(land);SetPaintTool(1);PointerStroke(MouseButtons.Left,new PointF(16,16),new PointF(496,240));
  Func<TilePlane> flat=()=>scene.Maps.Single(m=>m.Cells.Any(c=>c.Template==land.Id));bool messy=flat().Cells.Any(c=>c.Column>4);item=land.Blueprint.Copy();SaveAutoTile(land,item,tile.Copy());
  Expect(messy&&flat().Cells.All(c=>c.Column<4&&c.Row<4),"Splitting the storeys repairs what was already painted");ExitPaint();
 }
 void VerifySceneTools(){
  SetProject(Project.ClassicFixture(),null);applyAnswer=m=>2;
  // Objects and Library are separate places
  var art=p.Assets[3];var imported=new Prefab{Name="Soldier",Folder="Sprites"};
  imported.Update(new Item{Name="Soldier",Art=3,Width=20,Height=20,ComponentsOnly=true,AseResource=art.ResourceId});p.Prefabs.Add(imported);
  var rock=NewObject("",art,"Rock");NewObjectFolder("","Nature");MoveObject(rock,"Nature");
  Expect(NodeOf(imported,null)==null&&NodeOf(rock,null)!=null&&NodeOf(rock,null).Parent.Text=="Nature"&&p.Prefabs.Count==2,"Imported files stay out of the Objects panel");
  Expect(!LibraryPaths().Contains("Nature")&&ObjectFolders().Single()=="Nature"&&!Nodes(root).Any(n=>n.Tag is Prefab)&&!cards.Controls.Cast<Control>().Any(c=>c.Tag is Prefab),"Library lists files only and object folders are independent");
  MoveObjectFolder("Nature","World/Props");Expect(rock.Group=="World/Props"&&ObjectFolders().Count()==2,"Object folders move with their objects");
  DeleteObjectFolder("World/Props");Expect(rock.Group=="World"&&p.Prefabs.Contains(rock),"Deleting an object folder keeps the objects");
  RevealObject(imported);Expect(NodeOf(imported,null)!=null,"An imported model can become an object");
  // At exactly 100% each item still draws its own content
  using(var red=new Bitmap(20,20))using(var blue=new Bitmap(20,20)){
   Func<Bitmap,Color,string,Asset> plain=(picture,color,n)=>{using(var pen=Graphics.FromImage(picture))pen.Clear(color);using(var m=new MemoryStream()){picture.Save(m,System.Drawing.Imaging.ImageFormat.Png);return p.Add(n,m.ToArray(),false);}};
   var o=new Item{X=50,Y=50,Width=20,Height=20,Art=p.Assets.Count};AddObjectSprite(o,plain(red,Color.Red,"red.png"));o.ObjectSpriteId=AddObjectSprite(o,plain(blue,Color.Blue,"blue.png")).Id;CacheMedia();
   using(var canvas=new Bitmap(100,100))using(var g=Graphics.FromImage(canvas))using(var r=new SceneRenderer{p=p,current=new Scene{Width=100,Height=100,Items={o}},mediaById=mediaById}){
    r.RenderLayers(g,new Projection(canvas.Size,new RectangleF(0,0,100,100),1,PointF.Empty,0,true));Expect(canvas.GetPixel(50,50).ToArgb()==Color.Blue.ToArgb(),"At 100% zoom each item draws its own content");
   }
  }
  // One node per content and per animation
  var d=rock.Blueprint.Copy();AddObjectSprite(d,p.Assets[1]);AddObjectSprite(d,p.Assets[4]);
  d.Clips.Add(new SpriteClip{Name="Idle",Frames={new SpriteFrame{AssetId=art.ResourceId}}});d.Clips.Add(new SpriteClip{Name="Hit",Frames={new SpriteFrame{AssetId=art.ResourceId}}});
  ApplyClipStart(d,d.Clips[0],true);CommitObject(rock,d);
  Expect(Parts(rock).Count(x=>x.Kind=="content")==3&&Parts(rock).Count(x=>x.Kind=="animation")==2&&rock.Blueprint.SelectedSprite.Animation=="Idle","Each content and animation has its own node");
  RemovePart(rock,"content",rock.Blueprint.Sprites[0].Id);Expect(rock.Blueprint.Sprites.Count==2&&rock.Blueprint.SelectedSprite==rock.Blueprint.Sprites[0],"Removing the main content promotes the next");
  RemovePart(rock,"animation","Idle");Expect(rock.Blueprint.Clips.Single().Name=="Hit"&&rock.Blueprint.DefaultClip=="","Removing one animation keeps the others");
  d=rock.Blueprint.Copy();d.Width=d.Height=30;CommitObject(rock,d);
  // Strips
  using(var film=new Bitmap(320,48)){using(var g=Graphics.FromImage(film)){g.Clear(Color.Transparent);for(int i=0;i<8;i++)g.FillRectangle(Brushes.Green,i*40+8+i%2*3,10,22,30);}
   Expect(StripFrames(film)==8&&TightRegion(film,new Rectangle(0,0,40,48))==new Rectangle(8,10,22,30)&&StripFrames(p.Assets[1].Image)==1&&StripFrames(p.Assets[0].Image)==1,"Animation strips and empty margins are recognized");}
  // Fill regions
  scene.Items.Clear();var b=DefaultObjectBrush(rock);b.Spacing=30;SaveObjectBrush(rock,b);SetPaintTool(2);int steps=history.Count;
  Expect(RegionTool&&paintBar.Visible&&!galleryTools.Visible,"Paint bar offers region tools");
  PointerStroke(MouseButtons.Left,new PointF(100,100),new PointF(400,250));
  Expect(scene.Items.Count==50&&scene.Items.All(i=>i.X>=90&&i.X<=410&&i.Y>=90&&i.Y<=260&&i.PrefabId==rock.Id)&&history.Count==steps+1,"Rectangle fills an area in one step");
  PointerStroke(MouseButtons.Right,new PointF(80,80),new PointF(250,300));Expect(scene.Items.Count>15&&scene.Items.Count<35&&scene.Items.All(i=>i.X>245),"Rectangle erases an area");
  scene.Items.Clear();p.ObjectBrush(rock).Snap=true;p.ObjectBrush(rock).CellSize=32;ArmObject(rock);SetPaintTool(3);
  PointerStroke(MouseButtons.Left,new PointF(400,272),new PointF(500,272));int disk=scene.Items.Count;
  Expect(disk>24&&disk<40&&scene.Items.All(i=>(i.X-16)%32==0&&(i.Y-16)%32==0),"Circle on the grid places one per cell");
  PointerStroke(MouseButtons.Left,new PointF(400,272),new PointF(500,272));Expect(scene.Items.Count==disk,"Filling twice does not stack");
  SetPaintTool(1);p.ObjectBrush(rock).Radius=64;PointerStroke(MouseButtons.Left,new PointF(144,144),new PointF(144,144));Expect(scene.Items.Count>disk+6&&scene.Items.Count<disk+20,"Area on the grid fills the whole circle");
  // Selection
  SetProject(Project.ClassicFixture(),null);var backdrop=scene.Items[0];SetSceneTool(SceneTool.Box);Expect(!freeMode&&!Painting,"Selection stops painting");
  PointerStroke(MouseButtons.Left,new PointF(20,20),new PointF(940,520));Expect(groupItems.Count==scene.Items.Count-1&&!groupItems.Contains(backdrop),"Box selects items but not the background around it");
  var first=scene.Items[1];int x0=first.X;PointerStroke(MouseButtons.Left,new PointF(first.X,first.Y),new PointF(first.X+30,first.Y));Expect(Math.Abs(first.X-x0-30)<=2&&groupItems.Count==scene.Items.Count-1,"Dragging a selected item moves the group");
  PointerStroke(MouseButtons.Left,new PointF(700,30),new PointF(760,60));Expect(groupItems.Count==0,"Empty box clears the selection");
  SetSceneTool(SceneTool.Brush);var one=scene.Items[4];var two=scene.Items[5];lassoRadius=10;
  PointerStroke(MouseButtons.Left,new PointF(one.X,one.Y),new PointF(two.X,two.Y));Expect(groupItems.Contains(one)&&groupItems.Contains(two)&&!groupItems.Contains(backdrop),"Painting over items selects them");
  int count=groupItems.Count;PointerStroke(MouseButtons.Right,new PointF(two.X,two.Y),new PointF(two.X,two.Y));Expect(groupItems.Count==count-1&&!groupItems.Contains(two),"Right button takes items out");
  int total=scene.Items.Count,chosen=groupItems.Count;DeleteGroup();Expect(scene.Items.Count==total-chosen,"The whole selection is deleted at once");SetSceneTool(SceneTool.Move);
  int strength;Expect(FindPreset(shaderPresets[3].Text(40),out strength)==3&&strength==40&&FindPreset("return color*0.5;",out strength)==-1&&FindPreset("return color;",out strength)==0,"Shader presets are recognized with their strength");
 }
}
