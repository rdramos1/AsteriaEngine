# Current-user deployment. Does not modify machine settings or Windows UserChoice.
param([string]$Source=(Join-Path $PSScriptRoot '..\Distribution\Editor'))
$ErrorActionPreference='Stop'
$homeDir=Join-Path $env:LOCALAPPDATA 'Programs\Asteria'
$locations=@($homeDir,(Join-Path $homeDir 'Current'))
$start=Join-Path ([Environment]::GetFolderPath('Programs')) 'Astéria Engine.lnk'
$editor=Get-Item -LiteralPath (Join-Path $Source 'AsteriaEngine.exe')
$runtime=Get-Item -LiteralPath (Join-Path $Source 'Asteria.Runtime.dll')
if($editor.VersionInfo.ProductVersion -ne $runtime.VersionInfo.ProductVersion){throw 'Mismatched runtime'}
$wsh=New-Object -ComObject WScript.Shell
$last=$homeDir
if(Test-Path $start){
 $prior=$wsh.CreateShortcut($start).TargetPath
 $last=Split-Path $prior
 if($locations -notcontains $last -or (Split-Path $prior -Leaf) -ne 'Asteria.exe'){throw 'Start menu shortcut already belongs to another installation.'}
}
# Never replace an assembly used by a live editor. Reuse either of two slots.
$running=@(Get-Process -Name Asteria -ErrorAction SilentlyContinue | ForEach-Object Path)
$dir=$last
if($running -contains (Join-Path $dir 'Asteria.exe')){
 $dir=$locations|Where-Object {$_ -ne $last}|Select-Object -First 1
}
$exe=Join-Path $dir 'Asteria.exe'
$dll=Join-Path $dir 'Asteria.Runtime.dll'
if($running -contains $exe){throw 'Both editor slots are active. Save and close one before updating.'}
if((Test-Path $exe) -and [Reflection.AssemblyName]::GetAssemblyName($exe).Name -ne 'AsteriaEngine'){throw 'Unrelated executable at destination.'}
if((Test-Path $dll) -and [Reflection.AssemblyName]::GetAssemblyName($dll).Name -ne 'Asteria.Runtime'){throw 'Unrelated runtime at destination.'}
$null=New-Item -ItemType Directory -Force -Path $dir
Copy-Item -LiteralPath $runtime.FullName -Destination $dll -Force
Copy-Item -LiteralPath $editor.FullName -Destination $exe -Force
foreach($pair in @(@($editor.FullName,$exe),@($runtime.FullName,$dll))){
 if((Get-FileHash -LiteralPath $pair[0]).Hash -ne (Get-FileHash -LiteralPath $pair[1]).Hash){throw 'Copy failed'}
}
$lnk=$wsh.CreateShortcut($start)
$lnk.TargetPath=$exe
$lnk.WorkingDirectory=$dir
$lnk.IconLocation="$exe,0"
$lnk.Description='Astéria Engine — Asteria 2D editor'
$lnk.Save()

# Keep expandable PATH entries in their original form and preserve registry value type.
$key=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey('Environment')
try{
 $raw=$key.GetValue('Path','',[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
 $kind=if($key.GetValueNames() -contains 'Path'){$key.GetValueKind('Path')}else{[Microsoft.Win32.RegistryValueKind]::ExpandString}
 $paths=@($raw.Split(';')|ForEach-Object {[Environment]::ExpandEnvironmentVariables($_.Trim().Trim('"')).TrimEnd('\')})
 $entries=[Collections.Generic.List[string]]::new()
 $placed=$false
 for($i=0;$i -lt $paths.Count;$i++){
  if(!$placed -and $locations -contains $paths[$i]){
   $entries.Add($dir)
   $placed=$true
  }
  if($paths[$i] -ne $dir){$entries.Add($raw.Split(';')[$i])}
 }
 if(!$placed){$entries.Add($dir)}
 $next=if(!$raw){$dir}else{$entries -join ';'}
 if($next -cne $raw){
  $key.SetValue('Path',$next,$kind)
  if($key.GetValue('Path','',[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames) -cne $next){throw 'PATH verification failed'}
 }
}finally{$key.Dispose()}
$env:Path=$dir+';'+$env:Path
function Set-AsteriaRegistration([string]$SubKey,[string]$Name,[string]$Value){
 $k=[Microsoft.Win32.Registry]::CurrentUser.CreateSubKey($SubKey)
 try{$k.SetValue($Name,$Value,[Microsoft.Win32.RegistryValueKind]::String)}finally{$k.Dispose()}
}
$id='Asteria.Project'
$classes='Software\Classes'
$cmd='"'+$exe+'" "%1"'
Set-AsteriaRegistration "$classes\$id" '' 'Astéria Engine project'
Set-AsteriaRegistration "$classes\$id\DefaultIcon" '' ('"'+$exe+'",0')
Set-AsteriaRegistration "$classes\$id\shell\open\command" '' $cmd
Set-AsteriaRegistration "$classes\.ely\OpenWithProgids" $id ''
$prior=(Get-Item HKCU:\Software\Classes\.ely).GetValue('')
if(!$prior -or $prior -eq $id){Set-AsteriaRegistration "$classes\.ely" '' $id}
Set-AsteriaRegistration "$classes\Applications\Asteria.exe\SupportedTypes" '.ely' ''
Set-AsteriaRegistration "$classes\Applications\Asteria.exe\shell\open\command" '' $cmd
$cap='Software\Asteria\Capabilities'
Set-AsteriaRegistration $cap 'ApplicationName' 'Astéria Engine'
Set-AsteriaRegistration $cap 'ApplicationDescription' '2D game editor'
Set-AsteriaRegistration "$cap\FileAssociations" '.ely' $id
Set-AsteriaRegistration 'Software\RegisteredApplications' 'Astéria Engine' $cap
if(!('AsteriaNotify' -as [type])){
 Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class AsteriaNotify {
 [DllImport("shell32.dll")] public static extern void SHChangeNotify(int evt,uint flags,IntPtr item,IntPtr other);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeout(IntPtr h,uint message,IntPtr w,string value,uint flags,uint timeout,out IntPtr result);
}
'@
}
[AsteriaNotify]::SHChangeNotify(0x8000000,0,[IntPtr]::Zero,[IntPtr]::Zero)
$reply=[IntPtr]::Zero
$null=[AsteriaNotify]::SendMessageTimeout([IntPtr]0xffff,0x1a,[IntPtr]::Zero,'Environment',2,1200,[ref]$reply)
"Installed $($editor.VersionInfo.ProductVersion) in $dir"
"Start menu: $start"
"Command: $((Get-Command Asteria -CommandType Application).Source)"
