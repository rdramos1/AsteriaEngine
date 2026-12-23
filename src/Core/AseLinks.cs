using System;
using System.IO;
using System.Linq;
using System.ComponentModel;

public partial class Item {
 [Browsable(false)] public string AseResource,AseVersion;
}
public sealed class AseSlice {
 public string Name;
 public int Frame,X,Y,Width,Height;
 public bool HasPivot;
 public int PivotX,PivotY;
}
public partial class Asset {
 public System.Collections.Generic.List<AseSlice> Slices=new System.Collections.Generic.List<AseSlice>();
 public bool ShouldSerializeSlices(){return Slices!=null&&Slices.Count!=0;}
 [Browsable(false)] public string ArtSourceHash,ArtCacheHash;
 internal byte[] derived;
}
public partial class Project {
 internal void RefreshAse(Asset a,AseFile art){
  a.Slices=art.slices;
  var revision=AseFile.Hash(a.Data);
  foreach(var o in Prefabs.Select(t=>t.Blueprint).Concat(Scenes.SelectMany(s=>s.Items))){
   if(o.AseResource!=a.ResourceId||o.AseVersion==revision||o.Art!=Assets.IndexOf(a))continue;
   if(o.Clips.Any(c=>c.Frames.Any(f=>f.AssetId!=a.ResourceId)))continue;
   art.Bind(o,a);
  }
 }
}