using UnityEditor;
using UnityEngine;

namespace FishShooter.EditorTools
{
    /// <summary>Keeps the soundtrack compressed in memory, so 11 long tracks do not balloon the game's memory.</summary>
    public class MusicImportSettings : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Music/") && !assetPath.Contains("/Resources/GameMusic/")) return;
            var imp = (AudioImporter)assetImporter;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.5f;
            imp.defaultSampleSettings = s;
            imp.loadInBackground = true;

            // Web build: lighter audio so the browser download stays small (the Mac editor keeps the settings above)
            var web = imp.GetOverrideSampleSettings("WebGL");
            web.loadType = AudioClipLoadType.CompressedInMemory;
            web.compressionFormat = AudioCompressionFormat.AAC;
            web.quality = 0.3f;
            imp.SetOverrideSampleSettings("WebGL", web);
        }
    }
}
