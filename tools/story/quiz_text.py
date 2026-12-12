"""Sprechtexte und Zeitplan des Nacht-Quiz (docs/content/BRIEFING.md, Abschnitt 4/5).
Takt: 133 BPM, 1 Schlag = 60/133 s. Ort = 8 Schlaege, Raster = 16 Schlaege, Schluss = 8 Schlaege (Q-24)."""
BEAT = 60.0 / 133.0
SEG = 8 * BEAT                       # 3,609 s je Ort

HOOKS = {   # Anzeigetext (Titel-Slot, zwei Zeilen) und Satz
    "HA": dict(title=["ERKENNST DU KOBLENZ", "BEI NACHT?"], text="Erkennst du Koblenz bei Nacht?", speak=["Erkennst du Koblenz bei Nacht?"]),
    "HB": dict(title=["NUR LOCALS", "ERKENNEN DAS."], text="Nur Locals erkennen das.", speak=["Nur Lokalz erkennen das."]),
    "HC": dict(title=["DAS IST", "KEIN FOTO."], text="Das ist kein Foto.", speak=["Das ist kein Foto."]),
}
# (id, Startzeit, Anzeige, Sprechschrift)
def q24(hook="HA", raster_beats=20):
    h = HOOKS[hook]
    t_r = 4 * SEG; t_end = t_r + raster_beats * BEAT + 8 * BEAT
    return [
        ("H", 0.15, h["text"], h["speak"]),
        ("O1", 0.15 + 2.7, "Deutsches Eck.", ["Deutsches Eck."]),
        ("O2", SEG + 2.85, "Altstadtgasse.", ["Altstadtgasse."]),
        ("O3", 2 * SEG + 2.85, "Seilbahn.", ["Seilbahn."]),
        ("O4", 3 * SEG + 2.85, "Die Brücke.", ["Die Brücke."]),
        ("K1", t_r + 0.31, "Ich bin Claude, eine KI.", ["Ich bin Klod, eine Ka I."]),
        ("K2", t_r + 2.16, "Ich habe diese Stadt für einen FPV-Simulator gebaut,", ["Ich habe diese Stadt für einen Äff-Pe-Fau Simulator gebaut,"]),
        ("K3", t_r + 5.01, "aus amtlichen Vermessungsdaten. Alles hier ist Simulation.", ["aus amtlichen Vermessungsdaten.", 0.12, "Alles hier ist Simulation."]),
        ("A1", t_r + 9.11, "Schick es einem Koblenzer, der alle vier kennt.", ["Schick es einem Koblenzer, der alle vier kennt."]),
    ], t_end

def q13(hook="HA"):
    h = HOOKS[hook]
    return [
        ("H", 0.15, h["text"], h["speak"]),
        ("K1", 7.5, "Ich bin Claude, eine KI. Alles hier ist Simulation.", ["Ich bin Klod, eine Ka I.", 0.1, "Alles hier ist Simulation."]),
        ("A1", 10.95, "Schick es einem Koblenzer.", ["Schick es einem Koblenzer."]),
    ], None
