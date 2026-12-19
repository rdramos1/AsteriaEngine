param(
 [Parameter(Mandatory=$true)][string]$Arquivo,
 [int]$Esperado=0,
 [string]$Relatorio=""
)
# Valida a íntegra de uma série e produz um quadro por resolução e frequência.
$ErrorActionPreference="Stop"
$dados=@(Import-Csv -LiteralPath $Arquivo -Encoding UTF8)
if(!$dados.Count){throw "Nenhum teste concluído"}
$salto=$null -ne $dados[0].altura_salto
$colunaTempo=if($salto){"ms"}else{"milisegundos"}
$anterior=$null
$tempo=0L
$maiorIntervalo=0
$durationMax=0
for($i=0;$i -lt $dados.Count;$i++){
 $linha=$dados[$i]
 $tempoLinha=[long]$linha.$colunaTempo
 $agora=[datetimeoffset]::Parse($linha.utc)
 if([int]$linha.semente -ne $i -or [int]$linha.sons -ne 6 -or [int]$linha.coletas -ne 6 -or $tempoLinha -lt 1 -or [int]$linha.quadros -lt 1){
  throw "Falha de sequência ou coleta no registro $i"
 }
 if($salto){
  if([int]$linha.altura_salto -lt 97 -or [int]$linha.altura_salto -gt 140 -or [int]$linha.solo -le 0 -or [int]$linha.animacao -le 0){throw "Trajetória inválida no registro $i"}
 }elseif([int]$linha.frames_animados -lt 1 -or [int]$linha.desenho_us -lt 1){throw "Falha de animação ou desenho no registro $i"}
 if($null -ne $anterior){
  $gap=($agora-$anterior).TotalMilliseconds-$tempoLinha
  if($gap -lt -100){throw "Tempo inconsistente em $i"}
  if($gap -gt $maiorIntervalo){$maiorIntervalo=$gap}
 }
 $tempo+=$tempoLinha
 if($tempoLinha -gt $durationMax){$durationMax=$tempoLinha}
 $anterior=$agora
}
if($Esperado -gt 0 -and $dados.Count -ne $Esperado){throw "Esperadas $Esperado partidas, foram encontradas $($dados.Count)."}
$quadros=($dados|Measure-Object quadros -Sum).Sum
$sons=($dados|Measure-Object sons -Sum).Sum
$gdi=$dados|Measure-Object gdi -Minimum -Maximum
$mem=$dados|Measure-Object memoria -Minimum -Maximum
$handles=$dados|Measure-Object handles -Minimum -Maximum
$grupos=@($dados|Group-Object largura,altura,hz)
if($Esperado -ge 32 -and $grupos.Count -ne 32){throw "Faltaram combinações de resolução e passo"}
$saida=@(
 "# Ensaio de jogo independente"
 ""
 "$($dados.Count) partidas completas, $quadros quadros, $sons coletas e $sons solicitações de áudio. O mixer foi processado em memória."
 ""
 "Os intervalos de simulação equivalem a 30, 60, 90 e 120 Hz. A coluna de tempo mede o trabalho real para completar uma partida. Não é uma medida da frequência de atualização da tela."
 ""
 "Foram registrados $tempo ms de execução nas partidas. A maior diferença entre o tempo registrado e o intervalo entre partidas foi de $([Math]::Round($maiorIntervalo,2)) ms."
 ""
 "Recursos gráficos do processo entre $($gdi.Minimum) e $($gdi.Maximum) objetos GDI. Identificadores entre $($handles.Minimum) e $($handles.Maximum). Memória privada entre $([math]::Round($mem.Minimum/1MB,1)) e $([math]::Round($mem.Maximum/1MB,1)) MiB."
 ""
 "| Resolução | Simulação | Partidas | Quadros | Mediana por partida | P95 por partida |"
 "|---|---:|---:|---:|---:|---:|"
)
foreach($grupo in $grupos|Sort-Object Name){
 $item=$grupo.Group[0]
 $tempos=@($grupo.Group|ForEach-Object {[int]$_.$colunaTempo}|Sort-Object)
 $mediana=$tempos[[int][math]::Ceiling($tempos.Count*.5)-1]
 $p95=$tempos[[int][math]::Ceiling($tempos.Count*.95)-1]
 $n=($grupo.Group|Measure-Object quadros -Sum).Sum
 $saida+="| $($item.largura) × $($item.altura) | $($item.hz) Hz | $($grupo.Count) | $n | $mediana ms | $p95 ms |"
}
if($Relatorio){$saida|Set-Content -LiteralPath $Relatorio -Encoding UTF8}
[pscustomobject]@{Partidas=$dados.Count;Quadros=$quadros;Coletas=$sons;TotalMs=$tempo;MaiorPartidaMs=$durationMax;MaiorLacunaMs=[math]::Round($maiorIntervalo,3);Combinacoes=$grupos.Count;UltimoUTC=$dados[-1].utc}

