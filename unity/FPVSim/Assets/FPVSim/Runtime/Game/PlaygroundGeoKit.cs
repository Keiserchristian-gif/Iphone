using System.Collections.Generic;
using UnityEngine;

namespace FPVSim.Game
{
    // ---------------------------------------------------------------------------------------------------------------
    // More equipment for the playgrounds of the whole map (P3 to P27, see docs/spielplaetze/LISTE.md). Same rules as
    // PlaygroundGeo.cs: local frame standing on y = 0, front = +z, sizes in metres as on real equipment (EN 1176 sizes:
    // swing beams 2.3 to 2.6 m, slide platforms 1.2 to 2.0 m, guards 0.7 to 1.0 m above a deck), every part a whoop can
    // touch has a collider. Gaps a tiny whoop can fly through are left open on purpose: under decks, between the posts of
    // towers, through tube slides, hanging bridges, nets, the door and window of a playhouse, goals and the tunnel of a hill.
    //
    // A new kind of equipment: one Add(...) line in Register() and a model function below. Nothing else changes.
    // ---------------------------------------------------------------------------------------------------------------
    public static class PlayKit
    {
        static float P(PlayItem it, int i, float def) => PlayMesh.P(it, i, def);
        static float Sc(PlayItem it) => it.s <= 0f ? 1f : it.s;
        static int Colour(float c) => new[] { PlaySlot.Red, PlaySlot.Blue, PlaySlot.Yellow, PlaySlot.Green, PlaySlot.Orange, PlaySlot.Steel }[Mathf.Clamp((int)c, 0, 5)];

        public static void Register()
        {
            PlayItems.Add("combo", "Spielkombination", Combo, it => (0.5f * P(it, 2, 2.4f) + 1.45f + (P(it, 3, 1f) > 0.5f ? 2.0f : 2.6f)) * Sc(it));
            PlayItems.Add("nestswing", "Nestschaukel", NestSwing, it => 2.4f * Sc(it));
            PlayItems.Add("climbframe", "Klettergerüst", ClimbFrame, it => 0.5f * Mathf.Sqrt(P(it, 0, 2.5f) * P(it, 0, 2.5f) + P(it, 1, 1.6f) * P(it, 1, 1.6f)) * Sc(it) + 0.2f);
            PlayItems.Add("netpyramid", "Kletternetz", NetPyramid, it => (P(it, 0, 3f) + 0.3f) * Sc(it));
            PlayItems.Add("climbdome", "Kletterkuppel", ClimbDome, it => (P(it, 0, 1.6f) + 0.2f) * Sc(it));
            PlayItems.Add("springboard", "Federbrett", SpringBoard, it => 1.0f * Sc(it));
            PlayItems.Add("playhouse", "Spielhaus", PlayHouse, it => 1.3f * Sc(it));
            PlayItems.Add("tabletennis", "Tischtennisplatte", TableTennis, it => 1.65f * Sc(it));
            PlayItems.Add("hoop", "Basketballkorb", Hoop, it => 1.4f * Sc(it));
            PlayItems.Add("goal", "Tor", Goal, it => (0.5f * P(it, 0, 3f) + 0.4f) * Sc(it));
            PlayItems.Add("cableway", "Seilbahn", Cableway, it => (0.5f * P(it, 0, 15f) + 1.2f) * Sc(it));
            PlayItems.Add("bars", "Reckstangen", Bars, it => (0.5f * P(it, 2, 2.4f) + 0.3f) * Sc(it));
            PlayItems.Add("calisthenics", "Calisthenics-Gerüst", Calisthenics, it => (0.5f * P(it, 0, 3.6f) + 0.9f) * Sc(it));
            PlayItems.Add("speakingtube", "Sprechrohr", SpeakingTube, it => 0.45f * Sc(it));
            PlayItems.Add("musical", "Klangspiel", Musical, it => 0.8f * Sc(it));
            PlayItems.Add("hill", "Spielhügel", Hill, it => P(it, 0, 2.5f) * Sc(it));
            PlayItems.Add("quarterpipe", "Quarterpipe", QuarterPipe, it => 0.5f * Mathf.Sqrt(P(it, 0, 4f) * P(it, 0, 4f) + 9f) * Sc(it));
            PlayItems.Add("funbox", "Funbox", FunBox, it => 0.5f * Mathf.Sqrt(P(it, 0, 4.4f) * P(it, 0, 4.4f) + P(it, 1, 2.4f) * P(it, 1, 2.4f)) * Sc(it));
            PlayItems.Add("grindrail", "Rail", GrindRail, it => (0.5f * P(it, 0, 4f) + 0.2f) * Sc(it));
            PlayItems.Add("bench", "Bank", Bench, it => 1.0f * Sc(it));
            PlayItems.Add("bin", "Mülleimer", Bin, it => 0.3f * Sc(it));
            PlayItems.Add("picnic", "Picknicktisch", Picnic, it => 1.2f * Sc(it));
            PlayItems.Add("gate", "Tor im Zaun", Gate, it => 0.5f * P(it, 0, 1.2f) + 0.1f);
            PlayItems.Add("sail", "Sonnensegel", Sail, it => SailRadius(it) * Sc(it), (it, x, z) =>
            {
                // a tree only gives way to a mast (its crown may reach over the cloth)
                foreach (var c in SailCorners(it)) { var w = PlayItems.ToWorld(it, c.x, c.z); if ((w.x - x) * (w.x - x) + (w.y - z) * (w.y - z) < 1.2f * 1.2f) return true; }
                return false;
            });
            PlayItems.Add("trampoline", "Bodentrampolin", Trampoline, it => (P(it, 0, 0.9f) + 0.25f) * Sc(it));
        }

        // ============================================================================================ helpers

        /// <summary>A square tower: four posts (to the roof or 1 m above the deck), a deck at h, guards on the sides not
        /// listed as open (0 = -z back, 1 = +x, 2 = +z front, 3 = -x), a coloured pyramid roof when roof is a slot.</summary>
        static void TowerAt(PlayMesh m, Vector3 c, float h, float hw, int roof, bool[] open)
        {
            float top = roof >= 0 ? h + 1.5f : h + 1.0f;
            foreach (float sx in new[] { -hw + 0.05f, hw - 0.05f })
                foreach (float sz in new[] { -hw + 0.05f, hw - 0.05f })
                    m.Cyl(PlaySlot.Wood, c + new Vector3(sx, -0.1f, sz), c + new Vector3(sx, top, sz), 0.06f, 0.06f, 6);
            // deck of boards on two bearers (the space below stays open: 1.2 m and more for a whoop)
            for (int i = 0; i < 6; i++)
            {
                float z = -hw + 0.06f + (2f * hw - 0.12f) * (i + 0.5f) / 6f;
                m.Box(PlaySlot.Wood, c + new Vector3(0, h - 0.025f, z), new Vector3(2f * hw - 0.04f, 0.04f, (2f * hw - 0.12f) / 6f - 0.015f));
            }
            m.Box(PlaySlot.WoodDark, c + new Vector3(-hw + 0.12f, h - 0.11f, 0), new Vector3(0.06f, 0.12f, 2f * hw));
            m.Box(PlaySlot.WoodDark, c + new Vector3(hw - 0.12f, h - 0.11f, 0), new Vector3(0.06f, 0.12f, 2f * hw));
            var k = new[]
            {
                (c + new Vector3(-hw + 0.05f, h, -hw + 0.05f), c + new Vector3(hw - 0.05f, h, -hw + 0.05f)),
                (c + new Vector3(hw - 0.05f, h, -hw + 0.05f), c + new Vector3(hw - 0.05f, h, hw - 0.05f)),
                (c + new Vector3(hw - 0.05f, h, hw - 0.05f), c + new Vector3(-hw + 0.05f, h, hw - 0.05f)),
                (c + new Vector3(-hw + 0.05f, h, hw - 0.05f), c + new Vector3(-hw + 0.05f, h, -hw + 0.05f)),
            };
            for (int i = 0; i < 4; i++) if (open == null || !open[i]) PlayItems.Guard(m, k[i].Item1, k[i].Item2);
            if (roof >= 0) m.Cyl(roof, c + new Vector3(0, top - 0.02f, 0), c + new Vector3(0, top + 0.75f, 0), hw * 1.5f, 0.03f, 4, true, true);
        }

