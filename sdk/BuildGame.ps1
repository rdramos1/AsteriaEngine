param([switch]$Test,[switch]$Export,[switch]$Play)
$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try {
 $fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
 $modern=Join-Path $env:LOCALAPPDATA 'Asteria\Roslyn-4.12.0\tasks\net472'
 if(Test-Path "$modern\csc.exe"){$fx=$modern}
 $null=New-Item -ItemType Directory bin -Force
 $files=@(Get-ChildItem src -Recurse -File -Filter *.cs|ForEach-Object FullName)
 if(!$files.Count){throw 'Add a C# file under src.'}
 & "$fx\csc.exe" /nologo /target:winexe /optimize+ /out:bin\Game.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:lib\Asteria.Runtime.dll @files
 if($LASTEXITCODE){throw 'Game compilation failed.'}
 Copy-Item lib\Asteria.Runtime.dll bin -Force
 $exe="$PSScriptRoot\bin\Game.exe"
 if($Export){
  $null=New-Item -ItemType Directory dist -Force
  & "$fx\csc.exe" /nologo /target:winexe /optimize+ /out:dist\Game.exe /reference:System.Windows.Forms.dll '/resource:lib\Asteria.Runtime.dll,Runtime' '/resource:bin\Game.exe,Game' tools\Launcher.cs
  if($LASTEXITCODE){throw 'Export failed.'}
  $exe="$PSScriptRoot\dist\Game.exe"
 }
 if($Test){
  $p=Start-Process -FilePath $exe -ArgumentList '--test' -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru
  if(!$p.WaitForExit(60000)){
   $p.Kill()
   throw 'Test exceeded 60 seconds. Make sure Main handles --test and exits without opening a window.'
  }
  if($p.ExitCode){throw "Test failed with exit code $($p.ExitCode)"}
  'Test passed'
 }
 if($Play){Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Normal}
 $exe
}finally{Pop-Location}
