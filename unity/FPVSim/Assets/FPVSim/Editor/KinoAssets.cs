using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Makes the material asset in Resources that carries the film mode's clay shader (FPVSim/KinoKlotz) into the built
    /// app: Unity leaves out a shader that no asset uses, and Kino.cs makes its material at runtime. Same trick as NachtlichtAssets.
    /// </summary>
    public static class KinoAssets
    {
        const string Dir = "Assets/FPVSim/Resources";

        public static void Ensure()
        {
            EnsureMat("FPVSim/KinoKlotz", "KinoKlotz");
            EnsureMat("FPVSim/KinoAccum", "KinoAccum");
        }

        static void EnsureMat(string shader, string name)
        {
            var sh = Shader.Find(shader);
            if (sh == null) return;
            string path = Dir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && m.shader == sh) return;
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/FPVSim", "Resources");
            if (m == null) AssetDatabase.CreateAsset(new Material(sh) { name = name }, path);
            else { m.shader = sh; EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets();
        }
    }
}
