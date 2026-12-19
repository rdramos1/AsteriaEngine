param(
 [Parameter(Mandatory=$true)][string]$File,
 [int]$Expected=0,
 [string]$Report=""
)
# Validate a run and group samples by resolution and frequency.
$ErrorActionPreference="Stop"
$rows=@(Import-Csv -LiteralPath $File -Encoding UTF8)
if(!$rows.Count){throw "No completed tests"}
$jump=$null -ne $rows[0].jump_height
$timeColumn=if($jump){"ms"}else{"milliseconds"}
$previous=$null
$total=0L
$maxGap=0
$durationMax=0
for($i=0;$i -lt $rows.Count;$i++){
 $row=$rows[$i]
 $duration=[long]$row.$timeColumn
 $now=[datetimeoffset]::Parse($row.utc)
 if([int]$row.seed -ne $i -or [int]$row.sounds -ne 6 -or [int]$row.pickups -ne 6 -or $duration -lt 1 -or [int]$row.frames -lt 1){
  throw "Sequence or pickup mismatch at record $i"
 }
 if($jump){
  if([int]$row.jump_height -lt 97 -or [int]$row.jump_height -gt 140 -or [int]$row.ground -le 0 -or [int]$row.animation -le 0){throw "Invalid trajectory at record $i"}
 }elseif([int]$row.animated_frames -lt 1 -or [int]$row.draw_us -lt 1){throw "Animation or drawing failure at record $i"}
 if($null -ne $previous){
  $gap=($now-$previous).TotalMilliseconds-$duration
  if($gap -lt -100){throw "Inconsistent time at $i"}
  if($gap -gt $maxGap){$maxGap=$gap}
 }
 $total+=$duration
 if($duration -gt $durationMax){$durationMax=$duration}
 $previous=$now
}
if($Expected -gt 0 -and $rows.Count -ne $Expected){throw "Expected $Expected runs, found $($rows.Count)."}
$frames=($rows|Measure-Object frames -Sum).Sum
$sounds=($rows|Measure-Object sounds -Sum).Sum
$gdi=$rows|Measure-Object gdi -Minimum -Maximum
$mem=$rows|Measure-Object memory -Minimum -Maximum
$handles=$rows|Measure-Object handles -Minimum -Maximum
$groups=@($rows|Group-Object width,height,hz)
if($Expected -ge 32 -and $groups.Count -ne 32){throw "Missing resolution and time-step combinations"}
$output=@(
 "# Standalone game test"
 ""
 "$($rows.Count) completed runs, $frames frames, $sounds pickups and $sounds audio requests. Mixing ran in memory."
 ""
 "Simulation rates are 30, 60, 90 and 120 Hz. Time measures elapsed work per run, independent of display refresh rate."
 ""
 "Recorded $total ms across all runs. Maximum gap between runs was $([Math]::Round($maxGap,2)) ms."
 ""
 "Process GDI objects ranged from $($gdi.Minimum) to $($gdi.Maximum) . Handles ranged from $($handles.Minimum) to $($handles.Maximum). Private memory ranged from $([math]::Round($mem.Minimum/1MB,1)) to $([math]::Round($mem.Maximum/1MB,1)) MiB."
 ""
 "| Resolution | Simulation | Runs | Frames | Median per run | P95 per run |"
 "|---|---:|---:|---:|---:|---:|"
)
foreach($group in $groups|Sort-Object Name){
 $item=$group.Group[0]
 $times=@($group.Group|ForEach-Object {[int]$_.$timeColumn}|Sort-Object)
 $median=$times[[int][math]::Ceiling($times.Count*.5)-1]
 $p95=$times[[int][math]::Ceiling($times.Count*.95)-1]
 $n=($group.Group|Measure-Object frames -Sum).Sum
 $output+="| $($item.width) × $($item.height) | $($item.hz) Hz | $($group.Count) | $n | $median ms | $p95 ms |"
}
if($Report){$output|Set-Content -LiteralPath $Report -Encoding UTF8}
[pscustomobject]@{Runs=$rows.Count;Frames=$frames;Pickups=$sounds;TotalMs=$total;LongestRunMs=$durationMax;MaxGapMs=[math]::Round($maxGap,3);Combinations=$groups.Count;LastUTC=$rows[-1].utc}
