using UnityEditor;
using UnityEngine;

namespace Sam11.Editor
{
    /// <summary>art/에서 만든 모델과 그림을 들여올 때의 설정. 손으로 고치지 않는다.</summary>
    public sealed class ModelImport : AssetPostprocessor
    {
        /// <summary>가져오는 방식을 바꾸면 올린다. 그래야 이미 가져온 그림에도 적용된다.</summary>
        public override uint GetVersion() => 1;

        private void OnPreprocessModel()
        {
            if (!assetPath.Contains("/Art/Resources/Models/")) return;
            var importer = (ModelImporter)assetImporter;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.globalScale = 1;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            // 성 밖은 땅의 높이에 맞추느라 정점을 읽는다 (Castle.Surround).
            importer.isReadable = assetPath.Contains("/out_") || assetPath.Contains("/site_");
            importer.indexFormat = ModelImporterIndexFormat.Auto;
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/Resources/")) return;
            var importer = (TextureImporter)assetImporter;
            bool portrait = assetPath.Contains("/Portraits/");
            importer.sRGBTexture = portrait;
            importer.mipmapEnabled = true;
            // 초상화는 작게 줄여 보이므로, 줄인 그림의 붓선이 뭉개지지 않게 또렷한 쪽으로 만든다.
            importer.mipmapFilter = portrait ? TextureImporterMipFilter.KaiserFilter : TextureImporterMipFilter.BoxFilter;
            importer.mipMapBias = portrait ? -.6f : 0;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.wrapMode = assetPath.Contains("/Textures/") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = assetPath.Contains("/Textures/") ? 8 : 2;
            importer.textureCompression = assetPath.Contains("/Textures/") ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }
    }
}
