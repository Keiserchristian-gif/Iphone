using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace FPVSim.Game
{
    /// <summary>
    /// Real depth for the facades near the camera (Agent haeuser). The LoD2 walls carry painted windows with parallax;
    /// this adds the parts that stand out of a wall as geometry, placed exactly on the painted openings of the facade
    /// texture: window surrounds with reveals, sills, lintels with keystones, open shutters, flower boxes, door
    /// surrounds with a step and a house number, shop fronts with a ledge and sometimes an awning, a basalt plinth,
    /// profiled cornices above the ground floor, floor bands and quoins at the corners.
    ///
    /// What stands where is worked out at import (Editor/FacadeDetailImport.cs: the walls of the tile meshes and the
    /// window layout of FacadeGen) and stored compactly (<see cref="data"/>). The meshes are built here, only for the
    /// cells around the camera (near parts in 32 m cells, the long parts in 64 m cells), a few per frame within a time
    /// budget, and dropped again behind the camera: about 100 000 windows as meshes would cost several hundred MB.
    /// A camera jump (photo tour, start point) builds everything it needs at once.
    /// </summary>
    public class FacadeDetail : MonoBehaviour
    {
        // materials (slots of <see cref="materials"/>)
        public const int MatSandstone = 0, MatWhite = 1, MatBasalt = 2, MatAtlas = 3, MatCount = 4;

        // item types
        public const byte TWindow = 1, TDoor = 2, TShop = 3, TPlinth = 4, TCornice = 5, TBand = 6, TFlatBand = 7, TQuoin = 8,
                          TRoofWindow = 9, TAntenna = 10, TDish = 11, TRoofUnit = 12;

        // window flags
        public const int FShutters = 1, FLintel = 2, FFlower = 4, FFrame = 8, FMetalSill = 16, FPlain = 32, FShutterGrey = 64, FNoSill = 128;
        // door / shop flags
        public const int FArch = 1, FStep = 2, FAwning = 4, FNumber = 8;
        // run flags
        public const int FCapStart = 1, FCapEnd = 2, FExtEnd = 4, FExtStart = 8;

        // atlas regions (u0, v0, u1, v1) of the detail atlas (FacadeDetailImport.Atlas)
        public static readonly Vector4 AtlasShutterGreen = new Vector4(0.005f, 0.505f, 0.245f, 0.995f);
        public static readonly Vector4 AtlasShutterGrey = new Vector4(0.255f, 0.505f, 0.495f, 0.995f);
        public static readonly Vector4 AtlasShutterBrown = new Vector4(0.505f, 0.505f, 0.745f, 0.995f);
        public static readonly Vector4 AtlasFlowers = new Vector4(0.755f, 0.505f, 0.995f, 0.995f);
        public static readonly Vector4 AtlasMetal = new Vector4(0.01f, 0.26f, 0.24f, 0.49f);
        public static readonly Vector4 AtlasNumber = new Vector4(0.26f, 0.26f, 0.49f, 0.49f);
        public static readonly Vector4 AtlasAwningRed = new Vector4(0.51f, 0.26f, 0.74f, 0.49f);
        public static readonly Vector4 AtlasAwningGreen = new Vector4(0.76f, 0.26f, 0.99f, 0.49f);
        public static readonly Vector4 AtlasAwningBeige = new Vector4(0.01f, 0.01f, 0.24f, 0.24f);
        public static readonly Vector4 AtlasAwningBlue = new Vector4(0.26f, 0.01f, 0.49f, 0.24f);
        public static readonly Vector4 AtlasWood = new Vector4(0.51f, 0.01f, 0.74f, 0.24f);
        public static readonly Vector4 AtlasRoofWindow = new Vector4(0.765f, 0.125f, 0.995f, 0.24f);
        public static readonly Vector4 AtlasGrille = new Vector4(0.765f, 0.01f, 0.995f, 0.115f);

        public const float NearCell = 32f, FarCell = 64f;

        [Tooltip("Walls and items, written by FacadeDetailImport")]
        public TextAsset data;
        [Tooltip("Sandstone, white stone, basalt, atlas (shutters, flowers, metal, awnings)")]
        public Material[] materials;
        [Tooltip("Near parts (windows, doors, shops) are built within this distance (m) times the LOD bias")]
        public float nearRadius = 42f;
        [Tooltip("Long parts (plinth, cornices, bands, quoins) within this distance (m) times the LOD bias")]
        public float farRadius = 80f;
        [Tooltip("Time per frame for building cells (ms); a camera jump builds everything at once")]
        public float budgetMs = 1.2f;

        /// <summary>-noFacadeDetail switches the details off (for A/B measurements).</summary>
        public static bool Disabled => Array.IndexOf(Environment.GetCommandLineArgs(), "-noFacadeDetail") >= 0;

        // ---------------------------------------------------------------------------------------- data

        /// <summary>
        /// The frame of a wall (or a roof plane): P(u, v, d) = o + e u k + s v + n d. Facades: s = up, u and v the
        /// facade texture's metres. Roof planes: e along the eaves, s up the slope, n out of the roof, k = 1.
        /// </summary>
        public struct Wall
        {
            public Vector3 o, e, n, s;   // o: world point of (0, 0); e: unit along u; n: outward normal; s: unit along v
            public float k;              // metres of wall per metre of texture along u
        }

        public struct Item
        {
            public int wall; public byte type, mat; public ushort flags;
            public float a, b, c, d, f, g;
        }

        public Wall[] walls = new Wall[0];
        public Item[] items = new Item[0];

        public static void Write(BinaryWriter w, IList<Wall> walls, IList<Item> items)
        {
            w.Write(0x44565046);   // "FPVD"
            w.Write(2);
            w.Write(walls.Count); w.Write(items.Count);
            foreach (var x in walls)
            {
                w.Write(x.o.x); w.Write(x.o.y); w.Write(x.o.z);
                w.Write(x.e.x); w.Write(x.e.z); w.Write(x.n.x); w.Write(x.n.y); w.Write(x.n.z);
                w.Write(x.s.x); w.Write(x.s.y); w.Write(x.s.z); w.Write(x.k);
            }
            foreach (var it in items)
            {
                w.Write(it.wall); w.Write(it.type); w.Write(it.mat); w.Write(it.flags);
                w.Write(it.a); w.Write(it.b); w.Write(it.c); w.Write(it.d); w.Write(it.f); w.Write(it.g);
            }
        }

        public static bool Read(byte[] bytes, out Wall[] walls, out Item[] items)
        {
            walls = new Wall[0]; items = new Item[0];
            if (bytes == null || bytes.Length < 16) return false;
            using var r = new BinaryReader(new MemoryStream(bytes));
            if (r.ReadInt32() != 0x44565046 || r.ReadInt32() != 2) return false;
            int nw = r.ReadInt32(), ni = r.ReadInt32();
            walls = new Wall[nw]; items = new Item[ni];
            for (int i = 0; i < nw; i++)
            {
                var o = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var e = new Vector3(r.ReadSingle(), 0f, r.ReadSingle());
                var n = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                var sv = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                walls[i] = new Wall { o = o, e = e, n = n, s = sv, k = r.ReadSingle() };
            }
            for (int i = 0; i < ni; i++)
                items[i] = new Item
                {
                    wall = r.ReadInt32(), type = r.ReadByte(), mat = r.ReadByte(), flags = r.ReadUInt16(),
                    a = r.ReadSingle(), b = r.ReadSingle(), c = r.ReadSingle(), d = r.ReadSingle(), f = r.ReadSingle(), g = r.ReadSingle()
                };
            return true;
        }

        public static bool IsNear(byte type) => type == TWindow || type == TDoor || type == TShop;

        /// <summary>World position of an item (for its cell).</summary>
        public static Vector3 Position(in Wall w, in Item it)
        {
            if (it.type >= TRoofWindow) return w.o + w.e * (it.a * w.k) + w.s * it.b;
            float u = it.type == TPlinth || it.type == TCornice || it.type == TBand || it.type == TFlatBand ? (it.a + it.b) * 0.5f : it.a;
            return w.o + w.e * (u * w.k);
        }

        // ---------------------------------------------------------------------------------------- mesh building

        /// <summary>Vertex and index lists of one mesh under construction (reused, so building allocates nothing).</summary>
        public sealed class Buffers
        {
            public readonly List<Vector3> V = new List<Vector3>(8192), N = new List<Vector3>(8192);
            public readonly List<Vector4> T = new List<Vector4>(8192);
            public readonly List<Vector2> UV = new List<Vector2>(8192);
            public readonly List<int>[] I = new List<int>[MatCount];
            public Buffers() { for (int i = 0; i < MatCount; i++) I[i] = new List<int>(8192); }
            public void Clear() { V.Clear(); N.Clear(); T.Clear(); UV.Clear(); for (int i = 0; i < MatCount; i++) I[i].Clear(); }
            public int Triangles { get { int t = 0; for (int i = 0; i < MatCount; i++) t += I[i].Count / 3; return t; } }
        }

        // faces of a box
        const int Front = 1, Left = 2, Right = 4, Bottom = 8, Top = 16, All = 31;

        /// <summary>
        /// One quad: corners p0..p3 in order around it, normal n, uv per corner; tangent from the uv. Wound so that it
        /// faces along n (Unity: Cross(b - a, c - a) points out of a front face).
        /// </summary>
        static void Quad(Buffers B, int mat, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n,
                         Vector2 t0, Vector2 t1, Vector2 t2, Vector2 t3)
        {
            int b = B.V.Count;
            // tangent: world direction of +u over the quad (from p0->p1 and p0->p3)
            Vector3 e1 = p1 - p0, e2 = p3 - p0; Vector2 d1 = t1 - t0, d2 = t3 - t0;
            float det = d1.x * d2.y - d2.x * d1.y;
            Vector3 tu = Mathf.Abs(det) > 1e-9f ? (e1 * d2.y - e2 * d1.y) / det : e1;
            Vector3 tv = Mathf.Abs(det) > 1e-9f ? (e2 * d1.x - e1 * d2.x) / det : e2;
            tu = (tu - n * Vector3.Dot(n, tu)).normalized;
            float w = Vector3.Dot(Vector3.Cross(n, tu), tv) < 0f ? -1f : 1f;
            var tan = new Vector4(tu.x, tu.y, tu.z, w);
            B.V.Add(p0); B.V.Add(p1); B.V.Add(p2); B.V.Add(p3);
            for (int i = 0; i < 4; i++) { B.N.Add(n); B.T.Add(tan); }
            B.UV.Add(t0); B.UV.Add(t1); B.UV.Add(t2); B.UV.Add(t3);
            var I = B.I[mat];
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) >= 0f) { I.Add(b); I.Add(b + 1); I.Add(b + 2); I.Add(b); I.Add(b + 2); I.Add(b + 3); }
            else { I.Add(b); I.Add(b + 2); I.Add(b + 1); I.Add(b); I.Add(b + 3); I.Add(b + 2); }
        }

        /// <summary>One triangle with its own vertex normals (the dish), wound to face along nf.</summary>
        static void Tri(Buffers B, int mat, Vector3 a, Vector3 b, Vector3 c, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nf, Vector2 t)
        {
            int i = B.V.Count;
            var tu = Vector3.Cross(nf, Mathf.Abs(nf.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var tan = new Vector4(tu.x, tu.y, tu.z, 1f);
            B.V.Add(a); B.V.Add(b); B.V.Add(c); B.N.Add(na); B.N.Add(nb); B.N.Add(nc);
            B.T.Add(tan); B.T.Add(tan); B.T.Add(tan); B.UV.Add(t); B.UV.Add(t); B.UV.Add(t);
            var I = B.I[mat];
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nf) >= 0f) { I.Add(i); I.Add(i + 1); I.Add(i + 2); }
            else { I.Add(i); I.Add(i + 2); I.Add(i + 1); }
        }

        /// <summary>An upright frame at p (for masts and arms standing on a roof).</summary>
        static Wall Upright(Vector3 p) => new Wall { o = p, e = Vector3.right, n = Vector3.forward, s = Vector3.up, k = 1f };

        static Vector3 P(in Wall w, float u, float v, float d) => w.o + w.e * (u * w.k) + w.s * v + w.n * d;

        static Vector2 A(Vector4 r, float x, float y) => new Vector2(Mathf.Lerp(r.x, r.z, x), Mathf.Lerp(r.y, r.w, y));

        /// <summary>
        /// A box standing out of the wall: u in metres of texture, v in metres above the wall's foot, d in metres out of
        /// the wall. Stone materials get uv in metres (the scan repeats); the atlas maps the front onto region r and
        /// the sides onto its edge strip.
        /// </summary>
        static void Box(Buffers B, int mat, in Wall w, float u0, float u1, float v0, float v1, float d0, float d1, int faces, Vector4 r = default)
        {
            if (u1 <= u0 || v1 <= v0 || d1 <= d0) return;
            Vector3 up = w.s;
            float s0 = u0 * w.k, s1 = u1 * w.k;   // metres along the wall
            bool atlas = mat == MatAtlas;
            if ((faces & Front) != 0)
            {
                Vector2 a0, a1, a2, a3;
                if (atlas) { a0 = A(r, 0, 0); a1 = A(r, 1, 0); a2 = A(r, 1, 1); a3 = A(r, 0, 1); }
                else { a0 = new Vector2(s0, v0); a1 = new Vector2(s1, v0); a2 = new Vector2(s1, v1); a3 = new Vector2(s0, v1); }
                Quad(B, mat, P(w, u0, v0, d1), P(w, u1, v0, d1), P(w, u1, v1, d1), P(w, u0, v1, d1), w.n, a0, a1, a2, a3);
            }
            if ((faces & Top) != 0)
            {
                Vector2 a0, a1, a2, a3;
                if (atlas) { a0 = A(r, 0, 0.97f); a1 = A(r, 1, 0.97f); a2 = A(r, 1, 1); a3 = A(r, 0, 1); }
                else { a0 = new Vector2(s0, v1 - d1); a1 = new Vector2(s1, v1 - d1); a2 = new Vector2(s1, v1 - d0); a3 = new Vector2(s0, v1 - d0); }
                Quad(B, mat, P(w, u0, v1, d1), P(w, u1, v1, d1), P(w, u1, v1, d0), P(w, u0, v1, d0), up, a0, a1, a2, a3);
            }
            if ((faces & Bottom) != 0)
            {
                Vector2 a0, a1, a2, a3;
                if (atlas) { a0 = A(r, 0, 0); a1 = A(r, 1, 0); a2 = A(r, 1, 0.03f); a3 = A(r, 0, 0.03f); }
                else { a0 = new Vector2(s0, v0 + d0); a1 = new Vector2(s1, v0 + d0); a2 = new Vector2(s1, v0 + d1); a3 = new Vector2(s0, v0 + d1); }
                Quad(B, mat, P(w, u0, v0, d0), P(w, u1, v0, d0), P(w, u1, v0, d1), P(w, u0, v0, d1), -up, a0, a1, a2, a3);
            }
            if ((faces & Left) != 0)
            {
                Vector2 a0, a1, a2, a3;
                if (atlas) { a0 = A(r, 0, 0); a1 = A(r, 0.03f, 0); a2 = A(r, 0.03f, 1); a3 = A(r, 0, 1); }
                else { a0 = new Vector2(s0 - d0, v0); a1 = new Vector2(s0 - d1, v0); a2 = new Vector2(s0 - d1, v1); a3 = new Vector2(s0 - d0, v1); }
                Quad(B, mat, P(w, u0, v0, d0), P(w, u0, v0, d1), P(w, u0, v1, d1), P(w, u0, v1, d0), -w.e, a0, a1, a2, a3);
            }
            if ((faces & Right) != 0)
            {
                Vector2 a0, a1, a2, a3;
                if (atlas) { a0 = A(r, 0.97f, 0); a1 = A(r, 1, 0); a2 = A(r, 1, 1); a3 = A(r, 0.97f, 1); }
                else { a0 = new Vector2(s1 + d1, v0); a1 = new Vector2(s1 + d0, v0); a2 = new Vector2(s1 + d0, v1); a3 = new Vector2(s1 + d1, v1); }
                Quad(B, mat, P(w, u1, v0, d1), P(w, u1, v0, d0), P(w, u1, v1, d0), P(w, u1, v1, d1), w.e, a0, a1, a2, a3);
            }
        }

        /// <summary>
        /// A round arch band standing out of the wall (door and shop arches of the baroque houses): the ring between
        /// radius ri and ro (metres of texture, as the painter draws it) around (cu, cv), squashed vertically by sy, in
        /// 24 segments so it reads round from close by.
        /// </summary>
        static void ArchBand(Buffers B, int mat, in Wall w, float cu, float cv, float ri, float ro, float sy, float d)
        {
            const int Seg = 24;
            float k = w.k;
            for (int i = 0; i < Seg; i++)
            {
                float a0 = Mathf.PI * i / Seg, a1 = Mathf.PI * (i + 1) / Seg;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                // the painted arch is round in the texture: u with cos, v (metres) with sin
                float ui0 = cu + ri * c0, ui1 = cu + ri * c1, uo0 = cu + ro * c0, uo1 = cu + ro * c1;
                float vi0 = cv + ri * s0 * sy, vi1 = cv + ri * s1 * sy, vo0 = cv + ro * s0 * sy, vo1 = cv + ro * s1 * sy;
                // front
                Quad(B, mat, P(w, uo0, vo0, d), P(w, ui0, vi0, d), P(w, ui1, vi1, d), P(w, uo1, vo1, d), w.n,
                     new Vector2(uo0 * k, vo0), new Vector2(ui0 * k, vi0), new Vector2(ui1 * k, vi1), new Vector2(uo1 * k, vo1));
                // outer and inner faces (normals radial, flat per segment)
                float am = (a0 + a1) * 0.5f;
                Vector3 radial = (w.e * (Mathf.Cos(am) / k) + w.s * (Mathf.Sin(am) / sy)).normalized;
                Quad(B, mat, P(w, uo0, vo0, 0f), P(w, uo0, vo0, d), P(w, uo1, vo1, d), P(w, uo1, vo1, 0f), radial,
                     new Vector2(0f, a0 * ro * k), new Vector2(d, a0 * ro * k), new Vector2(d, a1 * ro * k), new Vector2(0f, a1 * ro * k));
                Quad(B, mat, P(w, ui0, vi0, d), P(w, ui0, vi0, 0f), P(w, ui1, vi1, 0f), P(w, ui1, vi1, d), -radial,
                     new Vector2(d, a0 * ri * k), new Vector2(0f, a0 * ri * k), new Vector2(0f, a1 * ri * k), new Vector2(d, a1 * ri * k));
            }
        }

        /// <summary>Appends the geometry of one item.</summary>
        public static void Emit(Buffers B, in Wall w, in Item it)
        {
            int mat = it.mat;
            int fl = it.flags;
            float ik = 1f / Mathf.Max(w.k, 0.05f);   // texture metres per metre of wall
            switch (it.type)
            {
                case TWindow:
                {
                    float c = it.a, s = it.b, t = it.c, hw = it.d, fd = it.f, shw = it.g;
                    bool plain = (fl & FPlain) != 0;
                    float fw = plain ? 0.08f : 0.16f;
                    float sw = (fl & FShutters) != 0 ? 0.04f : fw;
                    if ((fl & FNoSill) == 0)
                    {
                        if ((fl & FMetalSill) != 0)
                            Box(B, MatAtlas, w, c - hw - 0.06f, c + hw + 0.06f, s - 0.035f, s, -0.01f, 0.065f, All, AtlasMetal);
                        else
                            Box(B, mat, w, c - hw - 0.1f, c + hw + 0.1f, s - 0.075f, s, -0.01f, 0.09f, All);
                    }
                    if ((fl & FFrame) != 0)
                    {
                        Box(B, mat, w, c - hw - sw, c - hw, s, t, -0.01f, fd, Front | Left | Right);
                        Box(B, mat, w, c + hw, c + hw + sw, s, t, -0.01f, fd, Front | Left | Right);
                        Box(B, mat, w, c - hw - fw, c + hw + fw, t, t + fw, -0.01f, fd, All);
                    }
                    if ((fl & FLintel) != 0)
                    {
                        float z = t + fw;
                        Box(B, mat, w, c - hw - 0.20f, c + hw + 0.20f, z, z + 0.18f, -0.01f, fd + 0.015f, Front | Bottom | Left | Right);
                        Box(B, mat, w, c - hw - 0.25f, c + hw + 0.25f, z + 0.18f, z + 0.27f, -0.01f, fd + 0.065f, All);
                        Box(B, mat, w, c - 0.10f, c + 0.10f, t - 0.045f, z + 0.12f, -0.01f, fd + 0.028f, Front | Bottom | Left | Right);
                    }
                    if ((fl & FShutters) != 0)
                    {
                        var r = (fl & FShutterGrey) != 0 ? AtlasShutterGrey : AtlasShutterGreen;
                        Box(B, MatAtlas, w, c - hw - sw - shw, c - hw - sw, s + 0.01f, t - 0.01f, -0.01f, 0.028f, Front | Top | Bottom | Left, r);
                        Box(B, MatAtlas, w, c + hw + sw, c + hw + sw + shw, s + 0.01f, t - 0.01f, -0.01f, 0.028f, Front | Top | Bottom | Right, r);
                    }
                    if ((fl & FFlower) != 0)
                        Box(B, MatAtlas, w, c - hw + 0.02f, c + hw - 0.02f, s - 0.02f, s + 0.24f, 0.10f, 0.30f, All, AtlasFlowers);
                    break;
                }
                case TDoor:
                {
                    float c = it.a, top = it.b, g = it.c, nu = it.d;
                    float half = 0.55f, sur = 0.10f;
                    if ((fl & FArch) != 0)
                    {
                        float spring = 2.25f;
                        Box(B, mat, w, c - half - sur, c - half, 0.10f, spring, -0.01f, 0.07f, Front | Left | Right);
                        Box(B, mat, w, c + half, c + half + sur, 0.10f, spring, -0.01f, 0.07f, Front | Left | Right);
                        ArchBand(B, mat, w, c, spring, half, half + sur, 0.7f, 0.07f);
                    }
                    else
                    {
                        Box(B, mat, w, c - half - sur, c - half, 0.10f, top, -0.01f, 0.07f, Front | Left | Right);
                        Box(B, mat, w, c + half, c + half + sur, 0.10f, top, -0.01f, 0.07f, Front | Left | Right);
                        Box(B, mat, w, c - half - sur - 0.04f, c + half + sur + 0.04f, top, top + 0.14f, -0.01f, 0.09f, All);
                        // a small cornice over the door
                        Box(B, mat, w, c - half - sur - 0.10f, c + half + sur + 0.10f, top + 0.14f, top + 0.22f, -0.01f, 0.16f, All);
                    }
                    if ((fl & FStep) != 0)
                        Box(B, MatBasalt, w, c - 0.75f, c + 0.75f, g - 0.3f, g + 0.14f, -0.01f, 0.34f, Front | Top | Left | Right);
                    if ((fl & FNumber) != 0)
                    {
                        Box(B, MatAtlas, w, nu, nu + 0.16f * ik, 1.78f, 1.94f, -0.01f, 0.014f, All, AtlasNumber);
                        // the bell plate on the other side of the door
                        float bu = 2f * c - nu;
                        Box(B, MatAtlas, w, bu - 0.08f * ik, bu, 1.22f, 1.46f, -0.01f, 0.018f, All, AtlasMetal);
                    }
                    break;
                }
                case TShop:
                {
                    float c = it.a, hw = it.b, bottom = it.c, top = it.d;
                    const float fw = 0.08f;
                    Box(B, mat, w, c - hw - fw, c - hw, bottom, top, -0.01f, 0.06f, Front | Left | Right);
                    Box(B, mat, w, c + hw, c + hw + fw, bottom, top, -0.01f, 0.06f, Front | Left | Right);
                    if ((fl & FArch) == 0) Box(B, mat, w, c - hw - fw, c + hw + fw, top, top + fw, -0.01f, 0.06f, All);
                    else ArchBand(B, mat, w, c, top, hw, hw + fw, 0.6f, 0.06f);
                    Box(B, mat, w, c - hw - 0.12f, c + hw + 0.12f, bottom - 0.12f, bottom, -0.01f, 0.11f, All);
                    if ((fl & FAwning) != 0)
                    {
                        // a fabric awning over the window: rolled out 1.1 m, falling 0.5 m, with a valance
                        Vector4 r = it.f < 0.25f ? AtlasAwningRed : it.f < 0.5f ? AtlasAwningGreen : it.f < 0.75f ? AtlasAwningBeige : AtlasAwningBlue;
                        float u0 = c - hw - 0.06f, u1 = c + hw + 0.06f, z0 = top + 0.13f, z1 = top - 0.38f, out1 = 1.1f;
                        Vector3 a = P(w, u0, z0, 0.02f), b = P(w, u1, z0, 0.02f), cc = P(w, u1, z1, out1), dd = P(w, u0, z1, out1);
                        Vector3 nt = Vector3.Cross(cc - b, a - b).normalized;
                        if (nt.y < 0f) nt = -nt;
                        Quad(B, MatAtlas, a, b, cc, dd, nt, A(r, 0, 1), A(r, 1, 1), A(r, 1, 0.2f), A(r, 0, 0.2f));
                        Quad(B, MatAtlas, a, dd, cc, b, -nt, A(r, 0, 1), A(r, 0, 0.2f), A(r, 1, 0.2f), A(r, 1, 1));
                        Vector3 e0 = P(w, u0, z1 - 0.22f, out1), e1 = P(w, u1, z1 - 0.22f, out1);
                        Quad(B, MatAtlas, e0, e1, cc, dd, w.n, A(r, 0, 0), A(r, 1, 0), A(r, 1, 0.2f), A(r, 0, 0.2f));
                        Quad(B, MatAtlas, e1, e0, dd, cc, -w.n, A(r, 1, 0), A(r, 0, 0), A(r, 0, 0.2f), A(r, 1, 0.2f));
                    }
                    break;
                }
                case TPlinth:
                {
                    float u0 = it.a, u1 = it.b, ext = 0.045f * ik;
                    if ((fl & FExtEnd) != 0) u1 += ext;
                    if ((fl & FExtStart) != 0) u0 -= ext;
                    int f = Front | Top | ((fl & FCapStart) != 0 ? Left : 0) | ((fl & FCapEnd) != 0 ? Right : 0);
                    Box(B, mat, w, u0, u1, it.c - 0.6f, it.c + it.d, -0.01f, 0.045f, f);
                    // a chamfered top edge: a narrow sloped strip
                    break;
                }
                case TCornice:
                {
                    float g = it.c;
                    float[] lv = CorniceV, ld = CorniceD;
                    for (int l = 0; l < 3; l++)
                    {
                        float ext = ld[l] * ik;
                        float u0 = it.a - ((fl & FExtStart) != 0 ? ext : 0f), u1 = it.b + ((fl & FExtEnd) != 0 ? ext : 0f);
                        int f = Front | Bottom | (l == 2 ? Top : 0) | ((fl & FCapStart) != 0 ? Left : 0) | ((fl & FCapEnd) != 0 ? Right : 0);
                        Box(B, mat, w, u0, u1, g + lv[l], g + lv[l + 1], -0.01f, ld[l], f);
                    }
                    break;
                }
                case TBand:
                case TFlatBand:
                {
                    float d = it.type == TBand ? 0.035f : 0.045f, ext = d * ik;
                    float u0 = it.a - ((fl & FExtStart) != 0 ? ext : 0f), u1 = it.b + ((fl & FExtEnd) != 0 ? ext : 0f);
                    int f = Front | Top | Bottom | ((fl & FCapStart) != 0 ? Left : 0) | ((fl & FCapEnd) != 0 ? Right : 0);
                    Box(B, mat, w, u0, u1, it.c, it.c + it.d, -0.01f, d, f);
                    break;
                }
                case TRoofWindow:
                {
                    // a roof window lying in the slope: frame and glass stand 9 cm out of the roof
                    float c = it.a, v0 = it.b, hw = it.c * 0.5f;
                    Box(B, MatAtlas, w, c - hw, c + hw, v0, v0 + it.d, -0.04f, 0.09f, All, AtlasRoofWindow);
                    break;
                }
                case TAntenna:
                {
                    // a TV aerial on the ridge: mast with one or two Yagi booms
                    var t = Upright(w.o + w.e * it.a + w.s * it.b);
                    float h = it.c;
                    Box(B, MatAtlas, t, -0.022f, 0.022f, -0.35f, h, -0.022f, 0.022f, All, AtlasMetal);
                    int booms = it.f > 0.5f ? 2 : 1;
                    float rot = it.g;   // direction of the booms: rotate the frame about the mast
                    var tr = t; tr.e = new Vector3(Mathf.Cos(rot), 0f, Mathf.Sin(rot)); tr.n = new Vector3(-Mathf.Sin(rot), 0f, Mathf.Cos(rot));
                    for (int bm = 0; bm < booms; bm++)
                    {
                        float bv = h - 0.25f - bm * 0.6f;
                        Box(B, MatAtlas, tr, -0.012f, 0.012f, bv - 0.024f, bv, -0.75f, 0.75f, All, AtlasMetal);
                        for (int j = 0; j < 7; j++)
                        {
                            float dj = -0.66f + j * 0.22f, hl = 0.30f - j * 0.025f;
                            Box(B, MatAtlas, tr, -hl, hl, bv - 0.016f, bv - 0.006f, dj - 0.006f, dj + 0.006f, Front | Top | Bottom, AtlasMetal);
                        }
                    }
                    break;
                }
                case TDish:
                {
                    // a satellite dish on a short arm, facing south-south-east and 30 degrees up (Astra 19.2 E)
                    var basePt = P(w, it.a, it.b, 0f);
                    var t = Upright(basePt);
                    Box(B, MatAtlas, t, -0.02f, 0.02f, -0.05f, 0.62f, -0.02f, 0.02f, All, AtlasMetal);
                    var dir = new Vector3(0.15f, 0.50f, -0.85f).normalized;
                    var c0 = basePt + Vector3.up * 0.62f + dir * 0.04f;
                    var ax = Vector3.Cross(dir, Vector3.up).normalized; var ay = Vector3.Cross(ax, dir);
                    const int Seg = 14; const float R = 0.38f, Dp = 0.07f;
                    var mid = new Vector2(Mathf.Lerp(AtlasMetal.x, AtlasMetal.z, 0.5f), Mathf.Lerp(AtlasMetal.y, AtlasMetal.w, 0.5f));
                    var cBack = c0 - dir * Dp;
                    for (int i = 0; i < Seg; i++)
                    {
                        float a0 = Mathf.PI * 2f * i / Seg, a1 = Mathf.PI * 2f * (i + 1) / Seg;
                        Vector3 r0 = ax * Mathf.Cos(a0) + ay * Mathf.Sin(a0), r1 = ax * Mathf.Cos(a1) + ay * Mathf.Sin(a1);
                        Vector3 p0 = c0 + r0 * R, p1 = c0 + r1 * R;
                        Vector3 n0 = (dir + r0 * 0.35f).normalized, n1 = (dir + r1 * 0.35f).normalized;
                        Tri(B, MatAtlas, cBack, p0, p1, dir, n0, n1, dir, mid);
                        Tri(B, MatAtlas, cBack, p1, p0, -dir, -(dir - r1 * 0.35f).normalized, -(dir - r0 * 0.35f).normalized, -dir, mid);
                    }
                    // the feed arm and the LNB in front of the dish
                    var lnb = c0 + dir * 0.42f - ay * 0.05f;
                    var tl = Upright(lnb);
                    Box(B, MatAtlas, tl, -0.03f, 0.03f, -0.03f, 0.03f, -0.05f, 0.05f, All, AtlasMetal);
                    var start = c0 - ay * (R - 0.02f);
                    var an = (lnb - start).normalized;
                    var arm = new Wall { o = start, e = ax, n = an, s = Vector3.Cross(an, ax).normalized, k = 1f };
                    Box(B, MatAtlas, arm, -0.012f, 0.012f, -0.012f, 0.012f, 0f, (lnb - start).magnitude, All, AtlasMetal);
                    break;
                }
                case TRoofUnit:
                {
                    // an air conditioning or ventilation unit on a flat roof: grille on top, metal sides
                    float c = it.a, v0 = it.b, hw = it.c * 0.5f, depth = it.d, h = it.f;
                    Box(B, MatAtlas, w, c - hw, c + hw, v0, v0 + depth, -0.05f, h, Front, AtlasGrille);
                    Box(B, MatAtlas, w, c - hw, c + hw, v0, v0 + depth, -0.05f, h, Left | Right | Top | Bottom, AtlasMetal);
                    break;
                }
                case TQuoin:
                {
                    // ashlar blocks at a corner, long and short in turn; side +1: the corner is at the wall's end (u max)
                    float ue = it.a, v0 = it.b, v1 = it.c;
                    int side = (fl & FExtEnd) != 0 || it.d > 0f ? 1 : -1;
                    bool ext = (fl & FExtEnd) != 0;
                    const float h = 0.36f, joint = 0.025f, dq = 0.03f;
                    int row = 0;
                    for (float v = v0; v + h <= v1 + 0.01f; v += h + joint, row++)
                    {
                        bool longer = ((row + (side > 0 ? 0 : 1)) & 1) == 0;
                        float wq = (longer ? 0.52f : 0.30f) * ik;
                        float a, b;
                        if (side > 0) { a = ue - wq; b = ue + (ext ? dq * ik : 0f); }
                        else { a = ue - (ext ? dq * ik : 0f); b = ue + wq; }
                        Box(B, mat, w, a, b, v, v + h, -0.01f, dq, Front | Top | Bottom | (side > 0 ? Left : Right) | (ext ? (side > 0 ? Right : Left) : 0));
                    }
                    break;
                }
            }
        }

        // the profile of the cornice over the ground floor: three steps out of the wall
        static readonly float[] CorniceV = { 0f, 0.10f, 0.24f, 0.35f };
        static readonly float[] CorniceD = { 0.05f, 0.09f, 0.15f };

        // ---------------------------------------------------------------------------------------- streaming

        sealed class Cell
        {
            public readonly List<int> items = new List<int>();
            public Bounds bounds;
            public bool built, near;
            public int tris, verts;
            public GameObject go; public Mesh mesh; public MeshRenderer mr;
        }

        readonly Dictionary<int, Cell> nearCells = new Dictionary<int, Cell>(), farCells = new Dictionary<int, Cell>();
        readonly List<Cell> active = new List<Cell>(256);
        readonly List<(float, Cell)> queue = new List<(float, Cell)>(256);
        readonly Stack<(GameObject, Mesh, MeshRenderer)> pool = new Stack<(GameObject, Mesh, MeshRenderer)>();
        readonly Buffers buffers = new Buffers();
        readonly Material[][] matSets = new Material[1 << MatCount][];
        readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
        Vector3 lastCam = new Vector3(1e9f, 0f, 0f);
        bool ready;

        /// <summary>Cells with a mesh right now (tests, statistics).</summary>
        public int ActiveCells => active.Count;
        public int BuiltTriangles { get; private set; }
        int builtVerts, maxTris, maxVerts, maxCells, builds;
        double buildMs, maxBuildMs;

        void OnApplicationQuit()
        {
            if (!ready) return;
            // vertex: position, normal, tangent, uv = 48 bytes; indices 2 bytes (16 bit) each
            float mb = (maxVerts * 48f + maxTris * 6f) / (1024f * 1024f);
            Debug.Log($"FPV Sim: Fassadendetails – höchstens {maxCells} Zellen, {maxTris} Dreiecke, {maxVerts} Ecken (~{mb:F1} MB Meshdaten); " +
                      $"{builds} Zellen gebaut, im Mittel {(builds > 0 ? buildMs / builds : 0):F2} ms, längste {maxBuildMs:F2} ms");
        }

        static int Key(int x, int z) => ((x + 32768) << 16) | ((z + 32768) & 0xffff);

        void Awake()
        {
            // the run-off streaks below the sills (FacadeInput.hlsl) belong to this work too: off with the details
            Shader.SetGlobalFloat("_FPVNoRunoff", Disabled ? 1f : 0f);
            Shader.SetGlobalFloat(MppId, 0f);
            if (Disabled || !Init()) enabled = false;
        }

        static readonly int MppId = Shader.PropertyToID("_FPVFacadeDetailMpp");

        void OnDisable() => Shader.SetGlobalFloat(MppId, 0f);

        /// <summary>Reads the data and sorts the items into cells (Awake; tests call it in edit mode).</summary>
        public bool Init()
        {
            if (ready) return true;
            if (data == null || materials == null || materials.Length < MatCount) return false;
            if (!Read(data.bytes, out walls, out items)) { Debug.LogWarning("FPV Sim: Fassadendetails nicht lesbar"); return false; }
            for (int i = 0; i < items.Length; i++)
            {
                var p = Position(walls[items[i].wall], items[i]);
                bool near = IsNear(items[i].type);
                float cs = near ? NearCell : FarCell;
                var dict = near ? nearCells : farCells;
                int x = Mathf.FloorToInt(p.x / cs), z = Mathf.FloorToInt(p.z / cs);
                int key = Key(x, z);
                if (!dict.TryGetValue(key, out var cell))
                {
                    cell = new Cell { bounds = new Bounds(p, Vector3.zero), near = near };
                    dict[key] = cell;
                }
                cell.items.Add(i);
                cell.bounds.Encapsulate(p);
            }
            ready = true;
            return true;
        }

        void OnDestroy()
        {
            foreach (var c in active) if (c.mesh != null) Kill(c.mesh);
            while (pool.Count > 0) { var s = pool.Pop(); if (s.Item2 != null) Kill(s.Item2); }
        }

        static void Kill(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        void LateUpdate()
        {
            if (!ready) return;
            var cam = Camera.main;
            if (cam == null) return;
            Stream(cam.transform.position, false);
            // the facade shader stops raising its painted relief where the geometry stands (FacadeInput.hlsl): the
            // wall's metres per pixel at the edge of the near cells, seen square on
            float rn = nearRadius * Mathf.Max(0.3f, QualitySettings.lodBias);
            float h = Mathf.Max(1, cam.pixelHeight);
            Shader.SetGlobalFloat(MppId, rn * 2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / h);
        }

        /// <summary>Builds and drops cells for a camera at p; all at once after a jump or when forced.</summary>
        public void Stream(Vector3 p, bool force)
        {
            float bias = Mathf.Max(0.3f, QualitySettings.lodBias);
            float rn = nearRadius * bias, rf = farRadius * bias;
            bool jump = force || (p - lastCam).sqrMagnitude > 60f * 60f;
            lastCam = p;
            // drop what is out of reach (with some slack, so a cell does not flicker at the edge)
            for (int i = active.Count - 1; i >= 0; i--)
            {
                var c = active[i];
                bool near = c.near;
                float r = (near ? rn : rf) + (near ? NearCell : FarCell) * 0.5f;
                if (Dist(c.bounds, p) > r)
                {
                    Release(c);
                    active.RemoveAt(i);
                }
            }
            queue.Clear();
            Collect(nearCells, NearCell, p, rn);
            Collect(farCells, FarCell, p, rf);
            if (queue.Count == 0) return;
            queue.Sort(ByDistance.Instance);   // a shared comparer: sorting allocates nothing
            watch.Restart();
            foreach (var q in queue)
            {
                Build(q.Item2);
                if (!jump && watch.Elapsed.TotalMilliseconds > budgetMs) break;
            }
        }

        sealed class ByDistance : IComparer<(float, Cell)>
        {
            public static readonly ByDistance Instance = new ByDistance();
            public int Compare((float, Cell) a, (float, Cell) b) => a.Item1.CompareTo(b.Item1);
        }

        void Collect(Dictionary<int, Cell> cells, float cs, Vector3 p, float r)
        {
            int x0 = Mathf.FloorToInt((p.x - r) / cs), x1 = Mathf.FloorToInt((p.x + r) / cs);
            int z0 = Mathf.FloorToInt((p.z - r) / cs), z1 = Mathf.FloorToInt((p.z + r) / cs);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!cells.TryGetValue(Key(x, z), out var c) || c.built) continue;
                    float d = Dist(c.bounds, p);
                    if (d <= r) queue.Add((d, c));
                }
        }

        static float Dist(Bounds b, Vector3 p)
        {
            var q = b.ClosestPoint(new Vector3(p.x, b.center.y, p.z));
            return Vector2.Distance(new Vector2(q.x, q.z), new Vector2(p.x, p.z));
        }

        void Build(Cell c)
        {
            double t0 = watch.Elapsed.TotalMilliseconds;
            BuildCell(c);
            double dt = watch.Elapsed.TotalMilliseconds - t0;
            builds++; buildMs += dt; maxBuildMs = Math.Max(maxBuildMs, dt);
        }

        void BuildCell(Cell c)
        {
            var B = buffers;
            B.Clear();
            foreach (int i in c.items) Emit(B, walls[items[i].wall], items[i]);
            c.built = true;
            active.Add(c);
            if (B.V.Count == 0) return;
            GameObject go; Mesh mesh; MeshRenderer mr;
            if (pool.Count > 0) (go, mesh, mr) = pool.Pop();
            else
            {
                go = new GameObject("Fassadendetail");
                go.transform.SetParent(transform, false);
                mesh = new Mesh { name = "Fassadendetail" };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                mr = go.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
            mesh.Clear();
            mesh.indexFormat = B.V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(B.V); mesh.SetNormals(B.N); mesh.SetTangents(B.T); mesh.SetUVs(0, B.UV);
            int mask = 0, n = 0;
            for (int m = 0; m < MatCount; m++) if (B.I[m].Count > 0) { mask |= 1 << m; n++; }
            mesh.subMeshCount = n;
            int s = 0;
            for (int m = 0; m < MatCount; m++) if (B.I[m].Count > 0) mesh.SetTriangles(B.I[m], s++, false);
            mesh.RecalculateBounds();
            if (matSets[mask] == null)
            {
                var set = new Material[n]; int j = 0;
                for (int m = 0; m < MatCount; m++) if ((mask & (1 << m)) != 0) set[j++] = materials[m];
                matSets[mask] = set;
            }
            mr.sharedMaterials = matSets[mask];
            go.SetActive(true);
            c.go = go; c.mesh = mesh; c.mr = mr;
            c.tris = B.Triangles;
            BuiltTriangles += c.tris;
            builtVerts += B.V.Count;
            maxTris = Mathf.Max(maxTris, BuiltTriangles);
            maxVerts = Mathf.Max(maxVerts, builtVerts);
            maxCells = Mathf.Max(maxCells, active.Count);
            c.verts = B.V.Count;
        }

        void Release(Cell c)
        {
            c.built = false;
            if (c.go == null) return;
            BuiltTriangles -= c.tris; c.tris = 0;
            builtVerts -= c.verts; c.verts = 0;
            c.go.SetActive(false);
            pool.Push((c.go, c.mesh, c.mr));
            c.go = null; c.mesh = null; c.mr = null;
        }
    }
}
