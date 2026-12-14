using System;
using FPVSim.Core;
using UnityEngine;

namespace FPVSim.Game
{
    /// <summary>
    /// The trees of tools/vegetation in Unity: per species and variant three meshes (LOD0 bark + leaves, LOD1/LOD2
    /// one submesh), the materials (bark per species, one leaf atlas for all, the impostor atlas) and the city's tree
    /// sites. Everything from Resources/Vegetation (Art/Vegetation/Resources/Vegetation): baeume.bytes,
    /// baumstandorte.bytes, laub_arten(_n).png, rinde_*(_n).jpg, baum_impostor(_n).png, material templates
    /// Baum.mat/BaumImpostor.mat (Editor/VegetationAssets.cs keeps them, so the shaders are in the built app).
    /// Loaded once; <see cref="Ready"/> is false if anything is missing, and the callers keep the old trees.
    /// </summary>
    public static class BaumBibliothek
    {
        public sealed class Typ
        {
            public Vegetation.TreeType data;
            public Mesh[] lods = new Mesh[3];
            public int index;
        }

        public static bool Ready { get; private set; }
        public static bool Tried { get; private set; }
        public static Vegetation.Library Library;
        public static Typ[] Types;
        public static Vegetation.Tree[] Sites;
        public static Material Leaves, Impostor;
        public static Material[] Bark;      // per species
        public static string Error;

        public static bool Load()
        {
            if (Tried) return Ready;
            Tried = true;
            try
            {
                var lib = Resources.Load<TextAsset>("Vegetation/baeume");
                var sites = Resources.Load<TextAsset>("Vegetation/baumstandorte");
                if (lib == null || sites == null) throw new Exception("Resources/Vegetation/baeume oder baumstandorte fehlt");
                Library = Vegetation.ReadLibrary(lib.bytes);
                Sites = Vegetation.ReadTrees(sites.bytes);
                Types = new Typ[Library.Types.Length];
                for (int i = 0; i < Types.Length; i++)
                {
                    var t = new Typ { data = Library.Types[i], index = i };
                    for (int l = 0; l < 3; l++) t.lods[l] = ToMesh(t.data.Lods[l], $"{Vegetation.SpeciesNames[t.data.Species]} {t.data.Variant + 1} LOD{l}");
                    Types[i] = t;
                }
                MakeMaterials();
                Ready = true;
                Debug.Log($"FPV Sim: Baumbibliothek – {Types.Length} Baumtypen, {Sites.Length} Standorte");
            }
            catch (Exception e)
            {
                Error = e.Message;
                Ready = false;
                Debug.LogWarning("FPV Sim: neue Bäume nicht geladen, die alten bleiben: " + e.Message);
            }
            return Ready;
        }

        static Mesh ToMesh(Vegetation.Lod lod, string name)
        {
            int n = lod.VertexCount;
            var v = new Vector3[n]; var nr = new Vector3[n]; var uv = new Vector2[n]; var c = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(lod.Positions[i * 3], lod.Positions[i * 3 + 1], lod.Positions[i * 3 + 2]);
                nr[i] = new Vector3(lod.Normals[i * 3], lod.Normals[i * 3 + 1], lod.Normals[i * 3 + 2]);
                uv[i] = new Vector2(lod.Uvs[i * 2], lod.Uvs[i * 2 + 1]);
                c[i] = new Color32(lod.Colors[i * 4], lod.Colors[i * 4 + 1], lod.Colors[i * 4 + 2], lod.Colors[i * 4 + 3]);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.SetColors(c);
            m.subMeshCount = lod.Triangles.Length;
            for (int s = 0; s < lod.Triangles.Length; s++)
            {
                var tri = new int[lod.Triangles[s].Length];
                for (int i = 0; i < tri.Length; i++) tri[i] = lod.Triangles[s][i];
                m.SetTriangles(tri, s, false);
            }
            m.RecalculateBounds();
            m.RecalculateTangents();
            m.UploadMeshData(true);
            return m;
        }

        static Material Template(string name, string shader)
        {
            var t = Resources.Load<Material>("Vegetation/" + name);
            if (t != null) return new Material(t) { enableInstancing = true };
            var sh = Shader.Find(shader);
            if (sh == null) throw new Exception("Shader " + shader + " fehlt");
            return new Material(sh) { enableInstancing = true };
        }

        static void MakeMaterials()
        {
            var atlas = Resources.Load<Texture2D>("Vegetation/laub_arten");
            var atlasN = Resources.Load<Texture2D>("Vegetation/laub_arten_n");
            if (atlas == null) throw new Exception("Vegetation/laub_arten fehlt");
            Leaves = Template("Baum", "FPVSim/Baum");
            Leaves.name = "Baum Laub";
            Leaves.SetTexture("_BaseMap", atlas);
            if (atlasN != null) Leaves.SetTexture("_BumpMap", atlasN);
            Leaves.SetFloat("_Cutoff", 0.45f);
            Leaves.SetFloat("_Cull", 0f);
            Leaves.SetFloat("_AlphaToMask", 1f);
            Leaves.SetFloat("_Translucency", 1f);
            Leaves.SetFloat("_BumpScale", 0.7f);
            Leaves.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;

            Bark = new Material[Vegetation.SpeciesNames.Length];
            for (int s = 0; s < Bark.Length; s++)
            {
                string key = Vegetation.SpeciesNames[s].ToLowerInvariant();
                var m = Template("Baum", "FPVSim/Baum");
                m.name = "Rinde " + Vegetation.SpeciesNames[s];
                var tex = Resources.Load<Texture2D>("Vegetation/rinde_" + key);
                var nrm = Resources.Load<Texture2D>("Vegetation/rinde_" + key + "_n");
                if (tex != null) m.SetTexture("_BaseMap", tex);
                if (nrm != null) m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_Cutoff", 0f);
                m.SetFloat("_Cull", 2f);
                m.SetFloat("_AlphaToMask", 0f);
                m.SetFloat("_Translucency", 0f);
                m.SetFloat("_Gloss", 0.06f);
                m.SetFloat("_BumpScale", 1.2f);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
                Bark[s] = m;
            }

            var imp = Resources.Load<Texture2D>("Vegetation/baum_impostor");
            var impN = Resources.Load<Texture2D>("Vegetation/baum_impostor_n");
            if (imp != null)
            {
                Impostor = Template("BaumImpostor", "FPVSim/BaumImpostor");
                Impostor.SetTexture("_BaseMap", imp);
                if (impN != null) Impostor.SetTexture("_NormalMap", impN);
                var lib = Library;
                Impostor.SetVector("_Grid", new Vector4(lib.ImpostorWidth / (float)lib.ImpostorFramePx, lib.ImpostorHeight / (float)lib.ImpostorFramePx, lib.ImpostorFrames, 0));
            }
        }

        /// <summary>The type index of a species and variant (or the species' first variant), -1 if none.</summary>
        public static int TypeOf(int species, int variant)
        {
            if (Types == null) return -1;
            int first = -1;
            for (int i = 0; i < Types.Length; i++)
            {
                if (Types[i].data.Species != species) continue;
                if (Types[i].data.Variant == variant) return i;
                if (first < 0) first = i;
            }
            return first >= 0 ? first : 0;
        }
    }
}