        /// <summary>A ladder from the ground to a deck edge: two stringers, steel rungs every 25 cm. foot and top on the centre line.</summary>
        static void Ladder(PlayMesh m, Vector3 foot, Vector3 top, float hw = 0.22f)
        {
            var d = top - foot; var side = Vector3.Cross(Vector3.up, d).normalized * hw;
            m.Beam(PlaySlot.Wood, foot + side, top + side, 0.05f, 0.08f);
            m.Beam(PlaySlot.Wood, foot - side, top - side, 0.05f, 0.08f);
            int rungs = Mathf.Max(2, Mathf.FloorToInt(d.y / 0.25f));
            for (int i = 1; i <= rungs; i++)
            {
                var p = Vector3.Lerp(foot, top, i / (rungs + 0.5f));
                m.Cyl(PlaySlot.Steel, p - side, p + side, 0.015f, 0.015f, 6);
            }
        }

        /// <summary>An open slide from a deck edge e (on the centre line) running along dir (horizontal unit vector) down to the ground.</summary>
        static void OpenSlide(PlayMesh m, Vector3 e, Vector3 dir, float width, int rail)
        {
            float drop = e.y - 0.25f, run = drop / Mathf.Tan(35f * Mathf.Deg2Rad);
            var f = e + dir * run + Vector3.down * drop;
            var g = f + dir * 0.7f;
            m.Beam(PlaySlot.Chute, e, f, width, 0.03f);
            m.Beam(PlaySlot.Chute, f, g, width, 0.03f);
            var side = Vector3.Cross(Vector3.up, dir).normalized * (width * 0.5f + 0.02f);
            foreach (var sd in new[] { side, -side })
            {
                m.Beam(rail, e + sd + Vector3.up * 0.08f, f + sd + Vector3.up * 0.08f, 0.04f, 0.16f);
                m.Beam(rail, f + sd + Vector3.up * 0.08f, g + sd + Vector3.up * 0.08f, 0.04f, 0.16f);
            }
            var mid = Vector3.Lerp(e, f, 0.6f);
            m.Cyl(PlaySlot.Steel, new Vector3(mid.x, -0.1f, mid.z), mid + Vector3.down * 0.03f, 0.04f, 0.04f, 6);
        }

