using UnityEditor;
using UnityEngine;

namespace Ayaz.EditorTools
{
    // Import settings for the Quaternius CC0 characters/animations, as their Unity setup guide describes.
    public class ImportRules : AssetPostprocessor
    {
        bool IsChar => assetPath.Contains("/Art/Anim/") || assetPath.Contains("_FullBody");

        void OnPreprocessModel()
        {
            var mi = (ModelImporter)assetImporter;
            if (assetPath.Contains("/Art/"))
            {
                mi.bakeAxisConversion = true;
                mi.isReadable = assetPath.Contains("/Art/Characters/");
            }
            if (IsChar)
            {
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = assetPath.Contains("/Art/Anim/");
            }
            if (assetPath.Contains("/Art/Characters/") && !assetPath.Contains("_FullBody"))
            {
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
            }
            if (assetPath.Contains("/Art/Weapons/"))
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
            }
        }

        void OnPreprocessAnimation()
        {
            if (!assetPath.Contains("/Art/Anim/")) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            for (int i = 0; i < clips.Length; i++)
            {
                bool loop = clips[i].name.EndsWith("_Loop");
                clips[i].loopTime = loop;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.Contains("/Art/") && !assetPath.Contains("/Resources/")) return;
            var ti = (TextureImporter)assetImporter;
            if (assetPath.Contains("_Normal") || assetPath.Contains("_nor."))
                ti.textureType = TextureImporterType.NormalMap;
            ti.maxTextureSize = assetPath.Contains("/Comic/") ? 2048 : 1024;
            if (assetPath.Contains("/Comic/")) { ti.textureType = TextureImporterType.Sprite; ti.mipmapEnabled = false; }
        }
    }
}
