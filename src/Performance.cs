using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows.Forms;

partial class Studio{
 struct Metrics {
  internal int Frame,Objects,Scripts,Visible,Tiles,Checks,Hits,Events;
  internal double Logic,Render,Interval;
  internal string Csv(){
   return string.Format(CultureInfo.InvariantCulture,"{0},{1:F4},{2:F4},{3:F4},{4},{5},{6},{7},{8},{9},{10}",
    Frame,Interval,Logic,Render,Objects,Scripts,Visible,Tiles,Checks,Hits,Events);
  }
 }
 readonly Metrics[] recorded=new Metrics[600];
 int observations;
 double lastElapsed;
 string profiledName="";
 void NewProfile(){
  observations=0;lastElapsed=0;
  profiledName=current.Name;
 }
 Metrics SampleAt(int index){
  int count=Math.Min(observations,recorded.Length);
  if(index<0||index>=count)throw new ArgumentOutOfRangeException("index");
  return recorded[(observations-count+index)%recorded.Length];
 }
 void ProfileFrame(){
  if(bundle!=null||frameNumber==0||run==null)return;
  if(observations!=0&&recorded[(observations-1)%recorded.Length].Frame==frameNumber)return;
  recorded[observations%recorded.Length]=new Metrics{
   Frame=frameNumber,Interval=lastElapsed,Logic=lastLogic,Render=lastPaint,
   Objects=run.Count,Scripts=live.Count,Visible=drawnCount,Tiles=cellsDrawn,Checks=physicsChecks,Hits=physicsContacts,Events=eventCount
  };
  observations++;
 }
 void DrawGraph(Graphics g,Rectangle area){
  int total=Math.Min(observations,recorded.Length);
  if(total<=0||area.Width<290||area.Height<70)return;
  using(var fill=new SolidBrush(Color.FromArgb(236,18,23,32)))g.FillRectangle(fill,area);
  area.Inflate(-9,-5);
  int n=Math.Min(total,Math.Min(120,area.Width/3));
  int baseY=area.Bottom,chartH=area.Height-25;
  using(var logicColor=new SolidBrush(Color.FromArgb(107,213,205)))
  using(var drawColor=new SolidBrush(Color.FromArgb(187,164,245)))
  using(var threshold=new Pen(Color.FromArgb(214,255,208,110))){
   g.DrawString(Ui.T("Logic"),Font,logicColor,area.Left,area.Top);
   g.DrawString(Ui.T("Draw"),Font,drawColor,area.Left+69,area.Top);
   g.DrawString(Ui.T("16.7 ms target"),Font,Brushes.Wheat,area.Right-139,area.Top);
   for(int i=0;i<n;i++){
    var sample=SampleAt(total-n+i);
    int x=area.Right-3*(n-i);
    int logic=(int)Math.Min(chartH,Math.Ceiling(sample.Logic*chartH/33.333));
    int draw=(int)Math.Min(chartH-logic,Math.Ceiling(sample.Render*chartH/33.333));
    g.FillRectangle(logicColor,x,baseY-logic,2,logic);
    g.FillRectangle(drawColor,x,baseY-logic-draw,2,draw);
   }
   g.DrawLine(threshold,area.Left,baseY-chartH/2,area.Right,baseY-chartH/2);
  }
 }
 void ExportMetrics(string file){
  if(observations==0)throw new InvalidOperationException(Ui.T("Run the game to record metrics."));
  using(var output=new StreamWriter(file,false,new System.Text.UTF8Encoding(true))){
   output.WriteLine("frame,interval_ms,logic_ms,draw_ms,objects,scripts,visible,tiles,collision_checks,contacts,events");
   for(int i=0;i<Math.Min(observations,recorded.Length);i++)output.WriteLine(SampleAt(i).Csv());
  }
 }
 void MetricsDialog(){
  using(var d=new SaveFileDialog{Title=Ui.T("Metrics for ")+profiledName,DefaultExt="csv",Filter=Ui.T("Metrics |*.csv"),FileName="performance.csv"})
   if(d.ShowDialog(this)==DialogResult.OK){
    ExportMetrics(d.FileName);Message(Ui.T("Metrics saved to ")+d.FileName);
   }
 }
 void VerifyMeasurements(string dir){
  SetProject(Project.Gardens(),null);EnterScene(scene);
  showStats=true;
  using(var image=new Bitmap(view.Width,view.Height))using(var g=Graphics.FromImage(image)){
   for(int i=0;i<36;i++){
    PushKey(Keys.D);StepOnce(true);g.ResetTransform();g.ResetClip();PaintMeasured(g);
   }
   image.Save(Path.Combine(dir,"profile.png"),System.Drawing.Imaging.ImageFormat.Png);
   g.ResetTransform();g.ResetClip();PaintMeasured(g);
  }
  Expect(observations==36&&SampleAt(35).Frame==36&&SampleAt(35).Tiles>0,"Chart ignores duplicate repaints and measures real maps");
  for(int i=37;i<=660;i++){frameNumber=i;ProfileFrame();}
  Expect(SampleAt(0).Frame==61&&SampleAt(599).Frame==660,"Ring buffer retains 600 samples in order");
  showStats=false;Toggle();
  string path=Path.Combine(dir,"profile-retention.csv");
  ExportMetrics(path);
  var rows=File.ReadAllLines(path);
  Expect(rows.Length==601&&rows[1].StartsWith("61,")&&rows[600].StartsWith("660,"),"CSV retains data after simulation stops");
  NewProfile();SetProject(Project.ClassicFixture(),null);
 }
}

