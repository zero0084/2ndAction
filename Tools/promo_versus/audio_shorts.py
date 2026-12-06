# 2026-12-06 YouTube Shorts 版の音(edit_shorts.py と同じ時間の組み方)。すべて自作の音(Docs/Steam_2026-10-23/audio_rights.md で「自作」)
#   python audio_shorts.py <edl.json> <出力.wav> [--hold 2.5]
# ・BGM: 荒野街道の道中(bgm_wasteland_middle_n)→ 最後の等速の区切り(finale)から ボス戦の曲(bgm_boss_strong_n)へ 1.5 秒で切り替え
#   早送りの間も BGM だけ(4 人のゲーム音は重ねない・早送りの音も作らない)
# ・死神の乱入(「最後尾に？？？が迫る！」の表示と同時): ボスの警告音(boss_warning_n、gen_audio_v2 の自作)
# ・結果発表: BGM を 0.5 秒で約 -9dB に下げ、RESULT のジングル(jingle_result、gen_audio の自作)。最後の 2.5 秒で消す
# ・仕上げ: BGM の鋭い段差で AAC 後のピークが跳ねるので 15kHz より上を弱める(横画面版 第3版と同じ)→ Tools/steam/finalize_audio.py
import json, os, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
AUD = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Audio", "Placeholder")


def main():
    e = json.load(open(sys.argv[1], encoding="utf-8")); out = sys.argv[2]
    hold = float(sys.argv[sys.argv.index("--hold") + 1]) if "--hold" in sys.argv else 2.5
    t = 0.0; segs = []
    for s in e["segments"]:
        dur = (s["src"][1] - s["src"][0]) / s["rate"]; segs.append((t, t + dur, s)); t += dur
    total = t; T_END = total + hold
    rec0 = e["rec0_utc"]

    def src_to_out(v):
        for a, b, s in segs:
            if s["src"][0] <= v <= s["src"][1]:
                return a + (v - s["src"][0]) / s["rate"]
        raise ValueError(v)

    wn = next(r["player"] for r in e["result_rows"] if r["rank"] == 1)
    T_R = src_to_out(e["result_by_device_utc"][str(wn)] - rec0 + 0.12)
    T_A = src_to_out(e["t_reaper_utc"] - rec0)
    fin = segs[-1][0]; xf = 1.5
    a_len = fin + xf / 2; b_len = T_END - fin + xf / 2
    fc = (f"[0:a]atrim=0:{a_len:.3f},afade=t=in:d=0.3[a];"
          f"[1:a]atrim=0:{b_len:.3f}[b];"
          f"[a][b]acrossfade=d={xf}:c1=tri:c2=tri,volume='1-0.65*min(1,max(0,(t-{T_R:.3f})/0.5))':eval=frame[bgm];"
          f"[2:a]volume=9dB,adelay={int((T_A - 0.05) * 1000)}:all=1[warn];"
          f"[3:a]volume=-3dB,adelay={int((T_R + 0.6) * 1000)}:all=1[jin];"
          f"[bgm][warn][jin]amix=inputs=3:duration=first:normalize=0,afade=t=out:st={T_END - 2.5:.3f}:d=2.5,"
          f"atrim=0:{T_END:.3f},lowpass=f=15000:poles=2[o]")
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
                    "-stream_loop", "-1", "-i", os.path.join(AUD, "Bgm", "bgm_wasteland_middle_n.wav"),
                    "-stream_loop", "-1", "-i", os.path.join(AUD, "Bgm", "bgm_boss_strong_n.wav"),
                    "-i", os.path.join(AUD, "SE", "boss_warning_n.wav"),
                    "-i", os.path.join(AUD, "Jingle", "jingle_result.wav"),
                    "-filter_complex", fc, "-map", "[o]", "-ar", "48000", "-ac", "2", "-c:a", "pcm_s16le", out], check=True)
    print(f"audio {out}: total {T_END:.2f}s, boss bgm from {fin:.2f}s, warning at {T_A:.2f}s, result at {T_R:.2f}s")


if __name__ == "__main__":
    main()
