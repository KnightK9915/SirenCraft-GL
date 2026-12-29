#!/bin/sh
# 用法: tools/arena/build.sh <Artisan 仓库> <临时目录>      截出 Artisan 的求解器并编译评测场
set -e
here=$(cd "$(dirname "$0")" && pwd)
python -I "$here/extract_artisan.py" "$1" "$2/arena_artisan"
dotnet build "$here" -c Release --nologo -v q -p:Artisan="$(cygpath -m "$2/arena_artisan")"
