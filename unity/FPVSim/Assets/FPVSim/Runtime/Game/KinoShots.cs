namespace FPVSim.Game
{
    /// <summary>
    /// The camera shots of the short film "FPV KOBLENZ" (docs/film/STORYBOARD.md) as data, in the text format of Core/KinoPath.cs.
    /// Coordinates are the game's world in metres: x east, z north, y up; the Deutsches Eck lies near (0, 0), the monument at
    /// (-55.5, -56), the Altstadt to the south-west, the Festung Ehrenbreitstein east of the Rhine. With "agl 1" the y of a key
    /// is the height above the terrain (not above roofs or trees). Times are seconds of the clip proper; the renderer adds
    /// 0.5 s of handle before and after and carries the path on in a straight line there.
    /// </summary>
    public static class KinoShots
    {
        public const string Text = @"
# ---- S01: the meadow in the morning, the whoop stands in the grass, props spin up, it lifts off a little -------------
shot S01_wiese
note Testwiese im Morgenlicht, Whoop im Gras, Propeller laufen an
dur 5.5 ; scene wiese ; ease 0 ; sub 8 ; dof 3.2 ; shake 0.02 0.0006
opt pfov 1.25
opt sun 16 -40 1.5 1.0 0.80 0.58
opt drone meteor75pro 0 4 0
opt spin 2.0 3.4 26000
opt lift 4.0 5.6 0.26
key 0.0  -0.26 0.10 3.70   look 0 0.04 4.0   fov 42
key 2.0  -0.21 0.085 3.76  look 0 0.04 4.0   fov 40
key 3.6  -0.17 0.075 3.80  look 0 0.05 4.0   fov 38
key 4.6  -0.20 0.11 3.76   look 0 0.12 4.0   fov 40
key 5.5  -0.30 0.24 3.62   look 0 0.30 4.0   fov 42
end

# ---- S02 / S03 / S04: one path, three states (gelaende = clay terrain and water only, rohbau = white blocks that rise from
# ---- the middle outwards, fertig = the game). Over the Rhine towards the Deutsches Eck, climbing. ------------------------
shot S02_gelaende
note Gelaende und Wasser, Anflug ueber den Rhein auf das Eck, steigend
dur 2.5 ; state gelaende ; ease 0.3 ; sub 2
opt pfov 0.62
key 0.0  250 45 150   look -50 10 -60   fov 70
key 2.5  150 80 60    look -50 12 -60   fov 70
end
shot S03_rohbau
note Rohbau: weisse Klotzgebaeude wachsen von der Mitte nach aussen
dur 2.5 ; state rohbau ; ease 0.3 ; sub 2
opt pfov 0.62
opt reveal 0.2 2.2 -150 -150 1500 200
key 0.0  250 45 150   look -50 10 -60   fov 70
key 2.5  150 80 60    look -50 12 -60   fov 70
end
shot S04_fertig
note fertig: das Spiel
dur 2.5 ; state fertig ; ease 0.3 ; sub 2
opt pfov 0.62
key 0.0  250 45 150   look -50 10 -60   fov 70
key 2.5  150 80 60    look -50 12 -60   fov 70
end

# ---- S05: the monument, deep half circle round the base, sun behind it (the sun stands in the south-east) -------------
shot S05_denkmal_tag
note Reiterstandbild: tiefer Halbkreis um den Sockel von der Rheinseite zur Moselseite, Gegenlicht, Gleitflug in 6 bis 13 m
dur 3.5 ; agl 1 ; night 0 ; ease 0.25 ; shake 0.1 0.01 ; sub 2
opt pfov 0.68
opt sun 18 60 1.7 1.0 0.88 0.7
key 0.0  -24.0 6 -61.6   look -55.5 26 -56   fov 76
key 0.9  -25.6 8 -44.6   look -55.5 26 -56   fov 78
key 1.75  -34.9 10 -31.5   look -55.5 26 -56   fov 79
key 2.6  -49.5 12 -24.6   look -55.5 26 -56   fov 80
key 3.5  -66.4 13 -25.9   look -55.5 26 -56   fov 82
end

# ---- S06: Kornpfortstrasse in the old town, 2 m, ends at a house wall ------------------------------------------------
shot S06_gasse_tag
note Kornpfortstrasse Tag, 2 m, endet an der Hauswand
dur 3.5 ; agl 1 ; ease 0.15 ; fpv 1 ; tilt 4 ; bank 0.15 ; shake 0.3 0.02 ; sub 4
opt pfov 0.9
key 0.0 -630.0 2.1 -397.0 fov 90
key 2.10 -613.9 2.1 -364.8
key 3.5 -598.2 2.1 -344.6
key 4.0 -596.7 2.1 -342.1
end

# ---- S07: next to a gondola, the Festung behind it (follows the cabin nearest to the point; keys are offsets) --------
shot S07_seilbahn
note seitlich neben der Gondel, Festung dahinter
dur 3.0 ; ease 0.3 ; shake 0.15 0.01 ; sub 2
opt pfov 1.2
opt follow 520 176
key 0.0  -30 -2 20   look 0 0 0    fov 42
key 3.0  -9 0 28     look 3 0 -2   fov 38
end

# ---- S08: the whoop through the playground at the Peter-Altmeier-Ufer (FPV, no drone body in the picture) -------------
shot S08_whoop_spielplatz
note Whoop FPV durch den Spielplatz Peter-Altmeier-Ufer
dur 4.0 ; agl 1 ; ease 0.1 ; fpv 1 ; tilt 6 ; bank 0.2 ; shake 0.15 0.004 ; sub 8 ; shutter 0.4
opt pfov 0.8
key 0.0  -332 0.6 -216.5   fov 100
key 1.0  -348 0.5 -218
key 2.0  -364 0.6 -215.5
key 3.0  -380 0.5 -218
key 4.0  -396 0.7 -216
end

# ---- S09: the 5-inch freestyler: dive on the Pfaffendorf side, along the Rhine, under the Pfaffendorfer Bruecke -------
# (the Festung is 1.1 km upstream of the bridge, so the dive starts above the Pfaffendorf bank instead)
shot S09_freestyler_rhein
note Freestyler: Sturz ueber der Pfaffendorfer Seite, Rhein, unter der Bruecke
dur 4.0 ; agl 0 ; ease 0.05 ; fpv 1 ; tilt 8 ; bank 0.12 ; shake 0.25 0.01 ; sub 8 ; shutter 0.4
opt pfov 0.72
key 0.0  -222 62 -1458   fov 110
key 0.8  -231 32 -1388
key 1.6  -185 12 -1348
key 2.4  -185 8 -1294
key 3.2  -163 7 -1265
key 4.0  -139 9 -1210
end

# ---- S11: the S05 path, once by day (_tag) and once by night (_nacht); the cut dissolves between them ---------------
shot S11_nacht_umschalten_tag
note Reiterstandbild: tiefer Halbkreis um den Sockel von der Rheinseite zur Moselseite, Gegenlicht, Gleitflug in 6 bis 13 m
dur 3.5 ; agl 1 ; night 0 ; ease 0.25 ; shake 0.1 0.01 ; sub 2
opt pfov 0.68
opt sun 18 60 1.7 1.0 0.88 0.7
key 0.0  -24.0 6 -61.6   look -55.5 26 -56   fov 76
key 0.9  -25.6 8 -44.6   look -55.5 26 -56   fov 78
key 1.75  -34.9 10 -31.5   look -55.5 26 -56   fov 79
key 2.6  -49.5 12 -24.6   look -55.5 26 -56   fov 80
key 3.5  -66.4 13 -25.9   look -55.5 26 -56   fov 82
end

shot S11_nacht_umschalten_nacht
note Reiterstandbild: tiefer Halbkreis um den Sockel von der Rheinseite zur Moselseite, Gegenlicht, Gleitflug in 6 bis 13 m
dur 3.5 ; agl 1 ; night 1 ; ease 0.25 ; shake 0.1 0.01 ; sub 2
opt pfov 0.68
key 0.0  -24.0 6 -61.6   look -55.5 26 -56   fov 76
key 0.9  -25.6 8 -44.6   look -55.5 26 -56   fov 78
key 1.75  -34.9 10 -31.5   look -55.5 26 -56   fov 79
key 2.6  -49.5 12 -24.6   look -55.5 26 -56   fov 80
key 3.5  -66.4 13 -25.9   look -55.5 26 -56   fov 82
end

# ---- S12: night, just above the Rhine -------------------------------------------------------------------------------
shot S12_nacht_wasser
note Nacht, 1-3 m ueber dem Rhein
dur 4.0 ; night 1 ; agl 0 ; ease 0.15 ; shake 0.2 0.01 ; sub 4
opt pfov 0.8
key 0.0  90 4.2 -330   look 20 9 -250   fov 90
key 4.0  80 4.6 -40    look -10 12 10
end
# ---- S13: night in a lane of the old town ---------------------------------------------------------------------------
shot S13_nacht_gasse
note Nachtgasse, warme Fenster, 2 m
dur 3.0 ; agl 1 ; night 1 ; ease 0.15 ; fpv 1 ; tilt 4 ; bank 0.15 ; shake 0.3 0.02 ; sub 4
opt pfov 0.9
key 0.0 -738.0 2.1 -383.0 fov 90
key 1.80 -725.6 2.1 -356.3
key 3.0 -718.4 2.1 -337.2
key 3.5 -717.4 2.1 -335.0
end

# ---- S14: finale, night, the camera rises over the plaza and pulls back --------------------------------------------
shot S14_finale
note Finale: Nachtuebersicht Deutsches Eck, Kran-Flug nach oben und zurueck
dur 4.5 ; night 1 ; agl 1 ; ease 0.4 ; shake 0.05 0.01 ; sub 2
opt pfov 0.85
key 0.0  -15 14 -5     look -55.5 30 -56   fov 70
key 2.2  40 55 50      look -55.5 25 -56   fov 66
key 4.5  165 125 175   look -40 10 -50     fov 60
end
";
    }
}
