using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Incised lettering for the Kaiser-Wilhelm-Denkmal (photos deutsches_eck_00, _04, dk_09): a small stroke alphabet of
    /// our own (capitals, polylines on a unit height), cut as V-grooves into a depth map and turned into an albedo with
    /// alpha (only the grooves are drawn, darker than the stone) and a normal map. The letters are laid on a quad just in
    /// front of the stone; alpha clipping leaves the stone itself where nothing is cut.
    ///   - the hall's frieze: NIMMER WIRD DAS REICH ZERSTÖRET / WENN IHR EINIG SEID UND TREU, two lines of plain capitals
    ///   - the bastion's band: WILHELM DEM GROSSEN in tall letters drawn as outlines (two incised lines round each stroke)
    /// </summary>
    public static class Inschrift
    {
        static Dictionary<char, (float w, List<Vector2[]> s)> glyphs;

        static Vector2[] P(params float[] xy)
        {
            var r = new Vector2[xy.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
            return r;
        }

        static Vector2[] Arc(float cx, float cy, float rx, float ry, float a0, float a1, int n = 14)
        {
            var r = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, (float)i / n) * Mathf.Deg2Rad;
                r[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
            }
            return r;
        }

        static Vector2[] Join(params Vector2[][] parts)
        {
            var r = new List<Vector2>();
            foreach (var p in parts) r.AddRange(p);
            return r.ToArray();
        }

        static void Glyphs()
        {
            if (glyphs != null) return;
            glyphs = new Dictionary<char, (float, List<Vector2[]>)>();
            void G(char c, float w, params Vector2[][] s) => glyphs[c] = (w, new List<Vector2[]>(s));
            G('A', 0.72f, P(0f, 0f, 0.36f, 1f, 0.72f, 0f), P(0.13f, 0.36f, 0.59f, 0.36f));
            G('C', 0.66f, Arc(0.36f, 0.5f, 0.36f, 0.5f, 48f, 312f, 20));
            G('D', 0.66f, Join(P(0f, 0f, 0f, 1f, 0.26f, 1f), Arc(0.26f, 0.5f, 0.4f, 0.5f, 90f, -90f, 16), P(0f, 0f)));
            G('E', 0.54f, P(0.54f, 1f, 0f, 1f, 0f, 0f, 0.54f, 0f), P(0f, 0.52f, 0.42f, 0.52f));
            G('G', 0.70f, Join(Arc(0.36f, 0.5f, 0.36f, 0.5f, 48f, 330f, 20), P(0.70f, 0.42f)), P(0.42f, 0.42f, 0.70f, 0.42f));
            G('H', 0.66f, P(0f, 0f, 0f, 1f), P(0.66f, 0f, 0.66f, 1f), P(0f, 0.52f, 0.66f, 0.52f));
            G('I', 0f, P(0f, 0f, 0f, 1f));
            G('L', 0.52f, P(0f, 1f, 0f, 0f, 0.52f, 0f));
            G('M', 0.84f, P(0f, 0f, 0f, 1f, 0.42f, 0.28f, 0.84f, 1f, 0.84f, 0f));
            G('N', 0.68f, P(0f, 0f, 0f, 1f, 0.68f, 0f, 0.68f, 1f));
            G('O', 0.78f, Arc(0.39f, 0.5f, 0.39f, 0.5f, 0f, 360f, 28));
            G('R', 0.62f, Join(P(0f, 0f, 0f, 1f, 0.34f, 1f), Arc(0.34f, 0.755f, 0.26f, 0.245f, 90f, -90f, 10), P(0f, 0.51f)), P(0.30f, 0.51f, 0.64f, 0f));
            G('S', 0.60f, Join(Arc(0.30f, 0.75f, 0.28f, 0.25f, 30f, 270f, 14), Arc(0.30f, 0.25f, 0.30f, 0.25f, 90f, -150f, 14)));
            G('T', 0.66f, P(0f, 1f, 0.66f, 1f), P(0.33f, 1f, 0.33f, 0f));
            G('U', 0.64f, Join(P(0f, 1f, 0f, 0.32f), Arc(0.32f, 0.32f, 0.32f, 0.32f, 180f, 360f, 14), P(0.64f, 1f)));
            G('W', 0.96f, P(0f, 1f, 0.24f, 0f, 0.48f, 0.78f, 0.72f, 0f, 0.96f, 1f));
            G('Z', 0.62f, P(0.02f, 1f, 0.62f, 1f, 0f, 0f, 0.62f, 0f));
            G('Ö', 0.78f, Arc(0.39f, 0.43f, 0.39f, 0.43f, 0f, 360f, 28), P(0.26f, 0.98f, 0.26f, 1.0f), P(0.52f, 0.98f, 0.52f, 1.0f));
            G(' ', 0.40f);
        }

        /// <summary>The width of a line in letter heights.</summary>
        static float Width(string line, float track)
        {
            Glyphs();
            float w = 0f;
            foreach (char c in line) if (glyphs.TryGetValue(c, out var g)) w += g.w + track;
            return w - track;
        }

        /// <summary>
        /// The depth of the cut (0..1) over a W x H map: every line centred at its baseline row, letters
        /// <paramref name="hpx"/> pixels high, grooves <paramref name="half"/> pixels half wide (a V-cut). With
        /// <paramref name="outline"/> the stroke is a band <paramref name="outline"/> pixels half wide and only its two
        /// edges are cut.
        /// </summary>
        static float[] Depth(int W, int H, string[] lines, float[] baseRows, float hpx, float track, float half, float outline)
        {
            Glyphs();
            // the distance to the nearest stroke first (so that crossing strokes of an outline letter make one outline)
            var dist = new float[W * H];
            for (int i = 0; i < dist.Length; i++) dist[i] = 1e6f;
            float reach = half + outline + 2f;
            for (int li = 0; li < lines.Length; li++)
            {
                float lw = Width(lines[li], track) * hpx;
                float x = (W - lw) * 0.5f, y0 = baseRows[li];
                foreach (char c in lines[li])
                {
                    if (!glyphs.TryGetValue(c, out var g)) continue;
                    foreach (var stroke in g.s)
                    {
                        if (stroke.Length == 1) { Near(dist, W, H, Px(stroke[0]), Px(stroke[0]), reach, -half * 0.3f); continue; }
                        for (int k = 0; k + 1 < stroke.Length; k++) Near(dist, W, H, Px(stroke[k]), Px(stroke[k + 1]), reach, 0f);
                    }
                    x += (g.w + track) * hpx;
                    Vector2 Px(Vector2 q) => new Vector2(x + q.x * hpx, y0 - q.y * hpx);
                }
            }
            // a V-cut along the strokes, or along both edges of a band round them (outline letters)
            var d = new float[W * H];
            for (int i = 0; i < d.Length; i++)
            {
                float e = outline > 0f ? Mathf.Abs(dist[i] - outline) : dist[i];
                d[i] = Mathf.Clamp01(1f - e / half);
            }
            return d;
        }

        static void Near(float[] dist, int W, int H, Vector2 a, Vector2 b, float reach, float bias)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - reach)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + reach));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - reach)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + reach));
            var ab = b - a; float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                    float dd = (p - (a + ab * t)).magnitude + bias;
                    int i = y * W + x;
                    if (dd < dist[i]) dist[i] = dd;
                }
        }

        /// <summary>Albedo (dark grooves, alpha where cut) and a normal map (linear) from a depth map.</summary>
        static void Maps(float[] d, int W, int H, Color groove, float strength, out Texture2D albedo, out Texture2D normal, string name)
        {
            albedo = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = name + "_Farbe", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            normal = new Texture2D(W, H, TextureFormat.RGBA32, true, true) { name = name + "_Normal", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8 };
            var ca = new Color32[W * H]; var cn = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // the depth map's rows run down like an image, the texture's rows up
                    int i = (H - 1 - y) * W + x;
                    float l = d[y * W + Mathf.Max(0, x - 1)], r = d[y * W + Mathf.Min(W - 1, x + 1)];
                    float above = d[Mathf.Max(0, y - 1) * W + x], below = d[Mathf.Min(H - 1, y + 1) * W + x];
                    // the surface goes down where the depth rises: the normal leans towards the deeper side's far wall
                    var nrm = new Vector3((r - l) * strength, (above - below) * strength, 1f).normalized;
                    cn[i] = new Color32((byte)((nrm.x * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.z * 0.5f + 0.5f) * 255f), 255);
                    float dep = d[y * W + x];
                    // deeper is darker (dirt and shade in the cut); the alpha covers the groove with a little margin
                    var c = Color.Lerp(groove * 1.25f, groove * 0.6f, dep);
                    ca[i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f),
                                        (byte)(Mathf.Clamp01(dep * 3f) * 255f));
                }
            albedo.SetPixels32(ca); albedo.Apply(true, false);
            normal.SetPixels32(cn); normal.Apply(true, false);
        }

        static Material MakeMaterial(string gen, string name, Texture2D albedo, Texture2D normal)
        {
            AssetDatabase.CreateAsset(albedo, $"{gen}/{name}_Farbe.asset");
            AssetDatabase.CreateAsset(normal, $"{gen}/{name}_Normal.asset");
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetFloat("_Smoothness", 0.08f);
            AssetDatabase.CreateAsset(m, $"{gen}/{name}.mat");
            return m;
        }

        /// <summary>The frieze's two lines, 2048 x 288 for a field of 7.4 x 1.04 m.</summary>
        public static Material Frieze(string gen)
        {
            const int W = 2048, H = 288;
            var lines = new[] { "NIMMER WIRD DAS REICH ZERSTÖRET", "WENN IHR EINIG SEID UND TREU" };
            float hpx = 72f, track = 0.34f;
            // as wide as the field allows
            float wmax = Mathf.Max(Width(lines[0], track), Width(lines[1], track));
            hpx = Mathf.Min(hpx, (W - 40f) / wmax);
            var d = Depth(W, H, lines, new[] { H * 0.5f - 22f, H * 0.5f + 22f + hpx }, hpx, track, hpx * 0.075f, 0f);
            Maps(d, W, H, new Color(0.20f, 0.19f, 0.18f), 2.2f, out var a, out var n, "Inschrift_Reich");
            return MakeMaterial(gen, "Inschrift_Reich", a, n);
        }

        /// <summary>The bastion's band, 4096 x 256 for 19.6 x 1.22 m: tall outline letters.</summary>
        public static Material Band(string gen)
        {
            const int W = 4096, H = 256;
            var lines = new[] { "WILHELM DEM GROSSEN" };
            float track = 0.30f, hpx = 188f;
            hpx = Mathf.Min(hpx, (W - 60f) / Width(lines[0], track));
            var d = Depth(W, H, lines, new[] { (H + hpx) * 0.5f }, hpx, track, hpx * 0.022f, hpx * 0.07f);
            Maps(d, W, H, new Color(0.17f, 0.16f, 0.15f), 2.6f, out var a, out var n, "Inschrift_Wilhelm");
            return MakeMaterial(gen, "Inschrift_Wilhelm", a, n);
        }

        /// <summary>The width of a line of the band in letter heights (for the test).</summary>
        public static float LineWidth(string line) => Width(line, 0.3f);
    }
}
