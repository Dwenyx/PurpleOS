#!/usr/bin/env bash
# Builds dist/PurpleOS-Setup.exe. Like Clipr, the app is its own installer: launched from anywhere
# other than its install folder, it shows the setup and copies itself to %LOCALAPPDATA%\Programs\PurpleOS.
# Needs: .NET 8 SDK (with WindowsDesktop).
set -euo pipefail
cd "$(dirname "$0")"
rm -rf out/app && mkdir -p out/app dist
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o out/app
cp out/app/PurpleOS.exe dist/PurpleOS-Setup.exe
ls -la dist
