using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace FPVSim.Core
{
    /// <summary>
    /// The Festung Ehrenbreitstein and its rock as written by tools/festung/generator.py into data/citydata/festung/:
    ///   festung.bytes   meshes (tools/festung/fmesh.py): per part a name, a bounding box, positions as 16-bit fractions
    ///                   of the box, normals as 16-bit signed, uv as floats and a triangle list per material
    ///   festung.json    materials, groups (levels of detail, collider, screen heights), replaced LoD2 buildings
    ///   terrain_cut.bin terrain samples lowered under the buildings and the rock (only ever lowered)
    ///   maske.bin       building footprints at 0.5 m: no trees there
    /// Pure C#: read by the importer (Editor/FestungImport.cs) and by the tests in unity/CoreTests.
    /// </summary>
    public sealed class FestungData
    {
        public sealed class Part
        {
            public string Name;
            public int VertexCount;
            public float[] Min = new float[3], Size = new float[3];
            public ushort[] Pos;      // 3 per vertex
            public short[] Nrm;       // 3 per vertex
            public float[] Uv;        // 2 per vertex
            public int[] Materials;   // material number per submesh
            public int[][] Indices;   // triangle list per submesh

            public void Position(int i, out float x, out float y, out float z)
            {
                x = Min[0] + Pos[3 * i] / 65535f * Size[0];
                y = Min[1] + Pos[3 * i + 1] / 65535f * Size[1];
                z = Min[2] + Pos[3 * i + 2] / 65535f * Size[2];
            }

            public void Normal(int i, out float x, out float y, out float z)
            {
                x = Nrm[3 * i] / 32767f; y = Nrm[3 * i + 1] / 32767f; z = Nrm[3 * i + 2] / 32767f;
                float l = (float)Math.Sqrt(x * x + y * y + z * z);
                if (l > 1e-6f) { x /= l; y /= l; z /= l; } else { x = 0f; y = 1f; z = 0f; }
            }

            public int TriangleCount
            {
                get { int n = 0; foreach (var a in Indices) n += a.Length / 3; return n; }
            }
        }

        public sealed class Material
        {
            public string Name, Shader, Tex, Tex2, Worn, Soil;
            public float[] Size = { 1f, 1f };
            public float Size2 = 4f, WornSize = 2f, WornAmount, SoilSize = 2.5f;
            public float[] Tint = { 1f, 1f, 1f };
            public float[] Color;     // plain colour (no scan)
            public float Smooth = 0.2f, Macro, Bump = 1f, Mean = 1f, WornMean, Mean2, Metal;
            public bool Mix;
        }

        public sealed class Group
        {
            public string Name, Collider;
            public string[] Lods;
            public float[] Screen;    // relative screen height below which each level is left (LODGroup)
            public int[] Tris;
        }

        public readonly List<Part> Parts = new List<Part>();
        public readonly List<Material> Materials = new List<Material>();
        public readonly List<Group> Groups = new List<Group>();
        public readonly List<int> ReplacedIndex = new List<int>();
        public readonly List<string> ReplacedGml = new List<string>();
        public string Attribution = "";
        readonly Dictionary<string, Part> byName = new Dictionary<string, Part>();

        public Part Find(string name) => name != null && byName.TryGetValue(name, out var p) ? p : null;

        public static byte[] Unzip(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2 || bytes[0] != 0x1f || bytes[1] != 0x8b) return bytes;
            using var gz = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress);
            using var ms = new MemoryStream();
            gz.CopyTo(ms);
            return ms.ToArray();
        }

        /// <summary>Reads festung.bytes (gzip or plain) and festung.json; throws on a broken or inconsistent file.</summary>
        public static FestungData Read(byte[] bytes, string json)
        {
            var d = new FestungData();
            d.ReadMeshes(bytes);
            if (json != null) d.ReadInfo(json);
            return d;
        }

        void ReadMeshes(byte[] bytes)
        {
            bytes = Unzip(bytes);
            using var br = new BinaryReader(new MemoryStream(bytes));
            if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "FPVF") throw new InvalidDataException("festung.bytes: keine FPVF-Datei");
            int version = br.ReadInt32();
            if (version != 1) throw new InvalidDataException("festung.bytes: Version " + version);
            int count = br.ReadInt32();
            for (int o = 0; o < count; o++)
            {
                var p = new Part();
                int len = br.ReadInt32();
                p.Name = Encoding.UTF8.GetString(br.ReadBytes(len));
                p.VertexCount = br.ReadInt32();
                int ns = br.ReadInt32();
                for (int k = 0; k < 3; k++) p.Min[k] = br.ReadSingle();
                for (int k = 0; k < 3; k++) p.Size[k] = br.ReadSingle();
                p.Materials = new int[ns];
                var counts = new int[ns];
                for (int s = 0; s < ns; s++) { p.Materials[s] = br.ReadInt32(); counts[s] = br.ReadInt32(); }
                int nv = p.VertexCount;
                p.Pos = new ushort[3 * nv];
                for (int i = 0; i < p.Pos.Length; i++) p.Pos[i] = br.ReadUInt16();
                p.Nrm = new short[3 * nv];
                for (int i = 0; i < p.Nrm.Length; i++) p.Nrm[i] = br.ReadInt16();
                p.Uv = new float[2 * nv];
                for (int i = 0; i < p.Uv.Length; i++) p.Uv[i] = br.ReadSingle();
                bool small = nv <= 65535;
                p.Indices = new int[ns][];
                for (int s = 0; s < ns; s++)
                {
                    if (counts[s] % 3 != 0) throw new InvalidDataException($"festung.bytes: {p.Name}: {counts[s]} Indizes");
                    var idx = new int[counts[s]];
                    for (int k = 0; k < idx.Length; k++)
                    {
                        idx[k] = small ? br.ReadUInt16() : (int)br.ReadUInt32();
                        if (idx[k] >= nv) throw new InvalidDataException($"festung.bytes: Index {idx[k]} >= {nv} in {p.Name}");
                    }
                    p.Indices[s] = idx;
                }
                Parts.Add(p);
                byName[p.Name] = p;
            }
        }

        static float F(Dictionary<string, object> d, string k, float def) => d.TryGetValue(k, out var v) && v is double x ? (float)x : def;
        static string S(Dictionary<string, object> d, string k) => d.TryGetValue(k, out var v) ? v as string : null;
        static float[] Fa(Dictionary<string, object> d, string k)
        {
            if (!d.TryGetValue(k, out var v) || !(v is List<object> l)) return null;
            var a = new float[l.Count];
            for (int i = 0; i < a.Length; i++) a[i] = l[i] is double x ? (float)x : 0f;
            return a;
        }

        void ReadInfo(string json)
        {
            if (!(MiniJson.Parse(json) is Dictionary<string, object> root)) throw new InvalidDataException("festung.json: kein Objekt");
            if (root.TryGetValue("materials", out var mo) && mo is List<object> ml)
                foreach (var o in ml)
                {
                    if (!(o is Dictionary<string, object> m)) continue;
                    Materials.Add(new Material
                    {
                        Name = S(m, "name") ?? "Festung", Shader = S(m, "shader") ?? "lit", Tex = S(m, "tex"), Tex2 = S(m, "tex2"),
                        Worn = S(m, "worn"), Soil = S(m, "soil"), Size = Fa(m, "size") ?? new[] { 1f, 1f }, Size2 = F(m, "size2", 4f),
                        WornSize = F(m, "wornSize", 2f), WornAmount = F(m, "wornAmount", 0f), SoilSize = F(m, "soilSize", 2.5f),
                        Tint = Fa(m, "tint") ?? new[] { 1f, 1f, 1f }, Color = Fa(m, "color"), Smooth = F(m, "smooth", 0.2f),
                        Macro = F(m, "macro", 0f), Bump = F(m, "bump", 1f), Mean = F(m, "mean", 1f), WornMean = F(m, "wornMean", 0f),
                        Mean2 = F(m, "mean2", 0f), Metal = F(m, "metal", 0f), Mix = m.TryGetValue("mix", out var mx) && mx is bool b && b,
                    });
                }
            if (root.TryGetValue("groups", out var go) && go is List<object> gl)
                foreach (var o in gl)
                {
                    if (!(o is Dictionary<string, object> g)) continue;
                    var lods = new List<string>();
                    if (g.TryGetValue("lods", out var lo) && lo is List<object> ll) foreach (var x in ll) lods.Add(x as string);
                    var tris = Fa(g, "tris") ?? new float[0];
                    var t = new int[tris.Length];
                    for (int i = 0; i < t.Length; i++) t[i] = (int)tris[i];
                    Groups.Add(new Group { Name = S(g, "name"), Collider = S(g, "collider"), Lods = lods.ToArray(), Screen = Fa(g, "screen") ?? new float[0], Tris = t });
                }
            if (root.TryGetValue("replaced_index", out var ri) && ri is List<object> rl)
                foreach (var x in rl) if (x is double v) ReplacedIndex.Add((int)v);
            if (root.TryGetValue("replaced_gml", out var rg) && rg is List<object> gml)
                foreach (var x in gml) ReplacedGml.Add(x as string ?? "");
            Attribution = S(root, "attribution") ?? "";
            // every group must name parts that exist, every submesh a material that exists
            foreach (var g in Groups)
            {
                foreach (var l in g.Lods) if (Find(l) == null) throw new InvalidDataException($"festung.json: {g.Name}: Teil {l} fehlt");
                if (g.Collider != null && Find(g.Collider) == null) throw new InvalidDataException($"festung.json: {g.Name}: Kollider {g.Collider} fehlt");
            }
            foreach (var p in Parts)
                foreach (int m in p.Materials)
                    if (m < 0 || m >= Materials.Count) throw new InvalidDataException($"festung.bytes: {p.Name}: Material {m} unbekannt");
        }

        /// <summary>
        /// Lowers terrain.raw (uint16 per sample, little endian) to the heights of festung/terrain_cut.bin
        /// (int32 count, then per point uint32 sample index and uint16 height) where those are lower; never raises.
        /// Returns the number of samples lowered.
        /// </summary>
        public static int LowerTerrain(byte[] raw, byte[] cut)
        {
            if (raw == null || cut == null || cut.Length < 4) return 0;
            cut = Unzip(cut);
            using var br = new BinaryReader(new MemoryStream(cut));
            int n = br.ReadInt32(), lowered = 0;
            if (n < 0 || 4L + 6L * n > cut.Length) throw new InvalidDataException("terrain_cut.bin: Länge " + n);
            for (int i = 0; i < n; i++)
            {
                long k = br.ReadUInt32() * 2L;
                ushort h = br.ReadUInt16();
                if (k + 1 >= raw.Length) continue;
                int old = raw[k] | (raw[k + 1] << 8);
                if (h >= old) continue;
                raw[k] = (byte)(h & 0xff); raw[k + 1] = (byte)(h >> 8);
                lowered++;
            }
            return lowered;
        }

        /// <summary>Footprints of the fortress buildings (maske.bin): where no tree may stand.</summary>
        public sealed class Mask
        {
            public int Width, Height;
            public float X0, Z1, Cell;
            public byte[] Cells;

            public static Mask Read(byte[] bytes)
            {
                bytes = Unzip(bytes);
                using var br = new BinaryReader(new MemoryStream(bytes));
                if (Encoding.ASCII.GetString(br.ReadBytes(4)) != "FPVM") throw new InvalidDataException("maske.bin: keine FPVM-Datei");
                var m = new Mask { Width = br.ReadInt32(), Height = br.ReadInt32(), X0 = br.ReadSingle(), Z1 = br.ReadSingle(), Cell = br.ReadSingle() };
                if (m.Width <= 0 || m.Height <= 0 || m.Cell <= 0f || (long)m.Width * m.Height != bytes.Length - 24)
                    throw new InvalidDataException("maske.bin: Größe passt nicht");
                m.Cells = br.ReadBytes(m.Width * m.Height);
                return m;
            }

            /// <summary>True when a building covers any cell within <paramref name="margin"/> metres of (x, z).</summary>
            public bool Covers(float x, float z, float margin = 0f)
            {
                int c0 = (int)Math.Floor((x - margin - X0) / Cell), c1 = (int)Math.Floor((x + margin - X0) / Cell);
                int r0 = (int)Math.Floor((Z1 - z - margin) / Cell), r1 = (int)Math.Floor((Z1 - z + margin) / Cell);
                if (c1 < 0 || r1 < 0 || c0 >= Width || r0 >= Height) return false;
                c0 = Math.Max(c0, 0); r0 = Math.Max(r0, 0); c1 = Math.Min(c1, Width - 1); r1 = Math.Min(r1, Height - 1);
                for (int r = r0; r <= r1; r++)
                    for (int c = c0; c <= c1; c++)
                        if (Cells[r * Width + c] != 0) return true;
                return false;
            }
        }
    }
}
