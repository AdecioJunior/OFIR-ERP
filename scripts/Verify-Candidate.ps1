param([Parameter(Mandatory)][string]$Candidate)
$ErrorActionPreference='Stop';$candidatePath=[IO.Path]::GetFullPath($Candidate)
$manifest=Get-Content -LiteralPath (Join-Path $candidatePath 'candidate.json') -Raw|ConvertFrom-Json
if($manifest.version -ne 1 -or $manifest.productionAuthorized -ne $false -or $manifest.sourceCommit -notmatch '^[a-f0-9]{40}$'){throw 'Manifesto inválido.'}
$paths=[Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach($file in $manifest.files){
    $target=[IO.Path]::GetFullPath((Join-Path $candidatePath $file.path))
    if(-not $target.StartsWith($candidatePath+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -or -not $paths.Add($target)){throw 'Caminho inválido/duplicado no manifesto.'}
    if(-not (Test-Path -LiteralPath $target -PathType Leaf) -or (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant() -ne $file.sha256){throw 'Arquivo ausente ou alterado no candidato.'}
}
foreach($file in (Get-ChildItem -LiteralPath $candidatePath -Recurse -File)){
    if($file.FullName -eq (Join-Path $candidatePath 'candidate.json')){continue}
    if(-not $paths.Contains($file.FullName)){throw 'Arquivo adicional não previsto no candidato.'}
    if($file.Name -match '(^\.env|secrets|initial-access|\.pem$|\.pfx$|\.key$|appsettings\..*Local\.json$)'){throw 'Arquivo privado no candidato.'}
}
$actual=dotnet (Join-Path $candidatePath 'migrations/Ofir.Migrations.dll') --manifest|ConvertFrom-Json
if($LASTEXITCODE -ne 0 -or ($actual|ConvertTo-Json -Compress) -ne ($manifest.migrations|ConvertTo-Json -Compress)){throw 'Migrations do pacote divergem do manifesto.'}
[ordered]@{verified=$true;commit=$manifest.sourceCommit;workingTree=$manifest.workingTree;fileCount=$paths.Count;migrations=$actual.Count;productionAuthorized=$false}|ConvertTo-Json
