param([Parameter(Mandatory)][string]$Candidate)
. "$PSScriptRoot/Local.Common.ps1"
& "$PSScriptRoot/Verify-Candidate.ps1" -Candidate $Candidate | Out-Null
Set-OfirEnvironment
$sessionDirectory=Join-Path $OfirLocal ('qualification-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $sessionDirectory -Force | Out-Null
$qualified=Join-Path ([IO.Path]::GetFullPath($Candidate)) 'qualification/Ofir.Pilot.dll'
dotnet $qualified ([IO.Path]::GetFullPath($Candidate)) $sessionDirectory 1> (Join-Path $sessionDirectory 'stdout.json') 2> (Join-Path $sessionDirectory 'error.log')
if($LASTEXITCODE -ne 0){throw "Qualificação falhou. Diagnóstico privado em $sessionDirectory. Nenhuma autorização produtiva foi gerada."}
$evidence=Join-Path $OfirRoot 'output/sprint06'
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $sessionDirectory 'qualification.json') -Destination (Join-Path $evidence 'qualification.json')
Copy-Item -LiteralPath (Join-Path $sessionDirectory 'operations.json') -Destination (Join-Path $evidence 'operations.json')
Get-Content -LiteralPath (Join-Path $sessionDirectory 'stdout.json') -Raw
