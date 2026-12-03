#!/bin/bash
set -e
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$SCRIPT_DIR/brain"
echo "正在启动 FarmGuard 星露谷 AI 队友大脑（端口 8765）..."
echo "提示：启动后保持本窗口开启，然后正常通过 Steam/SMAPI 启动《星露谷物语》即可！"
echo ""
exec python3 server.py
