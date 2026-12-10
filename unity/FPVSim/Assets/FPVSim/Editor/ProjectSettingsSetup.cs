using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>Project settings the sim depends on, applied from code.</summary>
    public static class ProjectSettingsSetup
    {
        [MenuItem("FPV Sim/Projekteinstellungen anwenden")]
        public static void Apply()
        {
            Time.fixedDeltaTime = 0.001f;
            Time.maximumDeltaTime = 0.05f;
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
            Physics.bounceThreshold = 0.5f;

            PlayerSettings.productName = "FPV Sim Koblenz";
            PlayerSettings.companyName = "FPVSim";
            PlayerSettings.runInBackground = true;
            PlayerSettings.bakeCollisionMeshes = true;   // street, building and bridge colliders cooked at build time
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;

            // Input System + old input both active, so IMGUI and the new Input System coexist safely
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps.Length > 0)
            {
                var so = new SerializedObject(ps[0]);
                var p = so.FindProperty("activeInputHandler");
                if (p != null) { p.intValue = 2; so.ApplyModifiedProperties(); }
            }
            RenderSetup.Apply();   // render pipeline: edge smoothing, shadows, ambient occlusion, haze
            AssetDatabase.SaveAssets();
        }
    }
}
