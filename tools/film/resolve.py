"""Package for DaVinci Resolve (free): clips, single audio tracks, title PNG, FCPXML 1.9 and CMX3600 EDL.
Output: film/out/resolve/ . Usage: python resolve.py [--src shots|shots_test]"""
import argparse
import json
import shutil
import xml.etree.ElementTree as ET
from pathlib import Path
from xml.dom import minidom

import numpy as np

import edit
from common import AUDIO, OUT, SHOTS, SHOTS_TEST, SR, WORK, read_wav, write_wav

FPS = 30


def tc(frames, base_hour=1):
    f = int(frames)
    h, r = divmod(f, FPS * 3600)
    m, r = divmod(r, FPS * 60)
    s, ff = divmod(r, FPS)
    return "%02d:%02d:%02d:%02d" % (h + base_hour, m, s, ff)


def tcs(frames):
    return tc(frames, 0)


def rt(frames):
    return "%d/%ds" % (frames, FPS) if frames else "0s"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--src", default="shots")
    ap.add_argument("--edl", default="")
    ap.add_argument("--outdir", default="resolve")
    args = ap.parse_args()
    src_root = SHOTS if args.src == "shots" else SHOTS_TEST
    R = OUT / args.outdir
    (R / "clips").mkdir(parents=True, exist_ok=True)
    (R / "sprecher_einzeln").mkdir(parents=True, exist_ok=True)
    items, total, avail = edit.build_timeline(src_root, 1920, 1080)
    edl = json.loads((OUT / (args.edl or ("FPV_Koblenz_edl.json" if args.src == "shots" else "TEST_FPV_Koblenz_preview_edl.json"))).read_text())
    voice = edl["audio"]["voice"]
    timing = json.loads((AUDIO / "voice_timing.json").read_text())["lines"]

    # (1) clips
    used = sorted({it["src"] for it in items})
    for cid in used:
        shutil.copy2(src_root / cid / (cid + ".mp4"), R / "clips" / (cid + ".mp4"))
    # (2) audio tracks, full length starting at 0
    n = int(round(total / FPS * SR))
    def cut(x):
        return x[:n]
    voice_st, _ = read_wav(WORK / "voice_stem.wav")
    music_st, _ = read_wav(WORK / "music_stem.wav")
    sfx_st, _ = read_wav(WORK / "sfx_stem.wav")
    atmo_st, _ = read_wav(WORK / "atmo_stem.wav")
    write_wav(R / "sprecher.wav", cut(voice_st))
    write_wav(R / "musik.wav", cut(music_st))
    write_wav(R / "effekte.wav", cut(sfx_st + atmo_st))
    for k, v in voice.items():
        shutil.copy2(AUDIO / timing[k]["file"], R / "sprecher_einzeln" / (k + ".wav"))
    # (3) title graphic
    t_png = WORK / "title_1920.png"
    if not t_png.exists():
        edit.make_title(1920, 1080, t_png)
    shutil.copy2(t_png, R / "titel_FPV_KOBLENZ.png")

    # (4a) CMX3600 EDL (video track, hard cuts at the nominal boundaries; transitions are described in the README)
    lines = ["TITLE: FPV_KOBLENZ", "FCM: NON-DROP FRAME", ""]
    for i, it in enumerate(items, 1):
        spd = it.get("speed", 1.0)
        nsrc = int(round(it["frames"] * spd))
        s_in = edit.HANDLE + edit.fr(it["ss"])
        s_out = s_in + nsrc
        r_in, r_out = it["start"], it["start"] + it["frames"]
        lines.append("%03d  AX       V     C        %s %s %s %s" % (i, tcs(s_in), tcs(s_out), tc(r_in), tc(r_out)))
        if spd != 1.0:
            lines.append("M2   AX                %.1f                %s" % (spd * FPS, tcs(s_in)))
        lines.append("* FROM CLIP NAME: %s.mp4" % it["src"])
        lines.append("* COMMENT: %s%s" % (it["id"], " zoom %.2f" % it["zoom"] if it.get("zoom") else ""))
        lines.append("")
    (R / "schnittliste_video.edl").write_text("\n".join(lines))

    # (4b) FCPXML 1.9
    fx = ET.Element("fcpxml", version="1.9")
    res = ET.SubElement(fx, "resources")
    ET.SubElement(res, "format", id="r1", name="FFVideoFormat1080p30", frameDuration="1/30s", width="1920", height="1080",
                  colorSpace="1-1-1 (Rec. 709)")
    assets = {}
    def clip_asset(cid, fname, dur_fr, video=True, audio=False):
        a = ET.SubElement(res, "asset", id="a_" + cid, name=cid, start="0s", duration=rt(dur_fr), hasVideo="1" if video else "0",
                          hasAudio="1" if audio else "0", format="r1" if video else "", audioSources="1" if audio else "0",
                          audioChannels="2" if audio else "0", audioRate="48000" if audio else "0")
        if not video:
            del a.attrib["format"]
        ET.SubElement(a, "media-rep", kind="original-media", src=(R / fname).resolve().as_uri())
        return a
    for cid in used:
        clip_asset(cid, "clips/%s.mp4" % cid, avail[cid])
    for nm, f in (("sprecher", "sprecher.wav"), ("musik", "musik.wav"), ("effekte", "effekte.wav")):
        clip_asset(nm, f, total, video=False, audio=True)
    for k in voice:
        dur = int(round(timing[k]["duration"] * FPS))
        clip_asset("v_" + k, "sprecher_einzeln/%s.wav" % k, dur, video=False, audio=True)
    ET.SubElement(res, "asset", id="a_titel", name="titel_FPV_KOBLENZ", start="0s", duration="0s", hasVideo="1", format="r1")
    res[-1].append(ET.Element("media-rep", kind="original-media", src=(R / "titel_FPV_KOBLENZ.png").resolve().as_uri()))
    lib = ET.SubElement(fx, "library")
    ev = ET.SubElement(lib, "event", name="FPV Koblenz")
    pr = ET.SubElement(ev, "project", name="FPV Koblenz Schnitt")
    seq = ET.SubElement(pr, "sequence", format="r1", duration=rt(total), tcStart="0s", tcFormat="NDF", audioLayout="stereo", audioRate="48k")
    spine = ET.SubElement(seq, "spine")
    first = None
    for it in items:
        spd = it.get("speed", 1.0)
        nsrc = int(round(it["frames"] * spd))
        s_in = edit.HANDLE + edit.fr(it["ss"])
        c = ET.SubElement(spine, "asset-clip", ref="a_" + it["src"], name=it["id"] + " " + it["src"], offset=rt(it["start"]),
                          start=rt(s_in), duration=rt(it["frames"]), tcFormat="NDF", format="r1")
        if it.get("zoom"):
            ET.SubElement(c, "adjust-transform", scale="%.3f %.3f" % (it["zoom"], it["zoom"]))
        if spd != 1.0:
            tm = ET.SubElement(c, "timeMap")
            ET.SubElement(tm, "timept", time="0s", value=rt(s_in), interp="linear")
            ET.SubElement(tm, "timept", time=rt(it["frames"]), value=rt(s_in + nsrc), interp="linear")
        if first is None:
            first = c
            first_start = s_in
    # connected audio: relative to the first spine clip (which sits at timeline 0)
    def connect(ref, name, t_frames, dur_fr, src_start, lane):
        ET.SubElement(first, "asset-clip", ref=ref, name=name, lane=str(lane), offset=rt(first_start + t_frames),
                      start=rt(src_start), duration=rt(dur_fr), audioRole="dialogue" if lane == -1 else "effects")
    for k, v in voice.items():
        ssf = int(round(timing[k]["speech_start"] * FPS))
        t_file = int(round(v["start"] * FPS)) - ssf
        dfr = int(round(timing[k]["duration"] * FPS))
        s0 = 0
        if t_file < 0:
            s0, dfr, t_file = -t_file, dfr + t_file, 0
        connect("a_v_" + k, "Sprecher " + k, t_file, dfr, s0, -1)
    connect("a_musik", "Musik", 0, total, 0, -2)
    connect("a_effekte", "Effekte und Atmo", 0, total, 0, -3)
    t_title = int(round(edl["audio"]["t_title"] * FPS))
    ET.SubElement(first, "video", ref="a_titel", name="Titel", lane="1", offset=rt(first_start + t_title),
                  start="0s", duration=rt(total - t_title))
    xml = minidom.parseString(ET.tostring(fx, encoding="unicode")).toprettyxml(indent="  ")
    xml = xml.replace('<?xml version="1.0" ?>', '<?xml version="1.0" encoding="UTF-8"?>\n<!DOCTYPE fcpxml>')
    (R / "FPV_Koblenz.fcpxml").write_text(xml)

    # (4c) transitions text
    tl = ["Uebergaenge und Schnittpunkte (Zeiten in Sekunden, 30 fps). In den Schnittlisten sind alle Uebergaenge harte",
          "Schnitte an der Mitte des Uebergangs; im fertigen Film (out/FPV_Koblenz.mp4) sind sie so gebaut:", ""]
    for it in items[:-1]:
        kind, nfr = it["tr"]
        t = (it["start"] + it["frames"]) / FPS
        nxt = items[items.index(it) + 1]
        tl.append("%7.2f s  %s -> %s : %s%s" % (t, it["id"], nxt["id"], kind,
                                                (" (%d Bilder = %.2f s, Mitte auf dem Schnittpunkt)" % (nfr, nfr / FPS)) if nfr else ""))
    tl += ["", "Beschreibung:",
           "  whip     = Peitschenschwenk: beide Bilder gleiten horizontal, Richtungsunschaerfe, die in der Mitte am staerksten ist.",
           "  streak   = dunkler Streifen wischt von rechts nach links durchs Bild; hinter ihm erscheint das naechste Bild.",
           "  wall     = dunkle Wand fuellt das Bild kurz ganz und gibt es wieder frei.",
           "  dissolve = kurze Ueberblendung.",
           "Zoom der Zwischenschnitte (C1 bis C4) steht in der EDL als Kommentar und im FCPXML als Skalierung.",
           "Zeitlupe: S02, S03, S04 (0,86 bis 0,88), S07 (0,91). In FCPXML als timeMap, in der EDL als M2-Zeile."]
    (R / "uebergaenge.txt").write_text("\n".join(tl) + "\n")
    # checks
    ET.parse(R / "FPV_Koblenz.fcpxml")
    s = sum(it["frames"] for it in items)
    last = items[-1]["start"] + items[-1]["frames"]
    assert s == total == last, (s, total, last)
    print("resolve package in", R, "frames", total, "events", len(items))


if __name__ == "__main__":
    main()
