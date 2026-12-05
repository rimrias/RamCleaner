@echo off
setlocal

cd /d "%~dp0" || exit /b 1

set "CONFIGURATION=Release"
set "RUNTIME=win-x64"
set "OUTPUT=%~dp0publish\RamCleaner"

if not "%~1"=="" set "CONFIGURATION=%~1"
if not "%~2"=="" set "RUNTIME=%~2"

echo Publishing RamCleaner...
echo Configuration: %CONFIGURATION%
echo Runtime: %RUNTIME%
echo Output: %OUTPUT%

dotnet publish "RamCleaner\RamCleaner.csproj" ^
  --configuration "%CONFIGURATION%" ^
  --runtime "%RUNTIME%" ^
  --self-contained false ^
  --output "%OUTPUT%"

if errorlevel 1 (
  echo Publish failed.
  exit /b 1
)

echo Publish completed: %OUTPUT%
exit /b 0
