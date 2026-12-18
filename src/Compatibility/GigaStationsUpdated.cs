using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using DSPCore;

namespace ProjectOrbitalRing.Compatibility
{
    internal static class GigaStationsUpdated
    {
        internal const string GUID = "org.kremnev8.plugin.GigaStationsUpdated";

        private static readonly Harmony HarmonyPatch = new Harmony("ProjectOrbitalRing.Compatibility." + GUID);

        internal static void Awake()
        {
            if (!Chainloader.PluginInfos.TryGetValue(GUID, out PluginInfo pluginInfo)) return;

            Assembly assembly = pluginInfo.Instance.GetType().Assembly;

            Type type = assembly.GetType("GigaStations.GigaStationsPlugin");

            HarmonyPatch.Patch(AccessTools.Method(type, "AddGigaCollector"), null, null,
                new HarmonyMethod(typeof(GigaStationsUpdated), nameof(AddGigaCollector_Transpiler)));

            ProtoRegistration.Data(ProjectOrbitalRing.MODGUID, _ => AdjustStationProtos(),
                after: new[] { GUID }, priority: 100);
        }

        private static void AdjustStationProtos()
        {
            var pending = ProtoRegistration.GetByPhase(CoreDataPhase.Data)
                .Where(entry => entry.OwnerModGuid == GUID && entry.StableId == null).Select(entry => entry.Proto);
            foreach (RecipeProto proto in pending.OfType<RecipeProto>())
            {
                switch (proto.ID)
                {
                    case 410:
                        proto.ID = 430;
                        proto.Type = (ERecipeType)Utils.ERecipeType.Assemble;
                        break;

                    case 411:
                        proto.ID = 431;
                        proto.Type = (ERecipeType)Utils.ERecipeType.Assemble;
                        break;

                    case 412:
                        proto.ID = 432;
                        proto.Type = (ERecipeType)Utils.ERecipeType.Assemble;
                        break;
                }
            }

            foreach (ItemProto proto in pending.OfType<ItemProto>())
            {
                switch (proto.ID)
                {
                    case 2110:
                        proto.BuildIndex = 1207;
                        break;

                    case 2111:
                        proto.BuildIndex = 1208;
                        break;

                    case 2112:
                        proto.BuildIndex = 1209;
                        proto.DescFields = new[]
                        {
                            18, 32, 1, 40,
                        };
                        break;
                }
            }
        }

        public static IEnumerable<CodeInstruction> AddGigaCollector_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            matcher.MatchForward(false,
                new CodeMatch(OpCodes.Stfld, AccessTools.Field(typeof(PrefabDesc), nameof(PrefabDesc.workEnergyPerTick))));

            matcher.SetAndAdvance(OpCodes.Call, AccessTools.Method(typeof(GigaStationsUpdated), nameof(SetWorkEnergyPerTick)));

            return matcher.InstructionEnumeration();
        }

        public static void SetWorkEnergyPerTick(PrefabDesc desc, long workEnergyPerTick) => desc.workEnergyPerTick = 0;
    }
}
