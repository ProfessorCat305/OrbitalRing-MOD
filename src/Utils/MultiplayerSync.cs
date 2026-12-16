using System.IO;
using DSPCore;
using ProjectOrbitalRing.Patches.Logic;
using ProjectOrbitalRing.Patches.Logic.AssemblerModule;
using ProjectOrbitalRing.Patches.Logic.Farm;
using ProjectOrbitalRing.Patches.Logic.FullPowerMode;
using ProjectOrbitalRing.Patches.Logic.MathematicalRateEngine;
using ProjectOrbitalRing.Patches.Logic.MegaAssembler;
using ProjectOrbitalRing.Patches.Logic.ModifyUpgradeTech;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;
using ProjectOrbitalRing.Patches.Logic.PlanetFocus;
using ProjectOrbitalRing.Patches.Logic.QuantumStorage;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    internal static partial class MultiplayerSync
    {
        internal const string PlanetDataId = MODGUID + ".planet";
        private const string GlobalId = MODGUID + ".global";
        private static int? hostOverflow;
        internal static int ProductOverflow => Multiplayer.IsClient && hostOverflow.HasValue ? hostOverflow.Value : ProductOverflowEntry.Value;

        internal static void Initialize(ModContext mod)
        {
            mod.RegisterModSyncWhenWorldReady(VERSION, Export, ImportWhenWorldReady);
            mod.RegisterPlanetData(PlanetDataId, ExportPlanet, ImportPlanet, autoSyncOnPlanetLoad: true);
            mod.RegisterPacket(GlobalId, (payload, context) => {
                if (Multiplayer.IsClient && context.SenderIsHost) Multiplayer.Read(payload, ApplyGlobal);
            });
            RegisterOperations(mod);
            RegisterStorage(mod);
            MultiplayerTransfers.RegisterPackets(mod);
            Multiplayer.OnSessionChanged(SessionChanged);
        }

        private static void SessionChanged(MultiplayerSessionState session)
        {
            // 玩家进出也会刷新会话，保留同一房间里尚未收到的回执。
            if (!session.IsActive) ResetSession();
        }

        internal static void Shutdown()
        {
            Multiplayer.OffSessionChanged(SessionChanged);
            ResetSession();
        }

        private static void ResetSession()
        {
            hostOverflow = null;
            StorageVersions.Clear();
            MultiplayerTransfers.Reset();
        }

        private static void Export(BinaryWriter w)
        {
            w.Write(ProductOverflowEntry.Value);
            // 房主在选星系界面开房时，尚无恒星光度等运行数据。
            if (GameMain.galaxy != null && !DSPGame.IsMenuDemo) WriteGlobal(w);
        }

        private static void WriteGlobal(BinaryWriter w)
        {
            w.Write(VersionNumber());
            Unlock_Save_Load.Export(w);
            StarGate.Export(w);
            EnergyCalculate.Export(w);
            GlobalPowerSupplyPatches.Export(w);
            MoonPatch.Export(w);
            FullPowerModePatches.Export(w);
        }

        private static void ImportWhenWorldReady(BinaryReader r)
        {
            hostOverflow = r.ReadInt32();
            if (r.BaseStream.Position < r.BaseStream.Length) ApplyGlobal(r);
        }

        internal static void BroadcastGlobal()
        {
            if (Multiplayer.IsHost && GameMain.isRunning) Multiplayer.SendPacket(GlobalId, WriteGlobal);
        }

        private static void ApplyGlobal(BinaryReader r)
        {
            int previousVersion = importVersion;
            try {
                importVersion = r.ReadInt32();
                Unlock_Save_Load.Import(r);
                StarGate.Import(r);
                EnergyCalculate.Import(r);
                GlobalPowerSupplyPatches.Import(r);
                MoonPatch.Import(r);
                FullPowerModePatches.Import(r);
                Unlock_Save_Load.ApplyImportedLuminosity();
            } finally {
                importVersion = previousVersion;
            }
        }

        private static byte[] ExportPlanet(int planetId)
        {
            if (!Multiplayer.IsHost || GameMain.galaxy?.PlanetById(planetId) == null)
                throw new InvalidDataException($"Invalid OrbitalRing planet request {planetId}");
            return Multiplayer.Write(w => {
                w.Write(StorageVersion(planetId));
                MegaAssemblerPatches.ExportPlanetData(planetId, w);
                PlanetFocusPatches.ExportPlanetFocus(planetId, w);
                QuantumStoragePatches.ExportPlanetQuantumStorage(planetId, w);
                w.Write(VersionNumber());
                OrbitalStationManager.Export(w, planetId);
                AssemblerModulePatches.ExportPlanetData(planetId, w);
                FarmAssembler.Export(w);
                InfiniteTank.Export(w);
            });
        }

        private static void ImportPlanet(int planetId, byte[] payload)
        {
            if (!Multiplayer.IsClient || GameMain.galaxy?.PlanetById(planetId)?.factory == null) return;
            Multiplayer.Read(payload, r => {
                long versionAtExport = r.ReadInt64();
                if (versionAtExport < StorageVersion(planetId)) {
                    Multiplayer.RequestPlanetData(PlanetDataId, planetId);
                    return;
                }
                MegaAssemblerPatches.ImportPlanetData(r);
                PlanetFocusPatches.ImportPlanetFocus(r);
                QuantumStoragePatches.ImportPlanetQuantumStorage(r);
                int version = r.ReadInt32();
                OrbitalStationManager.ImportPlanetData(r, planetId, version);
                AssemblerModulePatches.ImportPlanetData(planetId, r);
                FarmAssembler.Import(r);
                InfiniteTank.Import(r);
                StorageVersions[planetId] = versionAtExport;
            });
        }

        internal static OrbitalRingStorage GetStorage(int planetId, int ringId, bool requireComplete = false)
        {
            PlanetOrbitalRingData planet = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
            if (planet == null || ringId < 0 || ringId >= planet.Rings.Count) return null;
            EquatorRing ring = planet.Rings[ringId];
            return !requireComplete || ring.IsOneFull() ? ring.orbitalRingStorage : null;
        }
    }
}
