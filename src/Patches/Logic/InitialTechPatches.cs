using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using ProjectOrbitalRing.Utils;

// ReSharper disable InconsistentNaming
// ReSharper disable RemoveRedundantBraces
// ReSharper disable LoopCanBePartlyConvertedToQuery
// ReSharper disable ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator

namespace ProjectOrbitalRing.Patches.Logic
{
    public static class InitialTechPatches
    {
        private static readonly List<int> InitialTechs = new List<int>
                                          {
                                              ProtoID.T戴森球计划,
                                              ProtoID.T科学理论,
                                          },
                                          BonusTechs = new List<int>
                                          {
                                          };

        [HarmonyPatch(typeof(GameData), nameof(GameData.SetForNewGame))]
        [HarmonyPostfix]
        public static void SetForNewGame(GameData __instance)
        {
            if (DSPGame.IsMenuDemo) { return; }

            __instance.history.recipeUnlocked.Remove(5);

            foreach (int tech in InitialTechs.Concat(BonusTechs))
            {
                if (__instance.history.TechUnlocked(tech)) { continue; }

                __instance.history.UnlockTech(tech);
            }
        }

        [HarmonyPatch(typeof(GameData), nameof(GameData.Import))]
        [HarmonyPostfix]
        public static void Import(GameData __instance)
        {
            if (DSPGame.IsMenuDemo) { return; }

            foreach (int tech in InitialTechs.Concat(BonusTechs))
            {
                if (__instance.history.TechUnlocked(tech)) { continue; }

                __instance.history.UnlockTech(tech);
            }

            foreach ((int key, TechState value) in __instance.history.techStates)
            {
                if (!value.unlocked) { continue; }

                TechProto techProto = LDB.techs.Select(key);

                if (techProto == null) { continue; }

                foreach (int t in techProto.UnlockRecipes) { __instance.history.UnlockRecipe(t); }
            }
        }

        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.DoBuyoutTech))]
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.DoStartTech))]
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.OnPointerEnter))]
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.OnPointerExit))]
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.OnPointerDown))]
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.OnOtherIconClick))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> UITechNode_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);
            matcher.MatchForward(true, new CodeMatch(OpCodes.Ldarg_0),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(UITechNode), nameof(UITechNode.techProto))),
                new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(Proto), nameof(Proto.ID))), new CodeMatch(OpCodes.Ldc_I4_1));

            matcher.SetInstructionAndAdvance(Transpilers.EmitDelegate<Func<int, bool>>(id => InitialTechs.Contains(id)));
            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse_S);

            return matcher.InstructionEnumeration();
        }

        // 原版在节点初始化时直接按科技等级读取元数据需求，早于前置判定。
        [HarmonyPatch(typeof(UITechNode), nameof(UITechNode.SetTechPrerequisite))]
        [HarmonyPrefix]
        public static bool UITechNode_Prerequisite_Prefix() => false;
    }
}
