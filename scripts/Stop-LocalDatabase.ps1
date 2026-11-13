param([string]$PgBin = $(if ($IsWindows) { 'C:\Program Files\PostgreSQL\18\bin' } else { '/usr/lib/postgresql/18/bin' }))
. "$PSScriptRoot/Local.Common.ps1"
& (Join-Path $PgBin 'pg_ctl') stop -D (Join-Path $OfirLocal 'postgres') -m fast -w -t 30
Assert-NativeSuccess 'parar PostgreSQL OFIR'
