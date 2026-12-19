param([Parameter(Mandatory=$true)][string]$Projeto)
$ErrorActionPreference='Stop'
$dest=(Resolve-Path -LiteralPath $Projeto).Path
if(!(Test-Path "$dest\Jogo.csproj") -or !(Test-Path "$dest\lib\Asteria.Runtime.dll")){throw 'Escolha uma pasta de jogo criada com o kit.'}
$lib=Join-Path $dest 'lib'
$src="$PSScriptRoot\Modelo\lib\Asteria.Runtime.dll"
$v=(Get-Content "$PSScriptRoot\VERSION" -Raw).Trim()
if((Get-Item $src).VersionInfo.ProductVersion -ne $v){throw 'Versão inconsistente no kit.'}
if((Get-FileHash $src).Hash -eq (Get-FileHash "$lib\Asteria.Runtime.dll").Hash){'Dependência já atualizada.';return}
$copy="$lib\Asteria.Runtime.dll.anterior"
Copy-Item "$lib\Asteria.Runtime.dll" $copy -Force
Copy-Item $src "$lib\Asteria.Runtime.dll" -Force
Copy-Item "$PSScriptRoot\VERSION" $lib -Force
"Runtime atualizado para $v. Recompile e execute os testes do jogo."
