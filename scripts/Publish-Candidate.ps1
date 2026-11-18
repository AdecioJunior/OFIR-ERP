param([switch]$WorkingTree,[string]$Version='0.1.0-demo.1')
$ErrorActionPreference='Stop'
$candidateRoot=Split-Path $PSScriptRoot -Parent
if($Version -notmatch '^\d+\.\d+\.\d+(?:-[a-zA-Z0-9.-]+)?$'){throw 'Versão inválida.'}
Push-Location $candidateRoot
try{
    $commit=(git rev-parse HEAD).Trim();if($LASTEXITCODE -ne 0){throw 'Não foi possível identificar o commit.'}
    $dirty=[bool](git status --porcelain)
    if($dirty -and -not $WorkingTree){throw 'O pacote exige árvore limpa. Use WorkingTree somente para ensaio identificado como não publicável.'}
    $buildId=$commit.Substring(0,12)+$(if($dirty){'-working'}else{''})
    $destination=Join-Path $candidateRoot ('output/candidates/'+$Version+'-'+$buildId+'-'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    dotnet restore Ofir.sln --locked-mode
    if($LASTEXITCODE -ne 0){throw 'Restore bloqueado falhou.'}
    foreach($project in @(@('src/Ofir.Web','web'),@('tools/Ofir.Migrations','migrations'),@('tools/Ofir.Recovery','recovery'),@('tools/Ofir.Pilot','qualification'))){
        dotnet publish "$($project[0])" -c Release --no-restore -o (Join-Path $destination $project[1]) -p:ContinuousIntegrationBuild=true "-p:Version=$Version" "-p:SourceRevisionId=$commit" --nologo
        if($LASTEXITCODE -ne 0){throw 'Publish falhou.'}
    }
    # Deployment never carries the automatic development worker or local simulator configuration.
    $development=Join-Path $destination 'web/appsettings.Development.json'
    if(Test-Path -LiteralPath $development){Remove-Item -LiteralPath $development}
    $migrationManifest=dotnet (Join-Path $destination 'migrations/Ofir.Migrations.dll') --manifest
    if($LASTEXITCODE -ne 0){throw 'Manifesto das migrations falhou.'}
    $files=@(Get-ChildItem -LiteralPath $destination -Recurse -File | Sort-Object FullName | ForEach-Object {
        [ordered]@{path=[IO.Path]::GetRelativePath($destination,$_.FullName).Replace('\','/');sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()}
    })
    $manifest=[ordered]@{version=1;productVersion=$Version;sourceCommit=$commit;workingTree=$dirty;purpose='demonstracao-e-qualificacao';productionAuthorized=$false;sdk=(dotnet --version).Trim();platform=[Runtime.InteropServices.RuntimeInformation]::OSDescription;architecture=[Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture.ToString();migrations=($migrationManifest|ConvertFrom-Json);files=$files}
    [IO.File]::WriteAllText((Join-Path $destination 'candidate.json'),($manifest|ConvertTo-Json -Depth 12))
    # Fixed entry ordering and timestamps allow identical source builds to produce the same archive.
    $archivePath=$destination+'.zip';$stream=[IO.File]::Create($archivePath)
    try{
        $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
        try{foreach($file in (Get-ChildItem -LiteralPath $destination -Recurse -File|Sort-Object FullName)){
            $entry=$zip.CreateEntry([IO.Path]::GetRelativePath($destination,$file.FullName).Replace('\','/'),[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $sourceStream=[IO.File]::OpenRead($file.FullName);$entryStream=$entry.Open();try{$sourceStream.CopyTo($entryStream)}finally{$entryStream.Dispose();$sourceStream.Dispose()}
        }}finally{$zip.Dispose()}
    }finally{$stream.Dispose()}
    [ordered]@{candidate=$destination;archive=$archivePath;sha256=(Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant();commit=$commit;workingTree=$dirty}|ConvertTo-Json
}finally{Pop-Location}
