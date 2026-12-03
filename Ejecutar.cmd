@echo off
rem Lanza MiVisualizador sin ventana de consola (usa dotnet, que si esta firmado).
rem Usa la compilacion de _build (la version con panel y widgets).
set "DLL=%~dp0_build\MiVisualizador.dll"
set "DOTNET=%USERPROFILE%\.dotnet\dotnet.exe"
if not exist "%DOTNET%" set "DOTNET=dotnet"
rem Si hay una version nueva esperando en _build_next (se compila ahi mientras la app esta abierta), se aplica.
if exist "%~dp0_build_next\MiVisualizador.dll" (
  robocopy "%~dp0_build_next" "%~dp0_build" /E /NFL /NDL /NJH /NJS /NP >nul
  if not errorlevel 8 rmdir /s /q "%~dp0_build_next"
)
if not exist "%DLL%" (
  echo Compilando por primera vez...
  "%DOTNET%" build "%~dp0MiVisualizador\MiVisualizador.csproj" -c Release -o "%~dp0_build"
)
powershell -NoProfile -WindowStyle Hidden -Command "Start-Process -FilePath '%DOTNET%' -ArgumentList '\"%DLL%\"' -WindowStyle Hidden"
