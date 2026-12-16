using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

// ReSharper disable CommentTypo
// ReSharper disable InconsistentNaming
// ReSharper disable Unity.UnknownResource

namespace ProjectOrbitalRing.Patches.Logic.AddVein
{
    public static partial class AddVeinPatches
    {
        // 兼容补丁可能先于主插件安装，需为星环的存档编号预留空间。
        internal static sbyte VeinTypeCount => (sbyte)Math.Max((int)OrbitalVeins.Ice + 1, DSPCore.Veins.GetVeinTypeCount());

        // DSPCore.Preloader 在运行时添加这些字段，编译只需原版程序集。
        private static readonly AccessTools.FieldRef<PlanetData, Vector3> BirthPoint2 =
            AccessTools.FieldRefAccess<PlanetData, Vector3>("birthResourcePoint2");
        internal static readonly AccessTools.FieldRef<PlanetData, Vector3> BirthPoint3 =
            AccessTools.FieldRefAccess<PlanetData, Vector3>("birthResourcePoint3");
        internal static readonly AccessTools.FieldRef<PlanetData, Vector3> BirthPoint4 =
            AccessTools.FieldRefAccess<PlanetData, Vector3>("birthResourcePoint4");

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> PlanetAlgorithm_InitialVeins_Transpiler(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var matcher = new CodeMatcher(instructions);

            Type type = original.DeclaringType;

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldarg_0), new CodeMatch(OpCodes.Ldc_I4_2),
                new CodeMatch(OpCodes.Stfld, AccessTools.Field(type, "veinVectorCount")));

