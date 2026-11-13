param([string]$PgBin = $(if ($IsWindows) { 'C:\Program Files\PostgreSQL\18\bin' } else { '/usr/lib/postgresql/18/bin' }))
. "$PSScriptRoot/Local.Common.ps1"
if (-not (Test-Path -LiteralPath (Join-Path $OfirLocal 'postgres/PG_VERSION'))) { return }
& (Join-Path $PgBin 'pg_ctl') status -D (Join-Path $OfirLocal 'postgres') *> $null
if ($LASTEXITCODE -eq 3) { return }
& (Join-Path $PgBin 'pg_ctl') stop -D (Join-Path $OfirLocal 'postgres') -m fast -w -t 30
Assert-NativeSuccess 'parar PostgreSQL OFIR'
