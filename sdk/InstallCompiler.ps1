$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'Asteria\Roslyn-4.12.0'
if(Test-Path "$root\tasks\net472\csc.exe"){Write-Output "Already installed at $root";return}
$archive=Join-Path $env:TEMP ("asteria-compiler-"+[guid]::NewGuid().ToString('N')+".zip")
try{
 Invoke-WebRequest 'https://api.nuget.org/v3-flatcontainer/microsoft.net.compilers.toolset/4.12.0/microsoft.net.compilers.toolset.4.12.0.nupkg' -OutFile $archive
 if((Get-FileHash $archive).Hash -ne 'FE24EF31A6FFCB7C49383D2FD362763DEE291AD9B9D98CC0C19EF80203B99EBC'){throw 'Compiler package digest mismatch'}
 Expand-Archive $archive $root
 if((Get-AuthenticodeSignature "$root\tasks\net472\csc.exe").Status -ne 'Valid'){throw 'Compiler signature check failed'}
 Write-Output 'Roslyn 4.12 installed for Astéria.'
}finally{if(Test-Path $archive){Remove-Item -LiteralPath $archive}}
