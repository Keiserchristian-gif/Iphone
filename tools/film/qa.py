"""Quality checks for the finished film: contact sheets, loudness/true peak, speech-to-music level, ducking depth,
silence gaps, clipping. Usage: python qa.py [FPV_Koblenz.mp4]   (reads film/out/<stem>_edl.json)"""
import json
import re
import subprocess
import sys

import numpy as np

import edit
from common import OUT, SR, WORK, db, ffmpeg_exe, lufs, read_wav, run, bp, sosf


def frame_at(video, t, w=480):
    p = subprocess.run([ffmpeg_exe(), "-v", "error", "-ss", "%.3f" % t, "-i", str(video), "-frames:v", "1", "-vf",
                        "scale=%d:-1" % w, "-f", "image2pipe", "-vcodec", "png", "-"], capture_output=True, check=True)
    from io import BytesIO
    from PIL import Image
    return Image.open(BytesIO(p.stdout)).convert("RGB")


def sheet(video, times, labels, path, cols=4, w=480):
    from PIL import Image, ImageDraw
    ims = [frame_at(video, t, w) for t in times]
    h = ims[0].height
    rows = (len(ims) + cols - 1) // cols
    img = Image.new("RGB", (cols * w, rows * h), (20, 20, 20))
    for i, (im, lb) in enumerate(zip(ims, labels)):
        x, y = (i % cols) * w, (i // cols) * h
        img.paste(im, (x, y))
        d = ImageDraw.Draw(img)
        d.rectangle([x, y, x + 190, y + 16], fill=(0, 0, 0))
        d.text((x + 3, y + 2), lb, fill=(255, 255, 0))
    img.save(path)


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "FPV_Koblenz.mp4"
    video = OUT / name
    edl = json.loads((OUT / (video.stem + "_edl.json")).read_text())
    ff = ffmpeg_exe()
    res = {}
    # --- duration
    p = subprocess.run([ff, "-hide_banner", "-i", str(video)], capture_output=True, text=True)
    m = re.search(r"Duration: (\d+):(\d+):(\d+\.\d+)", p.stderr)
    dur = int(m.group(1)) * 3600 + int(m.group(2)) * 60 + float(m.group(3))
    res["duration_s"] = dur
    res["stream_info"] = [l.strip() for l in p.stderr.splitlines() if "Stream #" in l]
    # --- loudness of the real output file (decoded AAC)
    p = subprocess.run([ff, "-hide_banner", "-i", str(video), "-af", "ebur128=peak=true", "-f", "null", "-"],
                       capture_output=True, text=True)
    tail = p.stderr[p.stderr.rindex("Summary:"):]
    res["integrated_lufs"] = float(re.search(r"I:\s+(-?\d+\.\d+) LUFS", tail).group(1))
    res["lra"] = float(re.search(r"LRA:\s+(-?\d+\.\d+) LU", tail).group(1))
    res["true_peak_dbtp"] = float(re.search(r"Peak:\s+(-?\d+\.\d+) dBFS", tail).group(1))
    # --- samples / silence
    p = subprocess.run([ff, "-hide_banner", "-i", str(video), "-af", "silencedetect=n=-50dB:d=0.25", "-f", "null", "-"],
                       capture_output=True, text=True)
    res["silence_gaps_-50dB_0.25s"] = re.findall(r"silence_(?:start|end): [\d.]+", p.stderr)
    p = subprocess.run([ff, "-hide_banner", "-i", str(video), "-af", "astats=metadata=0:measure_perchannel=Peak_level+Number_of_samples", "-f", "null", "-"],
                       capture_output=True, text=True)
    res["sample_peak_lines"] = [l.strip() for l in p.stderr.splitlines() if "Peak level" in l][:3]
    # --- speech vs music
    voice, _ = read_wav(WORK / "voice_stem.wav")
    music, _ = read_wav(WORK / "music_stem.wav")
    vsc = WORK / "qa_duck.wav"
    fmt = "aformat=sample_rates=48000:channel_layouts=stereo"
    g = "[0:a]%s,volume=%sdB[m];[1:a]%s[v];[m][v]sidechaincompress=threshold=%s:ratio=%s:attack=%s:release=%s:makeup=1:knee=2:detection=rms[o]" % (
        fmt, edit.DUCK["mv"], fmt, edit.DUCK["th"], edit.DUCK["ra"], edit.DUCK["at"], edit.DUCK["rl"])
    run([ff, "-y", "-v", "error", "-i", WORK / "music_stem.wav", "-i", WORK / "voice_stem.wav", "-filter_complex", g, "-map", "[o]",
         "-c:a", "pcm_f32le", vsc])
    ducked, _ = read_wav(vsc) if False else (None, None)
    import wave
    raw = np.fromfile(vsc, dtype=np.uint8)
    # float32 wav: parse manually (skip header up to 'data')
    i = raw.tobytes().index(b"data") + 8
    ducked = np.frombuffer(raw[i:].tobytes(), dtype="<f4").reshape(-1, 2).astype(np.float64)
    base = music * 10 ** (edit.DUCK["mv"] / 20)
    n = min(len(ducked), len(base))
    depth, gap, vl, ml = [], [], [], []
    for k, v in edl["audio"]["voice"].items():
        a, b = int((v["start"] + 0.25) * SR), int((v["end"] - 0.1) * SR)
        if b - a < SR // 2:
            continue
        rb = np.sqrt(np.mean(base[a:b] ** 2)); rd = np.sqrt(np.mean(ducked[a:b] ** 2)); rv = np.sqrt(np.mean(voice[a:b] ** 2))
        depth.append(20 * np.log10(rb / (rd + 1e-12)))
        gap.append(20 * np.log10(rv / (rd + 1e-12)))
    res["duck_depth_db_per_line"] = [round(float(x), 1) for x in depth]
    res["voice_minus_music_db_per_line"] = [round(float(x), 1) for x in gap]
    res["voice_minus_music_db_mean"] = round(float(np.mean(gap)), 1)
    res["duck_depth_db_mean"] = round(float(np.mean(depth)), 1)
    # --- contact sheets
    cuts = []
    t = 0.0
    for it in edl["items"]:
        kind, nfr = it["tr_after"]
        tb = it["start_s"] + it["dur_s"]
        if kind != "hard" and nfr:
            half = nfr / 60.0
            cuts += [(tb - half - 0.07, "%s %s -"%(kind, it["id"])), (tb, "%s %s 0"%(kind, it["id"])), (tb + half + 0.07, "%s %s +"%(kind, it["id"]))]
    # sheet A: every shot (first frame after the start + 1 s) and the title
    A_t = [it["start_s"] + min(0.9, it["dur_s"] * 0.5) for it in edl["items"]]
    A_l = ["%.1fs %s" % (it["start_s"] + min(0.9, it["dur_s"] * 0.5), it["id"]) for it in edl["items"]]
    A_t += [edl["audio"]["t_title"] + 1.0, dur - 0.5]
    A_l += ["title %.1fs" % (edl["audio"]["t_title"] + 1.0), "end"]
    sheet(video, A_t, A_l, OUT / (video.stem + "_sheet_shots.jpg"))
    B_t = [c[0] for c in cuts]
    B_l = ["%.2fs %s" % c for c in cuts]
    sheet(video, B_t, B_l, OUT / (video.stem + "_sheet_cuts.jpg"))
    res["contact_sheets"] = [str(OUT / (video.stem + "_sheet_shots.jpg")), str(OUT / (video.stem + "_sheet_cuts.jpg"))]
    res["n_frames_sheets"] = len(A_t) + len(B_t)
    (OUT / (video.stem + "_qa.json")).write_text(json.dumps(res, indent=1))
    print(json.dumps(res, indent=1))


if __name__ == "__main__":
    main()
