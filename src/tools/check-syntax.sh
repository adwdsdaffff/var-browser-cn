#!/usr/bin/env bash
# 语法 / 括号配平检查。
#
# 为什么不是完整编译：var_browser 需要引用 VaM 安装目录里的 UnityEngine.dll、
# Assembly-CSharp.dll 等闭源程序集，这些不能进仓库，所以云端无法真正编译。
# 这里用 Roslyn 只做「解析 + 语义绑定」一遍，并把「缺程序集」类错误过滤掉：
#   CS0246 / CS0234 / CS0006  —— 缺类型 / 缺命名空间 / 缺引用，预期噪音
# 真正必须为 0 的是语法类错误（CS1002 缺分号、CS1513 缺右括号、CS1519 非法标记 …）。
set -u

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
CSC="$ROOT/tools/csc/csc.dll"

if [ ! -f "$CSC" ]; then
    echo "找不到 $CSC，请先运行 tools/fetch-roslyn.sh" >&2
    exit 2
fi

REFDIR="$(dotnet --list-runtimes | tr -d '\r' | sed -n 's/^Microsoft\.NETCore\.App \([^ ]*\) \[\(.*\)\]$/\2|\1/p' | sort -V | tail -1 | cut -d'|' -f1)"
if [ -z "${REFDIR:-}" ] || [ ! -d "$REFDIR" ]; then
    echo "找不到 Microsoft.NETCore.App 运行时目录" >&2
    exit 2
fi

REFS=()
for name in System.Private.CoreLib System.Runtime System.Collections System.Linq System.IO.FileSystem mscorlib netstandard System.Xml.ReaderWriter; do
    if [ -f "$REFDIR/$name.dll" ]; then
        REFS+=("/r:$REFDIR/$name.dll")
    fi
done

OUT="$(mktemp -d)"
trap 'rm -rf "$OUT"' EXIT

# HeapSnapshotCollector.cs 依赖 UnityEditor，被 #if UNITY_EDITOR 包住，这里不参与检查
mapfile -t SOURCES < <(find "$ROOT/src" -name '*.cs' ! -name 'HeapSnapshotCollector.cs' | sort)

dotnet "$CSC" /nologo /noconfig /nostdlib+ /target:library /out:"$OUT/check.dll" \
    /langversion:7.3 /define:TRACE "${REFS[@]}" "${SOURCES[@]}" > "$OUT/log.txt" 2>&1

# 语法类错误：只要出现其中任何一个就失败
if grep -qE 'error CS(1002|1003|1010|1022|1026|1513|1514|1519|1520|1525|1526|1585|0116|8124|8025)' "$OUT/log.txt"; then
    echo "发现语法错误：" >&2
    grep -E 'error CS(1002|1003|1010|1022|1026|1513|1514|1519|1520|1525|1526|1585|0116|8124|8025)' "$OUT/log.txt" >&2
    exit 1
fi

total=$(grep -c 'error CS' "$OUT/log.txt" || true)
missing=$(grep -cE 'error CS(0246|0234|0006|0518)' "$OUT/log.txt" || true)
echo "语法检查通过：共 $total 条诊断，其中「缺程序集/缺预定义类型」类 $missing 条（预期噪音）。"
