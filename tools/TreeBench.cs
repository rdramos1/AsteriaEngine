using System;
using System.Diagnostics;
using System.Drawing;
using Asteria;
class TreeBench {
 [STAThread]static void Main(string[] args){
 foreach(bool gpu in args.Length>2?new[]{true}:new[]{false,true})foreach(int n in new[]{5,250})foreach(bool scripts in new[]{false,true}){
 var p=Project.Load(args[0]);var s=p.Scenes[0];s.Items.RemoveAll(i=>i.Name!="Lantern"&&i.Layer!=-2);
 var brush=p.SceneBrushes.Find(b=>b.Name=="Canopy");
 for(int i=0;i<n;i++){var o=brush.Variants[i%3].Create(p,brush,70+i*131%820,85+i*71%370);o.Name="Tree";s.Items.Add(o);}
 s.Graphics.OpenGL=gpu;
 using(var game=new Game2D(p))using(var bmp=new Bitmap(960,540))using(var g=Graphics.FromImage(bmp)){
 if(scripts)game.Attach("Tree",()=>new OcclusionFade());
 game.Start();long sim=0,draw=0;
 var hero=game.Find("Lantern");
 for(int i=-12;i<80;i++){
 if(args.Length>1&&args[1]=="move")hero.SetWorld(340+(i+12)*3,280);
 long a=Stopwatch.GetTimestamp();game.Step(.016f);long b=Stopwatch.GetTimestamp();game.Draw(g,bmp.Size);long c=Stopwatch.GetTimestamp();
 if(i>=0){sim+=b-a;draw+=c-b;}
 }
 double f=1000.0/80/Stopwatch.Frequency;
 Console.WriteLine("{0} {1} {2} sim={3:F3} draw={4:F3}",game.Backend,n,scripts,sim*f,draw*f);
 }
 }
 }
}
