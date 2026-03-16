@echo off
dotnet publish MAUI/MAUI.csproj -c Release -f net9.0-windows10.0.19041.0 -r win-x64 -p:PublishDir=../Publish
::timeout /t 3
pause
