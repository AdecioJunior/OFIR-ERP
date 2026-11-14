. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
dotnet test "$OfirRoot/Ofir.sln" --no-restore --configuration Release --logger 'console;verbosity=normal'
Assert-NativeSuccess 'testes'
