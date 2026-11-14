. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
dotnet run --project "$OfirRoot/tools/Ofir.Migrations" --no-launch-profile
Assert-NativeSuccess 'migrations'
