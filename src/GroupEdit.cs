using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Collections.Generic;
partial class Studio{
 readonly List<Item> groupItems=new List<Item>();
 readonly HashSet<Item> groupSet=new HashSet<Item>();
 Item[] copiedItems;
 string[] copiedArt,copiedAudio;
 Dictionary<Item,Point> groupOrigins;
 Point groupStart;
 bool GroupHit(Item o,Point q,bool extend){
  if(extend){
   var set=groupItems.ToList();
   if(o!=null&&!set.Remove(o))set.Add(o);
   SetGroup(set);return true;
  }
  if(groupItems.Count<2||o==null||!groupSet.Contains(o))return false;
  groupStart=q;groupOrigins=Roots().ToDictionary(i=>i,i=>new Point(i.X,i.Y));
  BeginBatch(Ui.T("Move selection"));if(!testing)view.Capture=true;return true;
 }
 void SetGroup(IEnumerable<Item> items){
  var members=new HashSet<Item>(scene.Items);var set=items.Where(members.Contains).Distinct().ToArray();
  SelectItem(set.LastOrDefault());groupItems.Clear();groupItems.AddRange(set);groupSet.Clear();groupSet.UnionWith(set);
  RememberSelection();objects.Invalidate();view.Invalidate();
  if(set.Length>1)Message(set.Length+Ui.T(" selected • Edit for alignment"));
 }
 static bool HasAncestor(Item i,HashSet<Item> set){for(var a=i.Parent;a!=null;a=a.Parent)if(set.Contains(a))return true;return false;}
 Item[] Roots(){var set=new HashSet<Item>(groupItems);return groupItems.Where(i=>!HasAncestor(i,set)).ToArray();}
 void DragGroup(Point q){
  int step=snap?20:1;int dx=(int)Math.Round((q.X-groupStart.X)/(double)step)*step,dy=(int)Math.Round((q.Y-groupStart.Y)/(double)step)*step;
  foreach(var pair in groupOrigins)pair.Key.SetWorld(pair.Value.X+dx,pair.Value.Y+dy);
  Sync();Changed();
 }
 void FinishGroup(){if(groupOrigins!=null){groupOrigins=null;settled=true;EndBatch();settled=false;}}
 void DrawGroup(Graphics g){
  if(groupItems.Count<2)return;
  if(groupItems.Count>48){Outlines(g,groupItems,mint);return;}
  var clip=Viewport().Clip;
  using(var pen=new Pen(mint,2/Zoom))foreach(var o in groupItems){
   int r=o.Width+o.Height;if(o.X+r<clip.Left||o.X-r>clip.Right||o.Y+r<clip.Top||o.Y-r>clip.Bottom)continue;
   var state=g.Save();g.TranslateTransform(o.X,o.Y);g.RotateTransform(o.Rotation);
   g.DrawRectangle(pen,-o.Width*.5f,-o.Height*.5f,o.Width,o.Height);g.Restore(state);
  }
 }
 // Many outlines at the same time are written straight into one picture. GDI+ would draw them one by one.
 Bitmap outlineImage;int[] outlinePixels;
 void Outlines(Graphics g,IEnumerable<Item> items,Color color){
  int w=Math.Max(1,view.Width),h=Math.Max(1,view.Height);
  if(outlineImage==null||outlineImage.Width!=w||outlineImage.Height!=h){if(outlineImage!=null)outlineImage.Dispose();outlineImage=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);outlinePixels=new int[w*h];}
  else Array.Clear(outlinePixels,0,outlinePixels.Length);
  var v=Viewport();int c=color.ToArgb();var to=outlinePixels;int thick=v.K<.5f?1:2;
  foreach(var o in items){
   RectangleF b;if(o.Rotation==0)b=new RectangleF(o.X-o.Width*.5f,o.Y-o.Height*.5f,o.Width,o.Height);else b=ItemBounds(o);
   double left=(b.X-(double)v.Cx)*v.K+v.HalfX,top=(b.Y-(double)v.Cy)*v.K+v.HalfY;if(left>=w||top>=h||left+b.Width*v.K<0||top+b.Height*v.K<0)continue;
   int x0=(int)Math.Floor(left),y0=(int)Math.Floor(top),x1=Math.Max(x0,(int)Math.Floor(left+b.Width*v.K)),y1=Math.Max(y0,(int)Math.Floor(top+b.Height*v.K)),xa=Math.Max(0,x0),xb=Math.Min(w-1,x1),ya=Math.Max(0,y0),yb=Math.Min(h-1,y1);
   for(int t=0;t<thick;t++){
    if(y0+t>=0&&y0+t<h)for(int x=xa,i=(y0+t)*w+xa;x<=xb;x++)to[i++]=c;
    if(y1-t>=0&&y1-t<h)for(int x=xa,i=(y1-t)*w+xa;x<=xb;x++)to[i++]=c;
    if(x0+t>=0&&x0+t<w)for(int y=ya,i=ya*w+x0+t;y<=yb;y++,i+=w)to[i]=c;
    if(x1-t>=0&&x1-t<w)for(int y=ya,i=ya*w+x1-t;y<=yb;y++,i+=w)to[i]=c;
   }
  }
  var data=outlineImage.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
  try{System.Runtime.InteropServices.Marshal.Copy(to,0,data.Scan0,to.Length);}finally{outlineImage.UnlockBits(data);}
  var state=g.Save();g.ResetTransform();g.DrawImageUnscaled(outlineImage,0,0);g.Restore(state);
 }
 int itemsToken;
 void DuplicateGroup(){
  if(groupItems.Count<2){Duplicate();return;}
  var old=copiedItems;var arts=copiedArt;var audio=copiedAudio;
  try{CopyGroup(false);PasteGroup(true);}finally{copiedItems=old;copiedArt=arts;copiedAudio=audio;}
 }
 void CopyGroup(){CopyGroup(true);}
 void CopyGroup(bool share){
  if(groupItems.Count==0||run!=null)return;
  var chosen=new HashSet<Item>(groupItems);var set=scene.Items.Where(i=>chosen.Contains(i)||HasAncestor(i,chosen)).ToArray();
  copiedItems=set.Select(i=>i.Copy()).ToArray();
  copiedArt=set.Select(i=>p.Assets[i.Art].ResourceId).ToArray();
  copiedAudio=set.Select(i=>i.Sound<0?null:p.Assets[i.Sound].ResourceId).ToArray();
  if(share)itemsToken=ShareItems(set);
  Message(set.Length+Ui.T(" objects copied"));
 }
 void PasteGroup(){PasteGroup(false);}
 void PasteGroup(bool local){
  if(run!=null)return;
  if(!local&&HasPack()&&(copiedItems==null||PackToken()!=itemsToken)){PastePack(browsePath,SelectedObjectFolder());return;}
  if(copiedItems==null)return;
  var clones=copiedItems.Select(i=>i.NewInstance()).ToArray();
  var ids=Enumerable.Range(0,clones.Length).ToDictionary(n=>copiedItems[n].Id,n=>clones[n].Id);
  for(int i=0;i<clones.Length;i++){
   var o=clones[i];o.Art=p.Assets.FindIndex(a=>a.ResourceId==copiedArt[i]);
   o.Sound=copiedAudio[i]==null?-1:p.Assets.FindIndex(a=>a.ResourceId==copiedAudio[i]);
   if(o.Art<0||copiedAudio[i]!=null&&o.Sound<0||o.Components.Any(l=>!p.Sources.Any(s=>s.Id==l.Id)))throw new InvalidOperationException(Ui.T("Missing copied resource"));
   string parent;o.ParentId=ids.TryGetValue(o.ParentId??"",out parent)?parent:"";
   foreach(var field in o.Components.SelectMany(a=>a.Fields))if(field.Value!=null&&ids.ContainsKey(field.Value))field.Value=ids[field.Value];
   o.SetWorld(o.X+16,o.Y+16);
  }
  Item.BindHierarchy(clones.ToList());
  BeginBatch(Ui.T("Paste objects"));
  try{scene.Items.AddRange(clones);RefreshScene(clones.Last());SetGroup(clones.Where(o=>o.Parent==null));Changed();}finally{EndBatch();}
 }
 void DeleteGroup(){
  if(groupItems.Count<=1){Remove();return;}
  var set=new HashSet<Item>(groupItems);
  foreach(var child in scene.Items.Where(i=>i.Parent!=null&&set.Contains(i.Parent)&&!set.Contains(i)))child.SetParent(null);
  scene.Items.RemoveAll(set.Contains);RefreshScene(null);Changed();
 }
 void ArrangeGroup(int mode){
  if(run!=null)return;
  var roots=Roots();if(roots.Length<2)return;
  bool horizontal=mode<3||mode==6;
  Func<Item,int> get=o=>horizontal?o.X:o.Y;
  Func<Item,double> extent=o=>{
   double angle=o.Rotation*Math.PI/180;
   return .5*(Math.Abs(Math.Cos(angle))*(horizontal?o.Width:o.Height)+Math.Abs(Math.Sin(angle))*(horizontal?o.Height:o.Width));
  };
  var list=roots.OrderBy(get).ToArray();
  double min=list.Min(o=>get(o)-extent(o)),max=list.Max(o=>get(o)+extent(o));
  double begin=get(list.First()),end=get(list.Last());
  BeginBatch(Ui.T("Align selection"));
  try{
   for(int i=0;i<list.Length;i++){
    var o=list[i];int v=(int)Math.Round(mode>=6?begin+(end-begin)*i/(list.Length-1):mode%3==0?min+extent(o):mode%3==1?(min+max)/2:max-extent(o));
    if(horizontal)o.X=v;else o.Y=v;
   }
   Sync();Changed();
  }finally{EndBatch();}
 }
 void GroupActions(ContextMenuStrip edit){
  Command(edit,Ui.T("Copy objects"),CopyGroup,"Ctrl+C",()=>run==null&&pick!=null);
  Command(edit,Ui.T("Paste objects"),PasteGroup,"Ctrl+V",()=>run==null&&(copiedItems!=null||HasPack()));
  var names=new[]{"Align left","Center horizontally","Align right","Align top","Center vertically","Align bottom","Distribute horizontally","Distribute vertically"};
  for(int i=0;i<names.Length;i++){
   int mode=i;
   Command(edit,Ui.T(names[i]),()=>ArrangeGroup(mode),"",()=>run==null&&groupItems.Count>1);
  }
 }
}
