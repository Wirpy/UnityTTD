using UnityEditor;

/// <summary>Keeps the OpenGFX textures pixel-sharp: no smoothing, shrinking or compression.
/// The ground gets mipmaps, so it does not shimmer when seen from far away.</summary>
public class OpenGfxImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/OpenGFX/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.filterMode = UnityEngine.FilterMode.Point;
        importer.mipmapEnabled = assetPath.EndsWith("/grass.png") || assetPath.EndsWith("/water.png");
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096;
        importer.alphaIsTransparency = true;
    }
}
