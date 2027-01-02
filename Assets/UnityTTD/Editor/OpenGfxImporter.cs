using UnityEditor;

/// <summary>Keeps the OpenGFX and model textures pixel-sharp: no smoothing, shrinking or compression.
/// The ground gets mipmaps, so it does not shimmer when seen from far away.</summary>
public class OpenGfxImporter : AssetPostprocessor
{
    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Resources/OpenGFX/") && !assetPath.StartsWith("Assets/Resources/Models/")) return;
        var importer = (TextureImporter)assetImporter;
        importer.filterMode = UnityEngine.FilterMode.Point;
        importer.mipmapEnabled = assetPath.EndsWith("/grass.png") || assetPath.EndsWith("/water.png")
            || assetPath.EndsWith("/rough.png") || assetPath.EndsWith("/rocks.png") || assetPath.EndsWith("/stone.png")
            || assetPath.EndsWith("/crag.png") || assetPath.EndsWith("/bog.png") || assetPath.EndsWith("/heath.png") || (assetPath.EndsWith("/reeds.png") || assetPath.EndsWith("/heather.png"));
        // Thin leaves would fade away in the smaller copies without this.
        importer.mipMapsPreserveCoverage = (assetPath.EndsWith("/reeds.png") || assetPath.EndsWith("/heather.png"));
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.maxTextureSize = 4096;
        // The bog's alpha is a number for its shader, and its colours count where that is 0.
        importer.alphaIsTransparency = !assetPath.EndsWith("/bog.png");
    }

    /// <summary>The pixel font has one true size, and its letters no grey edges.</summary>
    private void OnPreprocessAsset()
    {
        if (!assetPath.StartsWith("Assets/Resources/Fonts/") || !(assetImporter is TrueTypeFontImporter font)) return;
        font.fontSize = 10;
        font.fontRenderingMode = FontRenderingMode.HintedRaster;
    }
}
