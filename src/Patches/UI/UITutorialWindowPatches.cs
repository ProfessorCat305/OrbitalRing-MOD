using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using ProjectOrbitalRing.Utils;

namespace ProjectOrbitalRing.Patches
{
    public static class UITutorialWindowPatches
    {
        [HarmonyPatch(typeof(UITutorialWindow), nameof(UITutorialWindow.OnTutorialChange))] 
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> UITutorialWindow_Transpiler(
            IEnumerable<CodeInstruction> instructions,
            ILGenerator ilGenerator)
        {
            var matcher = new CodeMatcher(instructions, ilGenerator);
            
            /*
                string layoutStr = UILayoutParserManager.GetLayoutStr(UITutorialWindow.textFolder, this.tutorialProto.LayoutFileName);

                Ldarg_0
                Ldfld tutorialProto
                Call IsGenesisBookLayout
                Brfalse_S originalLogicLabel
                
                Ldarg_0
                Ldfld tutorialProto
                Call GetGenesisBookLayoutStr
                Br_S endLabel

                IL_0027: ldsfld       string UITutorialWindow::textFolder // originalLogicLabel
                IL_002c: ldarg.0      // this
                IL_002d: ldfld        class TutorialProto UITutorialWindow::tutorialProto
                IL_0032: ldfld        string TutorialProto::LayoutFileName
                IL_0037: call         string UILayoutParserManager::GetLayoutStr(string, string)
                IL_003c: stloc.0      // layoutStr // endLabel

             */
            
            matcher.MatchForward(false, new CodeMatch(OpCodes.Stloc_0));
            matcher.CreateLabelAt(matcher.Pos, out var endLabel);

            matcher.MatchBack(false, new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(typeof(UITutorialWindow), nameof(UITutorialWindow.textFolder))));
            matcher.CreateLabelAt(matcher.Pos, out var originalLogicLabel);
            
            // 插入预加载和判断
            matcher.InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(UITutorialWindow), nameof(UITutorialWindow.tutorialProto))),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UITutorialWindowPatches), nameof(IsOrbitalRingLayout))),
                new CodeInstruction(OpCodes.Brfalse_S, originalLogicLabel)
            );

            matcher.InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldfld, AccessTools.Field(typeof(UITutorialWindow), nameof(UITutorialWindow.tutorialProto))),
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(UITutorialWindowPatches), nameof(GetOrbitalRingLayoutStr))),
                new CodeInstruction(OpCodes.Br_S, endLabel)
            );

            return matcher.InstructionEnumeration();
        }

        public static bool IsOrbitalRingLayout(TutorialProto proto)
        {
            var layoutFileName = proto.LayoutFileName;
            
            return !string.IsNullOrEmpty(layoutFileName) && layoutFileName.StartsWith("orbitalring-tutorials-");
        }

        public static string GetOrbitalRingLayoutStr(TutorialProto proto)
        {
            string protoName = proto.Name;

            if (!protoName.EndsWith("标题")) return string.Empty;

            string bodyKey = protoName.Replace("标题", "前字");
            string title = protoName.TranslateFromJson();
            string body = bodyKey.TranslateFromJson();
            string template = TutorialLayoutStore.Get(proto.LayoutFileName);

            if (!string.IsNullOrEmpty(template)) {
                string layout = template
                   .Replace("{TITLE}", title)
                   .Replace("{BODY}", body);

                // {BODY2}、{BODY3}... 对应“前字2”“前字3”...，用于把图片插到段落之间。
                for (int i = 2; i <= 9; i++) {
                    string placeholder = $"{{BODY{i}}}";
                    if (!layout.Contains(placeholder)) continue;

                    string paragraphKey = protoName.Replace("标题", $"前字{i}");
                    layout = layout.Replace(placeholder, paragraphKey.TranslateFromJson());
                }

                return layout;
            }

            const string preText =
                "{$Text|fontsize=16;linespacing=1.1;textalignment=0,1;color=#FFFFFF52;material=UI/Materials/widget-text-alpha-5x-thick;margins=20,20,20,30}\n";

            const string postText =
                "{$Text|fontsize=14;linespacing=1.1;textalignment=0,1;color=#FFFFFF52;material=UI/Materials/widget-text-alpha-5x-thick;margins=20,20,20,20}\n";

            return $"{preText}{title}{postText}{body}";
        }
    }
}