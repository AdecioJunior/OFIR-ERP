param([ValidateSet('Menu','Start','Stop','Restart','StopAll','Status','Migrate','Logs')][string]$Action = 'Menu')
. "$PSScriptRoot/Local.Common.ps1"
if (-not $IsWindows) { throw 'Este gerenciador e o iniciar.bat destinam-se ao Windows.' }
$webDirectory = Join-Path $OfirRoot 'src/Ofir.Web'
$webExecutable = Join-Path $webDirectory 'bin/Release/net10.0/Ofir.Web.exe'
$allowedExecutables = @(
    [IO.Path]::GetFullPath($webExecutable),
    [IO.Path]::GetFullPath((Join-Path $webDirectory 'bin/Debug/net10.0/Ofir.Web.exe'))
)
$url = 'http://127.0.0.1:5180'

function Get-OfirWebProcess {
    # Nome sozinho não autoriza encerrar um processo: o caminho deve ser deste checkout.
    Get-Process -Name Ofir.Web -ErrorAction SilentlyContinue | Where-Object { $_.Path -in $allowedExecutables }
}

function Stop-OfirWeb {
    foreach ($process in @(Get-OfirWebProcess)) {
        if ($process.Path -notin $allowedExecutables) { throw 'Identidade do processo mudou. Encerramento cancelado.' }
        Stop-Process -InputObject $process -ErrorAction Stop
        if (-not $process.WaitForExit(10000)) { throw 'O host não encerrou dentro do prazo.' }
    }
    Write-Host 'Host OFIR encerrado (ou já estava parado). Banco local preservado.'
}

function Start-OfirWeb {
    if (@(Get-OfirWebProcess).Count) {
        & "$PSScriptRoot/Setup-Local.ps1"
        try { $null = Invoke-WebRequest "$url/health/ready" -TimeoutSec 3 }
        catch { throw 'O host está iniciado, mas sem prontidão. Consulte os logs ou use Reiniciar.' }
        Write-Host "Host OFIR já iniciado em $url. Use Reiniciar para recompilar."
        return
    }
    $listeners = [Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners()
    if ($listeners | Where-Object { $_.Port -eq 5180 }) { throw 'Porta 5180 ocupada por processo não reconhecido. Nenhum processo foi encerrado.' }
    & "$PSScriptRoot/Setup-Local.ps1"
    dotnet restore "$OfirRoot/Ofir.sln" --locked-mode
    Assert-NativeSuccess 'restaurar dependências'
    dotnet build "$webDirectory/Ofir.Web.csproj" -c Release --no-restore
    Assert-NativeSuccess 'compilar host'
    & "$PSScriptRoot/Migrate-Local.ps1"
    Set-OfirEnvironment
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $log = Join-Path $OfirLocal 'web.log'
    $errorLog = Join-Path $OfirLocal 'web-error.log'
    $process = Start-Process -FilePath $webExecutable -ArgumentList @('--urls', $url) -WorkingDirectory $webDirectory -WindowStyle Hidden -RedirectStandardOutput $log -RedirectStandardError $errorLog -PassThru
    $ready = $false
    for ($attempt = 0; $attempt -lt 30; $attempt++) {
        $process.Refresh()
        if ($process.HasExited) { throw "Host encerrou ao iniciar. Consulte $errorLog e $log." }
        try {
            $response = Invoke-WebRequest "$url/health/ready" -TimeoutSec 1
            if ($response.StatusCode -eq 200) { $ready = $true; break }
        } catch { Start-Sleep -Milliseconds 500 }
    }
    if (-not $ready) {
        Stop-OfirWeb
        throw "O host não ficou pronto. Consulte $log e $errorLog."
    }
    Write-Host "OFIR iniciado em $url (PID $($process.Id))."
}

function Show-OfirStatus {
    $processes = @(Get-OfirWebProcess)
    if ($processes.Count) {
        Write-Host "Host OFIR em execução: PID $($processes.Id -join ', ')."
        try {
            $response = Invoke-WebRequest "$url/health/ready" -TimeoutSec 3
            Write-Host "Prontidão: HTTP $($response.StatusCode). $url"
        } catch { Write-Host 'Host sem prontidão. Consulte os logs e o banco.' }
    } else { Write-Host 'Host OFIR parado.' }
    $pgCtl = 'C:\Program Files\PostgreSQL\18\bin\pg_ctl.exe'
    if (Test-Path -LiteralPath (Join-Path $OfirLocal 'postgres/PG_VERSION')) {
        & $pgCtl status -D (Join-Path $OfirLocal 'postgres')
        if ($LASTEXITCODE -eq 3) { Write-Host 'PostgreSQL OFIR parado.' }
        elseif ($LASTEXITCODE -ne 0) { Write-Host 'Não foi possível consultar o PostgreSQL OFIR.' }
    } else { Write-Host 'PostgreSQL OFIR ainda não preparado.' }
    $global:LASTEXITCODE = 0
}

function Invoke-OfirAction([string]$SelectedAction) {
    switch ($SelectedAction) {
        'Start' { Start-OfirWeb }
        'Stop' { Stop-OfirWeb }
        'Restart' { Stop-OfirWeb; Start-OfirWeb }
        'StopAll' { Stop-OfirWeb; & "$PSScriptRoot/Stop-LocalDatabase.ps1"; Write-Host 'Host e banco OFIR encerrados. Dados preservados.' }
        'Status' { Show-OfirStatus }
        'Migrate' {
            if (@(Get-OfirWebProcess).Count) { throw 'Encerre o host antes de executar migrations.' }
            & "$PSScriptRoot/Setup-Local.ps1"
            & "$PSScriptRoot/Migrate-Local.ps1"
        }
        'Logs' {
            foreach ($name in @('web.log','web-error.log','postgres.log')) {
                $path = Join-Path $OfirLocal $name
                Write-Host "--- $name ---"
                if (Test-Path -LiteralPath $path) { Get-Content -LiteralPath $path -Tail 30 }
                else { Write-Host 'Sem log disponível.' }
            }
        }
    }
}

if ($Action -ne 'Menu') {
    try { Invoke-OfirAction $Action; exit 0 }
    catch { Write-Host $_.Exception.Message -ForegroundColor Red; exit 1 }
}
do {
    Write-Host "`nOFIR ERP — servidor local"
    Write-Host '1 Iniciar (preparar banco, compilar e aplicar migrations)'
    Write-Host '2 Encerrar apenas o host'
    Write-Host '3 Reiniciar e recompilar'
    Write-Host '4 Consultar status'
    Write-Host '5 Aplicar migrations (host parado)'
    Write-Host '6 Ver logs'
    Write-Host '7 Encerrar host e banco OFIR'
    Write-Host '0 Sair do menu (mantém o servidor como está)'
    $choice = Read-Host 'Opção'
    $actions = @{ '1'='Start'; '2'='Stop'; '3'='Restart'; '4'='Status'; '5'='Migrate'; '6'='Logs'; '7'='StopAll' }
    if ($choice -eq '0') { break }
    if (-not $actions.ContainsKey($choice)) { Write-Host 'Opção inválida.'; continue }
    try { Invoke-OfirAction $actions[$choice] }
    catch { Write-Host $_.Exception.Message -ForegroundColor Red }
} while ($true)
