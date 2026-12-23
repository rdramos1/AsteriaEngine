using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 int ObjectContentsProbe(string dir){
  WindowState=FormWindowState.Normal;Opacity=0;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-30000,-30000);Show();
  Size=new Size(1366,768);Arrange();
  VerifyObjectContents(dir);
  Evidence("End • code 0");return 0;
 }
 void VerifyObjectContents(string dir){
  SetProject(Project.ClassicFixture(),null);
  var art=p.Assets[1];var other=p.Assets[2];
  var draft=new Item {Name="Sylvan tree",Art=p.Assets.IndexOf(art),Width=64,Height=64,Layer=3,Collidable=true};
  var oak=AddObjectSprite(draft,art);oak.Name="Oak";
  var stump=AddObjectSprite(draft,other);stump.Name="Stump";stump.Frame.Columns=2;stump.Frame.Column=1;
  var loop=new SpriteClip{Name="Wind"};
  loop.Frames.Add(new SpriteFrame{AssetId=art.ResourceId,Columns=2,Duration=60});
  loop.Frames.Add(new SpriteFrame{AssetId=art.ResourceId,Columns=2,Column=1,Duration=60});
  draft.Clips.Add(loop);oak.Animation=loop.Name;
  var model=SaveObject(null,draft.Name,"",draft,new System.Collections.Generic.List<Source>(),false);
  var objectBrush=model.CreateBrush(p,"Forest");
  var tileBrush=model.CreateBrush(p,"Tiles",true);
  var oldBrush=new SceneBrush{Name="Old brush"};
  oldBrush.Variants.Add(new BrushVariant{PrefabId=model.Id,ImageId=art.ResourceId,Width=64,Height=52});
  p.SceneBrushes.Add(objectBrush);p.SceneBrushes.Add(tileBrush);p.SceneBrushes.Add(oldBrush);
  var map=new TilePlane{Name="Linked tiles"};scene.Maps.Add(map);
  var tile=tileBrush.Variants[1].Cell();tile.Turns=2;map.Set(4,4,tile);
  for(int i=0;i<100;i++)scene.Items.Add(objectBrush.Variants[i%2].Create(p,objectBrush,32+i*7,160));
  var first=scene.Items.First(o=>o.PrefabId==model.Id);
  var next=scene.Items.First(o=>o.PrefabId==model.Id&&o!=first);
  first.Width=57;first.Sprites[0].Weight=3;
  string firstId=first.Id,nextId=next.Id;
  var staged=model.Blueprint.Copy();
  staged.Sprites[1].Frame.Column=0;staged.Sprites[1].Solid=true;staged.ColliderWidth=14;staged.Width=72;staged.Height=80;
  staged.ObjectSpriteId=staged.Sprites[1].Id;
  var source=p.Sources.First();
  staged.Components.Add(new Link{Id=source.Id,Fields={new Setting{Name="Speed",Value="4"}}});
  int updated=p.PublishObject(model,staged,true);
  var forest=scene.Items.Where(o=>o.PrefabId==model.Id).ToArray();
  first=forest.First(o=>o.Id==firstId);next=forest.First(o=>o.Id==nextId);
  Expect(updated==100&&forest.All(o=>o.ColliderWidth==14&&o.Components.Any(c=>c.Id==source.Id&&c.Fields.Single().Value=="4")),"One object update reaches 100 painted trees including script fields");
  Expect(first.Width==57&&next.X==39&&next.SelectedSprite.Name=="Stump"&&next.CurrentFrame.Column==0,"Painted sprite choice, position and instance override survive publication");
  Expect(first.SelectedSprite.Name=="Oak"&&first.Sprites[0].Weight==3&&first.Sprites[1].Frame.Column==0&&oldBrush.Variants[0].Width==72&&oldBrush.Variants[0].Height==52, "Inherited dimensions and per-entry edits update independently");
  Expect(map.Get(4,4).Column==0&&map.Get(4,4).Solid&&map.Get(4,4).Turns==2&&tileBrush.Variants[1].Column==0,"Publishing updates linked tile crop and keeps rotation");
  var copy=first.Copy();
  copy.StartDefaultAnimation();copy.AdvanceAnimation(.065);
  Expect(copy.CurrentFrame.Column==1&&copy.UseSprite("Stump")&&copy.CurrentFrame.AssetId==other.ResourceId,"Object can animate and switch to a named atlas entry in C#");
  const string configuration="using Asteria; public class ForestLayout : Behaviour { public int Spread=64; public override void ConfigureBrush(SceneBrush brush){ brush.Radius=Spread; brush.Variants[0].Weight=8; } }";
  var brushSource=new Source{Name="ForestLayout.cs",Text=configuration};p.Sources.Add(brushSource);
  var codeLink=new Link{Id=brushSource.Id,Fields={new Setting{Name="Spread",Value="124"}}};
  var configured=model.CreateBrush(p,"Configured forest");
  ConfigureObjectBrush(model,configured,codeLink);
  Expect(configured.Radius==124&&configured.Variants[0].Weight==8,"C# configures a brush using a public object field");
  var file=Path.Combine(dir,"Object Contents","Forest.ely");
  FolderProject.Create(file,p);
  var loaded=Project.Load(file);
  try{
   var imported=loaded.Prefabs.Single(o=>o.Name==model.Name);
   Expect(imported.Blueprint.Sprites.Count==2&&loaded.Scenes[0].Maps.Single().Get(4,4).Template==imported.Id&&loaded.SceneBrushes.Single(b=>b.Grid).Variants[1].ObjectSpriteId==imported.Blueprint.Sprites[1].Id,"Object slots, grid brush and painted tile links reopen from folder project");
  }finally{loaded.Release();}
  p.PublishObject(model,model.Blueprint.Copy(),true,true);
  Expect(scene.Items.First(o=>o.Id==firstId).Width==72&&scene.Items.First(o=>o.Id==nextId).SelectedSprite.Name=="Stump","Reset restores object size while retaining painted variation");
  var empty="Empty To Delete";p.Folders.Add(empty);RefreshTree("");
  var folderCard=cards.Controls.Cast<Control>().Single(c=>Equals(c.Tag,empty));
  typeof(Control).GetMethod("OnMouseDown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
   .Invoke(folderCard,new object[]{new MouseEventArgs(MouseButtons.Left,1,12,12,0)});
  Expect(browsePath==""&&selectedFiles.Contains(empty),"Single click selects folder without entering");
  typeof(Control).GetMethod("OnMouseDoubleClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
   .Invoke(folderCard,new object[]{new MouseEventArgs(MouseButtons.Left,2,12,12,0)});
  Expect(browsePath==empty,"Double click opens folder");
  ChangeBrushFolder(empty,null);
  Expect(!p.Folders.Contains(empty),"Folder deletion removes the empty library folder");
  SetProject(Project.ClassicFixture(),null);
 }
}
