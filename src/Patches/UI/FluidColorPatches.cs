using HarmonyLib;
using UnityEngine;
using ProjectOrbitalRing.Utils;

// ReSharper disable InconsistentNaming

namespace ProjectOrbitalRing.Patches.UI
{
    internal static class FluidColorPatches
    {
        [HarmonyPatch(typeof(UITankWindow), nameof(UITankWindow._OnUpdate))]
        [HarmonyPostfix]
        public static void UITankWindow_OnUpdate(UITankWindow __instance)
        {
            int tankId = __instance.tankId;

            TankComponent tankComponent = __instance.storage.tankPool[tankId];

            if (tankComponent.id != tankId) return;

            int fluidId = tankComponent.fluidId;
            if (fluidId == 6201 || fluidId == 7705) {
                __instance.exchangeAndColoring(Color.white);
                return;
            }

            if (IconDescUtils.IconDescs.TryGetValue(fluidId, out IconDescUtils.ModIconDesc value)) {
                __instance.exchangeAndColoring(value.Color);
            }
        }
    }
}
