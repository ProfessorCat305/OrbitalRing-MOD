using System;
using System.IO;
using DSPCore;
using ProjectOrbitalRing.Patches.Logic;
using ProjectOrbitalRing.Patches.Logic.FullPowerMode;
using ProjectOrbitalRing.Patches.Logic.MegaAssembler;
using ProjectOrbitalRing.Patches.Logic.PlanetFocus;
using ProjectOrbitalRing.Patches.Logic.QuantumStorage;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    internal static partial class MultiplayerSync
    {
        private const string SlotsId = MODGUID + ".slots";
        private const string SlotId = MODGUID + ".slot";
        private const string FocusId = MODGUID + ".focus";
        private const string QuantumAddId = MODGUID + ".quantum.add";
        private const string QuantumRemoveId = MODGUID + ".quantum.remove";
        private const string QuantumOrbitId = MODGUID + ".quantum.orbit";
        private const string PowerNodeId = MODGUID + ".power.node";
        private const string PowerRemoveId = MODGUID + ".power.remove";
        private const string FullPowerId = MODGUID + ".power.full";

        private static void RegisterOperations()
        {
            RegisterOperation(SlotsId, (planet, r) => {
                int entity = r.ReadInt32();
                int count = r.ReadInt32();
                if (entity <= 0 || count != 16) return false;
                var slots = new SlotData[count];
                for (int i = 0; i < count; i++) slots[i] = ReadSlot(r);
                MegaAssemblerPatches.SyncSlots((planet, entity), slots);
                return true;
            });
            RegisterOperation(SlotId, (planet, r) => {
                int entity = r.ReadInt32();
                int index = r.ReadInt32();
                if (entity <= 0 || index < 0 || index >= 16) return false;
                MegaAssemblerPatches.SyncSlot((planet, entity), index, ReadSlot(r));
                return true;
            });
            RegisterOperation(FocusId, (planet, r) => {
                int index = r.ReadInt32();
                int focus = r.ReadInt32();
                if (index < 0 || index >= PlanetFocusPatches.FocusMaxCount || !PlanetFocusPatches.FocusIds.ContainsKey(focus)) return false;
                PlanetFocusPatches.SyncPlanetFocus(planet, index, focus);
                return true;
            });
            RegisterQuantum(QuantumAddId, QuantumStoragePatches.SyncNewQuantumStorage);
            RegisterQuantum(QuantumRemoveId, QuantumStoragePatches.SyncRemoveQuantumStorage);
            RegisterQuantum(QuantumOrbitId, QuantumStoragePatches.SyncQuantumStorageOrbitChange);
            RegisterOperation(PowerNodeId, (planet, r) => {
                int node = r.ReadInt32();
                if (node <= 0) return false;
                GlobalPowerSupplyPatches.SyncGlobalPowerSupplyNodeId(planet, node);
                return true;
            });
            RegisterOperation(PowerRemoveId, (planet, _) => {
                GlobalPowerSupplyPatches.SyncGlobalPowerSupplyRemoved(planet);
                return true;
            });
            RegisterOperation(FullPowerId, (planet, r) => {
                int generator = r.ReadInt32();
                if (generator <= 0) return false;
                FullPowerModePatches.ApplySync(planet, generator, r.ReadBoolean());
                return true;
            });
        }

        // 发起端已经执行过操作。主机只转发校验通过的包，跳过发起者。
        private static void RegisterOperation(string id, Func<int, BinaryReader, bool> apply)
        {
            Multiplayer.RegisterPacket(id, MODGUID, (payload, context) => {
                if (!CanReceiveOperation(context)) return;
                Multiplayer.Read(payload, r => {
                    int planet = r.ReadInt32();
                    if (GameMain.galaxy?.PlanetById(planet) == null || !apply(planet, r)) return;
                    if (Multiplayer.IsHost) Multiplayer.SendPacketToOthers(context.SenderPlayerId, id, payload);
                });
            });
        }

        private static bool CanReceiveOperation(MultiplayerPacketContext context) =>
            (Multiplayer.IsClient && context.SenderIsHost) ||
            (Multiplayer.IsHost && !context.SenderIsHost && context.SenderPlayerId != 0);

        private static void RegisterQuantum(string id, Action<int, int, int> apply)
        {
            RegisterOperation(id, (planet, r) => {
                int storage = r.ReadInt32();
                int orbit = r.ReadInt32();
                if (storage <= 0 || orbit < 1 || orbit > 10) return false;
                apply(planet, storage, orbit);
                return true;
            });
        }

        private static void SendOperation(string id, int planet, Action<BinaryWriter> write = null)
        {
            if (!Multiplayer.IsMultiplayerActive || Multiplayer.IsHandlingRemoteRequest) return;
            Multiplayer.SendPacket(id, w => {
                w.Write(planet);
                write?.Invoke(w);
            });
        }

        internal static void SendSlots(int planet, int entity, SlotData[] slots) => SendOperation(SlotsId, planet, w => {
            w.Write(entity);
            w.Write(slots.Length);
            foreach (var slot in slots) WriteSlot(w, slot);
        });

        internal static void SendSlot(int planet, int index, int entity, SlotData slot) => SendOperation(SlotId, planet, w => {
            w.Write(entity);
            w.Write(index);
            WriteSlot(w, slot);
        });

        private static void WriteSlot(BinaryWriter w, SlotData slot)
        {
            w.Write((int)slot.dir);
            w.Write(slot.beltId);
            w.Write(slot.storageIdx);
            w.Write(slot.counter);
        }

        private static SlotData ReadSlot(BinaryReader r) => new SlotData {
            dir = (IODir)r.ReadInt32(), beltId = r.ReadInt32(), storageIdx = r.ReadInt32(), counter = r.ReadInt32()
        };

        internal static void SendFocus(int planet, int index, int focus) => SendOperation(FocusId, planet, w => {
            w.Write(index);
            w.Write(focus);
        });

        internal static void AddQuantumStorage(int planet, int storage, int orbit) => SendQuantum(QuantumAddId, planet, storage, orbit);
        internal static void RemoveQuantumStorage(int planet, int storage, int orbit) => SendQuantum(QuantumRemoveId, planet, storage, orbit);
        internal static void ChangeQuantumOrbit(int planet, int storage, int orbit) => SendQuantum(QuantumOrbitId, planet, storage, orbit);

        private static void SendQuantum(string id, int planet, int storage, int orbit) => SendOperation(id, planet, w => {
            w.Write(storage);
            w.Write(orbit);
        });

        internal static void SendPowerNode(int planet, int node) => SendOperation(PowerNodeId, planet, w => w.Write(node));
        internal static void RemovePowerNodes(int planet) => SendOperation(PowerRemoveId, planet);

        internal static void SendFullPower(int planet, int generator, bool isOn) => SendOperation(FullPowerId, planet, w => {
            w.Write(generator);
            w.Write(isOn);
        });
    }
}
