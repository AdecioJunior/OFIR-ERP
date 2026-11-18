param(
    [ValidateSet('Init','Token','Consultar','Apontar','Status')][string]$Action='Consultar',
    [string]$Subject,[Guid]$EmpresaId,[Guid]$EstabelecimentoId,[Guid]$OrdemId,[Guid]$EtapaId,
    [Guid]$OperationId,[string]$PayloadPath
)
. "$PSScriptRoot/Local.Common.ps1"
$simulatorDirectory=Join-Path $OfirLocal 'integration-simulator'
$privatePath=Join-Path $simulatorDirectory 'private.pem'
$publicPath=Join-Path $simulatorDirectory 'public.pem'
$tokenPath=Join-Path $simulatorDirectory 'access-token.txt'
function ConvertTo-Base64Url([byte[]]$bytes){return [Convert]::ToBase64String($bytes).TrimEnd('=').Replace('+','-').Replace('/','_')}
if($Action -eq 'Init'){
    if((Test-Path -LiteralPath $privatePath) -or (Test-Path -LiteralPath $publicPath)){throw 'As chaves já existem. Não são substituídas automaticamente.'}
    New-Item -ItemType Directory -Path $simulatorDirectory -Force | Out-Null
    # Keep the issuing key private to the current Windows account and SYSTEM.
    $acl=Get-Acl -LiteralPath $simulatorDirectory
    $acl.SetAccessRuleProtection($true,$false)
    foreach($sid in @([System.Security.Principal.WindowsIdentity]::GetCurrent().User,[System.Security.Principal.SecurityIdentifier]::new('S-1-5-18'))){
        $acl.AddAccessRule([System.Security.AccessControl.FileSystemAccessRule]::new($sid,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
    }
    Set-Acl -LiteralPath $simulatorDirectory -AclObject $acl
    $rsa=[System.Security.Cryptography.RSA]::Create(3072)
    try{[IO.File]::WriteAllText($privatePath,$rsa.ExportPkcs8PrivateKeyPem());[IO.File]::WriteAllText($publicPath,$rsa.ExportSubjectPublicKeyInfoPem())}finally{$rsa.Dispose()}
    Write-Output 'Simulador inicializado em .local/integration-simulator. Reinicie o host local. Nenhum acesso foi autorizado e nenhum token foi emitido.'
    return
}
if($Action -eq 'Token'){
    if([string]::IsNullOrWhiteSpace($Subject) -or $Subject.Length -gt 200){throw 'Informe o identificador técnico autorizado em Acessos de integração.'}
    $rsa=[System.Security.Cryptography.RSA]::Create()
    try{
        $rsa.ImportFromPem([IO.File]::ReadAllText($privatePath))
        $header=ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"RS256","typ":"JWT"}'))
        $claims=@{iss='https://ofir.local/issuer';aud='ofir-production';sub=$Subject;exp=[DateTimeOffset]::UtcNow.AddMinutes(5).ToUnixTimeSeconds()} | ConvertTo-Json -Compress
        $payload=ConvertTo-Base64Url ([Text.Encoding]::UTF8.GetBytes($claims))
        $unsigned=$header+'.'+$payload
        $signature=ConvertTo-Base64Url ($rsa.SignData([Text.Encoding]::UTF8.GetBytes($unsigned),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1))
        [IO.File]::WriteAllText($tokenPath,$unsigned+'.'+$signature)
    }finally{$rsa.Dispose()}
    Write-Output 'Token local de cinco minutos salvo em arquivo privado. O conteúdo não será exibido.'
    return
}
if($EmpresaId -eq [Guid]::Empty -or $EstabelecimentoId -eq [Guid]::Empty){throw 'Informe empresa e unidade.'}
$headers=@{Authorization='Bearer '+[IO.File]::ReadAllText($tokenPath);Accept='application/json'}
$prefix="http://127.0.0.1:5180/api/v1/integracao/empresas/$EmpresaId/estabelecimentos/$EstabelecimentoId"
if($Action -eq 'Consultar'){
    $url=if($OrdemId -eq [Guid]::Empty){$prefix+'/ordens'}else{$prefix+'/ordens/'+$OrdemId}
    Invoke-RestMethod -Uri $url -Headers $headers | ConvertTo-Json -Depth 12
    return
}
if($OrdemId -eq [Guid]::Empty -or $EtapaId -eq [Guid]::Empty -or $OperationId -eq [Guid]::Empty){throw 'Informe ordem, etapa e UUID original da operação.'}
$url="$prefix/ordens/$OrdemId/etapas/$EtapaId"
if($Action -eq 'Status'){Invoke-RestMethod -Uri "$url/operacoes/$OperationId" -Headers $headers | ConvertTo-Json -Depth 8;return}
if(-not $PayloadPath -or -not (Test-Path -LiteralPath $PayloadPath)){throw 'Informe o arquivo JSON de apontamento. A confirmação altera o banco de dados do ambiente local.'}
$headers['Idempotency-Key']=$OperationId.ToString()
Invoke-RestMethod -Method Post -Uri "$url/apontamentos" -Headers $headers -ContentType 'application/json' -Body ([IO.File]::ReadAllText((Resolve-Path -LiteralPath $PayloadPath))) | ConvertTo-Json -Depth 8
