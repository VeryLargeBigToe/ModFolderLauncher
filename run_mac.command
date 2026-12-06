#!/bin/bash
# Double-click this file on a Mac, or run it from Terminal, to launch ModFolderLauncher.
set -euo pipefail
cd "$(dirname "$0")"

need_dotnet() {
  echo
  echo "ModFolderLauncher needs the .NET 8 SDK."
  echo "Install it from https://dot.net/download then run this file again."
  echo
  read -r -p "Press Return to close. " _
  exit 1
}

if ! command -v dotnet >/dev/null 2>&1; then
  # Common install locations if PATH is thin in Finder-launched scripts
  for candidate in /usr/local/share/dotnet/dotnet "$HOME/.dotnet/dotnet"; do
    if [ -x "$candidate" ]; then
      export PATH="$(dirname "$candidate"):$PATH"
      export DOTNET_ROOT="$(dirname "$candidate")"
      break
    fi
  done
fi

command -v dotnet >/dev/null 2>&1 || need_dotnet
if ! dotnet --list-sdks | grep -q '^8\.'; then
  echo "A .NET 8 SDK is required. Installed SDKs:"
  dotnet --list-sdks || true
  need_dotnet
fi

echo "Starting ModFolderLauncher…"
exec dotnet run --project src/ModFolderLauncher/ModFolderLauncher.csproj -c Release --no-restore 2>/dev/null \
  || exec dotnet run --project src/ModFolderLauncher/ModFolderLauncher.csproj -c Release
