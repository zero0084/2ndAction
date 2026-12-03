#!/bin/bash
# 開発版(試験用の別製品名)を作る。$1 = ログ名
cd /c/GameProject/2ndAction
LOG=Docs/Multi_2026-12-03/I/${1:-build_dev}.log
timeout 1500 "/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe" -batchmode -quit -projectPath "$(cygpath -w Unity/2ndAction)" -executeMethod ${2:-BuildWindowsProductSandbox.BuildDev} -logFile "$(cygpath -w $LOG)"
echo exit=$?; grep -E "error CS" $LOG | sort -u | head -20; grep -E "Build Finished|result=|ReleaseCompileCheck" $LOG | tail -3
