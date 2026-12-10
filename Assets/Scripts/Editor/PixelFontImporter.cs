using UnityEditor;

/// <summary>
/// Import settings for the game font in Assets/Resources/Fonts (Pixelify Sans, SIL OFL - see PixelifySans-OFL.txt):
/// a dynamic font that falls back to system fonts for the symbols it does not have (→ ★ ☆ ✓ ←).
/// </summary>
public class PixelFontImporter : AssetPostprocessor
{
    private void OnPreprocessAsset()
    {
        if (!(assetImporter is TrueTypeFontImporter importer)) return;
        if (!assetPath.Replace('\\', '/').Contains("/Resources/Fonts/")) return;
        importer.fontTextureCase = FontTextureCase.Dynamic;
        importer.includeFontData = true;
        importer.fontNames = new[] { "Pixelify Sans", "Arial", "Arial Unicode MS", "Apple Symbols", "Segoe UI Symbol" };
    }
}
