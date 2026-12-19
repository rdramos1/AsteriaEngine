param([switch]$Testar,[switch]$Exportar,[switch]$Jogar)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $null=New-Item -ItemType Directory bin -Force
 $files=@(Get-ChildItem src -Recurse -File -Filter *.cs|ForEach-Object FullName)
 if(!$files.Count){throw 'Inclua um arquivo C# em src.'}
 & "$fx\csc.exe" /nologo /target:winexe /optimize+ /out:bin\Jogo.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:lib\Asteria.Runtime.dll @files
 if($LASTEXITCODE){throw 'Erro de compilação do jogo.'}
 Copy-Item lib\Asteria.Runtime.dll bin -Force
 $exe="$PSScriptRoot\bin\Jogo.exe"
 if($Exportar){
  $null=New-Item -ItemType Directory dist -Force
  & "$fx\csc.exe" /nologo /target:winexe /optimize+ /out:dist\Jogo.exe /reference:System.Windows.Forms.dll '/resource:lib\Asteria.Runtime.dll,Runtime' '/resource:bin\Jogo.exe,Jogo' tools\Exportado.cs
  if($LASTEXITCODE){throw 'Falha de exportação.'}
  $exe="$PSScriptRoot\dist\Jogo.exe"
 }
 if($Testar){
  $p=Start-Process -FilePath $exe -ArgumentList '--teste' -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru
  if(!$p.WaitForExit(60000)){
   $p.Kill()
   throw 'Teste excedeu 60 segundos. Confira se Main trata --teste e encerra sem abrir a janela.'
  }
  if($p.ExitCode){throw "Teste falhou com código $($p.ExitCode)"}
  'Teste aprovado'
 }
 if($Jogar){Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Normal}
 $exe
}finally{Pop-Location}
