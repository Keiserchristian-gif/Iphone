using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Makes the material assets in Resources that carry the night shaders (FPVSim/Leuchte, FPVSim/Lichtpfuetze and FPVSim/Scheinwerfer)
    /// into the built app. Unity leaves out a shader that no asset uses, and the game makes its lamp materials at
    /// runtime, so without these the lamps would be missing from the app.
    /// </summary>
    [InitializeOnLoad]
    public static class NachtlichtAssets
    {
        const string Dir = "Assets/FPVSim/Resources";

        static NachtlichtAssets()
        {
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlayingOrWillChangePlaymode) Ensure(); };
        }

        public static void Ensure()
        {
            Make("Leuchte", "FPVSim/Leuchte");
            Make("Lichtpfuetze", "FPVSim/Lichtpfuetze");
            Make("Scheinwerfer", "FPVSim/Scheinwerfer");
        }

        static void Make(string name, string shaderName)
        {
            string path = Dir + "/" + name + ".mat";
            var sh = Shader.Find(shaderName);
            if (sh == null) return;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null && m.shader == sh) return;
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/FPVSim", "Resources");
            if (m == null)
            {
                m = new Material(sh) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(m, path);
            }
            else { m.shader = sh; EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets();
        }
    }
}
