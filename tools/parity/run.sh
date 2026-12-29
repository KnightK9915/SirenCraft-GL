#!/bin/sh
# 用法: tools/parity/run.sh <Artisan 仓库> <Craftimizer 仓库> <Teamcraft simulator.umd.js> <临时目录> [局数] [种子]
set -e
here=$(cd "$(dirname "$0")" && pwd); tmp=$4
python -I "$here/extract_artisan.py" "$1" "$tmp/artisan_extract"
dotnet build "$here" -c Release --nologo -v q -p:Artisan="$(cygpath -m "$tmp/artisan_extract")" -p:Craftimizer="$(cygpath -m "$2")" | grep -E 'error|错误' | head -5
ok=0
dotnet "$here/bin/Release/net10.0/Parity.dll" "$here/../../data" "${5:-200000}" "${6:-1}" "$tmp/trace.jsonl" 20000 || ok=1
node "$here/teamcraft.js" "$3" "$tmp/trace.jsonl" || ok=1
exit $ok
