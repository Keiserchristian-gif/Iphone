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
    paths = {}
    for it in items:
        paths[it["path"].stem] = it["path"]
        if it.get("src2"):
            p2 = edit.clip_path(src_root, it["src2"])
            paths[p2.stem] = p2
    used = sorted(paths)
    for cid in used:
        if cid.startswith("S10_werkstatt_"):
            # workshop pages: the panel title contained a product name; patch it exactly like edit.py does
            import subprocess
            wt = WORK / "workshop_title.png"
            edit.make_workshop_title(wt)
            fc = ("[0:v]split=2[a][b];[b]crop=360:34:1030:130,scale=540:34[p];[1:v]format=rgba[t];"
                  "[a][p]overlay=x='476-7.06*t':y='139-10*t':eval=frame[o];"
                  "[o][t]overlay=x='476-7.06*t':y='139-10*t':eval=frame:shortest=1,format=yuv420p[v]")
            subprocess.run([edit.ffmpeg_exe(), "-y", "-v", "error", "-i", str(paths[cid]), "-loop", "1", "-framerate", "30",
                            "-i", str(wt), "-filter_complex", fc, "-map", "[v]", "-r", "30", "-c:v", "libx264",
                            "-crf", "12", "-preset", "slow", "-pix_fmt", "yuv420p", "-frames:v",
                            str(edit.probe_frames(paths[cid])), str(R / "clips" / (cid + ".mp4"))], check=True)
        else:
            shutil.copy2(paths[cid], R / "clips" / (cid + ".mp4"))
    avail = {c: edit.probe_frames(paths[c]) for c in used}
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
        s_in = edit.hd(it) + edit.fr(it["ss"])
        s_out = s_in + nsrc
        r_in, r_out = it["start"], it["start"] + it["frames"]
        lines.append("%03d  AX       V     C        %s %s %s %s" % (i, tcs(s_in), tcs(s_out), tc(r_in), tc(r_out)))
        if spd != 1.0:
            lines.append("M2   AX                %.1f                %s" % (spd * FPS, tcs(s_in)))
        lines.append("* FROM CLIP NAME: %s.mp4" % it["path"].stem)
        lines.append("* COMMENT: %s%s%s" % (it["id"], " zoom %.2f" % it["zoom"] if it.get("zoom") else "", " (second half crossfades to S11_nacht_umschalten_nacht.mp4 over 1 s at the middle)" if it.get("src2") else ""))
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
        s_in = edit.hd(it) + edit.fr(it["ss"])
        c = ET.SubElement(spine, "asset-clip", ref="a_" + it["path"].stem, name=it["id"] + " " + it["path"].stem, offset=rt(it["start"]),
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
        if it.get("src2"):
            O = it["frames"] // 2 - 15
            nz = ET.SubElement(c, "asset-clip", ref="a_" + edit.clip_path(src_root, it["src2"]).stem, name="S11 Nacht (blendet 1 s ein)",
                               lane="2", offset=rt(s_in + O), start=rt(s_in + O), duration=rt(it["frames"] - O), tcFormat="NDF", format="r1")
            ET.SubElement(nz, "adjust-blend", amount="1")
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
           "Zeitlupe: S02 (0,89), S03 (0,95), S07 (0,91). In FCPXML als timeMap, in der EDL als M2-Zeile."]
    (R / "uebergaenge.txt").write_text("\n".join(tl) + "\n")

    # (5) README
    readme = """# FPV KOBLENZ: Paket fuer DaVinci Resolve (kostenlose Version)

Alles liegt in diesem Ordner. Frames pro Sekunde: 30, Aufloesung 1920x1080, Tonabtastrate 48 kHz.
Der fertige Film zum Vergleichen: `../FPV_Koblenz.mp4`.

## Inhalt
- `clips/`  die verwendeten Kamera-Clips (stumm, mit je 0,5 s Vorlauf und Nachlauf), Dateinamen wie im Schnitt.
- `sprecher.wav`, `musik.wav`, `effekte.wav`  die drei Tonspuren, 48 kHz, 24 Bit, Stereo, exakt so lang wie der Film
  (%.2f s), Start bei 0. `effekte.wav` enthaelt Effekte (Whoosh, Riser, Impact) und Atmo (Wind, Wasser, Propeller).
  Die Spuren sind unbearbeitet: ohne Ducking der Musik und ohne Lautheitsanpassung (der Film ist auf -14 LUFS normalisiert).
- `sprecher_einzeln/`  jeder Satz des Sprechers als eigene Datei (V1a bis V7b). Die Versaetze (J-Cuts) stehen in der Schnittliste.
- `titel_FPV_KOBLENZ.png`  Titelgrafik (1920x1080, transparent), erscheint ab %.2f s.
- `FPV_Koblenz.fcpxml`  Zeitleiste (FCPXML 1.9) mit Bildspur, Zwischenschnitten, Zeitlupen, Titel, Sprechersaetzen an ihren
  J-Cut-Positionen, Musik und Effekten.
- `schnittliste_video.edl`  CMX3600-Schnittliste nur fuer die Bildspur (Notfall, falls der FCPXML-Import nicht klappt).
- `uebergaenge.txt`  Liste aller Schnittpunkte und Uebergaenge mit Zeiten.

## Schritte in Resolve
1. Neues Projekt, unter Projekteinstellungen: Zeitleisten-Aufloesung 1920x1080, Bildrate 30.
2. Medienseite: den Ordner `clips/` in den Medienpool ziehen (und `sprecher_einzeln/`, die drei WAV-Dateien und das PNG).
3. Datei > Importieren > Zeitleiste > FCPXML (...) und `FPV_Koblenz.fcpxml` waehlen. Wenn Resolve nach den Medien fragt,
   den Ordner `clips/` bzw. diesen Ordner angeben. Die Zeitleiste heisst "FPV Koblenz Schnitt".
4. Falls das nicht geht: Datei > Importieren > Zeitleiste > AAF/EDL/XML... und `schnittliste_video.edl` waehlen (nur Bild).
   Danach Tonspuren und Titel von Hand auf Spuren legen: `sprecher.wav`, `musik.wav`, `effekte.wav` auf Position 00:00:00:00
   (bei einer Zeitleiste mit Startzeit 01:00:00:00 auf deren Anfang), das PNG ab %.2f s.
5. Hinweise: Der Peitschenschwenk (%s), die dunklen Streifen und die Wand sind im Import harte Schnitte. Im fertigen Film
   sind sie als kurze Uebergaenge gerechnet (Beschreibung in `uebergaenge.txt`); in Resolve ersetzt du sie durch eigene
   Uebergaenge oder importierst den fertigen Film als Referenz. Die Zeitlupen von S02, S03 und S07 stehen als
   Geschwindigkeitsaenderung in der Zeitleiste (der Film rechnet Zwischenbilder durch Ueberblenden).
6. Tag zu Nacht (S11): die Zeitleiste enthaelt den Tag-Clip und darueber (Spur V2) den Nacht-Clip; blende ihn in Resolve ueber
   1 s ein (Ueberblendung am Anfang des Nacht-Clips), falls der Import das nicht schon tut.
7. Musik absenken, wenn der Sprecher spricht: Fairlight-Seite, Spur `musik` mit Automations-Kurve oder dem Dynamics-Ducker
   (etwa 8 dB, schneller Einsatz 40 ms, Rueckkehr 450 ms). Zielwerte des fertigen Films: Lautheit -14 LUFS, Spitze unter -1 dBTP.

## Grenzen (ehrlich)
- Die Schnittliste konnte ohne Resolve nicht im Programm geprueft werden. Geprueft wurden: gueltiges XML, Zeitcodes lueckenlos,
  Summe der Dauern = Filmlaenge (%d Bilder), alle Medienpfade zeigen auf diesen Ordner. Wenn der Import Fehler meldet,
  die EDL und die WAV-Spuren benutzen.
- Die Werkstatt-Clips (S10_werkstatt_*) in clips/ sind neu kodiert: der Panel-Titel (enthielt einen Produktnamen) ist durch
  "Werkstatt - 5-Zoll (eigener Quad)" ersetzt, genau wie im fertigen Film.
- Farbkorrektur (Tag warm, Nacht kuehl, Vignette) ist hier nicht enthalten, sie ist im fertigen Film eingebrannt.
"""
    t_sw = edl["audio"]["t_title"]
    whip_at = [("%.1f s" % ((it["start"] + it["frames"]) / FPS)) for it in items if it["tr"][0] == "whip"]
    (R / "README.md").write_text(readme % (total / FPS, t_sw, t_sw, ", ".join(whip_at), total))
    # checks
    ET.parse(R / "FPV_Koblenz.fcpxml")
    s = sum(it["frames"] for it in items)
    last = items[-1]["start"] + items[-1]["frames"]
    assert s == total == last, (s, total, last)
    print("resolve package in", R, "frames", total, "events", len(items))


if __name__ == "__main__":
    main()
