using UnityEditor;

namespace FPVSim.EditorTools
{
    /// <summary>
    /// Import settings for the cable car model from Blender (Art/Seilbahn/seilbahn_gondel.fbx, made by
    /// tools/seilbahn/export_unity.py): metres, the axis conversion baked into the meshes, normals as exported,
    /// readable meshes (SeilbahnBuilder copies them if the axis marker says so, and cooks the cabin's convex collider).
    /// </summary>
    public sealed class SeilbahnAssets : AssetPostprocessor
    {
        public const string Folder = "Assets/FPVSim/Art/Seilbahn";
        public const string Fbx = Folder + "/seilbahn_gondel.fbx";
        public const string Table = Folder + "/seilbahn_materialien.json";

        void OnPreprocessModel()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder + "/")) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.isReadable = true;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.meshOptimizationFlags = MeshOptimizationFlags.Everything;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.addCollider = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }
}
