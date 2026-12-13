using UnityEngine;

namespace FPVSim.Game
{
    public enum VideoMode { HD, Analog }

    /// <summary>
    /// What the goggles show on top of the camera image: a clean digital feed or analog video with
    /// noise, and signal breakup that grows with distance from the pilot and with walls/terrain in between.
    /// Drawn as a screen overlay below the OSD; no render pipeline changes needed.
    /// </summary>
    public class VideoFeed : MonoBehaviour
    {
        public QuadController quad;
        public CameraRig rig;
        public Vector3 pilotPosition;
        public VideoMode mode = VideoMode.HD;
        public bool signalLoss = true;   // off: picture stays clean everywhere (analog keeps its grain)

        // link budget, very simplified: free-space loss plus a fixed loss per obstacle
        const float CleanDistance = 120f;    // m in the open before the analog picture gets noisy
        const float BreakupSpanDb = 24f;     // dB from first noise to full breakup
        const float WallDb = 11f;            // per building hit
        const float TerrainDb = 22f;         // per terrain hit (hills, river banks)
        const float HdSpanFactor = 1.6f;     // digital keeps a clean picture longer, then drops out hard

        public float Quality { get; private set; } = 1f;   // 1 clean .. 0 no signal
        float targetLoss, smoothLoss, nextProbe, crashStatic, lastImpact;
        Texture2D[] noise;
        Texture2D scan, block;
        readonly RaycastHit[] hits = new RaycastHit[32];

        void Awake()
        {
            mode = (VideoMode)Mathf.Clamp(PlayerPrefs.GetInt("fpvsim.video", 0), 0, 1);
            signalLoss = PlayerPrefs.GetInt("fpvsim.signalloss", 1) == 1;
            noise = new Texture2D[4];
            var rnd = new System.Random(7);
            for (int k = 0; k < noise.Length; k++)
            {
                var t = new Texture2D(320, 180, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
                var px = new Color32[320 * 180];
                for (int i = 0; i < px.Length; i++)
                {
                    byte v = (byte)rnd.Next(0, 256);
                    px[i] = new Color32(v, v, v, 255);
                }
                t.SetPixels32(px); t.Apply(false, true);
                noise[k] = t;
            }
            scan = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            scan.SetPixels32(new[] { new Color32(0, 0, 0, 70), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 30) });
            scan.Apply(false, true);
            block = Texture2D.whiteTexture;
        }

        public void SetSignalLoss(bool on)
        {
            signalLoss = on;
            PlayerPrefs.SetInt("fpvsim.signalloss", on ? 1 : 0);
        }

        public void SetMode(VideoMode m)
        {
            mode = m;
            PlayerPrefs.SetInt("fpvsim.video", (int)m);
        }

        void Update()
        {
            using var _g = GcProbe.Measure("VideoFeed.Update");
            if (quad == null) return;
            if (quad.LastImpact > 0f && quad.LastImpact != lastImpact)
            {
                lastImpact = quad.LastImpact;
                crashStatic = Mathf.Clamp(lastImpact / 8f, 0.15f, 0.6f);   // seconds of static after a hit
            }
            crashStatic = Mathf.Max(0f, crashStatic - Time.unscaledDeltaTime);

            if (Time.unscaledTime >= nextProbe)
            {
                nextProbe = Time.unscaledTime + 0.1f;
                targetLoss = signalLoss ? LinkLoss() : 0f;
            }
            smoothLoss = Mathf.Lerp(smoothLoss, targetLoss, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            float span = BreakupSpanDb * (mode == VideoMode.HD ? HdSpanFactor : 1f);
            Quality = 1f - Mathf.Clamp01(smoothLoss / span);
        }

        /// <summary>dB above the clean-picture limit (0 = perfect).</summary>
        float LinkLoss()
        {
            Vector3 a = pilotPosition, b = quad.transform.position;
            float d = Vector3.Distance(a, b);
            float loss = 20f * Mathf.Log10(Mathf.Max(d, 1f) / CleanDistance);
            Vector3 dir = b - a;
            if (d > 0.5f)
            {
                int n = Physics.RaycastNonAlloc(a, dir / d, hits, d - 0.3f, ~(1 << 2), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                    loss += hits[i].collider is TerrainCollider ? TerrainDb : WallDb;
                // the ray also hits the back faces only when entering, so a thick building counts once: good enough
            }
            return Mathf.Max(0f, loss);
        }

        void OnGUI()
        {
            using var _g = GcProbe.Measure("VideoFeed.OnGUI");
            if (quad == null || rig == null || rig.mode != CamMode.Fpv || Time.timeScale == 0f) return;
            if (Event.current.type != EventType.Repaint) return;
            GUI.depth = 10;   // behind the OSD
            float W = Screen.width, H = Screen.height;
            float bad = 1f - Quality;
            var c0 = GUI.color;

            if (mode == VideoMode.Analog)
            {
                // always a bit of grain and scanlines, more with a weak signal or right after a crash
                float amount = 0.05f + 0.75f * bad * bad + crashStatic * 1.2f;
                var tex = noise[Random.Range(0, noise.Length)];
                var uv = new Rect(Random.value, Random.value, W / 640f, H / 360f);
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(amount));
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, W, H), tex, uv);
                // horizontal tearing bands
                int bands = Mathf.FloorToInt(bad * 6f + crashStatic * 10f);
                for (int i = 0; i < bands; i++)
                {
                    float y = Random.value * H, h = H * Random.Range(0.01f, 0.06f);
                    GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.25f + bad * 0.6f));
                    GUI.DrawTextureWithTexCoords(new Rect(0, y, W, h), noise[0], new Rect(Random.value, Random.value, W / 160f, h / 90f));
                }
                if (bad > 0.92f || crashStatic > 0.3f)
                {
                    GUI.color = new Color(0.55f, 0.55f, 0.55f, 0.85f);
                    GUI.DrawTextureWithTexCoords(new Rect(0, 0, W, H), tex, new Rect(Random.value, Random.value, W / 480f, H / 270f));
                }
                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, W, H), scan, new Rect(0, 0, 1, H / 4f));
            }
            else
            {
                // digital: clean until close to the edge, then blocky dropouts, then nothing
                if (bad > 0.55f || crashStatic > 0.4f)
                {
                    float p = Mathf.InverseLerp(0.55f, 0.97f, bad);
                    int blocks = Mathf.FloorToInt(p * p * 40f);
                    float bs = H / 12f;
                    for (int i = 0; i < blocks; i++)
                    {
                        float g = Random.Range(0.15f, 0.45f);
                        GUI.color = new Color(g, g * 1.05f, g, 0.9f);
                        GUI.DrawTexture(new Rect(Mathf.Floor(Random.value * W / bs) * bs, Mathf.Floor(Random.value * H / bs) * bs, bs * Random.Range(1, 4), bs), block);
                    }
                    if (bad > 0.97f)
                    {
                        GUI.color = Color.black;
                        GUI.DrawTexture(new Rect(0, 0, W, H), block);
                    }
                }
            }
            GUI.color = c0;
        }
    }
}
