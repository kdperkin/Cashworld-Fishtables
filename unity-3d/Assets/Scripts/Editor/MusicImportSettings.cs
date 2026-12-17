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
        }
    }
}
