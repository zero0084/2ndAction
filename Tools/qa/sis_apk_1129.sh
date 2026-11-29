#!/bin/bash
# 2026-11-29: 製品版のコンパイル確認 → 確認用 APK(BuildAndroid.Build)→ versionCode をプロジェクトの値 459 へ戻す
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
D=$ROOT/Docs/Sisters_2026-11-29
U="/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe"
P=$ROOT/Unity/2ndAction
W() { cygpath -w "$1"; }
echo "######## release compile check $(date +%H:%M:%S)"
"$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod ReleaseCompileCheck.Run -logFile "$(W $D/build_release_check.log)"
echo "exit=$?"; grep -a "ReleaseCompileCheck\|error CS" "$D/build_release_check.log" | sort -u | tail -8
echo "######## apk $(date +%H:%M:%S)"
"$U" -batchmode -quit -projectPath "$(W $P)" -executeMethod BuildAndroid.Build -logFile "$(W $D/build_apk.log)"
echo "exit=$?"; grep -a "BuildAndroid\|error CS\|Build Finished\|result" "$D/build_apk.log" | sort -u | tail -8
ls -la "$P/Builds/Android/2ndAction.apk"
grep -n "AndroidBundleVersionCode\|bundleVersion:" "$P/ProjectSettings/ProjectSettings.asset"
sed -i 's/AndroidBundleVersionCode: 460/AndroidBundleVersionCode: 459/' "$P/ProjectSettings/ProjectSettings.asset"
grep -n "AndroidBundleVersionCode" "$P/ProjectSettings/ProjectSettings.asset"
echo "######## all done $(date +%H:%M:%S)"
