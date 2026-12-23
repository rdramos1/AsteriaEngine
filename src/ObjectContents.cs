using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 ObjectSprite AddObjectSprite(Item draft,Asset image){
  string basis=Path.GetFileNameWithoutExtension(image.Name);
  string name=basis;
  for(int n=2;draft.Sprites.Any(s=>String.Equals(s.Name,name,StringComparison.OrdinalIgnoreCase));n++)name=basis+" "+n;
  var sprite=new ObjectSprite{Name=name,Frame=new SpriteFrame{AssetId=image.ResourceId}};
  if(AseFile.IsArt(image.Name)){
   var document=new AseFile(image.Data,image.ResourceId);
   foreach(var clip in document.clips){
    var copy=clip.Copy();
    var baseName=name+"/"+copy.Name;
    copy.Name=baseName;
    for(int n=2;draft.Clips.Any(c=>String.Equals(c.Name,copy.Name,StringComparison.OrdinalIgnoreCase));n++)copy.Name=baseName+" "+n;
    draft.Clips.Add(copy);
    if(sprite.Animation==""){
     sprite.Animation=copy.Name;
     sprite.Frame=copy.Frames[0].Copy();
    }
   }
  }
  draft.Sprites.Add(sprite);
  if(draft.Sprites.Count==1)draft.ObjectSpriteId=sprite.Id;
  return sprite;
 }
 void SelectObjectSprite(){
  if(pick==null||pick.Sprites.Count==0)return;
  using(var d=Config(BF("Object sprite","Imagem do objeto"),142)){
   var target=pick;
   var list=Put(d,new GraphiteCombo(),12,14,345,28);InitList(list);
   list.Items.Add(BF("Base sprite","Imagem base"));
   list.Items.AddRange(target.Sprites.Cast<object>().ToArray());
   list.SelectedIndex=target.SelectedSprite==null?0:list.Items.IndexOf(target.SelectedSprite);
   Btn(d,Ui.T("Apply"),210,82,146,()=>{
    var sprite=list.SelectedItem as ObjectSprite;
    target.ObjectSpriteId=sprite==null?"":sprite.Id;target.SpriteSelectionOverride=true;target.StopAnimation();Changed();view.Invalidate();d.Close();
   },true);d.ShowDialog(this);
  }
 }
 bool EditObjectSprites(Item item,Form owner){
  var draft=item.Copy();
  var art=p.Assets.Where(a=>!a.Audio&&a.Name!=PlaceholderName).ToArray();
  using(var d=Config(BF("Object contents","Conteúdo do objeto"),480)){
   d.ClientSize=new Size(870,480);
   var entries=Put(d,new ListBox{BackColor=ink,ForeColor=Color.WhiteSmoke,IntegralHeight=false},14,42,227,320);
   var library=Put(d,new TreeView{BackColor=ink,ForeColor=Color.WhiteSmoke,HideSelection=false},634,42,222,320);
   Title(d,BF("Sprite entries","Entradas de imagem"),14,12,220);
   Title(d,Ui.T("Assets"),634,12,222);
   var sourceRoot=library.Nodes.Add(Ui.T("Assets"));
   var paths=new Dictionary<string,TreeNode>{{"",sourceRoot}};
   Func<string,TreeNode> inside=null;
   inside=path=>{
    TreeNode node;
    if(paths.TryGetValue(path,out node))return node;
    node=inside(ParentBrushPath(path)).Nodes.Add(path.Split('/').Last());paths.Add(path,node);return node;
   };
   foreach(var image in art.OrderBy(a=>a.Folder).ThenBy(a=>a.Name))inside(image.Folder??"").Nodes.Add(new TreeNode(image.Name){Tag=image});
   sourceRoot.Expand();
   var panelEdit=Put(d,new Panel(),256,42,359,356);
   var field=Put(panelEdit,new TextBox(),0,0,359,27);StyleField(field);
   var combo=Put(panelEdit,new GraphiteCombo(),0,38,309,28);InitList(combo);
   combo.Items.AddRange(art.Cast<object>().ToArray());BrowseImageButton(d,combo,art,570,79,44);
   var display=Put(panelEdit,new Surface(),0,78,359,134);display.BackColor=ink;
   var numbers=new NumericUpDown[5];
   string[] labels={Ui.T("Columns"),Ui.T("Rows"),BF("Column","Coluna"),BF("Row","Linha"),Ui.T("Weight")};
   for(int n=0;n<numbers.Length;n++){
    int min=n<4?1:0,max=n<4?1024:10000;
    Title(panelEdit,labels[n],72*n,218,71);
    numbers[n]=Put(panelEdit,new NumericUpDown{Minimum=min,Maximum=max,Value=1},72*n,242,66,26);
   }
   var solid=Put(panelEdit,new CheckBox{Text=Ui.T("Solid tile")},0,273,145,26);
   var activeSprite=Put(panelEdit,new CheckBox{Text=BF("Default sprite","Imagem padrão")},165,273,188,26);
   Title(panelEdit,BF("Animation","Animação"),0,308,82);
   var clip=Put(panelEdit,new GraphiteCombo(),86,305,271,28);InitList(clip);
   ObjectSprite selected=null;
   bool loading=false;
   Action refreshClips=()=>{
    clip.Items.Clear();clip.Items.Add(BF("None","Nenhuma"));
    clip.Items.AddRange(draft.Clips.Select(c=>(object)c.Name).ToArray());
    int index=selected==null?0:clip.Items.IndexOf(selected.Animation);
    clip.SelectedIndex=Math.Max(0,index);
   };
   Action commit=()=>{
    if(loading||selected==null)return;
    var image=combo.SelectedItem as Asset;
    if(image==null)return;
    int cols=Math.Min((int)numbers[0].Value,image.Image.Width),rows=Math.Min((int)numbers[1].Value,image.Image.Height);
    loading=true;
    try{
     numbers[0].Value=cols;numbers[1].Value=rows;
     numbers[2].Maximum=cols;numbers[3].Maximum=rows;
     selected.Name=field.Text.Trim();selected.Frame.AssetId=image.ResourceId;
     selected.Frame.Columns=cols;selected.Frame.Rows=rows;
     selected.Frame.Column=(int)numbers[2].Value-1;selected.Frame.Row=(int)numbers[3].Value-1;
     selected.Weight=(int)numbers[4].Value;selected.Solid=solid.Checked;
     selected.Animation=clip.SelectedIndex>0?(string)clip.SelectedItem:"";
     if(activeSprite.Checked)draft.ObjectSpriteId=selected.Id;
     else if(draft.ObjectSpriteId==selected.Id)draft.ObjectSpriteId="";
     display.Invalidate();entries.Invalidate();
    }finally{loading=false;}
   };
   Action load=()=>{
    selected=entries.SelectedItem as ObjectSprite;
    loading=true;
    try{
     panelEdit.Enabled=selected!=null;
     field.Text=selected==null?"":selected.Name;
     if(selected==null){refreshClips();display.Invalidate();return;}
     var f=selected.Frame;var current=p.Assets.FirstOrDefault(a=>a.ResourceId==f.AssetId);if(current!=null&&!combo.Items.Contains(current))combo.Items.Add(current);combo.SelectedItem=current;
     numbers[0].Value=f.Columns;numbers[1].Value=f.Rows;
     numbers[2].Maximum=f.Columns;numbers[3].Maximum=f.Rows;
     numbers[2].Value=f.Column+1;numbers[3].Value=f.Row+1;numbers[4].Value=selected.Weight;
     solid.Checked=selected.Solid;activeSprite.Checked=draft.ObjectSpriteId==selected.Id;
     refreshClips();display.Invalidate();
    }finally{loading=false;}
   };
   Action<Asset> add=a=>{
    if(a==null)return;
    if(!combo.Items.Contains(a)){art=art.Concat(new[]{a}).ToArray();combo.Items.Add(a);inside(a.Folder??"").Nodes.Add(new TreeNode(a.Name){Tag=a});}
    var sprite=AddObjectSprite(draft,a);entries.Items.Add(sprite);entries.SelectedItem=sprite;
   };
   entries.DrawMode=DrawMode.OwnerDrawFixed;entries.ItemHeight=26;
   entries.DrawItem+=(s,e)=>{
    e.DrawBackground();
    if(e.Index>=0)TextRenderer.DrawText(e.Graphics,((ObjectSprite)entries.Items[e.Index]).Name,entries.Font,e.Bounds,Color.WhiteSmoke,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
    e.DrawFocusRectangle();
   };
   foreach(var sprite in draft.Sprites)entries.Items.Add(sprite);
   entries.SelectedIndexChanged+=delegate{load();};
   field.TextChanged+=delegate{commit();};combo.SelectedIndexChanged+=delegate{commit();};
   foreach(var n in numbers)n.ValueChanged+=delegate{commit();};
   clip.SelectedIndexChanged+=delegate{commit();};solid.CheckedChanged+=delegate{commit();};activeSprite.CheckedChanged+=delegate{commit();};
   display.Paint+=(s,e)=>{
    if(selected==null)return;
    var asset=combo.SelectedItem as Asset;
    if(asset==null)return;
    var region=selected.Frame.Region(asset.Image);
    if(region.Width<1||region.Height<1)return;
    float zoom=Math.Min((display.Width-8f)/region.Width,(display.Height-8f)/region.Height);
    float w=region.Width*zoom,h=region.Height*zoom;
    e.Graphics.InterpolationMode=InterpolationMode.NearestNeighbor;e.Graphics.PixelOffsetMode=PixelOffsetMode.Half;
    e.Graphics.DrawImage(asset.Image,new RectangleF((display.Width-w)/2,(display.Height-h)/2,w,h),region,GraphicsUnit.Pixel);
   };
   entries.AllowDrop=true;
   library.ItemDrag+=(s,e)=>{var node=e.Item as TreeNode;if(node!=null&&node.Tag is Asset)library.DoDragDrop(node.Tag,DragDropEffects.Copy);};
   entries.DragOver+=(s,e)=>e.Effect=e.Data.GetDataPresent(typeof(Asset))?DragDropEffects.Copy:DragDropEffects.None;
   entries.DragDrop+=(s,e)=>Safe(()=>add(e.Data.GetData(typeof(Asset)) as Asset));
   library.NodeMouseDoubleClick+=(s,e)=>Safe(()=>add(e.Node.Tag as Asset));
   Btn(d,BF("+ Image","+ Imagem"),14,372,105,()=>add(BrowseImage(null,d)));
   Btn(d,Ui.T("Remove"),126,372,115,()=>{
    if(selected==null)return;
    if(draft.ObjectSpriteId==selected.Id)draft.ObjectSpriteId="";
    draft.Sprites.Remove(selected);entries.Items.Remove(selected);load();
   });
   Title(d,BF("Drag images into the list","Arraste imagens para a lista"),635,373,222);
   d.CancelButton=Btn(d,Ui.T("Cancel"),575,425,130,d.Close);
   d.AcceptButton=Btn(d,Ui.T("Apply"),718,425,138,()=>{
    commit();p.CheckFrames(draft);
    item.Sprites=draft.Sprites;item.ObjectSpriteId=draft.ObjectSpriteId;item.Clips=draft.Clips;item.StopAnimation();
    d.DialogResult=DialogResult.OK;
   },true);
   if(entries.Items.Count>0)entries.SelectedIndex=0;else load();
   PrepareTestDialog(d);return d.ShowDialog(owner)==DialogResult.OK;
  }
 }
}

