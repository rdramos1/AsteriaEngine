param([switch]$Recompilar)
$ErrorActionPreference='Stop'
$repo=Split-Path $PSScriptRoot
Push-Location $repo
try{
 if($Recompilar){& .\Compilar.ps1}
 $v=(Get-Content VERSION -Raw).Trim()
 $dll=Get-Item Asteria.Runtime.dll
 if($dll.VersionInfo.ProductVersion -ne $v){throw 'Recompile a biblioteca desta versão.'}
 $null=New-Item Distribuicao -ItemType Directory -Force
 $folder=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ("AsteriaSDK-"+[guid]::NewGuid().ToString('N')) )
 $kit=New-Item -ItemType Directory -Path "$folder\SDK"
 foreach($d in 'Modelo','Orion'){
  $game=New-Item -ItemType Directory "$kit\$d"
  foreach($sub in 'src','tools','lib'){$null=New-Item -ItemType Directory "$game\$sub"}
  Copy-Item sdk\Jogo.csproj,sdk\CompilarJogo.ps1 $game
  Copy-Item sdk\Exportado.cs "$game\tools"
  Copy-Item "sdk\$d.cs" "$game\src\Program.cs"
  Copy-Item $dll.FullName "$game\lib"
  Copy-Item VERSION "$game\lib"
  "bin/","dist/","obj/",".vs/","*.user"|Set-Content "$game\.gitignore" -Encoding ASCII
 }
 Copy-Item sdk\LEIA-ME.md,sdk\Atualizar.ps1,VERSION $kit
 Copy-Item "build\$v\API.md" "$kit\API-editor.md"
 $zip="$repo\Distribuicao\AsteriaSDK.zip"
 Compress-Archive -Path "$kit\*" -DestinationPath $zip -Force
 $test=Join-Path $folder.FullName 'Projeto independente'
 Expand-Archive $zip $test
 $probe=New-Item -ItemType Directory "$folder\Teste"
 Copy-Item sdk\Teste.cs,"$test\Modelo\lib\Asteria.Runtime.dll" $probe
 Push-Location $probe.FullName
 try{
  & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /reference:Asteria.Runtime.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll Teste.cs
  if($LASTEXITCODE){throw 'Erro ao compilar teste externo.'}
  $examples=@()
  if(Test-Path "$repo\Exemplos"){ $examples=@(Get-ChildItem "$repo\Exemplos\*.ely" -File|ForEach-Object FullName) }
  & .\Teste.exe @examples
  if($LASTEXITCODE){throw 'Falha no teste externo do runtime.'}
 }finally{Pop-Location}
 foreach($d in 'Modelo','Orion'){
  & "$test\$d\CompilarJogo.ps1" -Testar
  & "$test\$d\CompilarJogo.ps1" -Testar -Exportar
 }
 Copy-Item "$test\Orion\dist\Jogo.exe" "$repo\Distribuicao\Orion.exe" -Force
 $p=Start-Process "$repo\Distribuicao\Orion.exe" -WorkingDirectory "$repo\Distribuicao" -ArgumentList '--teste','--captura' -Wait -PassThru -WindowStyle Hidden
 if($p.ExitCode){throw 'O exemplo exportado não passou na simulação.'}
 Get-FileHash $zip,"$repo\Distribuicao\Orion.exe"|ForEach-Object {$_.Hash+"  "+[IO.Path]::GetFileName($_.Path)}|Set-Content Distribuicao\SHA256.txt
 "Kit testado em $test"
}finally{Pop-Location}
