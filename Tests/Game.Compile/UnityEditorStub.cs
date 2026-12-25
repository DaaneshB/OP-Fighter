// Just enough of UnityEditor for Game/Assets/Editor to compile here (the NuGet reference assemblies have no editor).
using UnityEngine;

namespace UnityEditor
{
    public class AssetImporter { }
    public enum TextureImporterType { Default }
    public enum TextureImporterNPOTScale { None }
    public enum TextureImporterCompression { Uncompressed }

    public class TextureImporter : AssetImporter
    {
        public TextureImporterType textureType { get; set; }
        public TextureImporterNPOTScale npotScale { get; set; }
        public bool mipmapEnabled { get; set; }
        public FilterMode filterMode { get; set; }
        public TextureWrapMode wrapMode { get; set; }
        public TextureImporterCompression textureCompression { get; set; }
        public bool alphaIsTransparency { get; set; }
        public bool sRGBTexture { get; set; }
        public int maxTextureSize { get; set; }
    }

    public class AssetPostprocessor
    {
        public string assetPath { get; }
        public AssetImporter assetImporter { get; }
    }
}