            matcher.InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AddVeinPatches), nameof(InitBirthVeinVectors))));

            matcher.Advance(1).SetOpcodeAndAdvance(OpCodes.Ldc_I4_5);

            matcher.MatchForward(true, new CodeMatch(OpCodes.Ldloc_S), new CodeMatch(OpCodes.Ldc_I4_2));

            matcher.SetOpcodeAndAdvance(OpCodes.Ldc_I4_5);

            return matcher.InstructionEnumeration();
        }

        public static void InitBirthVeinVectors(PlanetAlgorithm algorithm)
        {
            algorithm.veinVectorTypes[3] = EVeinType.Coal;
            algorithm.veinVectors[3] = BirthPoint3(algorithm.planet);
            algorithm.veinVectorTypes[4] = EVeinType.Stone;
            algorithm.veinVectors[4] = BirthPoint4(algorithm.planet);
        }


        [HarmonyPatch(typeof(PlanetData), nameof(PlanetData.GenBirthPoints), typeof(PlanetRawData), typeof(int))]
        [HarmonyPostfix]
        public static void PlanetData_GenBirthPoints_Postfix(PlanetData __instance, PlanetRawData rawData, int _birthSeed)
        {
            PlaceBirthResources(__instance, rawData, _birthSeed);
        }

        internal static void PlaceBirthResources(PlanetData planet, PlanetRawData rawData, int seed)
        {
            var dotNet35Random = new DotNet35Random(seed);
            Pose pose = planet.PredictPose(85.0);
            Vector3 sunDirection = Maths.QInvRotateLF(pose.rotation, planet.star.uPosition - (VectorLF3)pose.position * 40000.0);
            sunDirection.Normalize();
            Vector3 tangent = Vector3.Cross(sunDirection, Vector3.up).normalized;
            Vector3 bitangent = Vector3.Cross(tangent, sunDirection).normalized;
            const int attemptsPerSearch = 512;

            for (int attempt = 0; attempt < attemptsPerSearch * 2; attempt++)
            {
                float tangentOffset = (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.5f;
                float bitangentOffset = (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.5f;
                Vector3 candidate = sunDirection + tangentOffset * tangent + bitangentOffset * bitangent;
                // Coastlines can exclude every sun-facing layout for the complete set of birth resources.
                if (attempt >= attemptsPerSearch)
                {
                    candidate = new Vector3(
                        (float)(dotNet35Random.NextDouble() * 2.0 - 1.0),
                        (float)(dotNet35Random.NextDouble() * 2.0 - 1.0),
                        (float)(dotNet35Random.NextDouble() * 2.0 - 1.0));
                }
                candidate.Normalize();
                planet.birthPoint = candidate * (float)(planet.realRadius + 0.20000000298023224 + 1.4500000476837158);
                tangent = Vector3.Cross(candidate, Vector3.up).normalized;
                bitangent = Vector3.Cross(tangent, candidate).normalized;

                for (var index = 0; index < 10; ++index)
                {
                    Vector2 firstOffset = new Vector2((float)(dotNet35Random.NextDouble() * 2.0 - 1.0),
                        (float)(dotNet35Random.NextDouble() * 2.0 - 1.0)).normalized * 0.1f;
                    Vector2 secondOffset = Rotate(firstOffset, 120);
                    Modify(dotNet35Random, ref secondOffset);
                    Vector2 thirdOffset = Rotate(firstOffset, 240);
                    Modify(dotNet35Random, ref thirdOffset);
                    Vector2 stoneOffset = Rotate(firstOffset, 60);
                    Modify(dotNet35Random, ref stoneOffset);

                    Vector3 resourceDirection = candidate + firstOffset.x * tangent + firstOffset.y * bitangent;
                    planet.birthResourcePoint0 = resourceDirection.normalized;

                    resourceDirection = candidate + secondOffset.x * tangent + secondOffset.y * bitangent;
                    planet.birthResourcePoint1 = resourceDirection.normalized;

                    resourceDirection = candidate + thirdOffset.x * tangent + thirdOffset.y * bitangent;
                    BirthPoint2(planet) = resourceDirection.normalized;

                    resourceDirection = candidate + firstOffset.x * -2 * tangent + firstOffset.y * -2 * bitangent;
                    BirthPoint3(planet) = resourceDirection.normalized;

                    resourceDirection = candidate + stoneOffset.x * 2 * tangent + stoneOffset.y * 2 * bitangent;
                    BirthPoint4(planet) = resourceDirection.normalized;

                    if (QueryHeightsNear(rawData, tangent, bitangent, planet.realRadius, candidate, planet.birthResourcePoint0,
                        planet.birthResourcePoint1, BirthPoint2(planet), BirthPoint3(planet), BirthPoint4(planet)))
                    {
                        return;
                    }
                }
            }
        }


        internal static Vector2 Rotate(Vector2 v, float angle)
        {
            float delta = angle * Mathf.PI / 180;

            return new Vector2(v.x * Mathf.Cos(delta) - v.y * Mathf.Sin(delta), v.x * Mathf.Sin(delta) + v.y * Mathf.Cos(delta));
        }
        private static void Modify(DotNet35Random dotNet35Random, ref Vector2 vector)
        {
            vector.x += (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.006f;
            vector.y += (float)(dotNet35Random.NextDouble() * 2.0 - 1.0) * 0.006f;
        }

        private static bool QueryHeights(PlanetRawData rawData, float radius, params Vector3[] points)
        {
            return points.All(point => rawData.QueryHeight(point) > radius);
        }

        private static bool QueryHeightsNear(PlanetRawData rawData, Vector3 x_vector, Vector3 y_vector, float radius,
            params Vector3[] points)
        {
            // ReSharper disable once LoopCanBeConvertedToQuery
            foreach (Vector3 point in points)
            {
                Vector3 pos1 = point + x_vector * 0.03f;
                Vector3 pos2 = point - x_vector * 0.03f;
                Vector3 pos3 = point + y_vector * 0.03f;
                Vector3 pos4 = point - y_vector * 0.03f;

                if (!QueryHeights(rawData, radius, point, pos1, pos2, pos3, pos4)) return false;
            }

            return true;
        }

        [HarmonyPatch(typeof(BuildTool_Click), nameof(BuildTool_Click.CheckBuildConditions))]
        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm7), nameof(PlanetAlgorithm7.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> SinglePointVeins(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = instructions.ToList();
            var locals = original.GetMethodBody().LocalVariables;
            var isSinglePoint = AccessTools.Method(typeof(OrbitalVeins), nameof(OrbitalVeins.IsSinglePoint));
            bool baseAlgorithm = original.DeclaringType == typeof(PlanetAlgorithm);
            int comparison = 0;
            for (int i = 1; i + 1 < code.Count; i++) {
                if (!code[i].LoadsConstant((long)EVeinType.Oil) || !LoadsVeinType(code[i - 1])) continue;
                var branch = code[i + 1];
                bool equal = branch.opcode == OpCodes.Beq || branch.opcode == OpCodes.Beq_S;
                if (!equal && branch.opcode != OpCodes.Bne_Un && branch.opcode != OpCodes.Bne_Un_S && branch.opcode != OpCodes.Ceq) continue;

                // 基类的水下原油配额、深度判定和最后的放置分支只适用于原油。
                comparison++;
                if (baseAlgorithm && comparison is 1 or 3 or 6 or 12) continue;
                code[i].opcode = OpCodes.Call;
                code[i].operand = isSinglePoint;
                branch.opcode = branch.opcode == OpCodes.Ceq ? OpCodes.Nop : equal ? OpCodes.Brtrue : OpCodes.Brfalse;
            }
            if (comparison == 0 || (baseAlgorithm && comparison != 12))
                throw new InvalidOperationException($"{original.DeclaringType}.{original.Name} 的原油判定匹配异常，共 {comparison} 处。");
            return code;

            bool LoadsVeinType(CodeInstruction instruction)
            {
                if (instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field)
                    return field.FieldType == typeof(EVeinType);
                if (!instruction.IsLdloc() || original.DeclaringType == typeof(BuildTool_Click)) return false;
                if (instruction.operand is LocalBuilder local) return local.LocalType == typeof(EVeinType);
                int index = instruction.operand == null
                    ? instruction.opcode.Value - OpCodes.Ldloc_0.Value
                    : Convert.ToInt32(instruction.operand);
                return (uint)index < locals.Count && locals[index].LocalType == typeof(EVeinType);
            }
        }

        public static void EliminateMoonTitaniumFloating(PlanetAlgorithm algorithm, ref int floating)
        {
            if (algorithm.planet.star.id == 1) {
                if (algorithm.planet.index == 2) {
                    floating = 0;
                }
            }
        }

        public static bool EliminateMoonTitaniumSpotFloating(PlanetAlgorithm algorithm, int eVeinType)
        {
            if (algorithm.planet.star.id == 1) {
                if (algorithm.planet.index == 2) {
                    if ((EVeinType)eVeinType == EVeinType.Titanium) {
                        return true;
                    }
                }
            }
            return false;
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> PlanetAlgorithm_GenerateVeins_ForMoon_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);
            matcher.MatchForward(false, new CodeMatch(OpCodes.Conv_U1));
            object V_36 = matcher.Advance(3).Operand;
            object IL_06EA = matcher.Advance(5).Operand;
            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloc_S, V_36),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AddVeinPatches), nameof(EliminateMoonTitaniumSpotFloating))),
                new CodeInstruction(OpCodes.Brtrue, IL_06EA)
            );

            matcher.MatchForward(false, new CodeMatch(OpCodes.Ldc_I4, 15000));

            object V_59 = matcher.Advance(7).Operand; // 变量索引

            //matcher.MatchForward(false, new CodeMatch(OpCodes.Stloc_S), new CodeMatch(OpCodes.Ldc_I4_0));
            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloca_S, V_59),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AddVeinPatches), nameof(EliminateMoonTitaniumFloating),
                new System.Type[] {
                    typeof(PlanetAlgorithm),
                    typeof(int).MakeByRefType(),
                }
            )));
            return matcher.InstructionEnumeration();
        }

        public static void AddBirthGalaxyRareVein(PlanetAlgorithm algorithm, int[] array, float[] array2, float[] array3)
        {
            ApplyBirthGalaxyVeins(algorithm.planet.radius, algorithm.planet.index, algorithm.planet.star.id == 1,
                array, array2, array3);
        }

        internal static void ApplyBirthGalaxyVeins(float radius, int bodyIndex, bool birthStar,
            int[] array, float[] array2, float[] array3)
        {
            // 启动标题背景星系（Frame 5）早于 VFPreload 数据阶段执行，此时原版数组长度仍为 15。
            int minLength = (int)OrbitalVeins.Ice + 1;
            if (array == null || array2 == null || array3 == null
                || array.Length < minLength || array2.Length < minLength || array3.Length < minLength) {
                return;
            }
            // 月球的矿物削减
            if (radius == 100f) {
                array3[1] = 0.24f;
                array3[2] = 0.24f;
                array3[3] = 0.36f;
                array3[4] = 0.36f;
                array3[5] = 0.6f;
                array3[15] = 0.12f;
                array3[8] = 0.24f;
                array3[12] = 0.2f;
                array3[18] = 0.04f;
                array3[19] = 0.12f;
            }
            if (birthStar) {
                if (bodyIndex == 0) {
                    array[17] = 5;
                    array2[17] = 0.35f;
                    array3[17] = 0.5f;
                }
                if (bodyIndex == 2) {
                    array[4] = 3;
                    //array2[4] = 0.6f;
                    array3[4] = 0.035f;
                    array[19] = 12;
                    array2[19] = 1.0f;
                    array3[19] = 1.0f;
                }
                if (bodyIndex == 4) {
                    array[3] = 3;
                    array2[3] = 0.8f;
                    array3[3] = 1.2f;

                    array[5] = 8;
                    array2[5] = 0.7f;
                    array3[5] = 0.5f;

                    array[8] = 7;
                    array2[8] = 0.8f;
                    array3[8] = 0.9f;

                    array[10] = 2;
                    array2[10] = 0.2f;
                    array3[10] = 0.3f;

                    array[15] = 5;
                    array2[15] = 0.5f;
                    array3[15] = 0.5f;

                    array[17] = 4;
                    array2[17] = 0.2f;
                    array3[17] = 0.5f;

                    array[18] = 5;
                    array2[18] = 0.2f;
                    array3[18] = 0.6f;

                    array[19] = 12;
                    array2[19] = 1.0f;
                    array3[19] = 1.2f;
                }
            }
        }

        [HarmonyPatch(typeof(PlanetAlgorithm), nameof(PlanetAlgorithm.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm11), nameof(PlanetAlgorithm11.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm12), nameof(PlanetAlgorithm12.GenerateVeins))]
        [HarmonyPatch(typeof(PlanetAlgorithm13), nameof(PlanetAlgorithm13.GenerateVeins))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> ApplyBirthDistribution(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);
            matcher.MatchForward(false, new CodeMatch(OpCodes.Newarr));
            object spots = matcher.Advance(1).Operand;
            object counts = matcher.Advance(5).Operand;
            object richness = matcher.Advance(4).Operand;

            matcher.MatchForward(false, new CodeMatch(OpCodes.Stloc_S), new CodeMatch(OpCodes.Ldc_I4_0));
            matcher.Advance(1).InsertAndAdvance(new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloc_S, spots),
                new CodeInstruction(OpCodes.Ldloc_S, counts),
                new CodeInstruction(OpCodes.Ldloc_S, richness),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AddVeinPatches), nameof(AddBirthGalaxyRareVein))));
            return matcher.InstructionEnumeration();
        }
    }
}
