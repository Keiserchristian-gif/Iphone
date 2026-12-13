using UnityEditor;
using UnityEngine;

namespace FPVSim.EditorTools
{
    /// <summary>Importeinstellungen der synthetisierten Umgebungsklaenge (Resources/Umgebung): mono, Dauerbetten komprimiert im Speicher (spart etwa 45 MB), Einzelklaenge entpackt.</summary>
    public sealed class UmgebungImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Umgebung/")) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = true;
            imp.loadInBackground = true;
            imp.preloadAudioData = false;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            bool bett = name.EndsWith("_a") || name.EndsWith("_b") || name.StartsWith("seilbahn_") || name == "schiff_diesel";
            var s = imp.defaultSampleSettings;
            s.loadType = bett ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = bett ? 0.6f : 0.8f;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
        }
    }
}
