#!/usr/bin/env bash
set -euo pipefail

version="${1:?Informe a versão, por exemplo: scripts/build-installer.sh 0.1.0}"
root="$(cd "$(dirname "$0")/.." && pwd)"
publish="$root/publish/win-x64"
releases="$root/Releases"

cd "$root"
rm -rf "$publish"
dotnet tool restore
dotnet publish src/ContabilDesk.UI -c Release -r win-x64 --self-contained -p:Version="$version" -o "$publish"
dotnet vpk "[win]" pack \
    --packId ContabilDeskApp \
    --packTitle ContabilDesk \
    --packVersion "$version" \
    --packDir "$publish" \
    --mainExe ContabilDesk.UI.exe \
    --icon "$root/src/ContabilDesk.UI/Assets/icon.ico" \
    --runtime win-x64 \
    --outputDir "$releases"
