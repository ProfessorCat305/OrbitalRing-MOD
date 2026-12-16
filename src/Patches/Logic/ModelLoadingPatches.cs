using System.Collections.Generic;
using DSPCore;
using HarmonyLib;

namespace ProjectOrbitalRing.Patches.Logic
{
    public static class ModelLoadingPatches
    {
        // 旧版星环模型与其他模组共用编号段，按本模组登记的物品和旧模型组合识别。
        private static readonly Dictionary<int, short> LegacyModels = new Dictionary<int, short>();

        internal static void ResolveLegacyModels()
        {
            LegacyModels.Clear();
            var entries = ProtoIds.GetSnapshot().Entries;
            var models = new HashSet<int>();
            foreach (var entry in entries) {
                if (entry.OwnerModGuid == ProjectOrbitalRing.MODGUID && entry.Kind == ProtoKind.Model &&
                    entry.RuntimeId is >= 801 and <= 819) models.Add(entry.RuntimeId);
            }
            foreach (var entry in entries) {
                if (entry.OwnerModGuid != ProjectOrbitalRing.MODGUID || entry.Kind != ProtoKind.Item) continue;
                var item = LDB.items.Select(entry.RuntimeId);
                if (item != null && models.Contains(item.ModelIndex)) LegacyModels[item.ID] = (short)item.ModelIndex;
            }
        }

        private static void Migrate(int itemId, ref short modelIndex)
        {
            if (modelIndex is >= 501 and <= 519 && LegacyModels.TryGetValue(itemId, out short target) &&
                modelIndex + 300 == target && LDB.items.Select(itemId)?.ModelIndex == target)
                modelIndex = target;
        }

        [HarmonyPatch(typeof(PrebuildData), nameof(PrebuildData.Import))]
        [HarmonyPostfix, HarmonyAfter(DSPCorePlugin.PluginGuid)]
        public static void PrebuildData_Import(ref PrebuildData __instance) =>
            Migrate(__instance.protoId, ref __instance.modelIndex);

        [HarmonyPatch(typeof(EntityData), nameof(EntityData.Import))]
        [HarmonyPostfix, HarmonyAfter(DSPCorePlugin.PluginGuid)]
        public static void EntityData_Import(ref EntityData __instance) =>
            Migrate(__instance.protoId, ref __instance.modelIndex);

        [HarmonyPatch(typeof(BlueprintBuilding), nameof(BlueprintBuilding.Import))]
        [HarmonyPostfix, HarmonyAfter(DSPCorePlugin.PluginGuid)]
        public static void BlueprintBuilding_Import(BlueprintBuilding __instance) =>
            Migrate(__instance.itemId, ref __instance.modelIndex);
    }
}
