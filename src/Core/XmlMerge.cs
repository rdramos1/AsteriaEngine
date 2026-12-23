using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

// Joins the work of two people on the same project file. Things are matched by ID, not by line.
sealed class XmlMerge {
 internal readonly List<string> Clashes=new List<string>();
 static readonly string[] ids={"Id","ResourceId","SceneId","MaterialId"};
 static XmlElement Root(byte[] data){
  if(data==null)return null;var doc=new XmlDocument{XmlResolver=null};
  using(var input=new MemoryStream(data))using(var reader=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null}))doc.Load(reader);
  return doc.DocumentElement;
 }
 internal static byte[] Text(XmlNode node){
  using(var data=new MemoryStream()){
   // One thing per line, so Git shows and stores only what changed.
   using(var writer=XmlWriter.Create(data,new XmlWriterSettings{Encoding=new UTF8Encoding(false),Indent=true,IndentChars=" ",NewLineChars="\n",NewLineHandling=NewLineHandling.Entitize,OmitXmlDeclaration=true}))node.WriteTo(writer);
   return data.ToArray();
  }
 }
 internal static string Identity(byte[] data){
  try{var root=Root(data);foreach(var n in ids)if(root[n]!=null)return root[n].InnerText;}catch(XmlException){}
  return "";
 }
 internal byte[] Join(byte[] old,byte[] mine,byte[] theirs){
  var a=Root(mine);var result=Merge(Root(old),a,Root(theirs),a.OwnerDocument,a.Name);return Text(result);
 }
 static bool Same(XmlElement a,XmlElement b){return a==null?b==null:b!=null&&a.OuterXml==b.OuterXml;}
 static string Key(XmlElement e){
  if(e.HasAttribute("X")&&e.HasAttribute("Y"))return e.Name+"|"+e.GetAttribute("X")+","+e.GetAttribute("Y");
  foreach(var name in new[]{"ref","id","plane"})if(e.HasAttribute(name))return e.Name+"|"+e.GetAttribute(name);
  if(e.HasAttribute("chunk"))return e.Name+"|"+e.GetAttribute("chunk");
  if(e.HasAttribute("Column")&&e.HasAttribute("Row"))return e.Name+"|"+e.GetAttribute("Column")+","+e.GetAttribute("Row");
  foreach(var name in ids)if(e[name]!=null)return e.Name+"|"+e[name].InnerText;
  if(e.Name=="string"&&!e.ChildNodes.OfType<XmlElement>().Any())return "string|"+e.InnerText;
  return null;
 }
 // Children with a clear identity. Null when the list only makes sense as a whole, like animation frames.
 static Dictionary<string,XmlElement> Parts(XmlElement e){
  var map=new Dictionary<string,XmlElement>();if(e==null)return map;
  if(e.ChildNodes.OfType<XmlText>().Any()||e.ChildNodes.OfType<XmlCDataSection>().Any())return null;
  var all=e.ChildNodes.OfType<XmlElement>().ToArray();var names=all.GroupBy(c=>c.Name).ToDictionary(g=>g.Key,g=>g.Count());
  foreach(var c in all){
   var key=Key(c);
   if(key==null){if(names[c.Name]>1&&c["Name"]!=null)key=c.Name+"|"+c["Name"].InnerText;else if(names[c.Name]==1)key=c.Name;else return null;}
   if(map.ContainsKey(key))return null;map.Add(key,c);
  }
  return map;
 }
 static string Label(XmlElement e){
  foreach(var n in new[]{"Nome","Name"})if(e[n]!=null)return e[n].InnerText;return e.Name;
 }
 XmlElement Merge(XmlElement old,XmlElement mine,XmlElement theirs,XmlDocument doc,string where){
  if(Same(mine,theirs)||Same(old,theirs))return mine;
  if(Same(old,mine))return (XmlElement)doc.ImportNode(theirs,true);
  var a=Parts(mine);var b=Parts(theirs);var o=Parts(old);
  if(a==null||b==null||o==null||a.Count+b.Count==0&&mine.InnerText!=theirs.InnerText){Clashes.Add(where);return mine;}
  var result=doc.CreateElement(mine.Name);
  foreach(var name in mine.Attributes.Cast<XmlAttribute>().Concat(theirs.Attributes.Cast<XmlAttribute>()).Select(x=>x.Name).Distinct()){
   string x=mine.HasAttribute(name)?mine.GetAttribute(name):null,y=theirs.HasAttribute(name)?theirs.GetAttribute(name):null,z=old!=null&&old.HasAttribute(name)?old.GetAttribute(name):null;
   var value=x==y||y==z?x:x==z?y:x??y;if(x!=y&&x!=z&&y!=z&&name!="hash")Clashes.Add(where+" / "+name);
   if(value!=null)result.SetAttribute(name,value);
  }
  foreach(var pair in a){
   XmlElement before,other;o.TryGetValue(pair.Key,out before);
   if(b.TryGetValue(pair.Key,out other)){result.AppendChild(Merge(before,pair.Value,other,doc,where+" / "+Label(pair.Value)));continue;}
   if(before!=null&&Same(before,pair.Value))continue; // Removed there and untouched here.
   result.AppendChild(pair.Value.CloneNode(true));
  }
  // What only the other person has keeps its neighbours when possible.
  XmlNode last=null;var placed=new Dictionary<string,XmlNode>();
  foreach(XmlElement c in result.ChildNodes.OfType<XmlElement>())placed[Key(c)??c.Name]=c;
  foreach(var pair in b){
   XmlElement before;
   if(a.ContainsKey(pair.Key)){XmlNode spot;if(placed.TryGetValue(pair.Key,out spot))last=spot;continue;}
   if(o.TryGetValue(pair.Key,out before)&&Same(before,pair.Value))continue; // Removed here and untouched there.
   var node=doc.ImportNode(pair.Value,true);if(last!=null&&last.ParentNode==result)result.InsertAfter(node,last);else result.AppendChild(node);last=node;
  }
  return result;
 }
}
