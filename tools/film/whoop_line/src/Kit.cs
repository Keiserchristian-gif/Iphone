using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace WhoopLine
{
    /// <summary>Verschiebungen aus der automatischen Anpassung (Kollisionsabstand, Kreisausrichtung); wird neben der Linie gespeichert.</summary>
    public sealed class Fit
    {
        public Dictionary<string, float[]> Wp = new Dictionary<string, float[]>();       // Name -> (dx, dh, dz)
        public Dictionary<int, float[]> Trick = new Dictionary<int, float[]>();         // Schritt -> (laengs, hoch)
    }

    /// <summary>Linienbaukasten: setzt aus einer Liste von Bausteinen (JSON) und den Hindernissen eines Spielplatzes eine Linie zusammen.</summary>
    public static class Kit
    {
        public sealed class Def { public string Key, Name; public double[] P; public Func<double[], Manual> Make; public Func<double[], double> Win; public float V, H; }
        public static readonly Dictionary<string, Def> Bank = new Dictionary<string, Def>
        {
            ["roll"] = new Def { Key = "roll", Name = "Rolle 360 Grad", P = Tricks.RollP3, Make = TrickLab.RollM, Win = TrickLab.RollWin, V = 7f, H = 1.3f },
            ["front"] = new Def { Key = "front", Name = "Frontflip", P = Tricks.FrontP3, Make = p => TrickLab.FlipM(p, 1), Win = TrickLab.RollWin, V = 7f, H = 1.3f },
            ["back"] = new Def { Key = "back", Name = "Backflip", P = Tricks.BackP3, Make = p => TrickLab.FlipM(p, -1), Win = TrickLab.RollWin, V = 7f, H = 1.3f },
            ["yaw"] = new Def { Key = "yaw", Name = "Gier-Snap (Bang)", P = Tricks.YawP3, Make = TrickLab.YawM, Win = TrickLab.YawWin, V = 7f, H = 1.3f },
            ["loop"] = new Def { Key = "loop", Name = "Powerloop", P = Tricks.LoopP3, Make = TrickLab.LoopM, Win = TrickLab.LoopWin, V = 5.6f, H = 1.2f },
            ["frontroll"] = new Def { Key = "frontroll", Name = "Kombo Frontflip + Rolle", P = Concat(new[] { 1.20 }, Tricks.FrontP3, Tricks.RollP3), Make = p => Combo(p, q => TrickLab.FlipM(q, 1), TrickLab.RollM, "Kombo Frontflip + Rolle"), Win = p => p[0] + TrickLab.RollWin(Tail(p)), V = 7f, H = 1.5f },
            ["backroll"] = new Def { Key = "backroll", Name = "Kombo Backflip + Rolle", P = Concat(new[] { 0.95 }, Tricks.BackP3, Tricks.RollP3), Make = p => Combo(p, q => TrickLab.FlipM(q, -1), TrickLab.RollM, "Kombo Backflip + Rolle"), Win = p => p[0] + TrickLab.RollWin(Tail(p)), V = 7f, H = 1.5f },
            ["split"] = new Def { Key = "split", Name = "Split-S", P = Tricks.SplitP3, Make = TrickLab.SplitM, Win = TrickLab.SplitWin, V = 6.5f, H = 3.6f },
        };

        static double[] Concat(params double[][] a) => a.SelectMany(x => x).ToArray();
        static double[] Tail(double[] p) => p.Skip(1 + 7).Take(7).ToArray();
        /// <summary>Zwei Stickskripte hintereinander (zweites beginnt p[0] s nach dem Start des ersten); Kanaele werden zusammengefuehrt.</summary>
        public static Manual Combo(double[] p, Func<double[], Manual> ma, Func<double[], Manual> mb, string name)
        {
            var a = ma(p.Skip(1).Take(7).ToArray()); var b = mb(Tail(p)); double dt = p[0];
            a.Roll.Append(b.Roll, dt); a.Pitch.Append(b.Pitch, dt); a.Thr.Append(b.Thr, dt); a.Yaw.Append(b.Yaw, dt); a.Name = name; return a;
        }

        static Vector3 Rot(Vector3 q, float headDeg) { float ph = headDeg * MathF.PI / 180f, c = MathF.Cos(ph), s = MathF.Sin(ph); return new Vector3(q.X * c - q.Z * s, q.Y, q.X * s + q.Z * c); }
        static float F(JsonElement e, string k, float d) => e.TryGetProperty(k, out var v) ? (float)v.GetDouble() : d;
        static string S(JsonElement e, string k, string d = null) => e.TryGetProperty(k, out var v) ? v.GetString() : d;

        static readonly Dictionary<string, Trick> cache = new Dictionary<string, Trick>();
        public static Trick Rec(World lab, string key, float? v = null, float? h = null)
        {
            var d = Bank[key]; float vv = v ?? d.V, hh = h ?? d.H; string ck = $"{key}/{vv}/{hh}";
            if (cache.TryGetValue(ck, out var t)) return t;
            t = Trick.Record(lab, key == "loop" ? "Powerloop" : d.Name, d.P, d.Make, d.Win(d.P), vv, hh); cache[ck] = t; return t;
        }

        public sealed class Result { public Built Bt; public List<(int step, string label)> CenterTricks = new List<(int, string)>(); public List<string> WpNames = new List<string>(); public Dictionary<string, bool> Locked = new Dictionary<string, bool>(); }

        /// <summary>Baut die Linie aus dem JSON; `fit` verschiebt Wegpunkte/Tricks (Ergebnis der Anpassung).</summary>
        public static Result Compose(World w, World lab, JsonElement spec, Fit fit)
        {
            var b = new Builder(w); var cur = b.Path(); var res = new Result();
            float g(float x, float z) => w.Ground.Height(x, z) + World.GroundOffset;
            Vector3 anchor = default; float aHead = 0; bool haveAnchor = false; int auto = 0, stepNo = -1;
            var evSpecs = new List<(string name, string a, string z)>();
            void Wp(string name, float x, float z, float h, float v, bool lockd = false)
            {
                name ??= "w" + (auto++);
                if (!lockd && fit.Wp.TryGetValue(name, out var s)) { x += s[0]; h += s[1]; z += s[2]; h = MathF.Max(h, 0.3f); }
                cur.P(name, x, z, h, v); res.WpNames.Add(name); res.Locked[name] = lockd;
            }
            foreach (var st in spec.GetProperty("steps").EnumerateArray())
            {
                stepNo++;
                bool lk = st.TryGetProperty("lock", out var lkv) && lkv.GetBoolean();
                if (st.TryGetProperty("wp", out var wpn))
                    Wp(wpn.GetString() == "" ? null : wpn.GetString(), F(st, "x", 0), F(st, "z", 0), F(st, "h", 1f), F(st, "v", 5f), lk);
                else if (!st.TryGetProperty("trick", out _) && st.TryGetProperty("rel", out var rel))
                {
                    float fw = rel[0].GetSingle(), lf = rel[1].GetSingle(), h = rel[2].GetSingle(), v = rel[3].GetSingle(); float ph = aHead * MathF.PI / 180f;
                    float x = anchor.X + fw * MathF.Cos(ph) - lf * MathF.Sin(ph), z = anchor.Z + fw * MathF.Sin(ph) + lf * MathF.Cos(ph);
                    Wp(S(st, "name"), x, z, h, v, lk);
                }
                else if (st.TryGetProperty("trick", out var tk))
                {
                    string key = tk.GetString(); var t = Rec(lab, key, st.TryGetProperty("tv", out var tv) ? (float?)tv.GetSingle() : null, st.TryGetProperty("th", out var th) ? (float?)th.GetSingle() : null);
                    float head = F(st, "heading", 0); float ph = head * MathF.PI / 180f; var dir = new Vector2(MathF.Cos(ph), MathF.Sin(ph));
                    float v = F(st, "v", t.V); string name = S(st, "name") ?? "t" + stepNo;
                    float along = 0, up = 0; if (fit.Trick.TryGetValue(stepNo, out var ts)) { along = ts[0]; up = ts[1]; }
                    Vector3 entry;
                    if (st.TryGetProperty("center", out var c))
                    {   // Kreismitte des Loops vorgeben (x, z, y absolut)
                        float cx = c[0].GetSingle(), cz = c[1].GetSingle(), cy = c[2].GetSingle();
                        entry = new Vector3(cx - dir.X * ((float)t.Cx + along), cy - (float)t.Cy - up, cz - dir.Y * ((float)t.Cx + along));
                        cur.Abs(name + "_ein", entry.X, entry.Y, entry.Z, v); res.WpNames.Add(name + "_ein"); res.Locked[name + "_ein"] = true;
                        res.CenterTricks.Add((stepNo, S(st, "label") ?? t.Name));
                    }
                    else
                    {
                        float x = F(st, "x", float.NaN), z = F(st, "z", float.NaN);
                        if (st.TryGetProperty("rel", out var trel)) { float fw = trel[0].GetSingle(), lf = trel[1].GetSingle(); float pa = aHead * MathF.PI / 180f; x = anchor.X + fw * MathF.Cos(pa) - lf * MathF.Sin(pa); z = anchor.Z + fw * MathF.Sin(pa) + lf * MathF.Cos(pa); }
                        if (!float.IsNaN(x)) { Wp(name + "_ein", x + dir.X * along, z + dir.Y * along, F(st, "h", t.H) + up, v, true); entry = cur.W[^1].P; }
                        else entry = cur.W[^1].P;
                    }
                    b.Do(t, head, S(st, "label") ?? t.Name);
                    anchor = entry + Rot(t.ExitRel, head); aHead = head; if (Environment.GetEnvironmentVariable("KITDBG") != null) Console.WriteLine($"  Trick {S(st, "label") ?? t.Name}: Einstieg ({entry.X:F2}, {entry.Y:F2}, {entry.Z:F2}) Ausstieg ({anchor.X:F2}, {anchor.Y:F2}, {anchor.Z:F2}) v aus {t.ExitVelRel.Length():F1}"); haveAnchor = true; cur = b.Path();
                }
                else if (st.TryGetProperty("block", out var bl))
                {
                    string kind = bl.GetString(); string pre = S(st, "name") ?? "b" + stepNo; float v = F(st, "v", 5f);
                    var names = new List<string>();
                    void W2(string suffix, float x, float z, float h, float vv) { string n = pre + suffix; Wp(n, x, z, h, vv); names.Add(n); }
                    if (kind == "dive")
                    {   // von (x,z) in Richtung dir: Anstieg auf top, Sturz, Abfangbogen bis out_h
                        float x0 = st.GetProperty("from")[0].GetSingle(), z0 = st.GetProperty("from")[1].GetSingle(), len = F(st, "len", 8f), top = F(st, "top", 3f), outH = F(st, "out_h", 1f), h0 = F(st, "h0", 1.5f);
                        float ph = F(st, "dir", 0) * MathF.PI / 180f, cx = MathF.Cos(ph), cz = MathF.Sin(ph);
                        float[] fr = { 0f, 0.3f, 0.55f, 0.8f, 1f }; float[] hh = { h0, top, (top + outH) * 0.5f + 0.4f, outH + 0.3f, outH };
                        for (int i = 0; i < fr.Length; i++) W2("_" + i, x0 + cx * len * fr[i], z0 + cz * len * fr[i], hh[i], v);
                    }
                    else if (kind == "postturn")
                    {   // Kreisbogen um einen Pfosten/ein Geraet
                        float cx = st.GetProperty("center")[0].GetSingle(), cz = st.GetProperty("center")[1].GetSingle(), prad = F(st, "r", 1f), a0 = F(st, "from_deg", 0), sw = F(st, "sweep", 180), h = F(st, "h", 0.7f);
                        int n = Math.Max(3, (int)(MathF.Abs(sw) / 25f) + 1);
                        for (int i = 0; i <= n; i++) { float a = (a0 + sw * i / n) * MathF.PI / 180f; W2("_" + i, cx + prad * MathF.Cos(a), cz + prad * MathF.Sin(a), h, v); }
                    }
                    else if (kind == "gate")
                    {   // gerader Durchflug durch eine Oeffnung
                        float x0 = st.GetProperty("at")[0].GetSingle(), z0 = st.GetProperty("at")[1].GetSingle(), sp = F(st, "span", 1.8f), h = F(st, "h", 0.8f); float ph = F(st, "dir", 0) * MathF.PI / 180f, cx = MathF.Cos(ph), cz = MathF.Sin(ph);
                        W2("_a", x0 - cx * sp, z0 - cz * sp, h, v); W2("_m", x0, z0, h, v); W2("_b", x0 + cx * sp, z0 + cz * sp, h, v);
                    }
                    else if (kind == "stall")
                    {
                        float x0 = st.GetProperty("at")[0].GetSingle(), z0 = st.GetProperty("at")[1].GetSingle(), h = F(st, "h", 1.4f);
                        W2("_a", x0, z0, h, 0.6f); W2("_b", x0 + 0.05f, z0 + 0.05f, h + 0.05f, 0.3f); W2("_c", x0 + 0.05f, z0 + 0.05f, h + 0.05f, 0.3f);
                    }
                    else throw new Exception("unbekannter Baustein " + kind);
                    evSpecs.Add((S(st, "label") ?? pre, names.First(), names.Last()));
                }
                else if (st.TryGetProperty("event", out var ev)) evSpecs.Add((ev.GetString(), S(st, "from"), S(st, "to")));
            }
            b.VMin = F(spec, "vmin", 0.3f); if (spec.TryGetProperty("latmax", out var lm)) b.LatMax = lm.GetSingle(); if (spec.TryGetProperty("accmax", out var am)) b.AccMax = am.GetSingle();
            var r = b.Compile();
            var evs = new List<(string, double, double)>(b.Events);
            foreach (var e in evSpecs) if (b.NameT.TryGetValue(e.a, out var ta) && b.NameT.TryGetValue(e.z, out var tz)) evs.Add((e.name, ta, tz));
            res.Bt = new Built { Name = spec.GetProperty("name").GetString(), Ref = r, Man = b.Windows, B = b, TSkip = F(spec, "tskip", 0.4f), Ev = evs.OrderBy(e => e.Item2).ToList() };
            return res;
        }

        static float MinDist(World w, Vector3 p)
        {
            float best = p.Y - (w.Ground.Height(p.X, p.Z) + World.GroundOffset);
            foreach (var o in w.Obstacles) { if (o.Quick(p) > best + 1f) continue; best = MathF.Min(best, o.Dist(p)); }
            return best;
        }

        /// <summary>Sucht die schlimmste Unterschreitung (Props/Linse) und verschiebt den naechsten freien Wegpunkt vom Hindernis weg. True = etwas geaendert.</summary>
        static bool Repair(World w, Run2.Result rr, Result cr, Fit fit, float wantProp, float wantCam)
        {
            var sim = rr.Sim; int k0 = (int)(rr.Bt.TSkip * 1000); double worst = 0; int wj = -1; bool isCam = false; Vector3 wp = default;
            for (int j = k0; j < sim.Log.Count; j += 4)
            {
                var L = sim.Log[j]; var r = Check.At(w, L.Pos, L.Rot, Check.Near(w, L.Pos, 1.0f));
                double dp = wantProp - r.Prop, dc = wantCam - r.Cam;
                if (dp > worst) { worst = dp; wj = j; isCam = false; wp = L.Pos; }
                if (dc > worst) { worst = dc; wj = j; isCam = true; wp = L.Pos + Vector3.Transform(Check.CamOff, L.Rot); }
            }
            if (wj < 0) return false;
            // Gradient der Entfernung zum naechsten Hindernis
            float e = 0.03f; var gr = new Vector3(MinDist(w, wp + new Vector3(e, 0, 0)) - MinDist(w, wp - new Vector3(e, 0, 0)), MinDist(w, wp + new Vector3(0, e, 0)) - MinDist(w, wp - new Vector3(0, e, 0)), MinDist(w, wp + new Vector3(0, 0, e)) - MinDist(w, wp - new Vector3(0, 0, e)));
            if (gr.Length() < 1e-4f) gr = Vector3.UnitY; gr = Vector3.Normalize(gr);
            double tRef = rr.Pilot.KLog[Math.Min(wj, rr.Pilot.KLog.Count - 1)] / 1000.0; string bestN = null; double bd = 1e9;
            foreach (var n in cr.WpNames) { if (cr.Locked.TryGetValue(n, out var lk) && lk) continue; if (!rr.Bt.B.NameT.TryGetValue(n, out var t)) continue; double d = Math.Abs(t - tRef); if (d < bd) { bd = d; bestN = n; } }
            if (bestN == null || bd > 1.5) { Console.WriteLine($"  Anpassung: kein freier Wegpunkt nahe t={tRef:F2}"); return false; }
            float mv = MathF.Min(0.5f, (float)worst + 0.08f);
            if (!fit.Wp.TryGetValue(bestN, out var s)) s = fit.Wp[bestN] = new float[3];
            s[0] += gr.X * mv; s[1] += gr.Y * mv; s[2] += gr.Z * mv;
            Console.WriteLine($"  Anpassung: {(isCam ? "Linse" : "Props")} {(isCam ? wantCam : wantProp) * 100 - worst * 100:F1} cm bei t={wj / 1000.0 - rr.Bt.TSkip:F2} s -> Wegpunkt {bestN} um ({gr.X * mv:F2}, {gr.Y * mv:F2}, {gr.Z * mv:F2}) m");
            return true;
        }

        static bool Align(World w, Run2.Result rr, Result cr, Fit fit, JsonElement spec)
        {
            bool changed = false; int mi = 0;
            // Reihenfolge der Tricks = Reihenfolge der Handfenster
            int stepNo = -1; var trickSteps = new List<(int step, JsonElement st)>();
            foreach (var st in spec.GetProperty("steps").EnumerateArray()) { stepNo++; if (st.TryGetProperty("trick", out _)) trickSteps.Add((stepNo, st)); }
            for (int i = 0; i < trickSteps.Count && i < rr.Bt.Man.Count; i++)
            {
                var st = trickSteps[i].st; if (!st.TryGetProperty("center", out var c)) continue;
                var m = rr.Bt.Man[i]; if (m.TStart < 0) continue; int ks = (int)(m.TStart * 1000), ke = Math.Min(ks + (int)((m.T1 - m.T0) * 1000), rr.Sim.Log.Count - 1);
                var f = TrickLab.FitLoop(rr.Sim, ks, ke); float head = F(st, "heading", 0) * MathF.PI / 180f;
                var cw = new Vector3(rr.Sim.Log[ks].Pos.X + (float)f.Cx * MathF.Cos(head), rr.Sim.Log[ks].Pos.Y + (float)f.Cy, rr.Sim.Log[ks].Pos.Z + (float)f.Cx * MathF.Sin(head));
                float ex = (c[0].GetSingle() - cw.X) * MathF.Cos(head) + (c[1].GetSingle() - cw.Z) * MathF.Sin(head), ey = c[2].GetSingle() - cw.Y;
                Console.WriteLine($"  Kreis-Ausrichtung: R {f.R:F2} Streuung {f.Spread * 100:F1} %, Fehler laengs {ex * 100:F0} cm, hoch {ey * 100:F0} cm");
                if (Math.Abs(ex) > 0.03f || Math.Abs(ey) > 0.03f)
                {
                    if (!fit.Trick.TryGetValue(trickSteps[i].step, out var s)) s = fit.Trick[trickSteps[i].step] = new float[2];
                    s[0] -= ex * 0.9f; s[1] -= ey * 0.9f; changed = true;
                }
            }
            return changed;
        }

        public static string FitPath(string repo, string name) => Path.Combine(repo, "tools", "film", "whoop_line", "lines", name + ".fit.json");
        static void SaveFit(string path, Fit fit)
        {
            var sb = new StringBuilder("{\n  \"wp\": {");
            sb.Append(string.Join(",", fit.Wp.Select(kv => $"\n    \"{kv.Key}\": [{string.Join(", ", kv.Value.Select(x => x.ToString("F3", CultureInfo.InvariantCulture)))}]")));
            sb.Append("\n  },\n  \"trick\": {");
            sb.Append(string.Join(",", fit.Trick.Select(kv => $"\n    \"{kv.Key}\": [{string.Join(", ", kv.Value.Select(x => x.ToString("F3", CultureInfo.InvariantCulture)))}]")));
            sb.Append("\n  }\n}\n"); File.WriteAllText(path, sb.ToString());
        }
        static Fit LoadFit(string path)
        {
            var fit = new Fit(); if (!File.Exists(path)) return fit;
            using var d = JsonDocument.Parse(File.ReadAllText(path));
            foreach (var p in d.RootElement.GetProperty("wp").EnumerateObject()) fit.Wp[p.Name] = p.Value.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
            foreach (var p in d.RootElement.GetProperty("trick").EnumerateObject()) fit.Trick[int.Parse(p.Name)] = p.Value.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
            return fit;
        }

        public static World WorldFor(JsonElement spec, World p2, ref World p1)
        {
            string pg = spec.GetProperty("playground").GetString();
            if (pg == "P2") return p2; return p1 ??= new World(null, pg);
        }

        /// <summary>Komplett: Linie bauen, anpassen (Kollision, Kreis), schreiben, Bilder. `adapt=false` nutzt nur die gespeicherte Anpassung.</summary>
        public static int Build(string specPath, World p2, bool adapt, float wantProp = 0.10f, float wantCam = 0.22f)
        {
            string repo = World.FindRepo(); World p1 = null;
            using var doc = JsonDocument.Parse(File.ReadAllText(specPath)); var spec = doc.RootElement;
            string name = spec.GetProperty("name").GetString(); var w = WorldFor(spec, p2, ref p1);
            string fp = FitPath(repo, name); var fit = adapt ? new Fit() : LoadFit(fp); if (adapt && File.Exists(fp)) fit = LoadFit(fp);
            Result cr = null; Run2.Result rr = null;
            int iters = adapt ? 14 : 0;
            for (int it = 0; it <= iters; it++)
            {
                cr = Compose(w, p2, spec, fit); Run2.Quiet = true; Run2.Do(w, cr.Bt, false); Run2.Quiet = false; rr = Run2.Last;
                Console.WriteLine($"  Lauf {it}: Dauer {rr.Dur:F1} s, Absturz {rr.Crashed}, Props min {rr.Prop * 100:F1} cm, Linse min {rr.Cam * 100:F1} cm");
                if (!adapt) break;
                bool ch = false;
                if (!rr.Crashed) { ch |= Align(w, rr, cr, fit, spec); if (!ch) ch |= Repair(w, rr, cr, fit, wantProp, wantCam); }
                else Console.WriteLine("  Absturz: Linie anpassen noetig");
                if (!ch) break;
            }
            if (adapt) { Directory.CreateDirectory(Path.GetDirectoryName(fp)); SaveFit(fp, fit); }
            var res = Run2.Do(w, cr.Bt, true);
            ExportObstacles(w, Path.Combine(repo, "tools", "film", "whoop_line", "out", "hindernisse_" + spec.GetProperty("playground").GetString() + ".json"));
            Plot(repo, cr.Bt.Name, spec.GetProperty("playground").GetString());
            return res;
        }

        public static void ExportObstacles(World w, string path)
        {
            var sb = new StringBuilder("[\n"); bool first = true; var ci = CultureInfo.InvariantCulture;
            string N(float f) => f.ToString("F2", ci);
            foreach (var o in w.Obstacles)
            {
                string s = null;
                if (o is CapsuleObs c) s = $"{{\"t\":\"cap\",\"n\":\"{c.Name}\",\"a\":[{N(c.A.X)},{N(c.A.Z)},{N(c.A.Y)}],\"b\":[{N(c.B.X)},{N(c.B.Z)},{N(c.B.Y)}],\"r\":{N(c.Rad)}}}";
                else if (o is BoxObs bx)
                {
                    var q = Quaternion.Inverse(bx.Inv); var pts = new List<string>();
                    foreach (var (sx, sz) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) { var p = bx.Ctr + Vector3.Transform(new Vector3(sx * bx.Half.X, 0, sz * bx.Half.Z), q); pts.Add($"[{N(p.X)},{N(p.Z)}]"); }
                    // sicherer: Eckpunkte aller 8 Ecken auf die Ebene projizieren (konvexe Huelle genuegt als Ueberblick)
                    var all = new List<Vector3>(); foreach (var sx in new[] { -1f, 1f }) foreach (var sy in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) all.Add(bx.Ctr + Vector3.Transform(new Vector3(sx * bx.Half.X, sy * bx.Half.Y, sz * bx.Half.Z), q));
                    s = $"{{\"t\":\"box\",\"n\":\"{bx.Name}\",\"p\":[{string.Join(",", all.Select(p => $"[{N(p.X)},{N(p.Z)}]"))}],\"top\":{N(all.Max(p => p.Y))}}}";
                }
                else if (o is CylObs cy) s = $"{{\"t\":\"cyl\",\"n\":\"{cy.Name}\",\"c\":[{N(cy.C.X)},{N(cy.C.Z)}],\"r\":{N(cy.R0)},\"top\":{N(cy.Y1)}}}";
                else if (o is EllipsoidObs el) s = $"{{\"t\":\"ell\",\"n\":\"{el.Name}\",\"c\":[{N(el.Ctr.X)},{N(el.Ctr.Z)}],\"r\":[{N(el.Rad.X)},{N(el.Rad.Z)}],\"y\":{N(el.Ctr.Y - el.Rad.Y)}}}";
                if (s == null) continue; if (!first) sb.Append(",\n"); sb.Append("  " + s); first = false;
            }
            sb.Append("\n]\n"); File.WriteAllText(path, sb.ToString());
        }

        static void Plot(string repo, string name, string pg)
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("python3", $"\"{Path.Combine(repo, "tools", "film", "whoop_line", "plot_line.py")}\" {name} {pg}") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                using var p = System.Diagnostics.Process.Start(psi); string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); Console.WriteLine(o.Trim());
            }
            catch (Exception e) { Console.WriteLine("Bilder nicht erzeugt: " + e.Message); }
        }
    }
}
