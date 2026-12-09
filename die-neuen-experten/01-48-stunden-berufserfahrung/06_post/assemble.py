"""Builds the final reel: graded scene segments -> concat -> overlays (subs, prompt, banner) -> mux mastered audio."""
import os, subprocess, sys
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from timeline import SCENES, W, H, FPS, scene_starts, cue_times

HERE = os.path.dirname(os.path.abspath(__file__))
CLIPS = os.path.join(HERE, "../04_clips")
WORK = os.path.join(HERE, "work")
FINAL = os.path.join(HERE, "../07_final")
os.makedirs(WORK, exist_ok=True); os.makedirs(FINAL, exist_ok=True)
ST, TOTAL = scene_starts()
GRADE = ("scale=1080:-2:flags=lanczos,crop=1080:1920,"
         "eq=contrast=1.05:saturation=0.86:gamma=0.985,"
         "colorbalance=rs=-0.02:bs=0.03:rh=0.02:bh=-0.02,"
         "noise=alls=6:allf=t+u,vignette=angle=PI/5")


def run(cmd):
    subprocess.run(cmd, check=True)


def dur(path):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path],
                                capture_output=True, text=True, check=True).stdout)


def segment(name, clip, t_in, d):
    out = os.path.join(WORK, name + ".mp4")
    frames = round(d * FPS)
    if clip is None:  # end card
        run(["ffmpeg", "-v", "error", "-y", "-loop", "1", "-i", os.path.join(HERE, "gfx/endcard.png"),
             "-vf", f"fps={FPS},format=yuv420p,noise=alls=4:allf=t+u", "-frames:v", str(frames),
             "-c:v", "libx264", "-crf", "12", "-preset", "medium", out])
        return out
    src = os.path.join(CLIPS, clip)
    avail = dur(src) - t_in - 0.05
    slow = max(1.0, d / avail)
    vf = f"setpts={slow:.4f}*(PTS-STARTPTS),fps={FPS},{GRADE},format=yuv420p"
    run(["ffmpeg", "-v", "error", "-y", "-ss", str(t_in), "-i", src, "-an", "-vf", vf, "-frames:v", str(frames),
         "-c:v", "libx264", "-crf", "12", "-preset", "medium", out])
    print(f"{name}: {d}s from {clip}@{t_in} slow x{slow:.3f}")
    return out


def typewriter(text, start, cps, length, out):
    """S09 prompt typed letter by letter -> alpha mov"""
    f = ImageFont.truetype("/usr/share/fonts/opentype/inter/Inter-Regular.otf", 44)
    seq = os.path.join(WORK, "tw"); os.makedirs(seq, exist_ok=True)
    full_w = f.getlength(text)
    bx0, bx1 = 540 - full_w / 2 - 44, 540 + full_w / 2 + 44
    for i in range(round(length * FPS)):
        t = i / FPS
        n = max(0, min(len(text), int((t - start) * cps)))
        img = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        d = ImageDraw.Draw(img)
        d.rounded_rectangle((bx0, 820, bx1, 920), radius=22, fill=(24, 24, 22, 215), outline=(242, 240, 235, 70), width=2)
        d.text((bx0 + 44, 844), text[:n], font=f, fill=(242, 240, 235, 255))
        if (i // 8) % 2 == 0 or n < len(text):  # caret
            cx = bx0 + 44 + f.getlength(text[:n]) + 3
            d.rectangle((cx, 846, cx + 3, 896), fill=(242, 240, 235, 220))
        img.save(os.path.join(seq, f"{i:04d}.png"))
    run(["ffmpeg", "-v", "error", "-y", "-framerate", str(FPS), "-i", os.path.join(seq, "%04d.png"),
         "-c:v", "qtrle", out])


def master_audio():
    pre = os.path.join(HERE, "stems/mix_premaster.wav")
    out = os.path.join(WORK, "mix_master.wav")
    # two-pass loudnorm to -14 LUFS / -1 dBTP
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", pre, "-af", "loudnorm=I=-14:TP=-1.5:LRA=11:print_format=json",
                        "-f", "null", "-"], capture_output=True, text=True, check=True).stderr
    import json
    m = json.loads(r[r.rindex("{"):r.rindex("}") + 1])
    af = (f"loudnorm=I=-14:TP=-1.5:LRA=11:measured_I={m['input_i']}:measured_TP={m['input_tp']}:"
          f"measured_LRA={m['input_lra']}:measured_thresh={m['input_thresh']}:offset={m['target_offset']}:linear=true,"
          f"aresample=48000")
    run(["ffmpeg", "-v", "error", "-y", "-i", pre, "-af", af, "-c:a", "pcm_f32le", out])
    return out


if __name__ == "__main__":
    segs = [segment(s[0], s[1], s[2], s[3]) for s in SCENES]
    lst = os.path.join(WORK, "concat.txt")
    open(lst, "w").write("".join(f"file '{p}'\n" for p in segs))
    base = os.path.join(WORK, "base.mp4")
    run(["ffmpeg", "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", base])

    tw = os.path.join(WORK, "prompt_S09.mov")
    typewriter("bitte mach dass es geht", 0.15, 14, ST["S10"] - ST["S09"], tw)

    inputs, chains, last = ["-i", base], [], "[0:v]"
    k = 1

    def add_overlay(path, s, e, extra_in=None):
        global k, last
        inputs.extend((extra_in or []) + ["-i", path])
        lbl = f"[v{k}]"
        chains.append(f"{last}[{k}:v]overlay=0:0:enable='between(t,{s:.3f},{e:.3f})'{lbl}")
        last = lbl; k += 1

    # S09 typewriter (shifted to scene start)
    inputs.extend(["-itsoffset", f"{ST['S09']:.3f}", "-i", tw])
    chains.append(f"{last}[{k}:v]overlay=0:0:eof_action=pass:enable='between(t,{ST['S09']:.3f},{ST['S10']:.3f})'[v{k}]")
    last = f"[v{k}]"; k += 1
    add_overlay(os.path.join(HERE, "gfx/banner_S11.png"), ST["S11"] + 0.6, ST["S12"])
    for i, (s, e, _) in enumerate(cue_times()):
        add_overlay(os.path.join(HERE, f"gfx/sub_{i:02d}.png"), s, e)

    audio = master_audio()
    inputs.extend(["-i", audio])
    out = os.path.join(FINAL, "DIE_NEUEN_EXPERTEN_01_48_Stunden_Berufserfahrung.mp4")
    run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(chains),
         "-map", last, "-map", f"{k}:a", "-c:v", "libx264", "-profile:v", "high", "-preset", "slow", "-crf", "17",
         "-pix_fmt", "yuv420p", "-r", str(FPS), "-c:a", "aac", "-b:a", "256k", "-ar", "48000",
         "-movflags", "+faststart", "-t", f"{TOTAL:.3f}", out])
    print("done", out)
