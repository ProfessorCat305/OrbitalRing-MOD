using DSPCore;
using HarmonyLib;
using ProjectOrbitalRing.Utils;

namespace ProjectOrbitalRing.Patches.Logic.AddVein
{
    internal static partial class ModifyPlanetTheme
    {
        internal static void ModifyThemeVanilla(ThemeProto theme)
        {
            ModifyResources(theme);
            if (theme.PlanetType == EPlanetType.Gas) return;

            switch (theme.ID)
            {
                case 6:
                    theme.BriefIntroduction = "干旱荒漠介绍";
                    break;
                case 8:
                    theme.BriefIntroduction = "海洋丛林介绍";
                    break;
                case 9:
                    theme.WaterItemId = ProtoID.I岩浆;
                    break;
                case 10:
                    theme.BriefIntroduction = "冰原冻土介绍";
                    theme.WaterItemId = ProtoID.I甲烷;
                    theme.WaterHeight = -0.5f;
                    theme.Distribute = EThemeDistribute.Interstellar;
                    break;
                case 17:
                    theme.DisplayName = "黑海盐滩类型";
                    theme.displayName = theme.DisplayName.TranslateFromJson();
                    theme.WaterItemId = ProtoID.I原油;
                    theme.WaterHeight = 0f;
                    theme.Distribute = EThemeDistribute.Interstellar;
                    theme.oceanMat = LDB.themes.Select(8).oceanMat;
                    break;
                case 19:
                    theme.Wind = 8;
                    break;
                case 25:
                    theme.BriefIntroduction = "潘多拉沼泽介绍";
                    break;
            }
        }

        internal static void ModifyResources(ThemeProto theme)
        {
            if (theme.PlanetType == EPlanetType.Gas) {
                var items = theme.GasItems;
                var speeds = theme.GasSpeeds;
                if (items?.Length != 2 || speeds?.Length != 2) return;

                int second;
                if (items[0] == ProtoID.I可燃冰 && items[1] == ProtoID.I氢) second = ProtoID.I甲烷;
                else if (items[0] == ProtoID.I氢 && items[1] == ProtoID.I重氢) second = ProtoID.I重氢;
                else return;

                theme.SetGasGiantResources(new[] { ProtoID.I氢, second, ProtoID.I气云 },
                    new[] { speeds[0], speeds[1], speeds[1] / 18 + speeds[0] / 18 });
                return;
            }

            if (!ThemeDatas.TryGetValue(theme.ID, out var data)) return;
            for (int i = 0; i < data.VeinIndices.Length; i++) {
                theme.SetVeinDistribution(data.VeinIndices[i] + 1, data.VeinSpot[i], data.VeinCount[i], data.VeinOpacity[i]);
            }

            // 原版珍奇矿按主题内的槽位覆盖，新增珍奇矿直接按矿脉 ID 写入。
            for (int i = 0; i < data.VanillaRareIndices.Length; i++) {
                int slot = data.VanillaRareIndices[i];
                if (theme.RareVeins != null && slot < theme.RareVeins.Length)
                    SetRare(theme.RareVeins[slot], data.VanillaRareSettings, i * 4);
            }
            for (int i = 0; i < data.RareVeins.Length; i++) {
                SetRare(data.RareVeins[i], data.RareSettings, i * 4);
            }

            void SetRare(int id, float[] values, int offset) => theme.SetRareVein(id,
                values[offset], values[offset + 1], values[offset + 2], values[offset + 3]);
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.CalcWaterPercent))]
        [HarmonyPrefix]
        public static void PlanetAlgorithm_RegenerateTerrain(PlanetAlgorithm __instance)
        {
            PlanetData planet = __instance.planet;
            if (planet.waterItemId != ProtoID.I原油) return;
            var planetAlgorithm3 = new PlanetAlgorithm3();
            planetAlgorithm3.Reset(planet.seed, planet);
            planetAlgorithm3.GenerateTerrain(planet.mod_x, planet.mod_y);
        }
    }
}
