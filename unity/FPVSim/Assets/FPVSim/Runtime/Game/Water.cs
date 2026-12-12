using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Rhine and Moselle: gives the water plane (shader FPVSim/Wasser) its ripples, a generated tiling map of wave
    /// slopes the shader layers at four sizes. Set up at runtime, no re-import needed.
    /// </summary>
    public class Water : MonoBehaviour
    {
        public static void Setup()
        {
            // test switch -dbgMirrorOld 1: the night reflection's former march (30 steps), to compare cost and look
            Shader.SetGlobalFloat("_WaterMirrorOld", Quality.DebugArg("-dbgMirrorOld") > 0 ? 1f : 0f);
            var go = GameObject.Find("Rhein und Mosel");
            if (go == null || go.GetComponent<Water>() != null) return;
            go.AddComponent<Water>();
        }

        void Start()
        {
            var r = GetComponent<Renderer>();
            if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty("_WaveMap")) return;
            var mat = new Material(r.sharedMaterial) { name = "Wasser (Laufzeit)" };
            mat.SetTexture("_WaveMap", SlopeMap(256, 20240611));
            r.sharedMaterial = mat;
        }

        /// <summary>
        /// Tiling map of wave slopes (red = along x, green = along z, scaled so their root mean square is 1) from a
        /// sum of integer-frequency waves, so it repeats seamlessly.
        /// </summary>
        static Texture2D SlopeMap(int n, int seed)
        {
            var rnd = new System.Random(seed);
            const int Waves = 22;
            var kx = new int[Waves]; var kz = new int[Waves]; var amp = new float[Waves]; var ph = new float[Waves];
            for (int w = 0; w < Waves; w++)
            {
                int f = 1 + rnd.Next(2 + w);   // more short waves than long ones
                double a = rnd.NextDouble() * System.Math.PI * 2;
                kx[w] = (int)System.Math.Round(System.Math.Cos(a) * f);
                kz[w] = (int)System.Math.Round(System.Math.Sin(a) * f);
                if (kx[w] == 0 && kz[w] == 0) kx[w] = 1;
                amp[w] = 1f / (1f + 0.6f * f);
                ph[w] = (float)(rnd.NextDouble() * System.Math.PI * 2);
            }
            var h = new float[n, n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f;
                    for (int w = 0; w < Waves; w++)
                        v += amp[w] * Mathf.Sin(2f * Mathf.PI * (kx[w] * x + kz[w] * y) / n + ph[w]);
                    h[y, x] = v;
                }
            var px = new Color[n * n];
            double sum = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = h[y, (x + 1) % n] - h[y, (x - 1 + n) % n];
                    float dz = h[(y + 1) % n, x] - h[(y - 1 + n) % n, x];
                    px[y * n + x] = new Color(dx, dz, 0f, 1f);
                    sum += dx * dx + dz * dz;
                }
            float norm = 1f / Mathf.Sqrt((float)(sum / (n * n)) + 1e-12f);
            for (int i = 0; i < px.Length; i++) { px[i].r *= norm; px[i].g *= norm; }
            var tex = new Texture2D(n, n, TextureFormat.RGHalf, true, true)
            {
                name = "Wellen", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
            };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
