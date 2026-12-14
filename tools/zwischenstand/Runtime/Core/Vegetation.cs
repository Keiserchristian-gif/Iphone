using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace FPVSim.Core
{
    /// <summary>
    /// Files of the new vegetation (tools/vegetation), pure C#: read by the game (Game/BaumBibliothek.cs, TreeField,
    /// Bewuchs) and by the tests in unity/CoreTests.
    /// <list type="bullet">
    /// <item>baeume.bytes (baeume_blender.py): per tree type (species x variant) size, crown, impostor frame, trunk
    /// and limb capsules and three levels of detail (positions, normals, uv, vertex colour, two triangle lists).</item>
    /// <item>baumstandorte.bytes (standorte.py): every tree of the city with trunk position, height and crown radius
    /// from the surface model, species and variant.</item>
    /// <item>bewuchs.bytes (standorte.py): a 2 m raster of what grows on the ground, plus the hedges of OpenStreetMap.</item>
    /// </list>
    /// All files are gzip-compressed, little-endian.
    /// </summary>
    public static class Vegetation
    {
        public static readonly string[] SpeciesNames = { "Platane", "Linde", "Spitzahorn", "Rosskastanie", "Robinie", "Pappel", "Weide", "Eiche" };

        public sealed class Lod
        {
            public int VertexCount;
            public float[] Positions;   // x, y, z
            public float[] Normals;     // x, y, z
            public float[] Uvs;         // u, v
            public byte[] Colors;       // r, g, b, a
            public ushort[][] Triangles; // per submesh: 0 bark, 1 leaves (LOD1/2 everything in 1)
            public int TriangleCount { get { int n = 0; foreach (var t in Triangles) n += t.Length / 3; return n; } }
        }

        public struct Capsule { public float Ax, Ay, Az, Bx, By, Bz, R; }

        public sealed class TreeType
        {
            public int Species, Variant;
            public float Height, CrownRadius, CrownBase, TrunkRadius, Top;
            public float ImpostorSize, ImpostorBottom;
            public int ImpostorColumn, ImpostorRow;
            public Capsule[] Capsules;
            public Lod[] Lods;
        }

        public sealed class Library
        {
            public int SpeciesCount, ImpostorWidth, ImpostorHeight, ImpostorFramePx, ImpostorFrames;
            public TreeType[] Types;

            /// <summary>The type of a species and variant, or the first variant of the species, or null.</summary>
            public TreeType Find(int species, int variant)
            {
                TreeType first = null;
                foreach (var t in Types)
                {
                    if (t.Species != species) continue;
                    if (t.Variant == variant) return t;
                    if (first == null) first = t;
                }
                return first;
            }
        }

        public struct Tree
        {
            public float X, Z, Height, CrownRadius;
            public byte Species, Variant, Source, Seed;
        }

        public sealed class Ground
        {
            public int Size;                 // pixels per side
            public float X0, Z0, Cell;       // south-west corner (Unity metres), metres per pixel
            public byte[] Classes;           // row 0 = south
            public List<float[]> Hedges = new List<float[]>();   // x, z, x, z, ...
            public const byte None = 0, Lawn = 1, Meadow = 2, UnderTrees = 3, Shrubs = 4;

            public byte At(float x, float z)
            {
                int i = (int)Math.Floor((x - X0) / Cell), j = (int)Math.Floor((z - Z0) / Cell);
                if (i < 0 || j < 0 || i >= Size || j >= Size) return None;
                return Classes[j * Size + i];
            }
        }

        static BinaryReader Open(byte[] gz)
        {
            var ms = new MemoryStream();
            using (var z = new GZipStream(new MemoryStream(gz), CompressionMode.Decompress)) z.CopyTo(ms);
            ms.Position = 0;
            return new BinaryReader(ms);
        }

        static void Magic(BinaryReader r, string m)
        {
            var b = r.ReadBytes(4);
            if (b.Length != 4 || b[0] != m[0] || b[1] != m[1] || b[2] != m[2] || b[3] != m[3]) throw new InvalidDataException("keine " + m + "-Datei");
        }

        static float[] Floats(BinaryReader r, int n)
        {
            var a = new float[n];
            var b = r.ReadBytes(n * 4);
            if (b.Length != n * 4) throw new EndOfStreamException();
            Buffer.BlockCopy(b, 0, a, 0, b.Length);
            return a;
        }

        public static Library ReadLibrary(byte[] gz)
        {
            using var r = Open(gz);
            Magic(r, "FPVT");
            int version = r.ReadInt32();
            if (version != 1) throw new InvalidDataException("baeume.bytes Version " + version);
            var lib = new Library();
            int n = r.ReadInt32();
            lib.SpeciesCount = r.ReadInt32();
            lib.ImpostorWidth = r.ReadInt32();
            lib.ImpostorHeight = r.ReadInt32();
            lib.ImpostorFramePx = r.ReadInt32();
            lib.ImpostorFrames = r.ReadInt32();
            lib.Types = new TreeType[n];
            for (int i = 0; i < n; i++)
            {
                var t = new TreeType { Species = r.ReadByte(), Variant = r.ReadByte() };
                r.ReadBytes(2);
                t.Height = r.ReadSingle(); t.CrownRadius = r.ReadSingle(); t.CrownBase = r.ReadSingle(); t.TrunkRadius = r.ReadSingle();
                t.Top = r.ReadSingle(); t.ImpostorSize = r.ReadSingle(); t.ImpostorBottom = r.ReadSingle();
                t.ImpostorColumn = r.ReadInt32(); t.ImpostorRow = r.ReadInt32();
                int nc = r.ReadInt32();
                t.Capsules = new Capsule[nc];
                for (int c = 0; c < nc; c++)
                    t.Capsules[c] = new Capsule { Ax = r.ReadSingle(), Ay = r.ReadSingle(), Az = r.ReadSingle(), Bx = r.ReadSingle(), By = r.ReadSingle(), Bz = r.ReadSingle(), R = r.ReadSingle() };
                t.Lods = new Lod[3];
                for (int l = 0; l < 3; l++)
                {
                    var lod = new Lod { VertexCount = r.ReadInt32() };
                    int subs = r.ReadInt32();
                    var counts = new int[subs];
                    for (int s = 0; s < subs; s++) counts[s] = r.ReadInt32();
                    int v = lod.VertexCount;
                    lod.Positions = Floats(r, v * 3);
                    lod.Normals = Floats(r, v * 3);
                    lod.Uvs = Floats(r, v * 2);
                    lod.Colors = r.ReadBytes(v * 4);
                    lod.Triangles = new ushort[subs][];
                    for (int s = 0; s < subs; s++)
                    {
                        var b = r.ReadBytes(counts[s] * 2);
                        var a = new ushort[counts[s]];
                        Buffer.BlockCopy(b, 0, a, 0, b.Length);
                        lod.Triangles[s] = a;
                    }
                    t.Lods[l] = lod;
                }
                lib.Types[i] = t;
            }
            return lib;
        }

        public static Tree[] ReadTrees(byte[] gz)
        {
            using var r = Open(gz);
            Magic(r, "FPVB");
            int version = r.ReadInt32();
            if (version != 1) throw new InvalidDataException("baumstandorte.bytes Version " + version);
            int n = r.ReadInt32();
            var a = new Tree[n];
            for (int i = 0; i < n; i++)
            {
                a[i].X = r.ReadSingle(); a[i].Z = r.ReadSingle();
                a[i].Height = r.ReadUInt16() / 100f; a[i].CrownRadius = r.ReadUInt16() / 100f;
                a[i].Species = r.ReadByte(); a[i].Variant = r.ReadByte(); a[i].Source = r.ReadByte(); a[i].Seed = r.ReadByte();
            }
            return a;
        }

        public static Ground ReadGround(byte[] gz)
        {
            using var r = Open(gz);
            Magic(r, "FPVG");
            int version = r.ReadInt32();
            if (version != 2) throw new InvalidDataException("bewuchs.bytes Version " + version);
            var g = new Ground { Size = r.ReadInt32(), X0 = r.ReadSingle(), Z0 = r.ReadSingle(), Cell = r.ReadSingle() };
            g.Classes = r.ReadBytes(g.Size * g.Size);
            int nh = r.ReadInt32();
            for (int h = 0; h < nh; h++)
            {
                int np = r.ReadInt32();
                g.Hedges.Add(Floats(r, np * 2));
            }
            return g;
        }

        // ------------------------------------------------------------------ placement rules (shared by game and tests)

        /// <summary>Scale of a tree type to the tree's measured height and crown: height exact, width from the crown
        /// radius but at most 25 % away from the height's scale, so no tree is squashed.</summary>
        public static void Scale(TreeType t, float height, float crownRadius, out float sy, out float sxz)
        {
            sy = Math.Max(0.15f, height / Math.Max(1f, t.Top));
            float sw = crownRadius > 0.1f ? crownRadius / Math.Max(0.5f, t.CrownRadius) : sy;
            sxz = Math.Min(sy * 1.25f, Math.Max(sy * 0.75f, sw));
        }

        /// <summary>Width of the blend band around the end of level i: 15 % of the distance, at least 4 m.</summary>
        public static float Band(float end) => Math.Max(4f, end * 0.15f);

        /// <summary>Distance bands of the three levels and the impostor: level i (0..3) is drawn up to ends[i] and
        /// blends over <see cref="Band"/> into the next one (dithered, see Shaders/BaumCommon.hlsl). The impostor
        /// ends at ends[3] (the draw distance), the first level starts at the camera.</summary>
        public static void LodRange(int level, float[] ends, out float fadeInStart, out float fadeInEnd, out float fadeOutStart, out float fadeOutEnd)
        {
            float b = Band(ends[level]);
            fadeOutStart = ends[level] - b * 0.5f;
            fadeOutEnd = ends[level] + b * 0.5f;
            if (level == 0) { fadeInStart = -2f; fadeInEnd = -1f; return; }
            float a = Band(ends[level - 1]);
            fadeInStart = ends[level - 1] - a * 0.5f;
            fadeInEnd = ends[level - 1] + a * 0.5f;
        }

        /// <summary>How much of level `level` shows at distance d (0..1); the two levels of a band add up to 1.</summary>
        public static float LodWeight(int level, float[] ends, float d)
        {
            LodRange(level, ends, out float a, out float b, out float c, out float e);
            float fin = Clamp01((d - a) / Math.Max(1e-3f, b - a));
            float fout = 1f - Clamp01((d - c) / Math.Max(1e-3f, e - c));
            return Math.Min(fin, fout);
        }

        static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

        /// <summary>A stable hash of a position in [0, 1): phase of the wind, tint, the grass's scatter.</summary>
        public static float Hash(float x, float z, int salt = 0)
        {
            unchecked
            {
                uint h = (uint)(int)Math.Floor(x * 7.31f) * 73856093u ^ (uint)(int)Math.Floor(z * 7.31f) * 19349663u ^ (uint)salt * 83492791u;
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
