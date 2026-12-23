using System;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Media;
using System.Windows.Forms;
using System.Collections.Generic;
using System.ComponentModel;

public partial class Asset {
 public string Folder="";
 public string Name;
 public byte[] Data;
 public bool Audio;

 public override string ToString(){return (Audio?"♫   ":"▧   ")+Name;}
 public void Decode(){
  if(Data==null||Data.Length==0)throw new InvalidDataException("Empty asset: "+Name);
  if(Audio){new SampleClip(Data);return;}
  var bitmapData=Data;
  if(AseFile.IsArt(Name)&&!Missing)bitmapData=derived??new AseFile(Data,ResourceId).png;
  using(var ms=new MemoryStream(bitmapData,false))
  using(var img=System.Drawing.Image.FromStream(ms)){
   if(img.Width>16384||img.Height>16384||(long)img.Width*img.Height>67108864)
    throw new InvalidDataException("Image exceeds 64 megapixels or 16384 pixels on one side: "+Name);
   Bitmap decoded=new Bitmap(img.Width,img.Height,PixelFormat.Format32bppPArgb);
   try{
    using(var g=Graphics.FromImage(decoded)){
     g.CompositingMode=CompositingMode.SourceCopy;
     g.DrawImageUnscaled(img,0,0);
    }
   }catch{decoded.Dispose();throw;}
   if(decodedImage!=null)decodedImage.Dispose();decodedImage=decoded;
  }
 }
}
public partial class Item {
 bool? solid;
 public bool Collidable {get{return solid??(LegacyName(LegacyRole)=="Wall"||LegacyName(LegacyRole)=="Player");}set{solid=value;}}
 public bool IsTrigger;
 public int ColliderWidth,ColliderHeight,OffsetX,OffsetY;
 [XmlIgnore] public int BoxWidth{get{return ColliderWidth>0?ColliderWidth:Width;}}
 [XmlIgnore] public int BoxHeight{get{return ColliderHeight>0?ColliderHeight:Height;}}
 public List<Link> Components=new List<Link>();
 [Browsable(false)]public string Script{get;set;}
 [XmlElement("Nome")]public string Name{get;set;}

 [XmlElement("Largura")]public int Width{get;set;}
 [XmlElement("Altura")]public int Height{get;set;}
 [XmlElement("Camada")]public int Layer{get;set;}
 [DisplayName("Rotation (°)")][XmlElement("Grau")]public int Rotation{get{return lr+(Parent==null?0:Parent.Rotation);}set{lr=value-(Parent==null?0:Parent.Rotation);}}
 [Browsable(false)][XmlElement("Papel")]public string LegacyRole{get;set;}
 [Browsable(false)]public int Art,Sound=-1;
 public override string ToString(){return Layer+"    "+Name;}
 public Item Copy(){var o=(Item)MemberwiseClone();DetachCopy(o);o.Animator=Animator.Copy();o.Body=Body.Copy();o.Clips=Clips.Select(c=>c.Copy()).ToList();o.StopAnimation();o.Sprites=Sprites.Select(s=>s.Copy()).ToList();o.Components=Components.Select(c=>c.Copy()).ToList();return o;}
}
public partial class Scene {
 public int Width=960,Height=540;
 public string Name;
 public List<Item> Items=new List<Item>();
 public override string ToString(){return Name;}
}
public partial class Project {
 public List<Source> Sources=new List<Source>();
 public List<string> Folders=new List<string>();
 public List<Asset> Assets=new List<Asset>();
 public List<Scene> Scenes=new List<Scene>();
 public int Active;
 public Asset Add(string name,byte[] data,bool audio){
  var a=new Asset{Name=name,Data=data,Audio=audio};a.Decode();Assets.Add(a);return a;
 }
 public Item Place(int art,int x,int y,int width,int height,int layer,string role){
  var o=new Item{Name=Path.GetFileNameWithoutExtension(Assets[art].Name),Art=art,X=x,Y=y,Width=width,Height=height,Layer=layer,LegacyRole=role};
  Scenes[Active].Items.Add(o);return o;
 }

