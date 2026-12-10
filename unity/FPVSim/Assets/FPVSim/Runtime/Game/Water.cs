using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// Rhine and Moselle: the flat water plane gets two layers of small ripples (a generated tiling normal map, once
    /// as the main and once as the detail normal map) that drift slowly downstream in different directions, so the
    /// sky reflection breaks up like on real river water. Set up at runtime, no re-import needed.
    /// </summary>
    public class Water : MonoBehaviour
    {
        const float RippleMetres = 9f;     // one repeat of the main ripple texture
        const float DetailMetres = 3.2f;

        Material mat;
        Vector2 scale;

        public static void Setup()
        {
            var go = GameObject.Find("Rhein und Mosel");
            if (go == null || go.GetComponent<Water>() != null) return;
            go.AddComponent<Water>();
        }

        void Start()
        {
            var r = GetComponent<Renderer>();
            if (r == null) return;
            mat = new Material(r.sharedMaterial) { name = "Wasser (Laufzeit)" };
            var normal = RippleNormalMap(256, 20240611);
            var detail = RippleNormalMap(128, 77);
            // the plane is 10 units across, scaled up: tile the ripples by real metres
            float size = 10f * transform.lossyScale.x;
            scale = new Vector2(size / RippleMetres, size / RippleMetres);
            mat.SetColor("_BaseColor", new Color(0.12f, 0.19f, 0.2f));
            mat.SetFloat("_Smoothness", 0.9f);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.45f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTextureScale("_BaseMap", scale);
            var grey = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            grey.SetPixel(0, 0, new Color(0.5f, 0.5f, 0.5f, 1f)); grey.Apply();
            mat.SetTexture("_DetailAlbedoMap", grey);
            mat.SetTexture("_DetailNormalMap", detail);
            mat.SetFloat("_DetailNormalMapScale", 0.35f);
            mat.SetTextureScale("_DetailAlbedoMap", new Vector2(size / DetailMetres, size / DetailMetres));
            mat.EnableKeyword("_DETAIL_MULX2");
            r.sharedMaterial = mat;
        }

        void Update()
        {
            if (mat == null) return;
            float t = Time.time;
            // offsets in texture repeats: about 0.4 m/s and 0.25 m/s in different directions
            mat.SetTextureOffset("_BaseMap", new Vector2(t * 0.4f / RippleMetres, t * 0.12f / RippleMetres));
            mat.SetTextureOffset("_DetailAlbedoMap", new Vector2(-t * 0.1f / DetailMetres, t * 0.25f / DetailMetres));
        }

        /// <summary>Tiling ripple normal map from a sum of integer-frequency waves (so it repeats seamlessly).</summary>
        static Texture2D RippleNormalMap(int n, int seed)
        {
            var rnd = new System.Random(seed);
            const int Waves = 14;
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
            var px = new Color32[n * n];
            const float Strength = 2.2f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (h[y, (x + 1) % n] - h[y, (x - 1 + n) % n]) * Strength;
                    float dz = (h[(y + 1) % n, x] - h[(y - 1 + n) % n, x]) * Strength;
                    var nrm = new Vector3(-dx, 1f, -dz).normalized;
                    // URP unpacks normal maps from the A and G channels on desktop (DXT5nm layout), R must be 1
                    px[y * n + x] = new Color32(255, (byte)((nrm.z * 0.5f + 0.5f) * 255f), (byte)((nrm.y * 0.5f + 0.5f) * 255f), (byte)((nrm.x * 0.5f + 0.5f) * 255f));
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }
    }
}
