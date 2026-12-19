Add-Type -AssemblyName System.Drawing
$stream=[IO.File]::Create((Join-Path $PSScriptRoot 'Asteria.ico'))
$w=[IO.BinaryWriter]::new($stream)
$sizes=@(16,24,32,48,64,128,256)
$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$sizes.Count)
$offset=6+16*$sizes.Count
$images=[Collections.ArrayList]::new()
foreach($n in $sizes){
 $b=[Drawing.Bitmap]::new($n,$n)
 $g=[Drawing.Graphics]::FromImage($b)
 $g.SmoothingMode='AntiAlias'
 $g.ScaleTransform($n/128,$n/128)
 $g.FillEllipse([Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#252334')),1,1,126,126)
 $shape=[Drawing.Drawing2D.GraphicsPath]::new()
 $shape.AddBezier(64,5,74,49,79,54,123,64)
 $shape.AddBezier(123,64,79,74,74,79,64,123)
 $shape.AddBezier(64,123,54,79,49,74,5,64)
 $shape.AddBezier(5,64,49,54,54,49,64,5)
 $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(40,20),[Drawing.Point]::new(80,109),[Drawing.Color]::White,[Drawing.ColorTranslator]::FromHtml('#9770ff'))
 $g.FillPath($gradient,$shape)
 $g.FillEllipse([Drawing.Brushes]::White,90,24,10,10)
 $g.FillEllipse([Drawing.Brushes]::MediumPurple,25,91,7,7)
 $ms=[IO.MemoryStream]::new();$b.Save($ms,[Drawing.Imaging.ImageFormat]::Png)
 $data=$ms.ToArray();[void]$images.Add($data)
 $w.Write([byte]($n%256));$w.Write([byte]($n%256));$w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]32);$w.Write([int]$data.Length);$w.Write([int]$offset);$offset+=$data.Length
 $gradient.Dispose();$shape.Dispose();$ms.Dispose();$g.Dispose();$b.Dispose()
}
foreach($bytes in $images){$w.Write([byte[]]$bytes)}
$w.Dispose()
