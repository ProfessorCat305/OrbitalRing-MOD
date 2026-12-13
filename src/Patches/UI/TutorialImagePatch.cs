using System;
using HarmonyLib;
using ProjectOrbitalRing.Utils;
using UnityEngine;
using UnityEngine.UI;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Patches
{
    internal static class TutorialImagePatch
    {
        private const string TutorialSpritePrefix = "Assets/texpack/tutorial/";

        [HarmonyPatch(typeof(ImageParamParser), nameof(ImageParamParser.SetSprite))]
        [HarmonyPrefix]
        private static bool SetSpritePrefix(ImageParamParser __instance, string val)
        {
            if (__instance?.opImage == null || string.IsNullOrEmpty(val)) return true;

            string path = val.Trim();
            if (!path.StartsWith(TutorialSpritePrefix, StringComparison.Ordinal)) return true;

            string name = path.Substring("Assets/texpack/".Length);
            if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);

            Sprite sprite = null;
            try {
                sprite = TextureHelper.GetSprite(name);
            } catch (Exception e) {
                LogError($"Failed to load tutorial image {path}: {e}");
            }

            Image image = __instance.opImage.image;

            image.sprite = sprite;
            image.raycastTarget = false;
            image.preserveAspect = true;

            if (sprite == null) LogWarning($"Missing tutorial image: {path}");

            return false;
        }
    }
}
