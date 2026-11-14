. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project "$OfirRoot/src/Ofir.Web" --no-launch-profile -- --urls http://127.0.0.1:5180
Assert-NativeSuccess 'host web'