 public static Project ClassicFixture(){
  var p=new Project();p.Scenes.Add(new Scene{Name="01   •   Moonlit Cove"});
  for(int i=0;i<5;i++){
   using(var bmp=new Bitmap(i==0?960:128,i==0?540:128))
   using(var g=Graphics.FromImage(bmp))
   using(var ms=new MemoryStream()){
    g.SmoothingMode=SmoothingMode.AntiAlias;
    if(i==0){
     using(var b=new LinearGradientBrush(new Point(0,0),new Point(960,540),Color.FromArgb(14,45,83),Color.FromArgb(17,125,136)))g.FillRectangle(b,0,0,960,540);
     var rng=new Random(4);
     using(var pen=new Pen(Color.FromArgb(55,151,255,244),2))
     for(int j=0;j<350;j++){int x=rng.Next(960),y=rng.Next(540);g.DrawArc(pen,x,y,17,7,15,145);}
    }
    if(i==1){
     var rng=new Random(8);
     for(int k=0;k<4;k++){
      Brush b=new Brush[]{Brushes.MediumTurquoise,Brushes.Bisque,Brushes.SeaGreen,Brushes.MediumSeaGreen}[k];
      for(int j=0;j<7;j++){
       double a=j*Math.PI*2/7;
       int r=38-k*5;g.FillEllipse(b,64+(int)(Math.Cos(a)*24)-r,64+(int)(Math.Sin(a)*20)-r,2*r,2*r);
      }
     }
     for(int j=0;j<14;j++){int x=rng.Next(34,83),y=rng.Next(37,80);g.FillEllipse(Brushes.DarkSlateGray,x,y,15,17);g.FillEllipse(Brushes.YellowGreen,x,y,14,12);}
    }
    if(i==2){
     g.FillPolygon(Brushes.Coral,new[]{new Point(6,82),new Point(122,82),new Point(95,111),new Point(26,111)});
     g.FillPolygon(Brushes.Ivory,new[]{new Point(58,6),new Point(58,76),new Point(8,76)});
     g.FillPolygon(Brushes.Gold,new[]{new Point(65,20),new Point(115,76),new Point(65,76)});
    }
    if(i==3){
     g.FillPolygon(Brushes.Gold,new[]{new Point(64,2),new Point(110,62),new Point(64,126),new Point(18,62)});
     g.FillPolygon(Brushes.LemonChiffon,new[]{new Point(64,2),new Point(64,78),new Point(18,62)});
     g.FillPolygon(Brushes.Orange,new[]{new Point(64,126),new Point(64,78),new Point(110,62)});
    }
    if(i==4){g.FillEllipse(Brushes.IndianRed,6,6,116,116);g.FillEllipse(Brushes.MidnightBlue,16,16,96,96);g.FillEllipse(Brushes.Salmon,42,42,44,44);}
    bmp.Save(ms,ImageFormat.Png);p.Add(new[]{"Ocean","Island","Sailboat","Crystal","Mine"}[i]+".png",ms.ToArray(),false);
   }
  }
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){
   foreach(int n in new[]{0x46464952,11060,0x45564157,0x20746d66,16,65537,22050,44100,1048578,0x61746164,11024})w.Write(n);
   for(int j=0;j<5512;j++)w.Write((short)(12000*Math.Sin(j*.25)*(1-j/5512.0)));
   p.Add("Bell.wav",ms.ToArray(),true);
  }
  p.Place(0,480,270,960,540,-1,"Scenery");
  p.Place(1,135,95,245,213,0,"Scenery");p.Place(1,845,408,235,220,0,"Scenery");p.Place(1,445,470,136,128,0,"Scenery");
  foreach(var island in p.Scenes[0].Items.Skip(1)){
   island.Collidable=true;island.ColliderWidth=island.Width*84/100;island.ColliderHeight=island.Height*82/100;
  }
  for(int j=0;j<5;j++)p.Place(3,140+j*165,new[]{385,180,310,115,213}[j],40,40,1,"Pickup").Sound=5;
  p.Place(4,388,242,44,44,1,"Hazard");p.Place(4,620,365,44,44,1,"Hazard");
  p.Folders.AddRange(new[]{"Sprites","Sounds","Scripts"});
  foreach(var a in p.Assets)a.Folder=a.Audio?"Sounds":"Sprites";
  var src=new Source{Name="Sailboat.cs",Folder="Scripts",Text=Source.Template("Sailboat")};p.Sources.Add(src);
  p.Place(2,230,273,88,88,2,"Player").Components.Add(new Link{Id=src.Id});
  var boat=p.Scenes[0].Items.Last();boat.ColliderWidth=64;boat.ColliderHeight=54;boat.OffsetY=4;
  return p;
 }
}










