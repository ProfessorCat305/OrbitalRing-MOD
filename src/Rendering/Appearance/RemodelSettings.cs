using DSPCore;
using ProjectOrbitalRing.Utils;

namespace ProjectOrbitalRing.Rendering
{
    internal static class RemodelSettings
    {
        internal static bool Structure { get; private set; } = true;
        internal static bool Power { get; private set; } = true;
        internal static bool Accelerator { get; private set; } = true;
        internal static bool AirRail { get; private set; } = true;
        internal static bool RingBraces { get; private set; } = true;
        internal static bool FacilityAttachments { get; private set; } = true;
        internal static bool AnyTrack => Structure || Power || Accelerator;
        internal static int AttachmentTracks => (Structure ? 3 : 0) | (Accelerator ? 4 : 0) | (Power ? 8 : 0);

        internal static void Configure(OptionSection config)
        {
            Structure = Bind(config, "Structure", "OrbitalRing.Option.Remodel.Structure", "OrbitalRing.Option.Remodel.Structure.Desc");
            Power = Bind(config, "Power", "OrbitalRing.Option.Remodel.Power", "OrbitalRing.Option.Remodel.Power.Desc");
            Accelerator = Bind(config, "Accelerator", "OrbitalRing.Option.Remodel.Accelerator", "OrbitalRing.Option.Remodel.Accelerator.Desc");
            AirRail = Bind(config, "AirRail", "OrbitalRing.Option.Remodel.AirRail", "OrbitalRing.Option.Remodel.AirRail.Desc");
            RingBraces = Bind(config, "RingBraces", "OrbitalRing.Option.Remodel.RingBraces", "OrbitalRing.Option.Remodel.RingBraces.Desc");
            FacilityAttachments = Bind(config, "FacilityAttachments", "OrbitalRing.Option.Remodel.FacilityAttachments", "OrbitalRing.Option.Remodel.FacilityAttachments.Desc");
        }

        private static bool Bind(OptionSection config, string key, string nameKey, string descKey) =>
            config.BindBool(key, true, descKey.TranslateFromJson(), new OptionUi(DisplayName: nameKey) { Tooltip = descKey }).Value;
    }
}
