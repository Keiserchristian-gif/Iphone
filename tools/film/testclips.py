"""Placeholder clips for testing the edit without the real Unity renders (film/shots_test/<id>/<id>.mp4).
Gradient + moving test pattern + clip id as text, 1920x1080, 30 fps, 0.5 s handles. Never used for the final film.
"""
import json
import sys

from common import SHOTS_TEST, ffmpeg_exe, run

CLIPS = [("S01_wiese", 5.5, "0x6aa84f"), ("S02_gelaende", 2.5, "0xc9b48a"), ("S03_rohbau", 2.5, "0xdddddd"),
         ("S04_fertig", 2.5, "0xd98c5f"), ("S05_denkmal_tag", 3.5, "0x4f8ad9"), ("S06_gasse_tag", 3.5, "0xb07a5a"),
         ("S07_seilbahn", 3.0, "0x5ab0b0"), ("S08_whoop_spielplatz", 4.0, "0xd9c24f"),
         ("S09_freestyler_rhein", 4.0, "0x3f6fd0"), ("S10_werkstatt", 4.0, "0x303a4a"),
         ("S11_nacht_umschalten", 3.5, "0x7a5ad9"), ("S12_nacht_wasser", 4.0, "0x1a2a5a"),
         ("S13_nacht_gasse", 3.0, "0x5a2a3a"), ("S14_finale", 4.5, "0x10183a")]


def main():
    ff = ffmpeg_exe()
    w, h = (int(sys.argv[1]), int(sys.argv[2])) if len(sys.argv) > 2 else (1920, 1080)
    for cid, dur, col in CLIPS:
        d = SHOTS_TEST / cid
        d.mkdir(parents=True, exist_ok=True)
        total = dur + 1.0
        fs = max(h // 6, 20)
        txt = cid.replace("_", " ")
        vf = (f"testsrc2=s={w}x{h}:r=30:d={total},"
              f"colorchannelmixer=rr=.6:gg=.6:bb=.6,"
              f"drawbox=x=0:y=0:w=iw:h=ih:color={col}@0.35:t=fill,"
              f"drawtext=text='{txt}':fontcolor=white:fontsize={fs//2}:x=(w-text_w)/2:y=h*0.12:box=1:boxcolor=black@0.5,"
              f"drawtext=text='%{{pts\\:hms}}  frame %{{n}}':fontcolor=white:fontsize={fs//3}:x=(w-text_w)/2:y=h*0.86:box=1:boxcolor=black@0.5,"
              f"format=yuv420p")
        out = d / (cid + ".mp4")
        try:
            run([ff, "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf, "-c:v", "libx264", "-preset", "veryfast",
                 "-crf", "16", "-pix_fmt", "yuv420p", "-r", "30", out])
        except Exception:
            # drawtext needs a font; fall back to no text
            vf2 = vf.split(",drawtext")[0] + ",format=yuv420p"
            run([ff, "-y", "-loglevel", "error", "-f", "lavfi", "-i", vf2, "-c:v", "libx264", "-preset", "veryfast",
                 "-crf", "16", "-pix_fmt", "yuv420p", "-r", "30", out])
        (d / (cid + ".json")).write_text(json.dumps({"id": cid, "duration": dur, "notes": "placeholder"}))
        (d / "READY").write_text("test")
    print("test clips in", SHOTS_TEST)


if __name__ == "__main__":
    main()
