@echo off
setlocal
set "OFIR_PWSH="
for /f "delims=" %%I in ('where pwsh.exe 2^>nul') do if not defined OFIR_PWSH set "OFIR_PWSH=%%I"
if not defined OFIR_PWSH if exist "%ProgramFiles%\PowerShell\7\pwsh.exe" set "OFIR_PWSH=%ProgramFiles%\PowerShell\7\pwsh.exe"
if not defined OFIR_PWSH if exist "%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe" set "OFIR_PWSH=%USERPROFILE%\.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe"
if not defined OFIR_PWSH (
  echo PowerShell 7 nao encontrado. Instale-o ou adicione pwsh.exe ao PATH.
  pause
  exit /b 1
)
"%OFIR_PWSH%" -NoLogo -NoProfile -File "%~dp0scripts\Manage-Local.ps1" %*
exit /b %errorlevel%
