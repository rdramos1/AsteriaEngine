param([switch]$Rebuild,[switch]$SideBySide)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
Push-Location $repo
try{
 if($Rebuild){& .\Build.ps1 -SideBySide:$SideBySide}
 $v=(Get-Content VERSION -Raw).Trim()
 $dll=if($SideBySide){Get-Item Distribution\Editor\Asteria.Runtime.dll}else{Get-Item Asteria.Runtime.dll}
 if($dll.VersionInfo.ProductVersion -ne $v){throw 'Rebuild the runtime for this version.'}
 $null=New-Item Distribution -ItemType Directory -Force
 $folder=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("AsteriaSDK-"+[guid]::NewGuid().ToString('N')) )
 $kit=New-Item -ItemType Directory -Path "$folder\SDK"
 foreach($d in 'Template','Orion'){
  $game=New-Item -ItemType Directory "$kit\$d"
  foreach($sub in 'src','tools','lib'){$null=New-Item -ItemType Directory "$game\$sub"}
  Copy-Item sdk\Game.csproj,sdk\BuildGame.ps1 $game
  Copy-Item sdk\Launcher.cs "$game\tools"
  Copy-Item "sdk\$d.cs" "$game\src\Program.cs"
  Copy-Item $dll.FullName "$game\lib"
  Copy-Item VERSION "$game\lib"
  "bin/","dist/","obj/",".vs/","*.user"|Set-Content "$game\.gitignore" -Encoding ASCII
 }
 Copy-Item sdk\OcclusionFade.cs $kit
 Copy-Item sdk\README.md,sdk\InstallCompiler.ps1,sdk\Update.ps1,docs\Migration.md,docs\Folders.md,VERSION $kit
 Copy-Item "build\$v\API.md" "$kit\API-editor.md"
 $zip="$repo\Distribution\AsteriaSDK.zip"
 Compress-Archive -Path "$kit\*" -DestinationPath $zip -Force
 $test=Join-Path $folder.FullName 'Independent project'
 Expand-Archive $zip $test
 $probe=New-Item -ItemType Directory "$folder\Test"
 Copy-Item sdk\Test.cs,"$test\OcclusionFade.cs","$test\Template\lib\Asteria.Runtime.dll" $probe
 Push-Location $probe.FullName
 try{
  & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /reference:Asteria.Runtime.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Test.cs OcclusionFade.cs
  if($LASTEXITCODE){throw 'External test failed to compile.'}
  $examples=@()
  if(Test-Path "$repo\Examples"){ $examples=@(Get-ChildItem "$repo\Examples\*.ely" -File|ForEach-Object FullName) }
  $sample=Get-ChildItem "$repo\build\$v\*\*\FolderGame\FolderGame.ely" -ErrorAction SilentlyContinue|Sort-Object LastWriteTime|Select-Object -Last 1
  if($sample){$examples+=$sample.FullName}
  & .\Test.exe @examples
  if($LASTEXITCODE){throw 'External runtime test failed.'}
 }finally{Pop-Location}
 foreach($d in 'Template','Orion'){
  & "$test\$d\BuildGame.ps1" -Test
  & "$test\$d\BuildGame.ps1" -Test -Export
 }
 Copy-Item "$test\Orion\dist\Game.exe" "$repo\Distribution\Orion.exe" -Force
 $p=Start-Process "$repo\Distribution\Orion.exe" -WorkingDirectory "$repo\Distribution" -ArgumentList '--test','--capture' -Wait -PassThru -WindowStyle Hidden
 if($p.ExitCode){throw 'Exported sample failed the simulation.'}
 Get-FileHash $zip,"$repo\Distribution\Orion.exe"|ForEach-Object {$_.Hash+"  "+[IO.Path]::GetFileName($_.Path)}|Set-Content Distribution\SHA256.txt
 "SDK tested in $test"
}finally{Pop-Location}
