using System;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;

partial class Studio {
 sealed class LineNumbers:Control {
  readonly RichTextBox source;
  internal LineNumbers(RichTextBox editor){
   source=editor;DoubleBuffered=true;TabStop=false;
   editor.VScroll+=(s,e)=>Invalidate();editor.Resize+=(s,e)=>Invalidate();
   editor.TextChanged+=(s,e)=>Invalidate();editor.SelectionChanged+=(s,e)=>Invalidate();
   editor.MouseWheel+=(s,e)=>Invalidate();
  }
  protected override void OnPaint(PaintEventArgs e){
   if(source.IsDisposed||!source.IsHandleCreated)return;
   var starting=source.GetLineFromCharIndex(source.GetCharIndexFromPosition(Point.Empty));
   var active=source.GetLineFromCharIndex(source.SelectionStart);
   int height=source.Font.Height;
   for(int i=starting;i<starting+Height/Math.Max(1,height)+4;i++){
    int ch=source.GetFirstCharIndexFromLine(i);if(ch<0)break;
    var pos=source.GetPositionFromCharIndex(ch);
    if(pos.Y>=Height)break;
    TextRenderer.DrawText(e.Graphics,(i+1).ToString(),source.Font,new Rectangle(0,pos.Y,Width-4,height),
     i==active?Color.FromArgb(205,192,255):Color.FromArgb(127,138,161),TextFormatFlags.Right|TextFormatFlags.NoPadding);
   }
  }
 }
 static bool GoToCode(RichTextBox editor,int line,int column){
  if(line<1||column<1)return false;
  int start=editor.GetFirstCharIndexFromLine(line-1);if(start<0)return false;
  int end=editor.GetFirstCharIndexFromLine(line);
  if(end<0)end=editor.TextLength;else end=Math.Max(start,end-1);
  editor.Select(start+Math.Min(end-start,column-1),0);editor.ScrollToCaret();editor.Focus();return true;
 }
 static bool NextCode(RichTextBox editor,string find,bool backwards){
  if(string.IsNullOrEmpty(find))return false;
  string text=editor.Text;
  int start=editor.SelectionStart;
  var cmp=StringComparison.OrdinalIgnoreCase;
  int found;
  if(backwards){
   found=start==0?-1:text.LastIndexOf(find,start-1,cmp);
   if(found<0)found=text.LastIndexOf(find,cmp);
  }else{
   found=text.IndexOf(find,start+editor.SelectionLength,cmp);
   if(found<0)found=text.IndexOf(find,cmp);
  }
  if(found<0)return false;
  editor.Select(found,find.Length);editor.ScrollToCaret();return true;
 }
 void EditorTools(Form f,RichTextBox editor,TextBox log,Button compile){
  var margin=Put(f,new LineNumbers(editor),14,92,56,377);
  margin.BackColor=Color.FromArgb(25,26,34);
  margin.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left;
  editor.SetBounds(71,92,773,377);editor.HideSelection=false;
  var find=Put(f,new TextBox{BorderStyle=BorderStyle.FixedSingle},16,55,207,27);find.BackColor=ink;
  var status=Title(f,"Ctrl+F buscar   •   F3 próxima   •   F6 compilar",402,53,436);status.ForeColor=dim;
  Action<bool> search=back=>{
   bool found=NextCode(editor,find.Text,back);
   status.Text=found?"Linha "+(1+editor.GetLineFromCharIndex(editor.SelectionStart))+"    •    F3 próxima   /   Shift+F3 anterior":"Nenhuma ocorrência";
  };
  Btn(f,"Anterior",230,50,78,()=>search(true));
  Btn(f,"Próxima",314,50,78,()=>search(false));
  find.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){search(e.Shift);e.SuppressKeyPress=true;}};
  log.DoubleClick+=(s,e)=>{
   int line=log.GetLineFromCharIndex(log.SelectionStart);
   var lines=log.Lines;if(line<0||line>=lines.Length)return;
   var m=Regex.Match(lines[line],@"\((\d+),(\d+)\)");
   if(m.Success)GoToCode(editor,int.Parse(m.Groups[1].Value),int.Parse(m.Groups[2].Value));
  };
  f.KeyDown+=(s,e)=>{
   if(e.KeyData==(Keys.Control|Keys.F)){
    if(editor.SelectionLength>0&&!editor.SelectedText.Contains("\n"))find.Text=editor.SelectedText;
    find.Focus();find.SelectAll();
   }else if(e.KeyCode==Keys.F3)search(e.Shift);
   else if(e.KeyData==Keys.F6)compile.PerformClick();
   else if(e.KeyData==(Keys.Control|Keys.G)){
    int n;string value=Ask("Ir para linha",(1+editor.GetLineFromCharIndex(editor.SelectionStart)).ToString());
    if(int.TryParse(value,out n)&&!GoToCode(editor,n,1))status.Text="Linha fora do documento";
   }else return;
   e.SuppressKeyPress=true;
  };
 }
 void VerifyCodeTools(){
  SetProject(Project.Example(),null);EditSource(p.Sources.First(s=>s.Name=="Cristal.cs"),Path.Combine(evidenceDir,"editor-csharp.png"));
  SetProject(Project.ClassicFixture(),null);
  using(var editor=new RichTextBox{Text="um\ndois A\ntrês a",WordWrap=false}){
   var handle=editor.Handle;
   Expect(GoToCode(editor,2,6)&&editor.SelectionStart==8,"Diagnóstico posiciona o cursor na linha e coluna");
   Expect(!GoToCode(editor,90,1),"Linha inexistente não altera a seleção");
   Expect(NextCode(editor,"a",false)&&editor.SelectedText=="A","Pesquisa sem distinção de caixa");
   Expect(NextCode(editor,"a",false)&&editor.SelectedText=="a","Pesquisa prossegue sem repetir a ocorrência");
   Expect(NextCode(editor,"a",true)&&editor.SelectedText=="A","Busca anterior no editor de scripts");
  }
 }
}

partial class Studio {
 // O RichEdit nativo ignora WM_PRINT do DrawToBitmap. EM_FORMATRANGE
 // desenha o conteúdo formatado diretamente no dispositivo da captura.
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct PrintBlock {
  public IntPtr Context,Target;
  public int Left,Top,Right,Bottom;
  public int PageLeft,PageTop,PageRight,PageBottom;
  public int First,Last;
 }
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr FormatText(IntPtr handle,int msg,IntPtr draw,ref PrintBlock info);
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW")]
 static extern IntPtr EndFormat(IntPtr handle,int msg,IntPtr draw,IntPtr info);
 static void PrintSource(RichTextBox editor,Bitmap bmp,Form form){
  var r=new Rectangle(form.PointToScreen(editor.Location),editor.ClientSize);
  r.Offset(-form.Left,-form.Top);
  using(var g=Graphics.FromImage(bmp)){
   int x=(int)Math.Round(1440/g.DpiX),y=(int)Math.Round(1440/g.DpiY);
   IntPtr dc=g.GetHdc();
   try{
    var info=new PrintBlock{Context=dc,Target=dc,Left=r.Left*x,Top=r.Top*y,Right=r.Right*x,Bottom=r.Bottom*y,PageRight=bmp.Width*x,PageBottom=bmp.Height*y,First=0,Last=-1};
    if(FormatText(editor.Handle,1081,new IntPtr(1),ref info).ToInt32()<=0)throw new InvalidOperationException("RichEdit sem linhas para impressão");
   }finally{EndFormat(editor.Handle,1081,IntPtr.Zero,IntPtr.Zero);g.ReleaseHdc(dc);}
  }
 }
}

