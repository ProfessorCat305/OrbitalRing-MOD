using HarmonyLib;
using ProjectOrbitalRing.Utils;
using UnityEngine.UI;

namespace ProjectOrbitalRing.Patches.Logic.MathematicalRateEngine
{
    internal class UI
    {
        private static Text starLabel, generationLabel;
        private static string originalStarLabel, originalGenerationLabel, originalTitle;
        private static int displayedStage;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIDEOverview), nameof(UIDEOverview._OnInit))]
        public static void InitOverview(UIDEOverview __instance)
        {
            displayedStage = 0;
            originalTitle = __instance.nameText?.text;
            starLabel = __instance.transform.Find("star-label")?.GetComponent<Text>();
            generationLabel = __instance.transform.Find("gen-label")?.GetComponent<Text>();
            originalStarLabel = starLabel?.text;
            originalGenerationLabel = generationLabel?.text;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UIDEOverview), nameof(UIDEOverview._OnFree))]
        public static void RestoreOverview(UIDEOverview __instance)
        {
            if (displayedStage == 0) return;
            if (__instance.nameText != null) __instance.nameText.text = originalTitle;
            if (starLabel != null) starLabel.text = originalStarLabel;
            if (generationLabel != null) generationLabel.text = originalGenerationLabel;
            displayedStage = 0;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIDEOverview), nameof(UIDEOverview._OnUpdate))]
        public static void UpdateOverview(UIDEOverview __instance)
        {
            var sphere = __instance.dysonSphere;
            var history = GameMain.history;
            if (!EnergyCalculate.IsEngine(sphere?.starData) || history == null) {
                RestoreOverview(__instance);
                return;
            }

            // 切换巨构时编辑器可以继续显示同一颗恒星，只在阶段发生变化时重写标签。
            int stage = !history.TechUnlocked(1802) ? 1 : !history.TechUnlocked(1952) ? 2 : !history.TechUnlocked(1960) ? 3 : 4;
            if (displayedStage != stage) {
                displayedStage = stage;
                string title = stage == 1 ? "???".Translate() : (stage == 2 ? "共鸣阵列" : "数学率引擎").TranslateFromJson();
                if (__instance.nameText != null) __instance.nameText.text = title + " " + sphere.starData.displayName;
                if (starLabel != null) starLabel.text = "引力系数".TranslateFromJson();
                if (generationLabel != null) generationLabel.text = stage == 1 ? "???".Translate() : (stage == 2 ? "引力共鸣" : "现实重构").TranslateFromJson();
            }
            if (__instance.genEnergyText == null) return;
            long energy = sphere.energyGenCurrentTick - sphere.energyReqCurrentTick;
            long second = EnergyCalculate.SecondLevelEnergy;
            __instance.genEnergyText.text = stage switch {
                1 => Capacity2Str(energy) + "?",
                2 => Capacity2Str(energy) + " g",
                3 => Capacity2Str(energy / 10000) + "休谟".TranslateFromJson(),
                _ => Capacity2Str((long)((second / 10000) * ((energy - second) / EnergyCalculate.ThirdLevelRatio))) + "休谟".TranslateFromJson()
            };
        }

        public static string Capacity2Str(long capacityPerSecond)
        {
            long midValue;
            string unitStr = "";
            if (capacityPerSecond >= 1000000000000000000)
            {
                midValue = capacityPerSecond / 1000000000000000;
                //return (midValue / 1000.0).ToString("G3") + " E";
                unitStr = " E";
            }
            else if (capacityPerSecond >= 1000000000000000)
            {
                midValue = capacityPerSecond / 1000000000000;
                //return (midValue / 1000.0).ToString("G3") + " P";
                unitStr = " P";
            }
            else if (capacityPerSecond >= 1000000000000)
            {
                midValue = capacityPerSecond / 1000000000;
                //return (midValue / 1000.0).ToString("G3") + " T";
                unitStr = " T";
            }
            else if (capacityPerSecond >= 1000000000)
            {
                midValue = capacityPerSecond / 1000000;
                //return (midValue / 1000.0).ToString("G3") + " G";
                unitStr = " G";
            }
            else if (capacityPerSecond >= 1000000)
            {
                midValue = capacityPerSecond / 1000;
                //return (midValue / 1000.0).ToString("G3") + " M";
                unitStr = " M";
            }
            else if (capacityPerSecond >= 1000)
            {
                midValue = capacityPerSecond;
                //return (midValue / 1000.0).ToString("G3") + " k";
                unitStr = " k";
            }
            else
            {
                return (capacityPerSecond + " ");
            }

            if (midValue >= 100000)
            {
                return (midValue / 1000) + unitStr;
            }

            if (midValue >= 10000)
            {
                return ((midValue / 100) / 10.0) + unitStr;
            }

            return ((midValue / 10) / 100.0) + unitStr;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIDELayerPanel), nameof(UIDELayerPanel.OnLayerAddClick))]
        public static void OnLayerAdded(UIDELayerPanel __instance)
        {
            WarnIfFull(__instance?.editor?.selection?.viewDysonSphere);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(DysonBlueprintData), nameof(DysonBlueprintData.FromBase64String))]
        public static void OnBlueprintImported(DysonSphere sphere, DysonBlueprintDataIOError __result)
        {
            if (__result == DysonBlueprintDataIOError.OK) WarnIfFull(sphere);
        }

        private static void WarnIfFull(DysonSphere sphere)
        {
            if (!EnergyCalculate.IsEngine(sphere?.starData) || GameMain.history?.TechUnlocked(1960) != false) return;
            // 三阶前建成的层在三阶无法再吸附游离帆。
            var layers = sphere.layersIdBased;
            if (layers == null || layers.Length <= 10) return;
            for (int i = 1; i <= 10; i++)
                if (layers[i] == null || layers[i].id == 0) return;
            UIMessageBox.Show("真通关三阶前粘贴蓝图标题".TranslateFromJson(), "真通关三阶前粘贴蓝图描述".TranslateFromJson(), "确定".TranslateFromJson(), 3, null);
        }
    }
}
