using UnityEditor;
using UnityEngine;

namespace OPFighter.EditorTools
{
    /// <summary>
    /// Forces pixel-art import settings on every texture under Resources/Art, so a sheet dropped in by hand (or a
    /// regenerated .meta) still imports sharp and at its exact size: sprites.json cell rectangles are in sheet pixels.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter;
            t.textureType = TextureImporterType.Default;
            t.npotScale = TextureImporterNPOTScale.None;
            t.mipmapEnabled = false;
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.alphaIsTransparency = true;
            t.sRGBTexture = true;
            t.maxTextureSize = 4096;
        }
    }
}
