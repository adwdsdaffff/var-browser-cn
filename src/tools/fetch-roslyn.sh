#!/usr/bin/env bash
# 下载 Roslyn 编译器到 tools/csc（仅用于语法检查，不需要 .NET SDK）。
set -eu

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DEST="$ROOT/tools/csc"
VERSION="${ROSLYN_VERSION:-4.8.0}"

if [ -f "$DEST/csc.dll" ]; then
    echo "已存在 $DEST/csc.dll，跳过下载"
    exit 0
fi

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

curl -sSL -o "$TMP/roslyn.nupkg" "https://www.nuget.org/api/v2/package/Microsoft.Net.Compilers.Toolset/$VERSION"
mkdir -p "$DEST"
unzip -q "$TMP/roslyn.nupkg" 'tasks/netcore/bincore/*' -d "$TMP"
cp -r "$TMP/tasks/netcore/bincore/." "$DEST/"
echo "Roslyn $VERSION 已解压到 $DEST"
