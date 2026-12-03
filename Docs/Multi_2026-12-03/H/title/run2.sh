#!/bin/bash
# 依頼H-②: タイトルの背景 = 最後に実際に出発したマップ。1つの試験用保存ファイル(-fileSave)で起動を繰り返す
cd /c/GameProject/2ndAction
T=$PWD/Docs/Multi_2026-12-03/H/title/${SUB:-.}
EXE=${EXE:-$PWD/Unity/2ndAction/Builds/WindowsDevSandbox/OneMoreMile.exe}
SAVE=$T/save_seq.json; rm -f "$SAVE"
n=0
run() { # w h args...
  local w=$1 h=$2; shift 2; n=$((n+1)); local d=$T/s$(printf %02d $n); rm -rf "$d"; mkdir -p "$d"
  local t0=$(date +%s.%N)
  "$EXE" -screen-fullscreen 0 -screen-width $w -screen-height $h -titleScreen 1 -qaTitle "$(cygpath -w $d)" -fileSave "$(cygpath -w $SAVE)" -logFile "$(cygpath -w $d/player.log)" "$@"
  local t1=$(date +%s.%N)
  echo "s$n [$*] ${w}x${h} took=$(awk "BEGIN{print $t1 - $t0}") fails=$(grep -c '\[FAIL\]' $d/qa_title.txt 2>/dev/null) exc=$(grep -c 'Exception' $d/player.log)"
  grep -a '\[FAIL\]\|\[Title\] background' $d/qa_title.txt $d/player.log 2>/dev/null | head -6
}
L="1280 720"
if [ "${MODE:-seq}" = seq ]; then
run $L -ttExpectBg blue                                                   # 新しいデータ = 青
run $L -ttExpectBg blue -ttDepart wasteland_road -ttEnd fail              # 出発 → 失敗
run $L -ttExpectBg wasteland_road -ttDepart natural_cave -ttEnd escape    # 次の起動で荒野 / 洞窟へ出発 → 脱出
run $L -ttExpectBg natural_cave -ttDepart sky_corridor -ttEnd interrupt   # 洞窟 / 天空へ出発 → 中断
run $L -ttExpectBg sky_corridor -ttDepart last_corridor -ttEnd fail       # 天空 / ラスダンへ
run $L -ttExpectBg last_corridor -ttSelectStage wasteland_road            # ラスダン / 選ぶだけでは変わらない
run $L -ttExpectBg last_corridor -ttSetLastMap bogus_map                  # 再起動後も同じ / 壊れた値を書く
run $L -ttExpectBg blue -ttSetLastMap arena                               # 壊れた値 → 青 / 地図でない値
run $L -ttExpectBg blue                                                   # 地図でない値 → 青
else
# 撮影: 4 マップ × 横(1280x720)・縦(540x960)・小さい横(800x480)
for m in wasteland_road natural_cave sky_corridor last_corridor; do
  run $L -ttSetLastMap $m
  run $L -ttExpectBg $m
  run 540 960 -ttExpectBg $m
  [ -n "$SMALL" ] && run 800 480 -ttExpectBg $m
done
fi
echo ALL DONE
