@echo off
dotnet publish MAUI/MAUI.csproj -c Release -f net9.0-windows10.0.19041.0 -r win-x64 -p:WindowsPackageType=None -p:GenerateAppxPackageOnBuild=false -p:PublishSingleFile=true -p:SelfContained=true -p:IncludeNativeLibrariesForSelfExtract=true -p:UseMonoRuntime=false -p:PublishDir=../Publish
timeout /t 3
