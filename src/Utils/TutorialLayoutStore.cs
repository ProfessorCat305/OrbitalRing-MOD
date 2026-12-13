using System;
using System.Collections.Generic;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    [Serializable]
    public class TutorialLayoutJson
    {
        public string LayoutFileName { get; set; }
        public string Layout { get; set; }
    }

    internal static class TutorialLayoutStore
    {
        private static readonly Dictionary<string, string> Layouts = LoadLayouts();

        internal static string Get(string layoutFileName)
        {
            if (string.IsNullOrEmpty(layoutFileName)) return null;

            return Layouts.TryGetValue(layoutFileName, out string layout) ? layout : null;
        }

        private static Dictionary<string, string> LoadLayouts()
        {
            var result = new Dictionary<string, string>();

            try {
                TutorialLayoutJson[] layouts = JsonHelper.GetJsonContent<TutorialLayoutJson>("tutorialLayouts");
                foreach (TutorialLayoutJson layout in layouts) {
                    if (layout == null || string.IsNullOrEmpty(layout.LayoutFileName) || string.IsNullOrEmpty(layout.Layout)) continue;

                    result[layout.LayoutFileName] = layout.Layout;
                }
            } catch (Exception e) {
                LogError($"Failed to load tutorialLayouts.json: {e}");
            }

            return result;
        }
    }
}
