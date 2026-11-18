param([string]$PostgresBin = 'C:\Program Files\PostgreSQL\18\bin')
. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
$backupDirectory = Join-Path $OfirLocal 'backups'
$null = New-Item -ItemType Directory -Path $backupDirectory -Force
if ($IsWindows) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().Name
    & icacls $backupDirectory /inheritance:r /grant:r "${identity}:(OI)(CI)F" '*S-1-5-18:(OI)(CI)F' | Out-Null
    Assert-NativeSuccess 'restringir acesso à cópia'
}
dotnet run --project "$OfirRoot/tools/Ofir.Recovery" -c Release --no-build -- $PostgresBin $backupDirectory
Assert-NativeSuccess 'backup e ensaio isolado de recuperação'
