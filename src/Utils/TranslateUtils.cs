using DSPCore;
using UnityEngine;

namespace ProjectOrbitalRing.Utils
{
    internal static class TranslateUtils
    {
        public static string TranslateFromJson(this string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string language = Localization.Loaded ? null : CurrentLanguage().ToString();
            return ModResources.Translate(s, language, s);
        }

        private static int CurrentLanguage()
        {
            int selected = PlayerPrefs.GetInt("language", 0);
            if (selected > 2) return selected;
            switch (Application.systemLanguage) {
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional: return 2052;
                case SystemLanguage.French: return 1036;
                case SystemLanguage.German: return 1031;
                case SystemLanguage.Japanese: return 1041;
                case SystemLanguage.Korean: return 1042;
                case SystemLanguage.Spanish: return 3082;
                case SystemLanguage.Russian: return 1049;
                default: return 1033;
            }
        }
    }
}
