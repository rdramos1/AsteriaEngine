using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 string lastImageFolder;
 Asset BrowseImage(Asset selected,Form owner){
  using(var d=Config(BF("Choose image","Escolher imagem"),460))
  using(var thumbs=new ImageList{ImageSize=new Size(72,56),ColorDepth=ColorDepth.Depth32Bit}){
   d.ClientSize=new Size(740,460);
   var folders=Put(d,new TreeView{BackColor=ink,ForeColor=Color.WhiteSmoke,HideSelection=false},12,12,201,393);
   var images=Put(d,new ListView{BackColor=ink,ForeColor=Color.WhiteSmoke,View=View.LargeIcon,MultiSelect=false,LargeImageList=thumbs,HideSelection=false},222,46,506,359);
   images.BackColor=folders.BackColor=ink;Title(d,Ui.T("Search"),226,12,60).Font=Face(9);var find=Put(d,new TextBox(),292,15,250,22);StyleField(find);var found=Hint(d,"",560,12,168,26);found.TextAlign=ContentAlignment.MiddleRight;
   var rootNode=folders.Nodes.Add(Ui.T("Assets"));rootNode.Tag="";
   var nodes=new Dictionary<string,TreeNode>(StringComparer.OrdinalIgnoreCase){{"",rootNode}};
   Func<string,TreeNode> ensure=null;
   ensure=path=>{
    TreeNode n;if(nodes.TryGetValue(path,out n))return n;
    n=ensure(ParentBrushPath(path)).Nodes.Add(path.Split('/').Last());n.Tag=path;nodes.Add(path,n);return n;
   };
   var art=p.Assets.Where(a=>!a.Audio&&a.Name!=PlaceholderName).ToArray();
   foreach(var path in p.Folders.Concat(art.Select(a=>a.Folder??"")).Distinct().OrderBy(x=>x))ensure(path);
   Asset result=null;
   var ok=Btn(d,BF("Choose","Escolher"),601,420,127,()=>{
    if(images.SelectedItems.Count!=1)return;
    result=images.SelectedItems[0].Tag as Asset;d.DialogResult=DialogResult.OK;
   },true);
   Btn(d,BF("Import from PC…","Importar do PC…"),12,420,201,()=>{
    using(var file=new OpenFileDialog{Filter=BF("Images","Imagens")+"|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ase;*.aseprite"}){
     if(file.ShowDialog(d)!=DialogResult.OK)return;
     var added=ImportBatch(new[]{file.FileName},folders.SelectedNode==null?"":(string)folders.SelectedNode.Tag);
     result=added.OfType<Asset>().FirstOrDefault()??added.OfType<Prefab>().Select(m=>p.Assets[m.Blueprint.Art]).FirstOrDefault();if(result!=null)d.DialogResult=DialogResult.OK;
    }
   });
   var cancel=Btn(d,Ui.T("Cancel"),465,420,124,d.Close);
   d.AcceptButton=ok;d.CancelButton=cancel;
   images.SelectedIndexChanged+=delegate{ok.Enabled=images.SelectedItems.Count==1;};
   images.DoubleClick+=delegate{ok.PerformClick();};
   Action fill=()=>{
    string place=folders.SelectedNode==null?"":(string)folders.SelectedNode.Tag,term=find.Text.Trim();
    images.BeginUpdate();try{
     images.Items.Clear();thumbs.Images.Clear();
     // The files of the folder come first, then the ones in its subfolders.
     var hits=art.Where(a=>(place==""||term!=""||UnderBrushPath(a.Folder??"",place))&&(term==""||(a.Folder+"/"+a.Name).IndexOf(term,StringComparison.CurrentCultureIgnoreCase)>=0)).OrderBy(a=>(a.Folder??"")==place?0:1).ThenBy(a=>a.Folder).ThenBy(a=>a.Name).ToArray();
     found.Text=hits.Length>80?BF("80 of ","80 de ")+hits.Length:hits.Length+BF(" images"," imagens");
     var shown=hits.Take(80).ToList();if(selected!=null&&hits.Contains(selected)&&!shown.Contains(selected))shown.Insert(0,selected);
     foreach(var a in shown){
      using(var bmp=new Bitmap(72,56))
      using(var g=Graphics.FromImage(bmp)){
       var img=a.Image;var part=ThumbRegion(img);float scale=Math.Min(4,Math.Min(72f/part.Width,56f/part.Height));
       int w=Math.Max(1,(int)(part.Width*scale)),h=Math.Max(1,(int)(part.Height*scale));
       g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
       g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
       g.DrawImage(img,new Rectangle((72-w)/2,(56-h)/2,w,h),part,GraphicsUnit.Pixel);
       thumbs.Images.Add(new Bitmap(bmp));
      }
      var entry=new ListViewItem(a.Name,thumbs.Images.Count-1){Tag=a,ToolTipText=a.Folder};
      images.Items.Add(entry);if(a==selected)entry.Selected=true;
     }
    }finally{images.EndUpdate();}
    ok.Enabled=images.SelectedItems.Count==1;
   };
   folders.AfterSelect+=delegate{if(find.TextLength>0)find.Clear();else fill();};var pause=new Timer{Interval=180};pause.Tick+=delegate{pause.Stop();fill();};d.Disposed+=delegate{pause.Dispose();};find.TextChanged+=delegate{pause.Stop();pause.Start();};images.ShowItemToolTips=true;
   rootNode.Expand();folders.SelectedNode=ensure(selected!=null?selected.Folder??"":lastImageFolder!=null&&nodes.ContainsKey(lastImageFolder)?lastImageFolder:browsePath);
   folders.SelectedNode.EnsureVisible();
   PrepareTestDialog(d);d.ShowDialog(owner??this);if(result!=null)lastImageFolder=result.Folder??"";return result;
  }
 }
 void BrowseImageButton(Form d,ComboBox combo,IList<Asset> entries,int x,int y,int width=36){
  var button=Btn(d,"…",x,y,width,()=>{
   var selected=combo.SelectedIndex<0?null:entries[combo.SelectedIndex];
   var asset=BrowseImage(selected,d);
   if(asset==null)return;
   int index=entries.IndexOf(asset);if(index<0){entries=entries.Concat(new[]{asset}).ToArray();index=combo.Items.Add(asset);}
   combo.SelectedIndex=index;
  });
  hints.SetToolTip(button,BF("Browse image folders","Navegar pelas pastas de imagens"));
 }
}
