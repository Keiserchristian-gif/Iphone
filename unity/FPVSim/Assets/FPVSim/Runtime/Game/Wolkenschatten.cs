using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace FPVSim.Game
{
    /// <summary>
    /// Cloud shadows: a soft, tiling pattern as the sun's light cookie that drifts slowly over city and country. It
    /// only dims the direct sunlight (never below <see cref="Darkest"/>), the light from the sky stays. Added to the
    /// sun at runtime by <see cref="Look"/>.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class Wolkenschatten : MonoBehaviour
    {
        public float size = 1700f;                          // metres one repeat of the pattern covers
        public Vector2 wind = new Vector2(5.2f, 2.1f);      // metres per second
        const float Darkest = 0.3f;
        const float Coverage = 0.36f;                       // share of the ground under a cloud

        UniversalAdditionalLightData data;
        static Texture2D cookie;

        void OnEnable()
        {
            var sun = GetComponent<Light>();
            // -wolkentest: small, pitch-black clouds, to see at a glance whether the cookie reaches the shaders
            bool test = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-wolkentest") >= 0;
            if (test) size = 500f;
            if (cookie == null) cookie = Pattern(256, 4711, test ? 0f : Darkest);
            sun.cookie = cookie;
            data = sun.GetUniversalAdditionalLightData();
            data.lightCookieSize = new Vector2(size, size);
            Debug.Log($"FPV Sim: Wolkenschatten an ({cookie.width} px, {cookie.graphicsFormat}, {size:F0} m)");
        }

        void OnDisable()
        {
            var sun = GetComponent<Light>();
            if (sun != null) sun.cookie = null;
        }

        void Update()
        {
            using var _g = GcProbe.Measure("Wolkenschatten.Update");
            if (data == null) return;
            // the offset is in metres (URP scales it with the cookie's size)
            var o = wind * Time.time;
            data.lightCookieOffset = new Vector2(Mathf.Repeat(o.x, size), Mathf.Repeat(o.y, size));
        }

        /// <summary>Tiling cloud pattern: 1 = full sun, <see cref="Darkest"/> under the middle of a cloud.</summary>
        static Texture2D Pattern(int n, int seed, float darkest)
        {
            var h = new float[n * n];
            float min = float.MaxValue, max = float.MinValue;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f, amp = 1f; int cells = 3;
                    for (int o = 0; o < 5; o++, cells *= 2, amp *= 0.5f)
                        v += amp * Noise(x * cells / (float)n, y * cells / (float)n, cells, seed + o * 31);
                    h[y * n + x] = v;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
            // threshold so that about Coverage of the area is cloud
            var sorted = (float[])h.Clone();
            System.Array.Sort(sorted);
            float edge = sorted[(int)((1f - Coverage) * (sorted.Length - 1))];
            float soft = (max - min) * 0.16f;
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float c = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edge - soft * 0.4f, edge + soft, h[i]));
                byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(1f, darkest, c) * 255f);
                px[i] = new Color32(b, b, b, 255);
            }
            // a single-channel format: URP then reads the red channel as the light's strength
            var tex = new Texture2D(n, n, TextureFormat.R8, true, true)
            {
                name = "Wolkenschatten", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear,
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // value noise that repeats after `period` cells
        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0, y0, period, seed), b = Hash(x0 + 1, y0, period, seed);
            float c = Hash(x0, y0 + 1, period, seed), d = Hash(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
        }
    }
}
