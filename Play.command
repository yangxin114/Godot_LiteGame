#!/bin/zsh
set -eu
cd "${0:A:h}"
engine=/Applications/Godot_mono.app/Contents/MacOS/Godot
export PATH="/usr/local/share/dotnet:/opt/homebrew/bin:$PATH"
dotnet build Test.csproj -p:RestorePackagesPath="$PWD/.godot/packages" -p:UseSharedCompilation=false -p:NuGetAudit=false
exec "$engine" --path "$PWD" "$@"
