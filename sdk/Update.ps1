param([Parameter(Mandatory=$true)][string]$Project)
$ErrorActionPreference='Stop'
$dest=(Resolve-Path -LiteralPath $Project).Path
if(!(Test-Path "$dest\Game.csproj") -or !(Test-Path "$dest\lib\Asteria.Runtime.dll")){throw 'Choose a game folder created with the SDK.'}
$lib=Join-Path $dest 'lib'
$src="$PSScriptRoot\Template\lib\Asteria.Runtime.dll"
$v=(Get-Content "$PSScriptRoot\VERSION" -Raw).Trim()
if((Get-Item $src).VersionInfo.ProductVersion -ne $v){throw 'SDK version mismatch.'}
if((Get-FileHash $src).Hash -eq (Get-FileHash "$lib\Asteria.Runtime.dll").Hash){'Dependency already up to date.';return}
$copy="$lib\Asteria.Runtime.dll.previous"
Copy-Item "$lib\Asteria.Runtime.dll" $copy -Force
Copy-Item $src "$lib\Asteria.Runtime.dll" -Force
Copy-Item "$PSScriptRoot\VERSION" $lib -Force
"Runtime updated to $v. Rebuild and run the game tests."
