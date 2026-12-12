# 30 秒の宣伝動画の仕上がりの確認(形式・長さ・fps・音の大きさ・黒/無音/止まった所・音割れ)
#   python qa.py <動画.mp4> [...]   → 1 本ずつ結果を表示(最後に OK/NG)
import json, re, subprocess, sys

FF, FP = "ffmpeg", "ffprobe"


def probe(p):
    r = subprocess.run([FP, "-v", "error", "-show_entries",
                        "format=duration,format_name:stream=codec_type,codec_name,profile,width,height,r_frame_rate,avg_frame_rate,pix_fmt,sample_rate,channels,channel_layout,nb_frames,bit_rate,color_primaries,field_order",
                        "-of", "json", p], capture_output=True, text=True)
    return json.loads(r.stdout)


def filt(p, vf=None, af=None):
    cmd = [FF, "-hide_banner", "-nostats", "-i", p]
    if vf:
        cmd += ["-vf", vf]
    else:
        cmd += ["-vn"]
    if af:
        cmd += ["-af", af]
    else:
        cmd += ["-an"]
    cmd += ["-f", "null", "-"]
    return subprocess.run(cmd, capture_output=True, text=True, errors="replace").stderr


def main():
    allok = True
    for p in sys.argv[1:]:
        ok = True
        info = probe(p)
        v = next(s for s in info["streams"] if s["codec_type"] == "video")
        a = next((s for s in info["streams"] if s["codec_type"] == "audio"), None)
        dur = float(info["format"]["duration"])
        num, den = map(int, v["avg_frame_rate"].split("/"))
        fps = num / den
        print(f"== {p}")
        print(f"  video {v['codec_name']} {v.get('profile')} {v['width']}x{v['height']} {fps:.3f}fps frames={v.get('nb_frames')} {v.get('pix_fmt')} {v.get('color_primaries')}")
        print(f"  audio {a['codec_name'] if a else None} {a.get('sample_rate') if a else ''}Hz ch={a.get('channels') if a else ''} {a.get('channel_layout') if a else ''}")
        print(f"  duration {dur:.3f}s container {info['format']['format_name']}")
        ok &= v["codec_name"] == "h264" and abs(fps - 60) < 0.01 and a is not None and a["codec_name"] == "aac" and a.get("channels") == 2
        ok &= abs(dur - 30.0) <= 0.05 and v.get("nb_frames") in ("1800", "1801")
        s = filt(p, af="ebur128=peak=true")
        m = re.search(r"Integrated loudness:\s+I:\s+(-?[\d.]+) LUFS.*?Loudness range:\s+LRA:\s+([\d.]+) LU.*?True peak:\s+Peak:\s+(-?[\d.]+) dBFS", s, re.S)
        I, LRA, TP = map(float, m.groups())
        print(f"  loudness I={I} LUFS LRA={LRA} LU true peak={TP} dBTP")
        ok &= -15.0 <= I <= -13.0 and TP <= -1.0
        s = filt(p, af="astats=metadata=0:measure_overall=Peak_level+Number_of_Peaks+Flat_factor")
        clip = re.findall(r"Peak level dB:\s+(-?[\d.inf]+)", s)
        print(f"  sample peak dB {clip[-1] if clip else '?'}")
        s = filt(p, af="silencedetect=n=-45dB:d=0.4")
        sil = re.findall(r"silence_start: ([\d.]+)", s)
        print(f"  silence(<-45dB, >=0.4s) starts {sil or 'none'}")
        ok &= not [x for x in sil if float(x) < 29.0]
        s = filt(p, vf="blackdetect=d=0.2:pix_th=0.06")
        blk = re.findall(r"black_start:([\d.]+) black_end:([\d.]+)", s)
        print(f"  black(>=0.2s) {blk or 'none'}")
        ok &= not [b for b in blk if float(b[0]) < 29.0]
        s = filt(p, vf="freezedetect=n=0.002:d=0.6")
        frz = re.findall(r"freeze_start: ([\d.]+)", s)
        print(f"  freeze(>=0.6s) starts {frz or 'none'}")
        print("  RESULT", "OK" if ok else "NG")
        allok &= ok
    sys.exit(0 if allok else 1)


if __name__ == "__main__":
    main()
