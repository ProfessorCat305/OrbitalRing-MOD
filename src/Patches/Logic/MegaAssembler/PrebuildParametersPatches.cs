using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using DSPCore;
using ProjectOrbitalRing.Utils;

// ReSharper disable InconsistentNaming

namespace ProjectOrbitalRing.Patches.Logic.MegaAssembler
{
    internal static partial class MegaAssemblerPatches
    {
        private static readonly FieldInfo PrefabDesc_assemblerRecipeType_Field =
            AccessTools.Field(typeof(PrefabDesc), nameof(PrefabDesc.assemblerRecipeType));

        private static readonly MethodInfo MegaAssemblerPatches_ContainsRecipeTypeRevert_Method =
            AccessTools.Method(typeof(MegaAssemblerPatches), nameof(ContainsRecipeTypeRevert));

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ApplyPrebuildParametersToEntity))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> BuildingParameters_ApplyPrebuildParametersToEntity_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            matcher.MatchForward(false,
                new CodeMatch(OpCodes.Stfld, AccessTools.Field(typeof(AssemblerComponent), nameof(AssemblerComponent.forceAccMode))));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_3),
                new CodeInstruction(OpCodes.Ldarg, 5),
                new CodeInstruction(OpCodes.Call,
                    AccessTools.Method(typeof(MegaAssemblerPatches),
                        nameof(BuildingParameters_ApplyPrebuildParametersToEntity_Patch_Method))));

            return matcher.InstructionEnumeration();
        }

        public static void BuildingParameters_ApplyPrebuildParametersToEntity_Patch_Method(int entityId, int[] parameters,
            PlanetFactory factory)
        {
            // 旧蓝图在 2048 个整数的固定数组里保存端口，新蓝图由 DSPCore 分发。
            if (parameters == null || parameters.Length != 2048 || !IsMegaAssembler(factory, entityId)) return;

            SlotData[] slots = GetSlots(factory.planetId, entityId);
            const int num4 = 192;

            for (var index = 0; index < slots.Length; ++index)
            {
                slots[index].dir = (IODir)parameters[num4 + index * 4];
                slots[index].storageIdx = parameters[num4 + index * 4 + 1];
            }

            MultiplayerSync.SendSlots(factory.planetId, entityId, slots);
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.FromParamsArray))]
        [HarmonyBefore(DSPCorePlugin.PluginGuid)]
        [HarmonyPostfix]
        public static void BuildingParameters_FromParamsArray(ref BuildingParameters __instance, int[] _parameters)
        {
            if (__instance.type != BuildingType.Assembler) return;

            if (_parameters == null || _parameters.Length != 2048) return;

            if (__instance.parameters.Length < 2048) Array.Resize(ref __instance.parameters, 2048);

            Array.Copy(_parameters, __instance.parameters, 2048);
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.ToParamsArray))]
        [HarmonyBefore(DSPCorePlugin.PluginGuid)]
        [HarmonyPostfix]
        public static void BuildingParameters_ToParamsArray(ref BuildingParameters __instance, ref int[] _parameters, ref int _paramCount)
        {
            if (__instance.type != BuildingType.Assembler) return;

            if (__instance.parameters?.Length == 2048)
            {
                if (_parameters == null || _parameters.Length < 2048) Array.Resize(ref _parameters, 2048);

                Array.Copy(__instance.parameters, _parameters, 2048);
                _paramCount = 2048;
            }
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromFactoryObject))]
        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CopyFromBuildPreview))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> BuildingParameters_CopyFromFactoryObject_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));


            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brtrue);

            return matcher.InstructionEnumeration();
        }

        internal static void RegisterBlueprints()
        {
            Blueprints.Register(ProjectOrbitalRing.MODGUID + ".slots", ProjectOrbitalRing.MODGUID,
                CopySlots, PasteSlots, applyPrebuild: PasteSlots);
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

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.PasteToFactoryObject))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> BuildingParameters_PasteToFactoryObject_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(3).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            return matcher.InstructionEnumeration();
        }

        [HarmonyPatch(typeof(BuildingParameters), nameof(BuildingParameters.CanPasteToFactoryObject))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> BuildingParameters_CanPasteToFactoryObject_Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldfld, PrefabDesc_assemblerRecipeType_Field));

            matcher.Advance(3).InsertAndAdvance(new CodeInstruction(OpCodes.Call, MegaAssemblerPatches_ContainsRecipeTypeRevert_Method));

            matcher.SetOpcodeAndAdvance(OpCodes.Brfalse);

            return matcher.InstructionEnumeration();
        }
    }
}
