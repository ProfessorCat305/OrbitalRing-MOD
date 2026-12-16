using System.Collections.Generic;
using System.Linq;
using DSPCore;
using UnityEngine;
using static ProjectOrbitalRing.Utils.JsonHelper;

namespace ProjectOrbitalRing.Utils
{
    internal static class TranslateUtils
    {
        private static readonly Dictionary<string, Dictionary<string, string>> Strings =
            GetJsonContent<StringProtoJson>("strings").ToDictionary(value => value.Name, value => new Dictionary<string, string> {
                ["2052"] = value.ZHCN, ["1033"] = value.ENUS,
                ["1036"] = value.FRFR, ["1031"] = value.DEDE, ["1041"] = value.JAJP
            });

        internal static void RegisterStrings() => LocalizationTable.RegisterAll(Strings, ProjectOrbitalRing.MODGUID);

        public static string TranslateFromJson(this string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            if (!Strings.TryGetValue(s, out var translations)) return s;
            string language = CurrentLanguage().ToString();
            if (ModResources.TryTranslate(s, out string text, language)) return text;
            return translations.TryGetValue(language, out text) && !string.IsNullOrWhiteSpace(text) ? text : translations["1033"];
        }

        private static int CurrentLanguage()
        {
            if (Localization.Loaded) return Localization.CurrentLanguageLCID;
            int selected = PlayerPrefs.GetInt("language", 0);
            if (selected > 2) return selected;
            switch (Application.systemLanguage) {
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified:
                case SystemLanguage.ChineseTraditional: return 2052;
                case SystemLanguage.French: return 1036;
                case SystemLanguage.German: return 1031;
                case SystemLanguage.Japanese: return 1041;
                default: return 1033;
            }
        }
    }
}
