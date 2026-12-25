using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml.Serialization;

public partial class Project {
 public int StartScene=-1;
 [XmlIgnore] internal int LaunchIndex{get{return StartScene>=0&&StartScene<Scenes.Count?StartScene:Active;}}
 internal void RemoveLevel(int index){
  if(Scenes.Count<=1)throw new InvalidOperationException("The project needs at least one scene.");
  if(index==StartScene)StartScene=-1;
  else if(StartScene>index)StartScene--;
  Scenes.RemoveAt(index);
  if(Active>index)Active--;
  Active=Math.Min(Active,Scenes.Count-1);
 }
 internal void MoveLevel(int delta){
  int next=Active+delta;
  if(next<0||next>=Scenes.Count)return;
  var current=Scenes[Active];Scenes[Active]=Scenes[next];Scenes[next]=current;
  if(StartScene==next)StartScene=Active;
  else if(StartScene==Active)StartScene=next;
  Active=next;
 }
 internal Scene DuplicateLevel(){
  var previous=Scenes[Active];
  var clone=new Scene{Name=previous.Name+" (copy)",Width=previous.Width,Height=previous.Height,
    GravityX=previous.GravityX,GravityY=previous.GravityY,Camera=previous.Camera.Copy(),
    Layers=previous.Layers.Select(l=>l.Copy()).ToList()};
  for(int n=2;Scenes.Any(s=>string.Equals(s.Name,clone.Name,StringComparison.OrdinalIgnoreCase));n++)
   clone.Name=previous.Name+" ("+n+")";
  foreach(var obj in previous.Items){
   var other=obj.NewInstance();clone.Items.Add(other);
   if(previous.Camera.TargetId==obj.Id)clone.Camera.TargetId=other.Id;
  }
  foreach(var map in previous.Maps){
   clone.Maps.Add(new TilePlane{Name=map.Name,Number=map.Number,Size=map.Size,High=map.High,Low=map.Low,Storey=map.Storey,Cells=map.Cells.Select(c=>c.Copy()).ToList()});
  }
  Active=Scenes.Count;Scenes.Add(clone);return clone;
 }
}