        static List<Vector3> Arc(Vector3 a, Vector3 b, float sag, int n)
        {
            var l = new List<Vector3>(n + 1);
            for (int i = 0; i <= n; i++) { float t = (float)i / n; l.Add(Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t))); }
            return l;
        }

        // ============================================================================================ combo
        // a[0] deck height (1.5), a[1] colour of the roofs and slide rails (0 red, 1 blue, 2 yellow, 3 green), a[2] length of the
        // hanging bridge (2.4), a[3] 1 = a spiral tube slide from the right tower, 0 = an open slide. Two towers on the x axis joined
        // by a hanging bridge (planks with gaps, rope rails); the left tower has an open slide to the front and a climbing net on its
        // left side, the right one a ladder at the back and the tube slide (or a second open slide) at its right.
        public static void Combo(PlayMesh m, PlayItem it)
        {
            float h = P(it, 0, 1.5f), L = P(it, 2, 2.4f);
            int col = Colour(P(it, 1, 0f));
            bool tube = P(it, 3, 1f) > 0.5f;
            const float hw = 0.7f;
            var A = new Vector3(-(0.5f * L + hw), 0, 0); var B = new Vector3(0.5f * L + hw, 0, 0);
            TowerAt(m, A, h, hw, col, new[] { false, true, true, true });
            TowerAt(m, B, h, hw, col == PlaySlot.Red ? PlaySlot.Blue : PlaySlot.Red, new[] { true, true, false, true });
            // hanging bridge: planks every 0.3 m on two chains, rope rails 0.9 m above
            var a0 = A + new Vector3(hw, h, 0); var b0 = B + new Vector3(-hw, h, 0);
            int planks = Mathf.Max(3, Mathf.RoundToInt(L / 0.3f));
            for (int i = 0; i < planks; i++)
            {
                float t = (i + 0.5f) / planks;
                var p = Vector3.Lerp(a0, b0, t) + Vector3.down * (0.12f * 4f * t * (1f - t)) + Vector3.down * 0.03f;
                m.Box(PlaySlot.Wood, p, new Vector3(0.2f, 0.04f, 0.7f));
            }
            foreach (float sz in new[] { -0.36f, 0.36f })
            {
                m.Sweep(PlaySlot.Chain, Arc(a0 + new Vector3(0, -0.06f, sz), b0 + new Vector3(0, -0.06f, sz), 0.12f, 6), 0.012f, 4, false);
                m.Sweep(PlaySlot.Rope, Arc(a0 + new Vector3(0, 0.9f, sz), b0 + new Vector3(0, 0.9f, sz), 0.06f, 6), 0.02f, 6, true);
                for (int i = 1; i < 4; i++)
                {
                    float t = i / 4f;
                    var lo = Vector3.Lerp(a0, b0, t) + Vector3.down * (0.12f * 4f * t * (1f - t)) + new Vector3(0, -0.04f, sz);
                    var hi = Vector3.Lerp(a0, b0, t) + Vector3.down * (0.06f * 4f * t * (1f - t)) + new Vector3(0, 0.9f, sz);
                    m.Cyl(PlaySlot.Rope, lo, hi, 0.012f, 0.012f, 4, false, true);
                }
            }
            // left tower: open slide to the front, climbing net on the left (-x) side from the ground to the deck
            OpenSlide(m, A + new Vector3(0, h + 0.01f, hw), Vector3.forward, 0.48f, col);
            var n0 = A + new Vector3(-hw - 0.9f, 0.05f, -0.6f); var n1 = A + new Vector3(-hw - 0.9f, 0.05f, 0.6f);
            var t0 = A + new Vector3(-hw, h, -0.6f); var t1 = A + new Vector3(-hw, h, 0.6f);
            m.Beam(PlaySlot.WoodDark, n0 + new Vector3(0, 0.05f, 0), n1 + new Vector3(0, 0.05f, 0), 0.1f, 0.1f);
            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                m.Cyl(PlaySlot.Rope, Vector3.Lerp(n0, n1, t), Vector3.Lerp(t0, t1, t), 0.014f, 0.014f, 4, false, true);
            }
            for (int j = 1; j <= 4; j++)
            {
                float t = j / 5f;
                m.Cyl(PlaySlot.Rope, Vector3.Lerp(n0, t0, t), Vector3.Lerp(n1, t1, t), 0.014f, 0.014f, 4, false, true);
            }
            // right tower: ladder at the back
            Ladder(m, B + new Vector3(0, 0, -hw - h * 0.32f), B + new Vector3(0, h, -hw));
            if (tube) TubeSlide(m, B + new Vector3(hw, h, 0), h, col);
            else OpenSlide(m, B + new Vector3(hw, h + 0.01f, 0), Vector3.right, 0.48f, col);
        }

        /// <summary>A spiral tube slide from a deck edge (entry on +x of the edge), three quarters of a turn down to the ground:
        /// a tube of 0.84 m across a tiny whoop can fly through; an entry hood over the deck edge.</summary>
        static void TubeSlide(PlayMesh m, Vector3 entry, float h, int col)
        {
            const float R = 1.15f, r = 0.42f;
            var centre = entry + new Vector3(R + 0.25f, 0, 0);
            var path = new List<Vector3>();
            path.Add(entry + new Vector3(-0.05f, 0.35f, 0));
            path.Add(entry + new Vector3(0.25f, 0.33f, 0));
            int n = 14;
            float y0 = h + 0.3f, y1 = 0.55f;
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, ang = Mathf.PI + t * 1.5f * Mathf.PI;     // from the tower side round three quarters
                path.Add(new Vector3(centre.x + Mathf.Cos(ang) * R, Mathf.Lerp(y0, y1, t), centre.z - Mathf.Sin(ang) * R));
            }
            var last = path[path.Count - 1]; var prev = path[path.Count - 2];
            var dir = new Vector3(last.x - prev.x, 0, last.z - prev.z).normalized;
            path.Add(last + dir * 0.6f + Vector3.down * 0.05f);
            m.Sweep(col, path, r, 12, true, true);
            // posts under the spiral
            for (int i = 5; i < path.Count - 1; i += 5)
                m.Cyl(PlaySlot.Steel, new Vector3(path[i].x, -0.1f, path[i].z), path[i] + Vector3.down * r, 0.05f, 0.05f, 6);
        }

        // ============================================================================================ swings
        // nest swing: a[0] height of the beam (2.5). Steel A-frames, one beam, a round nest (ring of 1.0 m with a rope net) on four ropes.
        public static void NestSwing(PlayMesh m, PlayItem it)
        {
            float H = P(it, 0, 2.5f);
            const float half = 1.3f;
            foreach (float ex in new[] { -half, half })
            {
                m.Cyl(PlaySlot.Steel, new Vector3(ex, -0.1f, -1.2f), new Vector3(ex, H - 0.03f, -0.03f), 0.05f, 0.05f, 8);
                m.Cyl(PlaySlot.Steel, new Vector3(ex, -0.1f, 1.2f), new Vector3(ex, H - 0.03f, 0.03f), 0.05f, 0.05f, 8);
            }
            m.Cyl(PlaySlot.Steel, new Vector3(-half - 0.1f, H, 0), new Vector3(half + 0.1f, H, 0), 0.06f, 0.06f, 10);
            const float rr = 0.5f, ys = 0.5f;
            var ring = new List<Vector3>();
            for (int i = 0; i <= 16; i++) { float a = i * 2f * Mathf.PI / 16f; ring.Add(new Vector3(Mathf.Cos(a) * rr, ys, Mathf.Sin(a) * rr)); }
            m.Sweep(PlaySlot.Red, ring, 0.045f, 6, true);
            for (int i = -2; i <= 2; i++)
            {
                float o = i * 0.18f, w = Mathf.Sqrt(Mathf.Max(0f, rr * rr - o * o));
                m.Cyl(PlaySlot.Rope, new Vector3(o, ys - 0.03f, -w), new Vector3(o, ys - 0.03f, w), 0.012f, 0.012f, 4, false, false);
                m.Cyl(PlaySlot.Rope, new Vector3(-w, ys - 0.03f, o), new Vector3(w, ys - 0.03f, o), 0.012f, 0.012f, 4, false, false);
            }
            m.ColBox(new Vector3(0, ys - 0.03f, 0), new Vector3(0.8f, 0.04f, 0.8f));
            foreach (float sx in new[] { -0.36f, 0.36f })
                foreach (float sz in new[] { -0.36f, 0.36f })
                    m.Cyl(PlaySlot.Chain, new Vector3(sx * 0.5f, H - 0.06f, 0f), new Vector3(sx, ys + 0.03f, sz), 0.012f, 0.012f, 4, false, true);
        }

        // ============================================================================================ climbing
        // climbing frame: a[0] width x (2.5), a[1] depth z (1.6), a[2] height (2.0). Steel tubes on a 0.5 m lattice: every face a ladder,
        // the inside open (a whoop fits through every square of the lattice: 0.45 m clear).
        public static void ClimbFrame(PlayMesh m, PlayItem it)
        {
            float w = P(it, 0, 2.5f), d = P(it, 1, 1.6f), h = P(it, 2, 2.0f);
            int nx = Mathf.Max(1, Mathf.RoundToInt(w / 0.5f)), nz = Mathf.Max(1, Mathf.RoundToInt(d / 0.5f)), ny = Mathf.Max(1, Mathf.RoundToInt(h / 0.5f));
            float dx = w / nx, dz = d / nz, dy = h / ny;
            int col = Colour(P(it, 3, 1f));
            for (int i = 0; i <= nx; i++)
                foreach (float z in new[] { -d * 0.5f, d * 0.5f })
                    m.Cyl(i == 0 || i == nx ? col : PlaySlot.Steel, new Vector3(-w * 0.5f + i * dx, -0.1f, z), new Vector3(-w * 0.5f + i * dx, h, z), i == 0 || i == nx ? 0.04f : 0.02f, i == 0 || i == nx ? 0.04f : 0.02f, 6);
            for (int k = 1; k < nz; k++)
                foreach (float x in new[] { -w * 0.5f, w * 0.5f })
                    m.Cyl(PlaySlot.Steel, new Vector3(x, -0.1f, -d * 0.5f + k * dz), new Vector3(x, h, -d * 0.5f + k * dz), 0.02f, 0.02f, 6);
            for (int j = 1; j <= ny; j++)
            {
                float y = j * dy;
                foreach (float z in new[] { -d * 0.5f, d * 0.5f }) m.Cyl(PlaySlot.Steel, new Vector3(-w * 0.5f, y, z), new Vector3(w * 0.5f, y, z), 0.02f, 0.02f, 6);
                foreach (float x in new[] { -w * 0.5f, w * 0.5f }) m.Cyl(PlaySlot.Steel, new Vector3(x, y, -d * 0.5f), new Vector3(x, y, d * 0.5f), 0.02f, 0.02f, 6);
            }
            // the top: a grid of bars (monkey bars)
            for (int i = 1; i < nx; i++) m.Cyl(PlaySlot.Steel, new Vector3(-w * 0.5f + i * dx, h, -d * 0.5f), new Vector3(-w * 0.5f + i * dx, h, d * 0.5f), 0.02f, 0.02f, 6);
        }

        // net pyramid: a[0] radius at the ground (3.0), a[1] height of the mast (4.5). A steel mast, six ropes from its top to anchors
        // in the ground, five rope rings between them: the meshes (0.6 to 1 m) are wide enough for a whoop.
        public static void NetPyramid(PlayMesh m, PlayItem it)
        {
            float R = P(it, 0, 3f), H = P(it, 1, 4.5f);
            const int sides = 6;
            m.Cyl(PlaySlot.Steel, new Vector3(0, -0.2f, 0), new Vector3(0, H + 0.2f, 0), 0.07f, 0.06f, 8);
            m.Cyl(PlaySlot.Red, new Vector3(0, H + 0.2f, 0), new Vector3(0, H + 0.35f, 0), 0.1f, 0.02f, 8);
            var top = new Vector3(0, H - 0.1f, 0);
            var anchors = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                anchors[i] = new Vector3(Mathf.Cos(a) * R, 0.15f, Mathf.Sin(a) * R);
                m.Cyl(PlaySlot.Rope, anchors[i], top, 0.016f, 0.016f, 5, false, true);
                m.Cyl(PlaySlot.Steel, anchors[i] + Vector3.down * 0.25f, anchors[i] + Vector3.up * 0.05f, 0.08f, 0.06f, 6);
            }
            const int rings = 5;
            for (int j = 1; j <= rings; j++)
            {
                float t = (float)j / (rings + 1);
                for (int i = 0; i < sides; i++)
                {
                    var p0 = Vector3.Lerp(anchors[i], top, t); var p1 = Vector3.Lerp(anchors[(i + 1) % sides], top, t);
                    m.Cyl(PlaySlot.Rope, p0, p1, 0.014f, 0.014f, 4, false, true);
                    // a diagonal in every other mesh of the lower rings: the net is a net, not a ladder
                    if (j <= 3 && i % 2 == 0)
                    {
                        var q = Vector3.Lerp(anchors[(i + 1) % sides], top, (float)(j - 1) / (rings + 1));
                        m.Cyl(PlaySlot.Rope, p0, q, 0.012f, 0.012f, 4, false, true);
                    }
                }
            }
        }

        // climbing dome: a[0] radius (1.6), a[1] colour. A half sphere of bars: 4 rings and 10 meridians; 0.45 to 0.9 m openings.
        public static void ClimbDome(PlayMesh m, PlayItem it)
        {
            float R = P(it, 0, 1.6f);
            int col = Colour(P(it, 1, 1f));
            const int mer = 10, lat = 4;
            Vector3 Node(int i, int j) { float th = 0.5f * Mathf.PI * j / lat, ph = 2f * Mathf.PI * i / mer; return new Vector3(Mathf.Cos(ph) * Mathf.Cos(th) * R, Mathf.Sin(th) * R, Mathf.Sin(ph) * Mathf.Cos(th) * R); }
            for (int i = 0; i < mer; i++)
                for (int j = 0; j < lat; j++)
                {
                    var a = Node(i, j); var b = j + 1 == lat ? new Vector3(0, R, 0) : Node(i, j + 1);
                    if (j == 0) a = a + Vector3.down * 0.15f;
                    m.Cyl(PlaySlot.Steel, a, b, 0.022f, 0.022f, 5);
                    if (j > 0 && (j < lat - 1 || i % 2 == 0)) m.Cyl(col, Node(i, j), Node((i + 1) % mer, j), 0.022f, 0.022f, 5);
                }
            var foot = new List<Vector3>();
            for (int i = 0; i <= mer * 2; i++) { float ph = Mathf.PI * i / mer; foot.Add(new Vector3(Mathf.Cos(ph) * R, 0.08f, Mathf.Sin(ph) * R)); }
            m.Sweep(col, foot, 0.03f, 5, true);
        }

        // ============================================================================================ small things
        // spring board (Federbrett, wobble board): a[0] length (1.6), a plank on two springs.
        public static void SpringBoard(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 1.6f);
            foreach (float z in new[] { -L * 0.3f, L * 0.3f })
            {
                m.Box(PlaySlot.Steel, new Vector3(0, 0.02f, z), new Vector3(0.3f, 0.04f, 0.3f));
                var coil = new List<Vector3>();
                for (int i = 0; i <= 30; i++) { float a = i * 4f * 2f * Mathf.PI / 30f; coil.Add(new Vector3(Mathf.Cos(a) * 0.08f, 0.05f + 0.25f * i / 30f, z + Mathf.Sin(a) * 0.08f)); }
                m.Sweep(PlaySlot.Steel, coil, 0.012f, 4, false);
                m.ColBox(new Vector3(0, 0.17f, z), new Vector3(0.18f, 0.25f, 0.18f));
            }
            m.Box(PlaySlot.Wood, new Vector3(0, 0.33f, 0), new Vector3(0.42f, 0.05f, L));
            int col = Colour(P(it, 1, 2f));
            m.Box(col, new Vector3(0, 0.29f, 0), new Vector3(0.3f, 0.04f, L * 0.8f), false);
        }

        // playhouse: a[0] colour of the roof. 1.5 x 1.5 m, walls 1.35 m, a door (front, 0.6 x 1.05 m) and a window on each side
        // (0.5 x 0.45 m): a whoop can fly in at the door and out at a window.
        public static void PlayHouse(PlayMesh m, PlayItem it)
        {
            const float w = 1.5f, wh = 1.35f, t = 0.04f;
            int roof = Colour(P(it, 0, 0f));
            m.Box(PlaySlot.WoodDark, new Vector3(0, 0.04f, 0), new Vector3(w, 0.08f, w));
            // back wall with a window
            WallWithHole(m, new Vector3(0, 0, -w * 0.5f + t * 0.5f), Vector3.right, w, wh, t, 0f, 0.5f, 0.55f, 0.45f);
            // front wall with the door
            WallWithHole(m, new Vector3(0, 0, w * 0.5f - t * 0.5f), Vector3.right, w, wh, t, 0f, 0.6f, 0.08f, 1.05f);
            // side walls with a window each
            WallWithHole(m, new Vector3(-w * 0.5f + t * 0.5f, 0, 0), Vector3.forward, w - 2f * t, wh, t, 0f, 0.5f, 0.55f, 0.45f);
            WallWithHole(m, new Vector3(w * 0.5f - t * 0.5f, 0, 0), Vector3.forward, w - 2f * t, wh, t, 0f, 0.5f, 0.55f, 0.45f);
            // gable roof: two slabs and the gables
            float rh = 0.6f, ov = 0.12f;
            var ridgeA = new Vector3(0, wh + rh, -w * 0.5f - ov); var ridgeB = new Vector3(0, wh + rh, w * 0.5f + ov);
            m.Slab(roof, new[] { ridgeA, ridgeB, new Vector3(-w * 0.5f - ov, wh - 0.05f, w * 0.5f + ov), new Vector3(-w * 0.5f - ov, wh - 0.05f, -w * 0.5f - ov) }, 0.04f);
            m.Slab(roof, new[] { ridgeA, new Vector3(w * 0.5f + ov, wh - 0.05f, -w * 0.5f - ov), new Vector3(w * 0.5f + ov, wh - 0.05f, w * 0.5f + ov), ridgeB }, 0.04f);
            foreach (float z in new[] { -w * 0.5f + t * 0.5f, w * 0.5f - t * 0.5f })
                for (int k = 0; k < 4; k++)
                {
                    float y = wh + rh * (k + 0.5f) / 4f, hw = (w * 0.5f) * (1f - (k + 1f) / 4f) + 0.02f;
                    m.Box(PlaySlot.Wood, new Vector3(0, y, z), new Vector3(2f * hw, rh / 4f, t));
                }
        }

        /// <summary>A wall along `along` (horizontal unit vector), centre c on the ground, with a rectangular hole (centre offset ho along
        /// the wall, width hw, from y0 up hh high).</summary>
        static void WallWithHole(PlayMesh m, Vector3 c, Vector3 along, float w, float h, float t, float ho, float hw, float y0, float hh)
        {
            var q = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up);   // local x = along
            Vector3 L(float u, float y) => c + along * u + Vector3.up * y;
            float a = ho - hw * 0.5f, b = ho + hw * 0.5f, y1 = y0 + hh;
            // left and right of the hole, below and above it
            m.Box(PlaySlot.Wood, L((-w * 0.5f + a) * 0.5f, h * 0.5f), new Vector3(a + w * 0.5f, h, t), q);
            m.Box(PlaySlot.Wood, L((b + w * 0.5f) * 0.5f, h * 0.5f), new Vector3(w * 0.5f - b, h, t), q);
            if (y0 > 0.01f) m.Box(PlaySlot.Wood, L(ho, y0 * 0.5f), new Vector3(hw, y0, t), q);
            if (y1 < h - 0.01f) m.Box(PlaySlot.Wood, L(ho, (y1 + h) * 0.5f), new Vector3(hw, h - y1, t), q);
        }

        // table tennis: an outdoor table of concrete, 2.74 x 1.525 m at 0.76 m, on two concrete feet, a steel net across the middle
        public static void TableTennis(PlayMesh m, PlayItem it)
        {
            m.Box(PlaySlot.Concrete, new Vector3(0, 0.73f, 0), new Vector3(1.525f, 0.06f, 2.74f));
            m.Box(PlaySlot.White, new Vector3(0, 0.762f, 0), new Vector3(0.02f, 0.002f, 2.7f), false);
            foreach (float z in new[] { -0.8f, 0.8f }) m.Box(PlaySlot.Concrete, new Vector3(0, 0.35f, z), new Vector3(1.1f, 0.7f, 0.12f));
            m.Box(PlaySlot.Steel, new Vector3(0, 0.84f, 0), new Vector3(1.75f, 0.15f, 0.02f));
            foreach (float x in new[] { -0.875f, 0.875f }) m.Cyl(PlaySlot.Steel, new Vector3(x, 0.7f, 0), new Vector3(x, 0.93f, 0), 0.02f, 0.02f, 6);
        }

        // basketball hoop: the pole stands behind (at -z), the board faces +z; ring at 3.05 m
        public static void Hoop(PlayMesh m, PlayItem it)
        {
            m.Cyl(PlaySlot.Steel, new Vector3(0, -0.2f, -1.0f), new Vector3(0, 3.3f, -1.0f), 0.08f, 0.07f, 10);
            m.Beam(PlaySlot.Steel, new Vector3(0, 3.25f, -1.0f), new Vector3(0, 3.35f, -0.1f), 0.08f, 0.08f);
            m.Beam(PlaySlot.Steel, new Vector3(0, 2.9f, -1.0f), new Vector3(0, 3.05f, -0.1f), 0.06f, 0.06f);
            m.Box(PlaySlot.White, new Vector3(0, 3.38f, -0.05f), new Vector3(1.8f, 1.05f, 0.04f));
            var ring = new List<Vector3>();
            for (int i = 0; i <= 14; i++) { float a = i * 2f * Mathf.PI / 14f; ring.Add(new Vector3(Mathf.Cos(a) * 0.23f, 3.05f, 0.27f + Mathf.Sin(a) * 0.23f)); }
            m.Sweep(PlaySlot.Orange, ring, 0.01f, 4, true);
            m.Beam(PlaySlot.Orange, new Vector3(0, 3.05f, -0.03f), new Vector3(0, 3.05f, 0.05f), 0.12f, 0.03f);
            // a chain net, six strands narrowing down
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                m.Cyl(PlaySlot.Chain, new Vector3(Mathf.Cos(a) * 0.22f, 3.04f, 0.27f + Mathf.Sin(a) * 0.22f), new Vector3(Mathf.Cos(a) * 0.14f, 2.62f, 0.27f + Mathf.Sin(a) * 0.14f), 0.006f, 0.006f, 3, false, false);
            }
        }

        // goal: a[0] width (3.0), a[1] height (2.0), a[2] depth at the ground (1.0). Steel frame, open to the front (+z), a net of cords
        // at the back and the sides (collision panels stand for it).
        public static void Goal(PlayMesh m, PlayItem it)
        {
            float W = P(it, 0, 3f), H = P(it, 1, 2f), D = P(it, 2, 1f);
            float x0 = -W * 0.5f, x1 = W * 0.5f;
            foreach (float x in new[] { x0, x1 })
            {
                m.Cyl(PlaySlot.White, new Vector3(x, -0.1f, 0), new Vector3(x, H, 0), 0.05f, 0.05f, 8);
                m.Cyl(PlaySlot.Steel, new Vector3(x, H, 0), new Vector3(x, 0.03f, -D), 0.025f, 0.025f, 6);
                m.Cyl(PlaySlot.Steel, new Vector3(x, 0.03f, 0), new Vector3(x, 0.03f, -D), 0.025f, 0.025f, 6);
            }
            m.Cyl(PlaySlot.White, new Vector3(x0 - 0.05f, H, 0), new Vector3(x1 + 0.05f, H, 0), 0.05f, 0.05f, 8);
            m.Cyl(PlaySlot.Steel, new Vector3(x0, 0.03f, -D), new Vector3(x1, 0.03f, -D), 0.025f, 0.025f, 6);
            // the net (cords every 0.3 m), and the panels the drone meets
            int nv = Mathf.Max(2, Mathf.RoundToInt(W / 0.3f));
            for (int i = 1; i < nv; i++)
            {
                float x = Mathf.Lerp(x0, x1, (float)i / nv);
                m.Cyl(PlaySlot.Rope, new Vector3(x, H, 0), new Vector3(x, 0.03f, -D), 0.006f, 0.006f, 3, false, false);
            }
            for (int j = 1; j < 7; j++)
            {
                float t = j / 7f;
                m.Cyl(PlaySlot.Rope, new Vector3(x0, H * (1 - t) + 0.03f * t, -D * t), new Vector3(x1, H * (1 - t) + 0.03f * t, -D * t), 0.006f, 0.006f, 3, false, false);
            }
            float slope = Mathf.Sqrt(H * H + D * D);
            m.ColBox(new Vector3(0, H * 0.5f, -D * 0.5f), new Vector3(W, 0.03f, slope), Quaternion.LookRotation(new Vector3(0f, -H, -D).normalized, Vector3.up));
        }

        // cableway (Seilbahn): a[0] length (15). A steel cable between an A-frame of 2.7 m at the start (-z) and one of 2.2 m at the end,
        // a trolley with a rope and a round seat, a start platform with three steps and a tyre as a buffer at the end.
        public static void Cableway(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 15f);
            float za = -L * 0.5f, zb = L * 0.5f, ha = 2.7f, hb = 2.2f;
            foreach (var (z, h) in new[] { (za, ha), (zb, hb) })
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    m.Cyl(PlaySlot.Wood, new Vector3(sx * 1.1f, -0.1f, z), new Vector3(0.05f * sx, h, z), 0.08f, 0.08f, 8);
                    m.Cyl(PlaySlot.Wood, new Vector3(0, -0.1f, z + (z < 0 ? -1.4f : 1.4f) * 0.8f), new Vector3(0, h - 0.1f, z), 0.07f, 0.07f, 8);
                }
                m.Beam(PlaySlot.WoodDark, new Vector3(-0.6f, 1.0f, z), new Vector3(0.6f, 1.0f, z), 0.08f, 0.08f);
            }
            var cable = Arc(new Vector3(0, ha - 0.05f, za), new Vector3(0, hb - 0.05f, zb), 0.25f, 10);
            m.Sweep(PlaySlot.Chain, cable, 0.012f, 4, true);
            var tr = cable[3];
            m.Box(PlaySlot.Steel, tr + Vector3.down * 0.07f, new Vector3(0.08f, 0.12f, 0.3f));
            m.Cyl(PlaySlot.Chain, tr + Vector3.down * 0.13f, new Vector3(tr.x, 0.62f, tr.z), 0.012f, 0.012f, 4, false, true);
            m.Cyl(PlaySlot.Red, new Vector3(tr.x, 0.55f, tr.z), new Vector3(tr.x, 0.62f, tr.z), 0.2f, 0.2f, 12);
            // start platform with steps
            m.Box(PlaySlot.Wood, new Vector3(0, 0.45f, za + 1.0f), new Vector3(1.2f, 0.08f, 1.2f));
            foreach (float sx in new[] { -0.55f, 0.55f }) foreach (float sz in new[] { za + 0.45f, za + 1.55f })
                    m.Cyl(PlaySlot.Wood, new Vector3(sx, -0.1f, sz), new Vector3(sx, 0.42f, sz), 0.05f, 0.05f, 6);
            for (int k = 1; k <= 2; k++) m.Box(PlaySlot.Wood, new Vector3(0, 0.15f * k, za + 1.6f + 0.3f * (3 - k)), new Vector3(1.0f, 0.06f, 0.28f));
            m.Ring(PlaySlot.Rubber, new Vector3(0, 0.9f, zb - 0.25f), 0.2f, 0.38f, 0.22f, 14);
        }

        // ============================================================================================ sport and fitness
        // bars (Reck): a[0] height of the low bar (1.2), a[1] of the high bar (1.7), a[2] length (2.4): three posts, two bars.
        public static void Bars(PlayMesh m, PlayItem it)
        {
            float h1 = P(it, 0, 1.2f), h2 = P(it, 1, 1.7f), L = P(it, 2, 2.4f);
            foreach (float x in new[] { -L * 0.5f, 0f, L * 0.5f }) m.Cyl(PlaySlot.Steel, new Vector3(x, -0.2f, 0), new Vector3(x, (x < -0.01f ? h1 : h2) + 0.08f, 0), 0.05f, 0.05f, 8);
            m.Cyl(PlaySlot.Steel, new Vector3(-L * 0.5f, h1, 0), new Vector3(0, h1, 0), 0.016f, 0.016f, 8);
            m.Cyl(PlaySlot.Steel, new Vector3(0, h2, 0), new Vector3(L * 0.5f, h2, 0), 0.016f, 0.016f, 8);
        }

        // calisthenics: a[0] length (3.6). A frame of 2.4 m posts with pull-up bars, monkey bars along the top, wall bars at one end
        // and parallel bars (dip) beside it.
        public static void Calisthenics(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 3.6f);
            const float D = 1.2f, H = 2.35f;
            int col = Colour(P(it, 1, 3f));
            foreach (float x in new[] { -L * 0.5f, 0f, L * 0.5f })
                foreach (float z in new[] { -D * 0.5f, D * 0.5f })
                    m.Cyl(col, new Vector3(x, -0.2f, z), new Vector3(x, H, z), 0.055f, 0.055f, 8);
            foreach (float z in new[] { -D * 0.5f, D * 0.5f }) m.Cyl(PlaySlot.Steel, new Vector3(-L * 0.5f, H, z), new Vector3(L * 0.5f, H, z), 0.02f, 0.02f, 8);
            // monkey bars on one half
            for (int i = 0; i <= 5; i++) { float x = Mathf.Lerp(-L * 0.5f, 0f, i / 5f); m.Cyl(PlaySlot.Steel, new Vector3(x, H, -D * 0.5f), new Vector3(x, H, D * 0.5f), 0.016f, 0.016f, 6); }
            // pull-up bars at two heights on the other half
            m.Cyl(PlaySlot.Steel, new Vector3(L * 0.25f, 2.0f, -D * 0.5f), new Vector3(L * 0.25f, 2.0f, D * 0.5f), 0.016f, 0.016f, 6);
            // wall bars at the end
            for (int j = 1; j <= 7; j++) m.Cyl(PlaySlot.Wood, new Vector3(L * 0.5f, 0.28f * j, -D * 0.5f), new Vector3(L * 0.5f, 0.28f * j, D * 0.5f), 0.02f, 0.02f, 6);
            // parallel bars beside the frame
            float px = -L * 0.25f, pz = D * 0.5f + 0.9f;
            foreach (float z in new[] { pz - 0.25f, pz + 0.25f })
            {
                foreach (float dx in new[] { -0.8f, 0.8f }) m.Cyl(col, new Vector3(px + dx, -0.2f, z), new Vector3(px + dx, 1.15f, z), 0.04f, 0.04f, 6);
                m.Cyl(PlaySlot.Steel, new Vector3(px - 0.85f, 1.15f, z), new Vector3(px + 0.85f, 1.15f, z), 0.022f, 0.022f, 6);
            }
        }

        // speaking tube: a bent steel pipe with a funnel at 0.9 m (the other end of the pair stands elsewhere)
        public static void SpeakingTube(PlayMesh m, PlayItem it)
        {
            var path = new List<Vector3> { new Vector3(0, -0.2f, 0), new Vector3(0, 0.6f, 0), new Vector3(0, 0.78f, 0.06f), new Vector3(0, 0.86f, 0.18f) };
            m.Sweep(PlaySlot.Steel, path, 0.04f, 8, true);
            m.Cyl(Colour(P(it, 0, 2f)), new Vector3(0, 0.86f, 0.18f), new Vector3(0, 0.9f, 0.34f), 0.045f, 0.16f, 12, true, true);   // closed mouth: an open cone would show its back faces
        }

        // musical: a xylophone of eight coloured bars in a steel frame, 0.75 m high
        public static void Musical(PlayMesh m, PlayItem it)
        {
            foreach (float x in new[] { -0.6f, 0.6f }) m.Cyl(PlaySlot.Steel, new Vector3(x, -0.2f, 0), new Vector3(x, 0.8f, 0), 0.04f, 0.04f, 8);
            m.Beam(PlaySlot.Steel, new Vector3(-0.6f, 0.75f, -0.15f), new Vector3(0.6f, 0.75f, -0.15f), 0.04f, 0.03f);
            m.Beam(PlaySlot.Steel, new Vector3(-0.6f, 0.75f, 0.15f), new Vector3(0.6f, 0.75f, 0.15f), 0.04f, 0.03f);
            int[] cols = { PlaySlot.Red, PlaySlot.Orange, PlaySlot.Yellow, PlaySlot.Green, PlaySlot.Blue, PlaySlot.Red, PlaySlot.Yellow, PlaySlot.Blue };
            for (int i = 0; i < 8; i++)
            {
                float x = -0.5f + i * (1f / 7f), len = 0.42f - i * 0.025f;
                m.Box(cols[i], new Vector3(x, 0.79f, 0), new Vector3(0.1f, 0.025f, len), false);
            }
            m.ColBox(new Vector3(0, 0.78f, 0), new Vector3(1.2f, 0.06f, 0.42f));
        }

        // hill (Spielhügel): a[0] radius (2.5), a[1] height (1.1), a[2] 1 = a tunnel through it along z (0.55 m high, 0.5 m wide).
        // A mound covered in rubber; the tunnel's portals are framed by a steel ring. A whoop can fly through.
        public static void Hill(PlayMesh m, PlayItem it)
        {
            float R = P(it, 0, 2.5f), H = P(it, 1, 1.1f);
            bool tunnel = P(it, 2, 1f) > 0.5f;
            const float tr = 0.5f;            // tunnel radius (a half circle on the ground)
            const int n = 14;
            float Y(float x, float z) { float d2 = (x * x + z * z) / (R * R); return d2 >= 1f ? 0f : H * (1f - d2) * (1f - d2 * 0.3f); }
            var v = new List<Vector3>(); var idx = new int[n + 1, n + 1];
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n; j++)
                {
                    float x = -R + 2f * R * i / n, z = -R + 2f * R * j / n;
                    idx[i, j] = v.Count; v.Add(new Vector3(x, Y(x, z) - 0.02f, z));
                }
            var cells = new List<Vector3[]>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    var a = v[idx[i, j]]; var b = v[idx[i + 1, j]]; var c = v[idx[i + 1, j + 1]]; var d = v[idx[i, j + 1]];
                    if (a.y + b.y + c.y + d.y <= 0.0f) continue;       // outside the mound
                    float cx = (a.x + c.x) * 0.5f, cy = (a.y + b.y + c.y + d.y) * 0.25f;
                    // the tunnel's mouths: where the mound is lower than the tunnel, its cells are left out
                    if (tunnel && Mathf.Abs(cx) < tr + 0.05f && cy < tr + 0.12f) continue;
                    cells.Add(new[] { a, b, c, d });
                }
            m.HeightCells(PlaySlot.Epdm, cells);
            if (tunnel)
            {
                // the tunnel: a half tube of rubber along z where the mound is higher than it
                float zl = 0f;
                for (float z = 0f; z < R; z += 0.05f) if (Y(0f, z) > tr + 0.12f) zl = z;
                zl += 0.05f;
                var path = new List<Vector3>();
                for (int k = 0; k <= 8; k++) path.Add(new Vector3(0, 0, Mathf.Lerp(-zl, zl, k / 8f)));
                m.HalfTube(PlaySlot.Epdm, path, tr, 10);
                foreach (float z in new[] { -zl, zl })
                {
                    var arc = new List<Vector3>();
                    for (int k = 0; k <= 10; k++) { float a = Mathf.PI * k / 10f; arc.Add(new Vector3(Mathf.Cos(a) * (tr + 0.03f), Mathf.Sin(a) * (tr + 0.03f), z)); }
                    m.Sweep(PlaySlot.Steel, arc, 0.035f, 6, true);
                }
            }
        }

        // ============================================================================================ skate
        // quarter pipe: a[0] width (4.0), a[1] height (1.2). The curved face (radius = height) towards +z, a 1 m deck with a coping pipe at
        // the back, closed sides and back wall. Concrete.
        public static void QuarterPipe(PlayMesh m, PlayItem it)
        {
            float W = P(it, 0, 4f), H = P(it, 1, 1.2f), R = H;
            const int k = 8;
            var cells = new List<Vector3[]>();
            for (int i = 0; i < k; i++)
            {
                float a0 = 0.5f * Mathf.PI * i / k, a1 = 0.5f * Mathf.PI * (i + 1) / k;
                // profile: from the ground at z = R (front) up to z = 0 at height R
                float z0 = R - Mathf.Sin(a0) * R, y0 = R - Mathf.Cos(a0) * R, z1 = R - Mathf.Sin(a1) * R, y1 = R - Mathf.Cos(a1) * R;
                cells.Add(new[] { new Vector3(-W * 0.5f, y0, z0), new Vector3(W * 0.5f, y0, z0), new Vector3(W * 0.5f, y1, z1), new Vector3(-W * 0.5f, y1, z1) });
            }
            m.HeightCells(PlaySlot.Concrete, cells);
            m.Box(PlaySlot.Concrete, new Vector3(0, H - 0.05f, -0.5f), new Vector3(W, 0.1f, 1.0f));
            m.Box(PlaySlot.Concrete, new Vector3(0, H * 0.5f, -1.0f + 0.05f), new Vector3(W, H, 0.1f));
            m.Cyl(PlaySlot.Steel, new Vector3(-W * 0.5f, H + 0.02f, 0f), new Vector3(W * 0.5f, H + 0.02f, 0f), 0.03f, 0.03f, 8);
            // side walls (a profile of the curve, as slabs)
            foreach (float x in new[] { -W * 0.5f, W * 0.5f })
                for (int i = 0; i < k; i++)
                {
                    float a1 = 0.5f * Mathf.PI * (i + 1) / k, a0 = 0.5f * Mathf.PI * i / k;
                    float z0 = R - Mathf.Sin(a0) * R, z1 = R - Mathf.Sin(a1) * R, y1 = R - Mathf.Cos(a1) * R;
                    m.Box(PlaySlot.Concrete, new Vector3(x, y1 * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.08f, y1, Mathf.Max(0.02f, z0 - z1)), false);
                }
            m.ColBox(new Vector3(-W * 0.5f, H * 0.5f, 0f), new Vector3(0.08f, H, 2f * R));
            m.ColBox(new Vector3(W * 0.5f, H * 0.5f, 0f), new Vector3(0.08f, H, 2f * R));
            m.Box(PlaySlot.Concrete, new Vector3(-W * 0.5f, H * 0.5f, -0.5f), new Vector3(0.08f, H, 1.0f), false);
            m.Box(PlaySlot.Concrete, new Vector3(W * 0.5f, H * 0.5f, -0.5f), new Vector3(0.08f, H, 1.0f), false);
        }

        // fun box: a[0] length (4.4), a[1] width (2.4), a[2] height (0.6): a flat top with ramps at both ends (along z), a grind rail on top.
        public static void FunBox(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 4.4f), W = P(it, 1, 2.4f), H = P(it, 2, 0.6f);
            float top = L - 2f * 1.4f;
            m.Box(PlaySlot.Concrete, new Vector3(0, H * 0.5f, 0), new Vector3(W, H, Mathf.Max(0.4f, top)));
            foreach (float sg in new[] { -1f, 1f })
            {
                float z0 = sg * top * 0.5f, z1 = sg * L * 0.5f;
                m.Slab(PlaySlot.Concrete, new[] { new Vector3(-W * 0.5f, H, z0), new Vector3(W * 0.5f, H, z0), new Vector3(W * 0.5f, 0.02f, z1), new Vector3(-W * 0.5f, 0.02f, z1) }, 0.06f);
                foreach (float x in new[] { -W * 0.5f, W * 0.5f })
                    m.Box(PlaySlot.Concrete, new Vector3(x, H * 0.25f, (z0 + z1) * 0.5f), new Vector3(0.06f, H * 0.5f, Mathf.Abs(z1 - z0) * 0.5f), false);
            }
            m.Cyl(PlaySlot.Steel, new Vector3(W * 0.3f, H + 0.3f, -top * 0.5f), new Vector3(W * 0.3f, H + 0.3f, top * 0.5f), 0.025f, 0.025f, 8);
            foreach (float z in new[] { -top * 0.4f, top * 0.4f }) m.Cyl(PlaySlot.Steel, new Vector3(W * 0.3f, H, z), new Vector3(W * 0.3f, H + 0.3f, z), 0.025f, 0.025f, 6);
        }

        // grind rail: a[0] length (4.0), a[1] height (0.35): a round steel rail on three posts along z
        public static void GrindRail(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 4f), H = P(it, 1, 0.35f);
            m.Cyl(PlaySlot.Steel, new Vector3(0, H, -L * 0.5f), new Vector3(0, H, L * 0.5f), 0.025f, 0.025f, 8);
            foreach (float z in new[] { -L * 0.45f, 0f, L * 0.45f })
            {
                m.Cyl(PlaySlot.Steel, new Vector3(0, 0.01f, z), new Vector3(0, H, z), 0.025f, 0.025f, 6);
                m.Box(PlaySlot.Steel, new Vector3(0, 0.01f, z), new Vector3(0.3f, 0.02f, 0.12f));
            }
        }

        // ============================================================================================ furniture
        // bench: a[0] length (1.8): two steel feet, a seat of three slats, a back of two (the back towards -z)
        public static void Bench(PlayMesh m, PlayItem it)
        {
            float L = P(it, 0, 1.8f);
            foreach (float x in new[] { -L * 0.4f, L * 0.4f })
            {
                m.Box(PlaySlot.Steel, new Vector3(x, 0.21f, 0f), new Vector3(0.06f, 0.42f, 0.45f));
                m.Beam(PlaySlot.Steel, new Vector3(x, 0.42f, -0.2f), new Vector3(x, 0.85f, -0.28f), 0.05f, 0.04f);
            }
            for (int i = 0; i < 3; i++) m.Box(PlaySlot.Wood, new Vector3(0, 0.44f, -0.16f + i * 0.15f), new Vector3(L, 0.04f, 0.12f));
            for (int i = 0; i < 2; i++) m.Box(PlaySlot.Wood, new Vector3(0, 0.6f + i * 0.17f, -0.25f - i * 0.03f), new Vector3(L, 0.12f, 0.03f));
        }

        public static void Bin(PlayMesh m, PlayItem it)
        {
            m.Cyl(PlaySlot.Steel, new Vector3(0, -0.2f, -0.2f), new Vector3(0, 1.0f, -0.2f), 0.035f, 0.035f, 6);
            m.Cyl(PlaySlot.Green, new Vector3(0, 0.35f, 0f), new Vector3(0, 0.95f, 0f), 0.2f, 0.2f, 12, true, true);
        }

        // picnic table: a table of 1.8 m and two benches along it (along x)
        public static void Picnic(PlayMesh m, PlayItem it)
        {
            m.Box(PlaySlot.Wood, new Vector3(0, 0.74f, 0), new Vector3(1.8f, 0.05f, 0.75f));
            foreach (float z in new[] { -0.6f, 0.6f }) m.Box(PlaySlot.Wood, new Vector3(0, 0.44f, z), new Vector3(1.8f, 0.045f, 0.28f));
            foreach (float x in new[] { -0.7f, 0.7f })
            {
                m.Beam(PlaySlot.WoodDark, new Vector3(x, 0f, -0.75f), new Vector3(x, 0.72f, 0f), 0.06f, 0.08f);
                m.Beam(PlaySlot.WoodDark, new Vector3(x, 0f, 0.75f), new Vector3(x, 0.72f, 0f), 0.06f, 0.08f);
                m.Beam(PlaySlot.WoodDark, new Vector3(x, 0.4f, -0.72f), new Vector3(x, 0.4f, 0.72f), 0.05f, 0.06f);
            }
        }

        // gate in a fence: a[0] width (1.2), a[1] height (1.1): two posts and a closed leaf of bars, along x
        public static void Gate(PlayMesh m, PlayItem it)
        {
            float W = P(it, 0, 1.2f), H = P(it, 1, 1.1f);
            foreach (float x in new[] { -W * 0.5f, W * 0.5f }) m.Cyl(PlaySlot.Steel, new Vector3(x, -0.1f, 0), new Vector3(x, H + 0.1f, 0), 0.045f, 0.045f, 8);
            foreach (float y in new[] { 0.12f, H - 0.05f }) m.Cyl(PlaySlot.Steel, new Vector3(-W * 0.5f + 0.06f, y, 0), new Vector3(W * 0.5f - 0.06f, y, 0), 0.018f, 0.018f, 6, true, false);
            int n = Mathf.Max(2, Mathf.RoundToInt(W / 0.12f));
            for (int i = 1; i < n; i++) { float x = -W * 0.5f + W * i / n; m.Cyl(PlaySlot.Steel, new Vector3(x, 0.08f, 0), new Vector3(x, H, 0), 0.01f, 0.01f, 4, true, false); }
            m.ColBox(new Vector3(0, H * 0.5f + 0.05f, 0), new Vector3(W, H, 0.04f));
        }

        // ============================================================================================ shade and ground
        // shade sail (Sonnensegel): a[0..5] the three corners (x, z) in the item's frame (default a triangle of 6 m), a[6] the height of the
        // high corners (3.2; the second corner hangs 0.7 m lower, which twists the cloth). A steel mast at each corner, a white cloth
        // between them with a collider: under it a whoop has 2.5 m and more.
        static Vector3[] SailCorners(PlayItem it)
        {
            float h = P(it, 6, 3.2f);
            return new[]
            {
                new Vector3(P(it, 0, -3f), h, P(it, 1, -1.7f)),
                new Vector3(P(it, 2, 3f), h - 0.7f, P(it, 3, -1.7f)),
                new Vector3(P(it, 4, 0f), h - 0.2f, P(it, 5, 3.4f)),
            };
        }

        static float SailRadius(PlayItem it)
        {
            float r = 0.5f;
            foreach (var c in SailCorners(it)) r = Mathf.Max(r, Mathf.Sqrt(c.x * c.x + c.z * c.z) + 0.3f);
            return r;
        }

        public static void Sail(PlayMesh m, PlayItem it)
        {
            var c = SailCorners(it);
            var mid = (c[0] + c[1] + c[2]) / 3f;
            var cloth = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                // the mast leans a little outwards; the cloth is pulled in by 0.35 m from its corner (the tension rope)
                var foot = new Vector3(c[i].x, -0.2f, c[i].z);
                m.Cyl(PlaySlot.Steel, foot, c[i] + new Vector3(0, 0.25f, 0), 0.07f, 0.06f, 8);
                var dir = mid - c[i]; dir.y = 0f; dir = dir.normalized;
                cloth[i] = c[i] + dir * 0.35f - new Vector3(0, 0.05f, 0);
                m.Cyl(PlaySlot.Rope, c[i] + new Vector3(0, -0.02f, 0), cloth[i], 0.008f, 0.008f, 4, false, false);
            }
            m.Slab(PlaySlot.White, cloth, 0.02f, true);
        }

        // ground trampoline: a[0] radius of the mat (0.9). Flush with the ground: a black mat, a rubber rim and a steel ring
        public static void Trampoline(PlayMesh m, PlayItem it)
        {
            float r = P(it, 0, 0.9f);
            m.Cyl(PlaySlot.Rubber, new Vector3(0, -0.05f, 0), new Vector3(0, 0.03f, 0), r, r, 24, true, false);
            m.Ring(PlaySlot.Steel, new Vector3(0, 0.0f, 0), r, r + 0.06f, 0.05f, 24, false);
            m.Ring(PlaySlot.Epdm, new Vector3(0, 0.0f, 0), r + 0.06f, r + 0.25f, 0.04f, 24, false);
            m.ColBox(new Vector3(0, 0.0f, 0), new Vector3(2f * r + 0.5f, 0.08f, 2f * r + 0.5f));
        }

        // ============================================================================================ fences
        /// <summary>A welded mesh fence (Doppelstabmatte) along a polyline, as round pitches have: rectangular posts every 2.5 m, a panel
        /// of vertical wires every 0.2 m and horizontal wires every 0.2 m, one collision panel per section.</summary>
        public static void MeshFence(PlayMesh m, PlayFence f)
        {
            int n = f.p.Length / 2;
            float h = f.h > 0f ? f.h : 2f;
            var gy = m.GroundY ?? ((x, z) => 0f);
            for (int i = 0; i + 1 < n; i++)
            {
                float x0 = f.p[i * 2], z0 = f.p[i * 2 + 1], x1 = f.p[i * 2 + 2], z1 = f.p[i * 2 + 3];
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
                if (len < 0.05f) continue;
                int parts = Mathf.Max(1, Mathf.CeilToInt(len / 2.5f));
                for (int k = 0; k < parts; k++)
                {
                    float ta = (float)k / parts, tb = (float)(k + 1) / parts;
                    var a = new Vector3(Mathf.Lerp(x0, x1, ta), 0f, Mathf.Lerp(z0, z1, ta));
                    var b = new Vector3(Mathf.Lerp(x0, x1, tb), 0f, Mathf.Lerp(z0, z1, tb));
                    a.y = gy(a.x, a.z); b.y = gy(b.x, b.z);
                    var dir = new Vector3(b.x - a.x, 0f, b.z - a.z); float sl = dir.magnitude; dir = dir / sl;
                    var q = Quaternion.LookRotation(dir, Vector3.up);
                    m.Box(PlaySlot.Green, a + Vector3.up * ((h + 0.1f) * 0.5f - 0.1f), new Vector3(0.06f, h + 0.1f, 0.04f), q, false);
                    if (k == parts - 1 && i == n - 2) m.Box(PlaySlot.Green, b + Vector3.up * ((h + 0.1f) * 0.5f - 0.1f), new Vector3(0.06f, h + 0.1f, 0.04f), q, false);
                    int nv = Mathf.Max(2, Mathf.RoundToInt(sl / 0.2f));
                    for (int v = 1; v < nv; v++)
                    {
                        var p = Vector3.Lerp(a, b, (float)v / nv);
                        m.Cyl(PlaySlot.Green, p + Vector3.up * 0.03f, p + Vector3.up * (h - 0.02f), 0.0045f, 0.0045f, 3, false, false);
                    }
                    int nh = Mathf.Max(2, Mathf.RoundToInt(h / 0.2f));
                    for (int v = 0; v <= nh; v++)
                    {
                        float y = 0.05f + (h - 0.08f) * v / nh;
                        m.Cyl(PlaySlot.Green, a + Vector3.up * y, b + Vector3.up * y, 0.0045f, 0.0045f, 3, false, false);
                    }
                    float lo = Mathf.Min(a.y, b.y);
                    m.ColBox(new Vector3((a.x + b.x) * 0.5f, lo + h * 0.5f, (a.z + b.z) * 0.5f), new Vector3(0.05f, h, sl), q);
                }
            }
        }
    }
}
