using System.Collections.Generic;
using DSPCore;
using static ProjectOrbitalRing.ProjectOrbitalRing;
using ProjectOrbitalRing.Patches.Logic.AssemblerModule;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    /// <summary>公共仓库的共享开关或物品上限变化；开关传目标值，重复应用不会反向切换。</summary>
    public sealed class SyncOrbitalStorageSetting
    {
        /// <summary>0 表示共享开关，1 表示物品上限。</summary>
        public int Kind { get; set; }
        /// <summary>目标星球。</summary>
        public int PlanetId { get; set; }
        /// <summary>目标环索引。</summary>
        public int RingId { get; set; }
        /// <summary>共享开关对应的物流站。</summary>
        public int StationId { get; set; }
        /// <summary>物流站储物槽索引。</summary>
        public int Slot { get; set; }
        /// <summary>上限对应的物品。</summary>
        public int ItemId { get; set; }
        /// <summary>共享值为0或1；上限为非负整数，-1表示恢复默认。</summary>
        public int Value { get; set; }

        /// <summary>应用单项设置，不触碰库存数量。</summary>
        /// <param name="validateAgainstStock">主机校验环的完成状态和当前库存。</param>
        /// <returns>是否成功定位并更新设置。</returns>
        internal bool Apply(bool validateAgainstStock)
        {
            OrbitalRingStorage storage = MultiplayerSync.GetStorage(PlanetId, RingId, requireComplete: validateAgainstStock && Kind == 1);
            if (storage == null) return false;
            if (Kind == 1) {
                if (LDB.items.Select(ItemId) == null || Value < -1 || Value > OrbitalRingStorageCalculate.StorageHardLimit) return false;
                int limit = Value == -1 ? OrbitalRingStorageCalculate.GetDefaultItemStorageLimit(ItemId) : Value;
                return OrbitalRingStorageCalculate.TrySetItemStorageLimit(storage, ItemId, limit, validateAgainstStock);
            }
            if (Kind != 0 || Slot < 0 || Slot >= 5 || (Value != 0 && Value != 1) ||
                !storage.storageShare.TryGetValue(StationId, out StationStoreIsShares shares)) return false;
            shares[Slot] = Value == 1;
            EquatorRing ring = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(PlanetId).Rings[RingId];
            for (int i = 0; i < ring.Capacity; i++) {
                var pair = ring.GetPair(i);
                int other = pair.elevatorPoolId == StationId ? pair.OrbitalStationPoolId :
                    pair.OrbitalStationPoolId == StationId ? pair.elevatorPoolId : -1;
                if (other > 0 && storage.storageShare.TryGetValue(other, out StationStoreIsShares linked)) linked[Slot] = Value == 1;
            }
            return true;
        }
    }

    /// <summary>一次手动转移后的物品余额；自动搬运不逐帧广播。</summary>
    public sealed class SyncOrbitalStorageItem
    {
        /// <summary>目标星球。</summary>
        public int PlanetId { get; set; }
        /// <summary>目标环。</summary>
        public int RingId { get; set; }
        /// <summary>库存中的物品编号。</summary>
        public int ItemId { get; set; }
        /// <summary>该物品的当前数量。</summary>
        public int Count { get; set; }
        /// <summary>该物品携带的总增产点数。</summary>
        public int Inc { get; set; }
    }

    internal static partial class MultiplayerSync
    {
        private const string ModuleId = MODGUID + ".module";
        private const string SettingId = MODGUID + ".storage.setting";
        private const string BalanceId = MODGUID + ".storage.balance";
        private const string FarmId = MODGUID + ".farm";

        // 工厂加载期间，后到的仓库操作可能比 DSPCore 暂存的快照新。
        private static readonly Dictionary<int, long> StorageVersions = new Dictionary<int, long>();

        private static long StorageVersion(int planetId) => StorageVersions.TryGetValue(planetId, out long version) ? version : 0;

        private static long NextStorageVersion(int planetId) => StorageVersions[planetId] = StorageVersion(planetId) + 1;

        private static void RegisterStorage()
        {
            Multiplayer.RegisterPacket(ModuleId, MODGUID, (payload, context) => {
                if (!Multiplayer.IsClient || !context.SenderIsHost) return;
                Multiplayer.Read(payload, r => {
                    int planet = r.ReadInt32();
                    int assembler = r.ReadInt32();
                    int entity = r.ReadInt32();
                    var data = new AssemblerModuleData {
                        ItemId = r.ReadInt32(), ItemCount = r.ReadInt32(), ItemInc = r.ReadInt32(), NeedCount = r.ReadInt32()
                    };
                    if (data.ItemCount < 0 || data.ItemCount > 1 || data.ItemInc < 0 || data.ItemInc > data.ItemCount * 10 ||
                        data.NeedCount < 0 || data.NeedCount > 1 ||
                        !MultiplayerTransfers.TryGetAssembler(planet, assembler, out var factory) ||
                        factory.assemblerPool[assembler].entityId != entity) return;
                    AssemblerModulePatches.ApplyNetworkData(factory, assembler, data);
                });
            });
            Multiplayer.RegisterPacket(SettingId, MODGUID, (payload, context) => {
                if (!CanReceiveOperation(context)) return;
                Multiplayer.Read(payload, r => {
                    var setting = new SyncOrbitalStorageSetting {
                        Kind = r.ReadInt32(), PlanetId = r.ReadInt32(), RingId = r.ReadInt32(), StationId = r.ReadInt32(),
                        Slot = r.ReadInt32(), ItemId = r.ReadInt32(), Value = r.ReadInt32()
                    };
                    long version = r.ReadInt64();
                    if (Multiplayer.IsHost) {
                        if (setting.Apply(validateAgainstStock: true)) Send(setting);
                    } else if (version > StorageVersion(setting.PlanetId)) {
                        StorageVersions[setting.PlanetId] = version;
                        setting.Apply(validateAgainstStock: false);
                    }
                });
            });
            Multiplayer.RegisterPacket(BalanceId, MODGUID, (payload, context) => {
                if (!Multiplayer.IsClient || !context.SenderIsHost) return;
                Multiplayer.Read(payload, r => {
                    int planet = r.ReadInt32();
                    int ring = r.ReadInt32();
                    int item = r.ReadInt32();
                    int count = r.ReadInt32();
                    int inc = r.ReadInt32();
                    long version = r.ReadInt64();
                    if (version <= StorageVersion(planet) || count < 0 || inc < 0 || LDB.items.Select(item) == null) return;
                    StorageVersions[planet] = version;
                    var storage = GetStorage(planet, ring);
                    if (storage == null) return;
                    lock (storage.storageItem) {
                        if (count == 0) storage.storageItem.Remove(item);
                        else storage.storageItem[item] = new[] { count, inc };
                    }
                });
            });
            RegisterOperation(FarmId, ApplyFarmRecipe);
        }

        internal static void SendModule(int planet, int assembler, int entity, AssemblerModuleData module)
        {
            Multiplayer.SendPacket(ModuleId, w => {
                w.Write(planet);
                w.Write(assembler);
                w.Write(entity);
                w.Write(module.ItemId);
                w.Write(module.ItemCount);
                w.Write(module.ItemInc);
                w.Write(module.NeedCount);
            });
        }

        internal static void Send(SyncOrbitalStorageSetting setting)
        {
            if (!Multiplayer.IsMultiplayerActive) return;
            Multiplayer.SendPacket(SettingId, w => {
                w.Write(setting.Kind);
                w.Write(setting.PlanetId);
                w.Write(setting.RingId);
                w.Write(setting.StationId);
                w.Write(setting.Slot);
                w.Write(setting.ItemId);
                w.Write(setting.Value);
                w.Write(Multiplayer.IsHost ? NextStorageVersion(setting.PlanetId) : 0L);
            });
        }

        internal static void Send(SyncOrbitalStorageItem balance)
        {
            if (!Multiplayer.IsHost) return;
            Multiplayer.SendPacket(BalanceId, w => {
                w.Write(balance.PlanetId);
                w.Write(balance.RingId);
                w.Write(balance.ItemId);
                w.Write(balance.Count);
                w.Write(balance.Inc);
                w.Write(NextStorageVersion(balance.PlanetId));
            });
        }

        internal static void SendFarmRecipe(int planet, int assembler, int recipe) => SendOperation(FarmId, planet, w => {
            w.Write(assembler);
            w.Write(recipe);
        });

        private static bool ApplyFarmRecipe(int planet, System.IO.BinaryReader r)
        {
            int assembler = r.ReadInt32();
            int recipe = r.ReadInt32();
            if (recipe < 0 || (recipe != 0 && LDB.recipes.Select(recipe) == null) ||
                !MultiplayerTransfers.TryGetAssembler(planet, assembler, out var system)) return false;
            PlanetFactory factory = system.factory;
            int entityId = system.assemblerPool[assembler].entityId;
            if (factory.entityPool[entityId].protoId != ProtoID.I生态温室) return false;
            system.assemblerPool[assembler].SetRecipe(recipe, factory.entitySignPool);
            Patches.Logic.Farm.SyncFarmAssemblerRecipes.SyncRecipes(factory, assembler, false, false);
            return true;
        }
    }
}
