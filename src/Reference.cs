using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Studio {
 sealed class Article {
  internal string Title,Content;
  public override string ToString(){return Title;}
  internal bool Contains(string query){
   return Title.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||Content.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0;
  }
 }
 static List<Article> ReadReference(string resource){
  var chapters=new List<Article>();Article chapter=null;
  using(var input=typeof(Studio).Assembly.GetManifestResourceStream(resource))
  using(var reader=new StreamReader(input,System.Text.Encoding.UTF8)){
   string line;
   while((line=reader.ReadLine())!=null){
    if(line.StartsWith("## ")){
     chapter=new Article{Title=line.Substring(3),Content=""};
     chapters.Add(chapter);
    }else if(chapter!=null&&!line.StartsWith("```")){
     chapter.Content+=line.Replace("**","").Replace("`","").Replace("### ","")+Environment.NewLine;
    }
   }
  }
  return chapters;
 }
 void OpenReference(IWin32Window owner,string initial="",bool manual=false,string capture=null){
  var chapters=ReadReference(manual?"Asteria.Manual.md":"Asteria.API.md");
  using(var f=Config(manual?Ui.T("Editor manual"):Ui.T("C# reference"),576)){
   f.ClientSize=new Size(934,576);f.MinimumSize=new Size(804,480);f.FormBorderStyle=FormBorderStyle.Sizable;f.MaximizeBox=true;
   Title(f,manual?"MANUAL   /   @VERSION@":Ui.T("C# API   /   @VERSION@"),17,12,236).ForeColor=mint;
   var header=Title(f,"",291,12,620);header.ForeColor=mint;header.AutoEllipsis=true;
   header.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;
   var search=Put(f,new TextBox{BorderStyle=BorderStyle.FixedSingle},16,50,202,27);search.BackColor=ink;
   Btn(f,"×",227,46,42,()=>{search.Clear();search.Focus();});
   var list=Put(f,new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false},16,89,253,427);list.BackColor=ink;
   list.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom;
   var content=Put(f,new RichTextBox{BorderStyle=BorderStyle.None,ReadOnly=true,DetectUrls=false,HideSelection=false,WordWrap=true,ScrollBars=RichTextBoxScrollBars.Vertical},291,50,626,466);
   content.Font=new Font("Segoe UI",10);content.BackColor=ink;content.ForeColor=Color.Gainsboro;content.Anchor=(AnchorStyles)15;
   Title(f,Ui.T("Ctrl+F   Search       F3   Next match"),16,530,395).Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
   var close=Btn(f,Ui.T("Close    Esc"),784,527,136,()=>f.Close(),true);close.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;f.CancelButton=close;
   Action<bool> highlight=next=>{
    if(search.TextLength==0)return;
    int start=next?content.SelectionStart+content.SelectionLength:0;
    int found=content.Find(search.Text,start,RichTextBoxFinds.None);
    if(found<0&&next)found=content.Find(search.Text,0,RichTextBoxFinds.None);
    if(found>=0)content.ScrollToCaret();
   };
   list.SelectedIndexChanged+=(s,e)=>{
    var chapter=list.SelectedItem as Article;if(chapter==null)return;
    header.Text=chapter.Title;content.Text=chapter.Content.TrimEnd();
    int offset=0;
    foreach(var line in content.Lines){
     if(line.StartsWith("    ")){content.Select(offset,line.Length);content.SelectionColor=Color.FromArgb(153,234,211);}
     offset+=line.Length+1;
    }
    content.Select(0,0);content.ScrollToCaret();highlight(false);
   };
   Action filter=()=>{
    list.BeginUpdate();
    list.Items.Clear();foreach(var chapter in chapters)if(chapter.Contains(search.Text))list.Items.Add(chapter);
    list.EndUpdate();
    if(list.Items.Count==0){header.Text=Ui.T("No results");content.Text=Ui.T("Try another term or clear the filter.");}
    else list.SelectedIndex=0;
   };
   search.TextChanged+=(s,e)=>filter();
   f.KeyPreview=true;f.KeyDown+=(s,e)=>{
    if(e.KeyData==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();}
    else if(e.KeyCode==Keys.F3)highlight(true);
    else return;
    e.SuppressKeyPress=true;
   };
   if(initial.Length==0)filter();else search.Text=initial;
   if(testing&&capture!=null){
    f.Opacity=0;f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-30000,-30000);f.Show();
    using(var bmp=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(bmp,new Rectangle(Point.Empty,f.Size));PrintSource(content,bmp,f);bmp.Save(capture);}
    f.Close();
   }else f.ShowDialog(owner);
  }
 }
 void VerifyReference(string dir){
  var articles=ReadReference("Asteria.API.md");
  Expect(articles.Count>=12&&articles.Any(a=>a.Contains("spawn"))&&articles.Any(a=>a.Contains("LoadScene")),"Searchable offline API embedded in executable");
  Expect(ReadReference("Asteria.Manual.md").Any(a=>a.Contains("history")),"Built-in editor manual");
  OpenReference(this,"Spawn",false,Path.Combine(dir,"reference.png"));
 }
}

