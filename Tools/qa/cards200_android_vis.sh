#!/bin/bash
# 2026-12-02 カード200枚化: Android(エミュレーター)で見やすさの試験(-qaC2Verify -c2vOnly V)を横・縦で走らせ、撮った画像と表を取り出す。
#  使い方: bash Tools/qa/cards200_android_vis.sh <出力フォルダ> [APK(開発版。省略 = 入れ直さない)]
#  ・保存は -memSave(エミュの保存ファイルに触れない)。エミュは -force-gles30 必須(Vulkan で止まる)
#  ・ONLINE の試験と同時に動かさない(エミュがいると HOST の Relay が切れる)
ADB="${ADB:-/c/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe}"
export MSYS_NO_PATHCONV=1
P=com.zero0084.action2nd; A=$P/com.unity3d.player.UnityPlayerGameActivity
OUT=$(realpath -m "${1:?out}"); APK=$2; mkdir -p "$OUT"
"$ADB" wait-for-device; until [ "$("$ADB" shell getprop sys.boot_completed 2>/dev/null | tr -d '\r')" = "1" ]; do sleep 3; done
[ -n "$APK" ] && "$ADB" install -r -d "$APK" | tail -1
"$ADB" shell svc power stayon true
for ori in landscape portrait; do
  R=c2v_$ori; D=/sdcard/Android/data/$P/files/$R # 撮影はアプリのフォルダからの相対で渡す(絶対パスだと保存されない)
  "$ADB" shell am force-stop $P; "$ADB" logcat -c; "$ADB" shell rm -rf $D
  "$ADB" shell "am start -n $A -e unity '-force-gles30 -memSave -qaOrient $ori -qaC2Verify $R -c2vOnly V -c2vSecs 30'" >/dev/null
  t0=$(date +%s)
  while :; do
    sleep 20; s=$(( $(date +%s) - t0 ))
    "$ADB" logcat -d -s Unity 2>/dev/null | grep -aq -E "CHECK\(S\) FAILED|ALL CHECKS PASSED" && { echo "$ori finished at ${s}s"; break; }
    "$ADB" shell pidof $P >/dev/null || { echo "$ori: app ended at ${s}s"; break; }
    [ $s -gt 1500 ] && { echo "$ori: time limit"; break; }
  done
  mkdir -p "$OUT/$ori"; "$ADB" pull $D/. "$(cygpath -w "$OUT/$ori")" >/dev/null 2>&1
  "$ADB" logcat -d -s Unity > "$OUT/$ori/unity.log" 2>/dev/null
  echo "$ori: $(grep -a -h -E 'ALL CHECKS PASSED|CHECK\(S\) FAILED' $OUT/$ori/qa_*.txt | tail -1) exceptions $(grep -a -c 'Exception' $OUT/$ori/unity.log) shots $(ls $OUT/$ori/*.png 2>/dev/null | wc -l)"
  grep -a -h "^\[V\]\|\[c2v\] screen" $OUT/$ori/qa_*.txt | cut -c1-200
done
"$ADB" shell am force-stop $P
