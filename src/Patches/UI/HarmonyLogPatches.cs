using System.Collections.Generic;
using BepInEx.Logging;

namespace ProjectOrbitalRing.Patches.UI
{
    internal class HarmonyLogListener : ILogListener
    {
        internal static readonly List<string> LogData = new List<string>();

        public void LogEvent(object sender, LogEventArgs eventArgs)
        {
            var s = eventArgs.Data.ToString();

            if ((eventArgs.Source.SourceName == "HarmonyX" || s.Contains("InvalidProgramException")) && eventArgs.Level == LogLevel.Error)
                LogData.Add(s);
        }

        public void Dispose() {}
    }

    public static class HarmonyLogPatches
    {
        internal static void ShowErrors()
        {
            while (HarmonyLogListener.LogData.Count > 0) {
                var error = HarmonyLogListener.LogData[0];
                HarmonyLogListener.LogData.RemoveAt(0);
                UIFatalErrorTip.instance.ShowError("Harmony throws an error when patching!", error);
            }
        }
    }
}
