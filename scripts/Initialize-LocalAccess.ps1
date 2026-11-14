. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
& "$PSScriptRoot/Migrate-Local.ps1"
$credentialPath = Join-Path $OfirLocal 'initial-access.json'
if (-not (Test-Path -LiteralPath $credentialPath)) {
    $credential = @{ Login='OFIR.ADMIN'; Password=[Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(20)) }
    [IO.File]::WriteAllText($credentialPath, ($credential | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
}
$credential = Get-Content -LiteralPath $credentialPath -Raw | ConvertFrom-Json
try {
    $env:OFIR_INITIAL_PASSWORD=$credential.Password
    dotnet run --project "$OfirRoot/tools/Ofir.Migrations" --no-launch-profile -- --bootstrap-local
    Assert-NativeSuccess 'bootstrap de acesso local'
} finally { Remove-Item Env:OFIR_INITIAL_PASSWORD -ErrorAction SilentlyContinue }
Write-Host "Login inicial: $($credential.Login). Senha disponível apenas em $credentialPath (fora do Git)."
