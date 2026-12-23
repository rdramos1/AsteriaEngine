using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Xml.Serialization;
using System.ComponentModel;

public partial class Scene {
 public Asteria.Canvas2D Canvas=new Asteria.Canvas2D();
}
namespace Asteria {
 public enum WidgetKind{Button,Text,Image,Bar,Panel}
 public enum Anchor2D{TopLeft,Top,TopRight,Left,Center,Right,BottomLeft,Bottom,BottomRight,StretchTop,StretchMiddle,StretchBottom,StretchLeft,StretchCenter,StretchRight,StretchAll}
 public sealed partial class Widget {
  public string Name{get;set;}
  public WidgetKind Kind{get;set;}
  public Anchor2D Anchor{get;set;}
  public int X{get;set;}public int Y{get;set;}
  public int Width{get;set;}public int Height{get;set;}
  public int FontSize{get;set;}
  public string Text{get;set;}
  public string ImageId{get;set;}
  public string Menu{get;set;}public string OpenMenu{get;set;}
  public bool Visible{get;set;}
  public float Value{get;set;}
  public string Tint{get;set;}
  public Widget(){Name="Button";Text="Play";Visible=true;Width=160;Height=46;FontSize=18;Value=.75f;Tint="#7261dd";}
  public RectangleF Bounds(Size size){
   float scale=Math.Min(size.Width/960f,size.Height/540f);
   if(StretchX||StretchY||PivotX>=0||PivotY>=0)return Rect(new RectangleF(Point.Empty,size),scale);
   int index=(int)Anchor;
   float x=(index%3)*.5f,y=(index/3)*.5f;
   float w=Math.Max(1,Width)*scale,h=Math.Max(1,Height)*scale;
   return new RectangleF((size.Width-w)*x+X*scale,(size.Height-h)*y+Y*scale,w,h);
  }
  public override string ToString(){return Name;}
  public Widget Copy(){return (Widget)MemberwiseClone();}
 }
 public sealed partial class Canvas2D:IDisposable {
  public string Name="Canvas";
  public bool Created;
  public override string ToString(){return "▣   "+Name;}
  public List<Widget> Widgets=new List<Widget>();
  public string Menu="";
  public byte[] FontData;
  PrivateFontCollection fonts;IntPtr bytes;
  Widget hover,pressed;
  public event Action<Widget> Click,Enter,Leave;
  public Canvas2D Copy(){return new Canvas2D{ReferenceWidth=ReferenceWidth,ReferenceHeight=ReferenceHeight,ScaleMode=ScaleMode,Match=Match,Name=Name,Created=Created,Widgets=Widgets.Select(w=>w.Copy()).ToList(),Menu=Menu,FontData=FontData};}
  public Widget Find(string name){return Widgets.FirstOrDefault(w=>w.Name==name);}
  bool Active(Widget w){return IsVisible(w);}
  public void Pointer(Point point,Size size,bool down){
   var hit=Widgets.LastOrDefault(w=>Active(w)&&w.Kind==WidgetKind.Button&&Bounds(w,size).Contains(point));
   if(hover!=hit){if(hover!=null&&Leave!=null)Leave(hover);hover=hit;if(hit!=null&&Enter!=null)Enter(hit);}
   if(down)pressed=hit;
   else if(pressed!=null){
    var before=pressed;pressed=null;
    if(hit!=null&&before==hit){if(!string.IsNullOrEmpty(hit.OpenMenu))Menu=hit.OpenMenu;if(Click!=null)Click(hit);}
   }
  }
  public void Hover(Point point,Size size){var initial=pressed;pressed=null;Pointer(point,size,false);pressed=initial;}
  FontFamily Typeface(){
   if(FontData==null||FontData.Length==0)return FontFamily.GenericSansSerif;
   if(fonts==null){
    fonts=new PrivateFontCollection();bytes=Marshal.AllocHGlobal(FontData.Length);
    Marshal.Copy(FontData,0,bytes,FontData.Length);fonts.AddMemoryFont(bytes,FontData.Length);
   }
   return fonts.Families.Length==0?FontFamily.GenericSansSerif:fonts.Families[0];
  }
  public void Draw(Graphics g,Size size,Project project){
   foreach(var w in Widgets){
    if(!Active(w))continue;
    var box=Bounds(w,size);
    Color color=Color.SlateBlue;try{color=ColorTranslator.FromHtml(w.Tint);}catch(ArgumentException){}
    if(w.Kind==WidgetKind.Image){
     var asset=project.Assets.FirstOrDefault(a=>a.ResourceId==w.ImageId||a.Name==w.ImageId);
     if(asset!=null&&!asset.Audio&&asset.Image!=null)g.DrawImage(asset.Image,box);continue;
    }
    if(w.Kind==WidgetKind.Bar){
     g.FillRectangle(Brushes.Black,box);
     using(var brush=new SolidBrush(color))g.FillRectangle(brush,box.X,box.Y,box.Width*Math.Max(0,Math.Min(1,w.Value)),box.Height);
    }else if(w.Kind!=WidgetKind.Text){
     using(var brush=new SolidBrush(w==pressed?Color.MidnightBlue:w==hover?Color.MediumPurple:color))g.FillRectangle(brush,box);
    }
    if(!string.IsNullOrEmpty(w.Text)){
     using(var font=new Font(Typeface(),Math.Max(1,Math.Min(1024,w.FontSize*Scale(size))),GraphicsUnit.Pixel))
     using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
     using(var ink=new SolidBrush(w.Kind==WidgetKind.Text?color:Color.White))g.DrawString(w.Text,font,ink,box,format);
    }
   }
  }
  public void Dispose(){if(fonts!=null)fonts.Dispose();fonts=null;if(bytes!=IntPtr.Zero)Marshal.FreeHGlobal(bytes);bytes=IntPtr.Zero;}
 }
 public abstract partial class Behaviour {public Canvas2D Canvas{get;internal set;}}
 public sealed partial class Game2D {public Canvas2D Canvas{get;private set;}}
}
