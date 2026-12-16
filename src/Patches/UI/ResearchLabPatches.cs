using System.Collections.Generic;
using System.Reflection.Emit;
using DSPCore;
using HarmonyLib;
using ProjectOrbitalRing.Utils;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.UI
{
    internal static class ResearchLabPatches
    {
        internal static void Register(ModContext mod)
        {
            // 星环的两种扩展矩阵互为元数据来源，按单层换算保留旧科技的需求。
            var information = mod.AddMatrix(ProtoID.I信息矩阵, new Color32(255, 115, 1, 255));
            var electromagnetic = mod.AddMatrix(ProtoID.I电磁矩阵, new Color32(255, 11, 149, 255));
            information.SetMetadataEquivalent(ProtoID.I电磁矩阵).SetMetadataEquivalent(ProtoID.I能量矩阵);
            electromagnetic.SetMetadataEquivalent(ProtoID.I结构矩阵).SetMetadataEquivalent(ProtoID.I信息矩阵);
        }

        internal static void ConfigureLabShader()
        {
            for (int i = Matrices.VanillaCount; i < Matrices.Count && i + 1 < LabComponent.matrixShaderStates.Length; i++) {
                switch (Matrices.GetItemId(i)) {
                    case ProtoID.I信息矩阵: LabComponent.matrixShaderStates[i + 1] = 77777.2f; break;
                    case ProtoID.I电磁矩阵: LabComponent.matrixShaderStates[i + 1] = 88888.2f; break;
                }
            }
        }

        // 研究模式使用组合色，独立于科技元数据的换算关系。
        private static int CompositeColors(int itemId)
        {
            switch (itemId) {
                case ProtoID.I信息矩阵: return 3;
                case ProtoID.I电磁矩阵: return 12;
                default: return 0;
            }
        }

        private static int ResearchColors(int mask, TechProto tech)
        {
            if (mask != 32) return mask;
            int colors = 0;
            foreach (int item in tech.Items) {
                int composite = CompositeColors(item);
                if (composite != 0) colors |= composite;
                else if (Matrices.TryGetIndex(item, out int index) && index < 5) colors |= 1 << index;
                else return mask;
            }
            return colors;
        }

        // DSPCore 已映射槽位。组合矩阵要同时点亮多个基础方块。
        [HarmonyPatch(typeof(LabMatrixEffect), nameof(LabMatrixEffect.Update))]
        [HarmonyTranspiler, HarmonyAfter(DSPCorePlugin.PluginGuid)]
        private static IEnumerable<CodeInstruction> ShowCompositeCubes(IEnumerable<CodeInstruction> instructions)
        {
            return new CodeMatcher(instructions).MatchForward(false,
                    new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(LabMatrixEffect), nameof(LabMatrixEffect.techMatUse))),
                    new CodeMatch(OpCodes.Ldloc_S), new CodeMatch(OpCodes.Ldc_I4_1), new CodeMatch(OpCodes.Stelem_I1))
                .Advance(2).RemoveInstructions(2).Insert(Transpilers.EmitDelegate<System.Action<bool[], int>>((used, index) => {
                    int colors = index >= Matrices.VanillaCount && index < Matrices.Count ? CompositeColors(Matrices.GetItemId(index)) : 0;
                    if (colors == 0) used[index] = true;
                    for (int i = 0; colors != 0; i++, colors >>= 1) used[i] |= (colors & 1) != 0;
                })).InstructionEnumeration();
        }

        private static float ResearchSpeed(float speed, FactorySystem system, ref LabComponent lab)
        {
            int model = system.factory.entityPool[lab.entityId].modelIndex;
            return speed * PlanetFactory.PrefabDescByModelIndex[model].labResearchSpeed;
        }

        [HarmonyPatch(typeof(FactorySystem), nameof(FactorySystem.GameTickLabResearchMode))]
        [HarmonyTranspiler, HarmonyAfter(DSPCorePlugin.PluginGuid)]
        private static IEnumerable<CodeInstruction> ApplyLabModel(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);
            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(TechProto), nameof(TechProto.Items))));
            var tech = matcher.InstructionAt(-1);
            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(LabComponent), nameof(LabComponent.techShaderStates))))
                .Advance(2).InsertAndAdvance(new CodeInstruction(tech.opcode, tech.operand),
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ResearchLabPatches), nameof(ResearchColors))));
            matcher.MatchForward(false, new CodeMatch(OpCodes.Call, AccessTools.Method(typeof(LabComponent), nameof(LabComponent.InternalUpdateResearch))));
            var lab = matcher.InstructionAt(-8);
            matcher.Advance(-5).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(lab.opcode, lab.operand),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ResearchLabPatches), nameof(ResearchSpeed))));
            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(UILabWindow), nameof(UILabWindow._OnUpdate))]
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> ShowLabSpeed(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);
            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldc_R8, 600000.0)).Advance(-1)
                .InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0), Transpilers.EmitDelegate<System.Func<int, UILabWindow, int>>((ticks, window) =>
                    ticks / window.factorySystem.labPool[window.labId].recipeExecuteData.productCounts[0]));
            matcher.MatchForward(true, new CodeMatch(OpCodes.Ldfld, AccessTools.Field(typeof(GameHistoryData), nameof(GameHistoryData.techSpeed))),
                new CodeMatch(OpCodes.Conv_R4)).Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                Transpilers.EmitDelegate<System.Func<float, UILabWindow, float>>((speed, window) =>
                    ResearchSpeed(speed, window.factorySystem, ref window.factorySystem.labPool[window.labId])));
            return matcher.InstructionEnumeration();
        }
    }
}
