$ErrorActionPreference = 'Stop'
$OfirRoot = Split-Path $PSScriptRoot -Parent
$OfirLocal = Join-Path $OfirRoot '.local'
function Get-OfirSettings {
    $path = Join-Path $OfirLocal 'secrets.json'
    if (-not (Test-Path -LiteralPath $path)) { throw 'Execute scripts/Setup-Local.ps1 primeiro.' }
    return Get-Content -LiteralPath $path -Raw | ConvertFrom-Json
}
function Set-OfirEnvironment {
    $settings = Get-OfirSettings
    $prefix = 'Host=127.0.0.1;Port=55432;Timeout=5;Command Timeout=15;'
    $env:ConnectionStrings__Ofir = $prefix + 'Database=ofir_dev;Username=ofir_app;Password=' + $settings.AppPassword
    $env:OFIR_MIGRATION_CONNECTION = $prefix + 'Database=ofir_dev;Username=ofir_migrator;Password=' + $settings.MigrationPassword
    $env:OFIR_TEST_ADMIN_CONNECTION = $prefix + 'Database=postgres;Username=ofir_admin;Password=' + $settings.AdminPassword
    $env:OFIR_TEST_MIGRATION_CONNECTION = $env:OFIR_MIGRATION_CONNECTION
    $operationsKey=Join-Path $OfirLocal 'operations.key'
    if(Test-Path -LiteralPath $operationsKey){$env:Operations__Enabled='true';$env:Operations__Key=[IO.File]::ReadAllText($operationsKey)}
    $simulatorPublicKey=Join-Path $OfirLocal 'integration-simulator/public.pem'
    if(Test-Path -LiteralPath $simulatorPublicKey){
        $env:Integration__Enabled='true'
        $env:Integration__Issuer='https://ofir.local/issuer'
        $env:Integration__Audience='ofir-production'
        $env:Integration__DevelopmentPublicKeyPem=[IO.File]::ReadAllText($simulatorPublicKey)
    }
}
function Assert-NativeSuccess([string]$operation) { if ($LASTEXITCODE -ne 0) { throw "Falha: $operation (código $LASTEXITCODE)." } }
