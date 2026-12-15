using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using DSPCore;

// ReSharper disable InconsistentNaming

namespace ProjectOrbitalRing.Patches.UI {
    public static class IconSetPatches {
        private static readonly HashSet<TechProto> UpgradeIcons = new HashSet<TechProto>();

        internal static void RegisterTech(TechProto tech)
        {
            if (tech.page == (int)TechPage.Upgrade) UpgradeIcons.Add(tech);
        }

        // 为星环物品保留图集空间，保留原版引导使用的升级图标。
        [HarmonyPatch(typeof(IconSet), nameof(IconSet.Create))]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> IconSet_Create_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var matcher = new CodeMatcher(instructions);

            // 定位跳转目标 (IL_05f8: brfalse      IL_06ff)
            // 注意这个能匹配到两个地方，需要的刚好是第一个地方
            matcher.MatchForward(false,
                new CodeMatch(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(TechProto), nameof(TechProto.iconSprite))));

            // 抓取 brfalse 指向的 Label
            var targetLabel = matcher.Clone().Advance(5).Operand;

            // 拿到存储的 techProto 局部变量
            var techProtoLocal = matcher.Clone().Advance(-1).Operand;

            // 在IL_05f8之后插入：if (IsInvalidTech(techProto)) goto targetLabel;
            matcher.Advance(6).InsertAndAdvance(new CodeInstruction(OpCodes.Ldloc, techProtoLocal), // 将 techProto 压栈
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(IconSetPatches), nameof(IsInvalidTech))), // 调用静态方法
                new CodeInstruction(OpCodes.Brtrue, targetLabel)
            );

            return matcher.InstructionEnumeration();
        }

        // 返回 true 表示需要跳转
        public static bool IsInvalidTech(TechProto proto)
        {
            if (proto == null) return false;

            if (proto.ID > 2100 && proto.ID < 2106) return false;

            switch (proto.ID) {
                case 2701:
                case 2902:
                case 2904:
                case 3508:
                case 3509:
                case 3510:
                    return false;
            }

            return UpgradeIcons.Contains(proto) && proto.page == (int)TechPage.Upgrade;
        }
    }
}
