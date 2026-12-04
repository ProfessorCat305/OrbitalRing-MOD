using System.Collections.Concurrent;
using System.Collections.Generic;
using HarmonyLib;

// ReSharper disable InconsistentNaming
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable MemberCanBeInternal

namespace ProjectOrbitalRing.Patches.Logic.FullPowerMode
{
    /// <summary>
    /// 全功率发电模式的发电逻辑补丁。
    /// 原版在 PowerSystem.GameTick 里按 generaterRatio（电网负荷）缩放燃料设施的发电量，
    /// 发电量同时就是燃料燃烧量，所以电网有富余时燃料设施的燃烧速度会自动降低。
    /// 这里在原版 tick 结束后，给开启了全功率的燃料设施补烧「满功率产能 - 本帧已发电量」，
    /// 让它们无视电网负荷按满功率燃烧（多出来的电能不进入电网，只是被烧掉）。
    /// </summary>
    internal static class PowerSystemFullPowerModePatch
    {
        /// <summary>原版电力 tick 结束后补烧燃料，使开启了全功率的设施满功率燃烧。</summary>
        /// <param name="__instance">当前星球的电力系统。</param>
        [HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.GameTick))]
        [HarmonyPostfix]
        public static void PowerSystem_GameTick_Postfix(PowerSystem __instance)
        {
            if (__instance == null) return;

            PlanetData planet = __instance.planet;
            PlanetFactory factory = __instance.factory;
            if (planet == null || factory == null) return;

            int planetId = planet.id;

            if (!FullPowerModePatches.TryGetGenerators(planetId, out ConcurrentDictionary<int, bool> generators)) return;

            PowerGeneratorComponent[] genPool = __instance.genPool;
            if (genPool == null) return;

            int[] consumeRegister = GetConsumeRegister(factory);
            if (consumeRegister == null) return;

            foreach (KeyValuePair<int, bool> pair in generators) {
                int generatorId = pair.Key;

                if (generatorId <= 0 || generatorId >= genPool.Length) continue;

                ref PowerGeneratorComponent generator = ref genPool[generatorId];

                if (generator.id != generatorId) continue;
                if (!FullPowerModePatches.IsSupported(generator)) continue;
                if (!IsInNetwork(__instance, generator.networkId, generatorId)) continue;

                // capacityCurrentTick 是本帧满功率产能，generateCurrentTick 是本帧实际发电量（即已燃烧的燃料）。
                long remain = generator.capacityCurrentTick - generator.generateCurrentTick;
                if (remain <= 0L) continue;

                generator.GenEnergyByFuel(remain, consumeRegister);
            }
        }

        /// <summary>发电设施被拆除（设施id可能被复用）时清除全功率记录。</summary>
        /// <param name="__instance">当前星球的电力系统。</param>
        /// <param name="id">被拆除的发电设施id。</param>
        [HarmonyPatch(typeof(PowerSystem), nameof(PowerSystem.RemoveGeneratorComponent))]
        [HarmonyPostfix]
        public static void PowerSystem_RemoveGeneratorComponent_Postfix(PowerSystem __instance, int id)
        {
            if (__instance == null || id <= 0) return;

            PlanetData planet = __instance.planet;
            if (planet == null) return;

            FullPowerModePatches.RemoveLocal(planet.id, id);
        }

        /// <summary>
        /// 发电设施必须在本帧参与发电计算（出现在电网的发电机列表里），
        /// 才能保证 capacityCurrentTick / generateCurrentTick 是本帧的数据。
        /// </summary>
        private static bool IsInNetwork(PowerSystem powerSystem, int networkId, int generatorId)
        {
            PowerNetwork[] netPool = powerSystem.netPool;

            if (netPool == null || networkId <= 0 || networkId >= netPool.Length) return false;

            PowerNetwork network = netPool[networkId];

            // generators 由 list_sorted_add / list_sorted_merge 维护，是有序表
            return network != null && network.id == networkId && network.generators.BinarySearch(generatorId) >= 0;
        }

        /// <summary>取燃料消耗统计，与原版 PowerSystem.GameTick 里使用的是同一份。</summary>
        private static int[] GetConsumeRegister(PlanetFactory factory)
        {
            GameStatData statData = GameMain.statistics;

            if (statData == null) return null;

            ProductionStatistics production = statData.production;
            if (production == null) return null;

            FactoryProductionStat[] statPool = production.factoryStatPool;
            int factoryIndex = factory.index;

            if (statPool == null || factoryIndex < 0 || factoryIndex >= statPool.Length) return null;

            FactoryProductionStat productionStat = statPool[factoryIndex];

            return productionStat == null ? null : productionStat.consumeRegister;
        }
    }
}
