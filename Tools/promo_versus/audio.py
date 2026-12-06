# 2026-12-06 X 宣伝動画「4つの戦術、勝つのは誰だ!?」の音: ゲームの自作 BGM だけ(4 人のゲーム音は重ねない・早送りの音も作らない)
#   python audio.py <edl.json> <出力.wav>
# ・タイトル〜中盤: bgm_wasteland_middle_n.wav(荒野街道の道中、自作)をくり返す
# ・最後の 30 秒(等速の finale)から: bgm_boss_strong_n.wav(自作)へ 1.5 秒で切り替え、最後の 2.5 秒で消す
#   どちらも Docs/Steam_2026-10-23/audio_rights.md で「自作」と確認済みの曲(以前の宣伝動画と同じ)
import json, os, subprocess, sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
BGM = os.path.join(ROOT, "Unity", "2ndAction", "Assets", "Audio", "Placeholder", "Bgm")


def main():
    e = json.load(open(sys.argv[1], encoding="utf-8")); out = sys.argv[2]
    t = e["title_sec"]; starts = []
    for s in e["segments"]:
        starts.append(t); t += (s["src"][1] - s["src"][0]) / s["rate"]
    total = t
    fin = starts[-1]
    xf = 1.5
    a_len = fin + xf / 2
    b_len = total - fin + xf / 2
    fc = (f"[0:a]atrim=0:{a_len:.3f},afade=t=in:d=0.6[a];"
          f"[1:a]atrim=0:{b_len:.3f}[b];"
          f"[a][b]acrossfade=d={xf}:c1=tri:c2=tri,afade=t=out:st={total - 2.5:.3f}:d=2.5,atrim=0:{total:.3f}[o]")
    subprocess.run(["ffmpeg", "-hide_banner", "-loglevel", "error", "-y",
                    "-stream_loop", "-1", "-i", os.path.join(BGM, "bgm_wasteland_middle_n.wav"),
                    "-stream_loop", "-1", "-i", os.path.join(BGM, "bgm_boss_strong_n.wav"),
                    "-filter_complex", fc, "-map", "[o]", "-ar", "48000", "-c:a", "pcm_s16le", out], check=True)
    print(f"audio {out}: total {total:.2f}s, switch at {fin:.2f}s")


if __name__ == "__main__":
    main()
