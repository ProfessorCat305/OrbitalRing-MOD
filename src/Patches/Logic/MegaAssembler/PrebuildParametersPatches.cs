using System;
using HarmonyLib;
using DSPCore;
using ProjectOrbitalRing.Utils;

// ReSharper disable InconsistentNaming

namespace ProjectOrbitalRing.Patches.Logic.MegaAssembler
{
    internal static partial class MegaAssemblerPatches
    {
        private const int LegacyParameterCount = 2048;

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
        [HarmonyBefore(DSPCorePlugin.PluginGuid)]
        [HarmonyPostfix]
        private static void ApplyLegacySlots(int entityId, int[] parameters, PlanetFactory factory)
        {
            // 旧蓝图在 2048 个整数的固定数组里保存端口，新蓝图由 DSPCore 分发。
            if (parameters?.Length != LegacyParameterCount || !IsMegaAssembler(factory, entityId)) return;

            var slots = GetSlots(factory.planetId, entityId);
            const int slotOffset = 192;
            for (int i = 0; i < slots.Length; i++) {
                slots[i].dir = (IODir)parameters[slotOffset + i * 4];
                slots[i].storageIdx = parameters[slotOffset + i * 4 + 1];
            }

            MultiplayerSync.SendSlots(factory.planetId, entityId, slots);
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.FromParamsArray))]
        [HarmonyBefore(DSPCorePlugin.PluginGuid)]
        [HarmonyPostfix]
        public static void BuildingParameters_FromParamsArray(ref BuildingParameters __instance, int[] _parameters)
        {
            if (__instance.type != BuildingType.Assembler || _parameters?.Length != LegacyParameterCount) return;
            if (__instance.parameters.Length < LegacyParameterCount) Array.Resize(ref __instance.parameters, LegacyParameterCount);
            Array.Copy(_parameters, __instance.parameters, LegacyParameterCount);
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
        [HarmonyBefore(DSPCorePlugin.PluginGuid)]
        [HarmonyPostfix]
        public static void BuildingParameters_ToParamsArray(ref BuildingParameters __instance, ref int[] _parameters, ref int _paramCount)
        {
            if (__instance.type != BuildingType.Assembler || __instance.parameters?.Length != LegacyParameterCount) return;
            if (_parameters == null || _parameters.Length < LegacyParameterCount) Array.Resize(ref _parameters, LegacyParameterCount);
            Array.Copy(__instance.parameters, _parameters, LegacyParameterCount);
            _paramCount = LegacyParameterCount;
        }

        internal static void RegisterBlueprints(ModContext mod)
        {
            mod.Blueprint(mod.Guid + ".slots", CopySlots, PasteSlots, applyPrebuild: PasteSlots);
        }

        private static bool IsMegaAssembler(PlanetFactory factory, int entityId)
        {
            if (entityId <= 0 || entityId >= factory.entityPool.Length || factory.entityPool[entityId].id != entityId) return false;
            int id = factory.entityPool[entityId].assemblerId;
            var pool = factory.factorySystem.assemblerPool;
            return id > 0 && id < pool.Length && pool[id].id == id && pool[id].speed >= MegaAssemblerSpeed;
        }

        private static int[] CopySlots(PlanetFactory factory, int entityId)
        {
            if (!IsMegaAssembler(factory, entityId)) return null;
            var slots = GetSlots(factory.planetId, entityId);
            var data = new int[slots.Length * 2];
            for (int i = 0; i < slots.Length; i++) {
                data[i * 2] = (int)slots[i].dir;
                data[i * 2 + 1] = slots[i].storageIdx;
            }
            MultiplayerSync.SendSlots(factory.planetId, entityId, slots);
            return data;
        }

        private static void PasteSlots(PlanetFactory factory, int entityId, int[] data)
        {
            if (!IsMegaAssembler(factory, entityId)) return;
            var slots = GetSlots(factory.planetId, entityId);
            if (data.Length != slots.Length * 2) return;
            for (int i = 0; i < slots.Length; i++) {
                slots[i].dir = (IODir)data[i * 2];
                slots[i].storageIdx = data[i * 2 + 1];
            }
            MultiplayerSync.SendSlots(factory.planetId, entityId, slots);
        }
    }
}
