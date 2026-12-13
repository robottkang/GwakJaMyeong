@echo off
setlocal
pushd "%~dp0Server\GameServer" || exit /b 1

if exist "..\.cache\packages\" set "NUGET_PACKAGES=%~dp0Server\.cache\packages"
dotnet run --project GameServer.csproj --no-launch-profile
set "result=%errorlevel%"

popd
if not "%result%"=="0" pause
exit /b %result%
