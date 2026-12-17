#!/usr/bin/env bash
set -euo pipefail
ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
VERSION="${1:-1.0.0}"
DIST="dist/ofviremp-mad-${VERSION}"
rm -rf publish "$DIST"
mkdir -p publish "$DIST"

echo "[1/4] Build & test"
dotnet build -c Release
DOTNET_ROLL_FORWARD=Major dotnet test -c Release

echo "[2/4] Publish CLI for Windows/macOS/Linux"
dotnet publish src/OficinaEmpleo.Cli -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish/windows-x64
dotnet publish src/OficinaEmpleo.Cli -c Release -r osx-x64 --self-contained true -p:PublishSingleFile=true -o publish/macos-x64
dotnet publish src/OficinaEmpleo.Cli -c Release -r osx-arm64 --self-contained true -p:PublishSingleFile=true -o publish/macos-arm64
dotnet publish src/OficinaEmpleo.Cli -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o publish/linux-x64

echo "[3/4] Package docs/source"
cp -r README.md LICENSE docs src OficinaEmpleo.sln scripts .github "$DIST/"

echo "[4/4] Create zip artifacts"
mkdir -p dist
(cd publish/windows-x64 && zip -qr "../../dist/ofviremp-mad-${VERSION}-windows-x64.zip" .)
(cd publish/macos-x64 && zip -qr "../../dist/ofviremp-mad-${VERSION}-macos-x64.zip" .)
(cd publish/macos-arm64 && zip -qr "../../dist/ofviremp-mad-${VERSION}-macos-arm64.zip" .)
(cd publish/linux-x64 && zip -qr "../../dist/ofviremp-mad-${VERSION}-linux-x64.zip" .)
(cd dist && zip -qr "ofviremp-mad-${VERSION}-source.zip" "ofviremp-mad-${VERSION}")

echo "Artifacts created in dist/"
ls -lh dist/
