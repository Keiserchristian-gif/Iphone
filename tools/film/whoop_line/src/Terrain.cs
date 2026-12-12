using System;
using System.IO;
using System.Text.Json;

namespace WhoopLine
{
    /// <summary>Gelaendehoehe aus data/citydata/terrain.raw (16 Bit, 1 m Raster, wie CityImporter), Unity-Hoehe in Metern.</summary>
    public sealed class Terrain
    {
        readonly int n; readonly float x0, z0, hmin, hmax; readonly byte[] raw;

        public Terrain(string dir)
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "terrain.json")));
            var r = doc.RootElement;
            n = r.GetProperty("resolution").GetInt32();
            x0 = (float)r.GetProperty("x0").GetDouble(); z0 = (float)r.GetProperty("z0").GetDouble();
            hmin = (float)r.GetProperty("hmin").GetDouble(); hmax = (float)r.GetProperty("hmax").GetDouble();
            raw = File.ReadAllBytes(Path.Combine(dir, "terrain.raw"));
        }

        float V(int r, int c) { int k = (r * n + c) * 2; return (raw[k] | (raw[k + 1] << 8)) / 65535f * (hmax - hmin) + hmin; }

        public float Height(float x, float z)
        {
            float c = x - x0, rr = z - z0;
            int c0 = Math.Clamp((int)Math.Floor(c), 0, n - 2), r0 = Math.Clamp((int)Math.Floor(rr), 0, n - 2);
            float tc = Math.Clamp(c - c0, 0f, 1f), tr = Math.Clamp(rr - r0, 0f, 1f);
            float a = V(r0, c0) * (1 - tc) + V(r0, c0 + 1) * tc;
            float b = V(r0 + 1, c0) * (1 - tc) + V(r0 + 1, c0 + 1) * tc;
            return a * (1 - tr) + b * tr;
        }
    }
}
