. "$PSScriptRoot/Local.Common.ps1"
Set-OfirEnvironment
dotnet build "$OfirRoot/Ofir.sln" --no-restore --configuration Release -m:1
Assert-NativeSuccess 'compilação para testes'
dotnet test "$OfirRoot/tests/Ofir.Tests/Ofir.Tests.csproj" --no-build --no-restore --configuration Release -m:1 --logger 'console;verbosity=normal'
Assert-NativeSuccess 'testes'
