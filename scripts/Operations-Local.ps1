param([ValidateSet('Init','Snapshot','Check','Drain','Stop')][string]$Action='Check',[int]$QueueAgeSeconds=0)
. "$PSScriptRoot/Local.Common.ps1"
$keyPath=Join-Path $OfirLocal 'operations.key'
if($Action -eq 'Init'){
    if(-not (Test-Path -LiteralPath $keyPath)){[IO.File]::WriteAllText($keyPath,[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(32)))}
    Write-Output 'Chave operacional privada preparada. Reinicie o host local para ativar; o conteúdo não será exibido.';return
}
if(-not (Test-Path -LiteralPath $keyPath)){throw 'Inicialize a chave operacional e reinicie o host.'}
$headers=@{'X-Ofir-Operations-Key'=[IO.File]::ReadAllText($keyPath)}
$base='http://127.0.0.1:5180'
if($Action -in @('Drain','Stop')){
    $null=Invoke-RestMethod -Method Post -Uri ($base+'/ops/drain') -Headers $headers
    if($Action -eq 'Stop'){$null=Invoke-RestMethod -Method Post -Uri ($base+'/ops/stop') -Headers $headers}
    @{draining=$true;stopping=($Action -eq 'Stop')}|ConvertTo-Json;return
}
try{$snapshot=Invoke-RestMethod -Uri ($base+'/ops/snapshot') -Headers $headers -TimeoutSec 15}
catch{ @{version=1;alerts=@('OFIR_UNREACHABLE');procedure='Conferir processo, chave operacional e logs privados; não repetir operações de negócio.'}|ConvertTo-Json;$global:LASTEXITCODE=2;return}
if($Action -eq 'Snapshot'){$snapshot|ConvertTo-Json -Depth 12;return}
$alerts=[Collections.Generic.List[string]]::new()
if(-not $snapshot.ready){$alerts.Add($(if($snapshot.draining){'OFIR_DRAINING'}else{'OFIR_DEPENDENCY_UNAVAILABLE'}))}
if($null -ne $snapshot.database){
    if($snapshot.database.failed -gt 0){$alerts.Add('OFIR_OUTBOX_FAILED')}
    if($QueueAgeSeconds -gt 0 -and $snapshot.database.oldestPendingSeconds -ge $QueueAgeSeconds){$alerts.Add('OFIR_OUTBOX_DELAYED')}
    if($snapshot.database.lockWaits -gt 0){$alerts.Add('OFIR_LOCK_WAIT')}
}
$result=[ordered]@{version=1;sampledUtc=$snapshot.sampledUtc;instance=$snapshot.instance;ready=$snapshot.ready;alerts=@($alerts);queueAgeThresholdSeconds=$(if($QueueAgeSeconds -gt 0){$QueueAgeSeconds}else{$null});procedure='docs/operacao/demonstracao-e-qualificacao.md';responsible='Responsável pela demonstração; operação do cliente a designar';productionAuthorized=$false}
$log=Join-Path $OfirLocal 'operations-alerts.jsonl'
[IO.File]::AppendAllText($log,($result|ConvertTo-Json -Compress)+[Environment]::NewLine)
$result|ConvertTo-Json;$global:LASTEXITCODE=$(if($alerts.Count){2}else{0})
