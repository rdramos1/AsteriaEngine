param([switch]$BuildOnly,[switch]$SideBySide)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$v=(Get-Content VERSION -Raw).Trim()
if($v -notmatch '^\d+\.\d+(?:\.\d+)?$'){throw 'Use MAJOR.MINOR or MAJOR.MINOR.PATCH in VERSION.'}
$build=New-Item -ItemType Directory -Force "build\$v"
$assembly=if($v.Split(".").Count -eq 2){"$v.0.0"}else{"$v.0"}
$core=New-Item -ItemType Directory -Force "$build\Core"
foreach($file in Get-ChildItem src\Core\*.cs){
 (Get-Content $file.FullName -Encoding UTF8 -Raw).Replace('@VERSION@.0',$assembly).Replace('@VERSION@',$v)|Set-Content "$core\$($file.Name)" -Encoding UTF8
}
$files=foreach($file in Get-ChildItem src\*.cs){
 $target=Join-Path $build.FullName $file.Name
 (Get-Content $file.FullName -Encoding UTF8 -Raw).Replace('@VERSION@.0',$assembly).Replace('@VERSION@',$v)|Set-Content $target -Encoding UTF8
 $target
}
foreach($file in Get-ChildItem docs\*.md){
 (Get-Content $file.FullName -Encoding UTF8 -Raw).Replace('@VERSION@.0',$assembly).Replace('@VERSION@',$v)|Set-Content (Join-Path $build.FullName $file.Name) -Encoding UTF8
}
Copy-Item sdk\OcclusionFade.cs "$build\Fade.txt" -Force
Copy-Item tools\Icon.ps1 $build.FullName -Force
& "$build\Icon.ps1"
Push-Location $build.FullName
try{
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /target:library /nologo /optimize+ /out:Asteria.Runtime.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Core\*.cs
 if($LASTEXITCODE){throw 'Runtime build failed'}
 & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /reference:Asteria.Runtime.dll /target:winexe /nologo /optimize+ /out:AsteriaEngine.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /win32icon:Asteria.ico /resource:API.md,Asteria.API.md /resource:Manual.md,Asteria.Manual.md /resource:Fade.txt,Asteria.Fade.cs /reference:Microsoft.CSharp.dll @files
 if($LASTEXITCODE){throw 'C# build failed'}
}finally{Pop-Location}
if(!$BuildOnly){
 foreach($fixture in "tests\compat","tests\legado.ely"){if(Test-Path $fixture){Copy-Item $fixture $build.FullName -Recurse -Force}}
 $run=New-Item -ItemType Directory -Path (Join-Path $build.FullName ([datetime]::UtcNow.ToString('yyyyMMdd-HHmmssfff')))
 $p=Start-Process "$build\AsteriaEngine.exe" -ArgumentList '--test' -WorkingDirectory $run.FullName -PassThru -Wait -WindowStyle Hidden
 if($p.ExitCode){Get-Content "$run\error.txt" -ErrorAction SilentlyContinue;throw "Failed in $run"}
 $log=Get-ChildItem "$run\*\tests.log"|Select-Object -First 1
 if(!$log -or (Get-Content $log.FullName -Tail 1) -notmatch 'code 0'){throw 'Incomplete regression log'}
 Write-Output ("Checks passed in "+$log.FullName+" = "+(Select-String -Path $log.FullName -Pattern 'OK •').Count)
}
$destination=if($SideBySide){New-Item Distribution\Editor -ItemType Directory -Force}else{Get-Item .}
Copy-Item "$build\AsteriaEngine.exe","$build\Asteria.Runtime.dll" $destination.FullName -Force
Write-Output "Astéria Engine $v"
