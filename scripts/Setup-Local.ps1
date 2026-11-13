param([string]$PgBin = $(if ($IsWindows) { 'C:\Program Files\PostgreSQL\18\bin' } else { '/usr/lib/postgresql/18/bin' }))
. "$PSScriptRoot/Local.Common.ps1"
if (-not (Test-Path -LiteralPath (Join-Path $PgBin 'initdb.exe')) -and
    -not (Test-Path -LiteralPath (Join-Path $PgBin 'initdb'))) { throw 'PostgreSQL 18 não encontrado. Informe -PgBin.' }
$version = & (Join-Path $PgBin 'pg_ctl') --version
if ($version -notmatch '\b18\.') { throw 'É necessário PostgreSQL 18.' }
$null = New-Item -ItemType Directory -Path $OfirLocal -Force
if ($IsWindows) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent().User
    # icacls altera apenas a DACL, sem exigir privilégios para escrever a SACL.
    & icacls $OfirLocal /inheritance:r /grant:r "*$($identity.Value):(OI)(CI)F" | Out-Null
    Assert-NativeSuccess 'permissões do diretório local'
    $unexpected = @((Get-Acl -LiteralPath $OfirLocal).Access | Where-Object {
        $_.AccessControlType -eq 'Allow' -and $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value -ne $identity.Value
    })
    if ($unexpected.Count) { throw 'Diretório .local tem acesso adicional. Revise suas permissões antes de gravar credenciais.' }
} else { & chmod 700 $OfirLocal; Assert-NativeSuccess 'permissão do diretório local' }
$secretPath = Join-Path $OfirLocal 'secrets.json'
if (-not (Test-Path -LiteralPath $secretPath)) {
    if (Test-Path -LiteralPath (Join-Path $OfirLocal 'postgres/PG_VERSION')) { throw 'Cluster existente sem credenciais. Recuperar o arquivo sem reinicializar dados.' }
    $secrets = @{
        AdminPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
        MigrationPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
        AppPassword = [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24))
    }
    [IO.File]::WriteAllText($secretPath, ($secrets | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
}
$settings = Get-OfirSettings
$pgData = Join-Path $OfirLocal 'postgres'
if (-not (Test-Path -LiteralPath (Join-Path $pgData 'PG_VERSION'))) {
    $passwordPath = Join-Path $OfirLocal 'init-password'
    try {
        [IO.File]::WriteAllText($passwordPath, $settings.AdminPassword, [Text.UTF8Encoding]::new($false))
        & (Join-Path $PgBin 'initdb') -D $pgData -U ofir_admin --encoding=UTF8 --locale=C --auth=scram-sha-256 "--pwfile=$passwordPath"
        Assert-NativeSuccess 'initdb'
    } finally { if (Test-Path -LiteralPath $passwordPath) { Remove-Item -LiteralPath $passwordPath } }
    Add-Content -LiteralPath (Join-Path $pgData 'postgresql.conf') -Value "`nlisten_addresses = '127.0.0.1'`nport = 55432`nmax_connections = 30`nshared_buffers = '64MB'"
    # Builds Debian usam /var/run/postgresql para sockets Unix; o runner não é dono dele.
    # A instância OFIR só precisa de TCP em loopback, também no Linux.
    if (-not $IsWindows) {
        Add-Content -LiteralPath (Join-Path $pgData 'postgresql.conf') -Value "unix_socket_directories = ''"
    }
}
& (Join-Path $PgBin 'pg_ctl') status -D $pgData *> $null
if ($LASTEXITCODE -ne 0) {
    & (Join-Path $PgBin 'pg_ctl') start -D $pgData -l (Join-Path $OfirLocal 'postgres.log') -w -t 30
    Assert-NativeSuccess 'iniciar PostgreSQL OFIR'
}
$oldPassword = $env:PGPASSWORD
try {
    $env:PGPASSWORD = $settings.AdminPassword
    $psqlArgs = @('-X','--no-password','-h','127.0.0.1','-p','55432','-U','ofir_admin','-d','postgres','-v','ON_ERROR_STOP=1')
    $sql = @"
DO `$ofir`$
BEGIN
 IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname='ofir_migrator') THEN
  CREATE ROLE ofir_migrator LOGIN PASSWORD '$($settings.MigrationPassword)';
 END IF;
 IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname='ofir_app') THEN
  CREATE ROLE ofir_app LOGIN PASSWORD '$($settings.AppPassword)';
 END IF;
END `$ofir`$;
"@
    $sql | & (Join-Path $PgBin 'psql') @psqlArgs
    Assert-NativeSuccess 'criar usuários exclusivos'
    $exists = & (Join-Path $PgBin 'psql') @psqlArgs -tAc "SELECT 1 FROM pg_database WHERE datname='ofir_dev'"
    Assert-NativeSuccess 'consultar banco OFIR'
    if ($exists -ne '1') { 'CREATE DATABASE ofir_dev OWNER ofir_migrator;' | & (Join-Path $PgBin 'psql') @psqlArgs; Assert-NativeSuccess 'criar banco OFIR' }
    'REVOKE ALL ON DATABASE ofir_dev FROM PUBLIC; GRANT CONNECT ON DATABASE ofir_dev TO ofir_migrator, ofir_app;' | & (Join-Path $PgBin 'psql') @psqlArgs
    Assert-NativeSuccess 'permissões do banco'
    'REVOKE CREATE ON SCHEMA public FROM PUBLIC;' | & (Join-Path $PgBin 'psql') @psqlArgs -d ofir_dev
    Assert-NativeSuccess 'permissões do schema público'
} finally { $env:PGPASSWORD = $oldPassword }
'PostgreSQL local OFIR pronto em 127.0.0.1:55432. Credenciais restritas em .local (ignorado pelo Git).'
