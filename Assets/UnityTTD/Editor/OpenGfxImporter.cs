using UnityEditor;

/// <summary>Keeps the OpenGFX textures pixel-sharp: no smoothing, shrinking or compression.</summary>
public class OpenGfxImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/OpenGFX/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.filterMode = UnityEngine.FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096;
        importer.alphaIsTransparency = true;
    }
}
