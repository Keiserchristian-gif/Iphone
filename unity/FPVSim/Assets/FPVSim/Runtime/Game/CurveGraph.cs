using System;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// A small line graph in a texture for IMGUI (rate and throttle curves in the workshop). The texture is only
    /// redrawn when the key of the shown values changes, so drawing it every frame costs nothing.
    /// </summary>
    public sealed class CurveGraph
    {
        readonly int w, h;
        readonly Color32[] px;
        Texture2D tex;
        int key;
        bool drawn;

        static readonly Color32 Background = new Color32(22, 24, 28, 255);
        static readonly Color32 Grid = new Color32(52, 56, 64, 255);
        static readonly Color32 Border = new Color32(96, 102, 112, 255);

        public CurveGraph(int width, int height)
        {
            w = width; h = height;
            px = new Color32[w * h];
        }

        public Texture2D Texture
        {
            get
            {
                if (tex == null)
                {
                    tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.hideFlags = HideFlags.HideAndDontSave;
                    drawn = false;
                }
                return tex;
            }
        }

        /// <summary>True when the graph has to be drawn again for these values. Then call Clear, Plot..., Upload.</summary>
        public bool NeedsRedraw(int valuesKey)
        {
            var t = Texture; // a lost texture counts as not drawn
            if (drawn && t != null && valuesKey == key) return false;
            key = valuesKey;
            return true;
        }

        /// <summary>Background with a grid of the given number of cells.</summary>
        public void Clear(int cellsX, int cellsY)
        {
            for (int i = 0; i < px.Length; i++) px[i] = Background;
            for (int c = 1; c < cellsX; c++) { int x = c * (w - 1) / cellsX; for (int y = 0; y < h; y++) px[y * w + x] = Grid; }
            for (int c = 1; c < cellsY; c++) { int y = c * (h - 1) / cellsY; for (int x = 0; x < w; x++) px[y * w + x] = Grid; }
            for (int x = 0; x < w; x++) { px[x] = Border; px[(h - 1) * w + x] = Border; }
            for (int y = 0; y < h; y++) { px[y * w] = Border; px[y * w + w - 1] = Border; }
        }

        /// <summary>Draws y = f(x) for x and y in 0..1 (0,0 is bottom left).</summary>
        public void Plot(Func<float, float> f, Color32 color, int thickness)
        {
            int prev = -1;
            for (int x = 0; x < w; x++)
            {
                float v = Mathf.Clamp01(f(x / (float)(w - 1)));
                int y = Mathf.RoundToInt(v * (h - 1));
                int from = prev < 0 ? y : Mathf.Min(prev, y), to = prev < 0 ? y : Mathf.Max(prev, y);
                for (int yy = from; yy <= to; yy++) Dot(x, yy, color, thickness);
                prev = y;
            }
        }

        /// <summary>A square marker at a point (x and y in 0..1).</summary>
        public void Marker(float x, float y, Color32 color, int size)
        {
            Dot(Mathf.RoundToInt(Mathf.Clamp01(x) * (w - 1)), Mathf.RoundToInt(Mathf.Clamp01(y) * (h - 1)), color, size);
        }

        void Dot(int cx, int cy, Color32 color, int size)
        {
            int lo = -(size / 2), hi = lo + size - 1;
            for (int dy = lo; dy <= hi; dy++)
            {
                int y = cy + dy;
                if (y < 0 || y >= h) continue;
                for (int dx = lo; dx <= hi; dx++)
                {
                    int x = cx + dx;
                    if (x >= 0 && x < w) px[y * w + x] = color;
                }
            }
        }

        public void Upload()
        {
            var t = Texture;
            t.SetPixels32(px);
            t.Apply(false);
            drawn = true;
        }

        public void Dispose()
        {
            if (tex != null) UnityEngine.Object.Destroy(tex);
            tex = null;
            drawn = false;
        }
    }
}
