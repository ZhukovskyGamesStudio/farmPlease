using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for generated placeholder art and sounds in Assets/Generated:
/// pixel-perfect sprites (point filter, no compression, 1 pixel = 1 unit like the UI) and small uncompressed sounds.
/// </summary>
public class GeneratedAssetsImporter : AssetPostprocessor {
    private const string ROOT = "Assets/Generated/";

    private void OnPreprocessTexture() {
        if (!assetPath.StartsWith(ROOT)) {
            return;
        }

        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.spritePixelsPerUnit = assetPath.Contains("/World/") ? 16 : 1;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteAlignment = assetPath.Contains("/World/") ? (int)SpriteAlignment.BottomCenter : (int)SpriteAlignment.Center;
        importer.SetTextureSettings(settings);
    }

    private void OnPreprocessAudio() {
        if (!assetPath.StartsWith(ROOT)) {
            return;
        }

        var importer = (AudioImporter)assetImporter;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.compressionFormat = AudioCompressionFormat.PCM;
        importer.defaultSampleSettings = settings;
    }
}
