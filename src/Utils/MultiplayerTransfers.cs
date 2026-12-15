using System.Collections.Generic;
using DSPCore;
using static ProjectOrbitalRing.ProjectOrbitalRing;
using ProjectOrbitalRing.Patches.Logic;
using ProjectOrbitalRing.Patches.Logic.AssemblerModule;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    /// <summary>仅协调玩家与插件、共享空间之间的实物转移；自动生产和搬运仍由各端计算。</summary>
    internal static class MultiplayerTransfers
    {
        internal const int InstallModule = 0;
        internal const int RemoveModule = 1;
        internal const int DepositStorage = 2;
        internal const int WithdrawStorage = 3;
        internal const int ReplaceModule = 4;
        private const string RequestPacketId = MODGUID + ".transfer.request";
        private const string ResultId = MODGUID + ".transfer.result";
        private static long nextRequest;
        private static readonly HashSet<long> Pending = new HashSet<long>();

        internal static void RegisterPackets()
        {
            Multiplayer.RegisterPacket(RequestPacketId, MODGUID, (payload, context) => {
                if (!Multiplayer.IsHost || context.SenderIsHost || context.SenderPlayerId == 0) return;
                Multiplayer.Read(payload, r => {
                    var request = new OrbitalRingItemRequest {
                        RequestId = r.ReadInt64(), Kind = r.ReadInt32(), PlanetId = r.ReadInt32(), TargetId = r.ReadInt32(),
                        EntityId = r.ReadInt32(), ItemId = r.ReadInt32(), Count = r.ReadInt32(), Inc = r.ReadInt32(),
                        LevelDelta = r.ReadInt32(), ToHand = r.ReadBoolean()
                    };
                    if (request.RequestId <= 0 || request.Kind < InstallModule || request.Kind > ReplaceModule) return;
                    SendResult(context.SenderPlayerId, Execute(request));
                });
            });
            Multiplayer.RegisterPacket(ResultId, MODGUID, (payload, context) => {
                if (!Multiplayer.IsClient || !context.SenderIsHost) return;
                Multiplayer.Read(payload, r => Receive(new OrbitalRingItemResult {
                    RequestId = r.ReadInt64(), ItemId = r.ReadInt32(), Count = r.ReadInt32(), Inc = r.ReadInt32(), ToHand = r.ReadBoolean()
                }));
            });
        }

        private static void SendResult(ushort player, OrbitalRingItemResult result)
        {
            Multiplayer.SendPacketToPlayer(player, ResultId, w => {
                w.Write(result.RequestId);
                w.Write(result.ItemId);
                w.Write(result.Count);
                w.Write(result.Inc);
                w.Write(result.ToHand);
            });
        }

        /// <summary>丢弃结束会话的请求。未收到回执时不擅自退款，避免已在主机入库的物品被复制。</summary>
        internal static void Reset() => Pending.Clear();

        /// <summary>处理联机界面的插件点击；返回 true 时调用方不再执行本地取放。</summary>
        /// <param name="factory">目标工厂。</param>
        /// <param name="assemblerId">制造台编号。</param>
        /// <param name="player">实际操作者。</param>
        /// <returns>是否已由联机流程接管。</returns>
        internal static bool ClickModule(FactorySystem factory, int assemblerId, Player player)
        {
            if (!Multiplayer.IsMultiplayerActive) return false;
            if (player == null) return true;
            if (player.inhandItemId == 0 || player.inhandItemCount <= 0) {
                Remove(factory, assemblerId, player, true);
            } else {
                Install(factory, assemblerId, player, false, null);
            }
            return true;
        }

        /// <summary>预留本端插件实物，由主机决定能否安装；拒绝部分按回执返还。</summary>
        /// <param name="factory">目标工厂。</param>
        /// <param name="assemblerId">制造台编号。</param>
        /// <param name="player">实际操作者。</param>
        /// <param name="fromPackage">是否沿用原版从背包取物的方式。</param>
        /// <param name="bundle">原版快捷填充携带的物品包。</param>
        internal static void Install(FactorySystem factory, int assemblerId, Player player, bool fromPackage, ItemBundle bundle)
        {
            if (Multiplayer.IsHandlingRemoteRequest || !TryGetAssembler(factory?.planet.id ?? 0, assemblerId, out _)) return;
            ref AssemblerComponent assembler = ref factory.assemblerPool[assemblerId];
            AssemblerModuleData data = AssemblerModulePatches.GetAssemblerModuleData(factory, assemblerId);
            int required = AssemblerModulePatches.GetModuleId(assembler.recipeId);
            int itemId = player.inhandItemId;
            if (itemId != required && !(required == 7617 && itemId == 7618)) {
                UIRealtimeTip.Popup("不相符的物品".TranslateFromJson());
                return;
            }
            if (data.ItemCount > 0) {
                UIRealtimeTip.Popup("栏位已满".TranslateFromJson());
                return;
            }
            int count = 1;
            player.TakeItemFromPlayer(ref itemId, ref count, out int inc, fromPackage, bundle);
            if (count <= 0) return;
            Submit(new OrbitalRingItemRequest {
                Kind = InstallModule, PlanetId = factory.planet.id, TargetId = assemblerId,
                EntityId = assembler.entityId, ItemId = itemId, Count = count, Inc = inc, ToHand = true
            }, player);
        }

        /// <summary>卸下插件；远端建筑操作的返还由主机送给包作者，不使用主机玩家背包。</summary>
        /// <param name="factory">目标工厂。</param>
        /// <param name="assemblerId">制造台编号。</param>
        /// <param name="player">本地操作时的玩家。</param>
        /// <param name="toHand">是否优先返还至手持槽。</param>
        internal static void Remove(FactorySystem factory, int assemblerId, Player player, bool toHand)
        {
            if (!TryGetAssembler(factory?.planet.id ?? 0, assemblerId, out _)) return;
            var request = new OrbitalRingItemRequest {
                Kind = RemoveModule, PlanetId = factory.planet.id, TargetId = assemblerId,
                EntityId = factory.assemblerPool[assemblerId].entityId, ToHand = toHand
            };
            if (Multiplayer.IsHandlingRemoteRequest) {
                ushort author = Multiplayer.RemoteRequestAuthor;
                if (!Multiplayer.IsHost || author == 0) return;
                SendResult(author, Execute(request));
            } else {
                Submit(request, player);
            }
        }

        /// <summary>用背包中相邻等级的插件替换建筑内插件；发起端预留新插件，主机确认并返还旧插件。</summary>
        /// <param name="factory">目标工厂。</param>
        /// <param name="assemblerId">制造台编号。</param>
        /// <param name="player">实际操作者。</param>
        /// <param name="levelDelta">等级差：正数升级，负数降级。</param>
        internal static void SwapModule(FactorySystem factory, int assemblerId, Player player, int levelDelta)
        {
            if (Multiplayer.IsHandlingRemoteRequest || player == null) return;
            if (!TryGetAssembler(factory?.planet.id ?? 0, assemblerId, out _)) return;
            if (!AssemblerModulePatches.TryGetAssemblerModuleData(factory, assemblerId, out AssemblerModuleData data) ||
                data.ItemId == 0 || data.ItemCount != 1) return;
            if (!ModuleUpgradeTable.TryGetTarget(data.ItemId, levelDelta, out int targetItemId)) return;

            // 先在发起端预留新插件，主机拒绝时整包按回执退回，避免复制物品。
            int itemId = targetItemId;
            int count = 1;
            player.package.TakeTailItems(ref itemId, ref count, out int inc, false);
            if (count < 1) return; // 收集目标时已按背包数量过滤，这里只处理并发消耗的情况
            Submit(new OrbitalRingItemRequest {
                Kind = ReplaceModule, PlanetId = factory.planet.id, TargetId = assemblerId,
                EntityId = factory.assemblerPool[assemblerId].entityId,
                ItemId = itemId, Count = count, Inc = inc, LevelDelta = levelDelta, ToHand = false
            }, player);
        }

        /// <summary>预留手持物品，由主机决定共享空间实际接收的数量。</summary>
        /// <param name="planetId">目标星球。</param>
        /// <param name="ringId">目标环。</param>
        /// <param name="player">实际操作者。</param>
        internal static void Deposit(int planetId, int ringId, Player player)
        {
            if (Multiplayer.IsHandlingRemoteRequest) return;
            int itemId = player.inhandItemId;
            int count = player.inhandItemCount;
            player.TakeItemFromPlayer(ref itemId, ref count, out int inc, false, null);
            if (count <= 0) return;
            Submit(new OrbitalRingItemRequest {
                Kind = DepositStorage, PlanetId = planetId, TargetId = ringId,
                ItemId = itemId, Count = count, Inc = inc, ToHand = true
            }, player);
        }

        internal static void Withdraw(int planetId, int ringId, int itemId, int count, Player player)
        {
            if (count <= 0) return;
            Submit(new OrbitalRingItemRequest {
                Kind = WithdrawStorage, PlanetId = planetId, TargetId = ringId,
                ItemId = itemId, Count = count, ToHand = true
            }, player);
        }

        /// <summary>发送有回执的操作；主机本地操作复用相同执行路径。</summary>
        /// <param name="request">已预留实物的请求，或无需预留的取出请求。</param>
        /// <param name="player">本地操作者。</param>
        private static void Submit(OrbitalRingItemRequest request, Player player)
        {
            request.RequestId = ++nextRequest;
            if (Multiplayer.IsClient) {
                Pending.Add(request.RequestId);
                bool sent = Multiplayer.SendPacket(RequestPacketId, w => {
                    w.Write(request.RequestId);
                    w.Write(request.Kind);
                    w.Write(request.PlanetId);
                    w.Write(request.TargetId);
                    w.Write(request.EntityId);
                    w.Write(request.ItemId);
                    w.Write(request.Count);
                    w.Write(request.Inc);
                    w.Write(request.LevelDelta);
                    w.Write(request.ToHand);
                }, MultiplayerSendTarget.Host);
                if (!sent && Pending.Remove(request.RequestId) && request.Kind != WithdrawStorage) {
                    Deliver(new OrbitalRingItemResult {
                        ItemId = request.ItemId, Count = request.Count, Inc = request.Inc, ToHand = request.ToHand
                    }, player);
                }
            } else {
                Deliver(Execute(request), player);
            }
        }

        /// <summary>主机执行一次实物操作，返回未接收的预留物或取出的插件。</summary>
        /// <param name="request">玩家提交的操作。</param>
        /// <returns>只交给操作者的物品回执。</returns>
        internal static OrbitalRingItemResult Execute(OrbitalRingItemRequest request)
        {
            var result = new OrbitalRingItemResult {
                RequestId = request.RequestId, ItemId = request.ItemId,
                Count = request.Count, Inc = request.Inc, ToHand = request.ToHand
            };
            if (request.Count < 0 || request.Inc < 0 || (long)request.Inc > (long)request.Count * 10) {
                result.Count = 0;
                result.Inc = 0;
                return result;
            }
            if (request.Kind == DepositStorage) {
                DepositIntoStorage(request, result);
                return result;
            }
            if (request.Kind == WithdrawStorage) {
                WithdrawFromStorage(request, result);
                return result;
            }
            if (!TryGetAssembler(request.PlanetId, request.TargetId, out FactorySystem factory) ||
                factory.assemblerPool[request.TargetId].entityId != request.EntityId) return result;
            AssemblerModuleData data = AssemblerModulePatches.GetAssemblerModuleData(factory, request.TargetId);
            if (request.Kind == InstallModule) {
                ref AssemblerComponent assembler = ref factory.assemblerPool[request.TargetId];
                int required = AssemblerModulePatches.GetModuleId(assembler.recipeId);
                if (request.Count != 1 || data.ItemCount != 0 ||
                    !Patches.UI.UIAssemblerWindowPatch.ShouldModuleButtonActive(assembler.recipeType, assembler.recipeId, assembler.speed) ||
                    (request.ItemId != required && !(required == 7617 && request.ItemId == 7618))) return result;
                AssemblerModulePatches.ApplyNetworkData(factory, request.TargetId, new AssemblerModuleData {
                    ItemId = request.ItemId, ItemCount = 1, ItemInc = request.Inc, NeedCount = 1
                });
                result.Count = 0;
                result.Inc = 0;
            } else if (request.Kind == RemoveModule) {
                result.ItemId = data.ItemId;
                result.Count = data.ItemCount;
                result.Inc = data.ItemInc;
                AssemblerModulePatches.ApplyNetworkData(factory, request.TargetId, new AssemblerModuleData { NeedCount = data.NeedCount });
            } else if (request.Kind == ReplaceModule) {
                // 只接受“用同一条升级链上的相邻等级替换”，并把旧插件作为回执返还给发起端。
                if (request.LevelDelta == 0 || request.Count != 1 || request.ItemId == 0 ||
                    data.ItemId == 0 || data.ItemCount != 1 ||
                    !ModuleUpgradeTable.TryGetTarget(data.ItemId, request.LevelDelta, out int targetItemId) ||
                    targetItemId != request.ItemId) return result;

                int oldItemId = data.ItemId;
                int oldItemCount = data.ItemCount;
                int oldItemInc = data.ItemInc;
                AssemblerModulePatches.ApplyNetworkData(factory, request.TargetId, new AssemblerModuleData {
                    ItemId = request.ItemId, ItemCount = 1, ItemInc = request.Inc,
                    NeedCount = data.NeedCount > 0 ? data.NeedCount : 1
                });
                result.ItemId = oldItemId;
                result.Count = oldItemCount;
                result.Inc = oldItemInc;
                result.ToHand = false;
            } else {
                return result;
            }
            AssemblerModulePatches.BroadcastModule(factory, request.TargetId);
            return result;
        }

        private static void DepositIntoStorage(OrbitalRingItemRequest request, OrbitalRingItemResult result)
        {
            OrbitalRingStorage storage = MultiplayerSync.GetStorage(request.PlanetId, request.TargetId, requireComplete: true);
            int itemId = TheMountainMovingMappings.GetOreId(request.ItemId);
            if (storage == null || request.Count == 0 || LDB.items.Select(itemId) == null) return;

            int remainingCount = request.Count;
            int remainingInc = request.Inc;
            SyncOrbitalStorageItem balance;
            lock (storage.storageItem) {
                if (OrbitalRingStorageCalculate.DepositItem(storage, request.ItemId, ref remainingCount, ref remainingInc) == 0) return;
                result.Count = remainingCount;
                result.Inc = remainingInc;
                balance = ReadStorageBalance(request, storage, itemId);
            }
            MultiplayerSync.Send(balance);
        }

        private static void WithdrawFromStorage(OrbitalRingItemRequest request, OrbitalRingItemResult result)
        {
            result.Count = 0;
            result.Inc = 0;
            OrbitalRingStorage storage = MultiplayerSync.GetStorage(request.PlanetId, request.TargetId, requireComplete: true);
            if (storage == null || request.Count == 0 || LDB.items.Select(request.ItemId) == null) return;

            SyncOrbitalStorageItem balance;
            lock (storage.storageItem) {
                result.Count = OrbitalRingStorageCalculate.WithdrawItem(storage, request.ItemId, request.Count, out int inc);
                if (result.Count == 0) return;
                result.Inc = inc;
                balance = ReadStorageBalance(request, storage, request.ItemId);
            }
            MultiplayerSync.Send(balance);
        }

        private static SyncOrbitalStorageItem ReadStorageBalance(OrbitalRingItemRequest request, OrbitalRingStorage storage, int itemId)
        {
            storage.storageItem.TryGetValue(itemId, out int[] stack);
            return new SyncOrbitalStorageItem {
                PlanetId = request.PlanetId, RingId = request.TargetId, ItemId = itemId,
                Count = stack?[0] ?? 0, Inc = stack?[1] ?? 0
            };
        }

        /// <summary>核对网络请求引用的制造台身份，禁止用池中的空槽执行操作。</summary>
        /// <param name="planetId">星球编号。</param>
        /// <param name="assemblerId">制造台编号。</param>
        /// <param name="factory">成功时返回所属工厂。</param>
        /// <returns>是否仍是有效的制造台。</returns>
        internal static bool TryGetAssembler(int planetId, int assemblerId, out FactorySystem factory)
        {
            factory = GameMain.galaxy?.PlanetById(planetId)?.factory?.factorySystem;
            return factory != null && assemblerId > 0 && assemblerId < factory.assemblerCursor &&
                factory.assemblerPool[assemblerId].id == assemblerId;
        }

        /// <summary>只消费仍在等待的本端回执，重复回执不再次发物品。</summary>
        /// <param name="result">主机确认的返还物品。</param>
        internal static void Receive(OrbitalRingItemResult result)
        {
            if (result.RequestId != 0 && !Pending.Remove(result.RequestId)) return;
            Deliver(result, GameMain.mainPlayer);
        }

        /// <summary>把回执实物交给本地操作者，手持槽不兼容时沿用背包返还。</summary>
        /// <param name="result">主机确认的实物。</param>
        /// <param name="player">本地操作者。</param>
        private static void Deliver(OrbitalRingItemResult result, Player player)
        {
            if (player == null || result.ItemId <= 0 || result.Count <= 0) return;
            if (result.ToHand && player.inhandItemCount == 0) {
                player.SetHandItemId_Unsafe(result.ItemId);
                player.SetHandItemCount_Unsafe(result.Count);
                player.SetHandItemInc_Unsafe(result.Inc);
            } else {
                player.TryAddItemToPackage(result.ItemId, result.Count, result.Inc, true, 0);
            }
        }
    }

    /// <summary>插件装卸或共享仓库物品转移请求。</summary>
    public sealed class OrbitalRingItemRequest
    {
        /// <summary>操作者在当前进程中分配的回执编号。</summary>
        public long RequestId { get; set; }
        /// <summary>0 安装插件，1 卸下插件，2 存入乾坤物品，3 从共享空间取出，4 升降级替换插件。</summary>
        public int Kind { get; set; }
        /// <summary>目标星球。</summary>
        public int PlanetId { get; set; }
        /// <summary>制造台编号，或仓库转移请求的环索引。</summary>
        public int TargetId { get; set; }
        /// <summary>制造台当前实体身份，防止拆除后的组件编号被复用。</summary>
        public int EntityId { get; set; }
        /// <summary>已预留的实物编号。</summary>
        public int ItemId { get; set; }
        /// <summary>已预留的数量，或请求取出的数量。</summary>
        public int Count { get; set; }
        /// <summary>已预留实物携带的总增产点数。</summary>
        public int Inc { get; set; }
        /// <summary>升降级插件时的等级差：正数升级，负数降级。</summary>
        public int LevelDelta { get; set; }
        /// <summary>返回物品时是否优先使用空手持槽。</summary>
        public bool ToHand { get; set; }
    }

    /// <summary>只发给操作者的实际返还；状态广播本身不产生玩家物品。</summary>
    public sealed class OrbitalRingItemResult
    {
        /// <summary>对应请求；0 表示原版建筑拆除触发的直接返还。</summary>
        public long RequestId { get; set; }
        /// <summary>返还实物编号。</summary>
        public int ItemId { get; set; }
        /// <summary>返还数量，0 表示无需返还。</summary>
        public int Count { get; set; }
        /// <summary>返还实物携带的总增产点数。</summary>
        public int Inc { get; set; }
        /// <summary>是否优先使用空手持槽。</summary>
        public bool ToHand { get; set; }
    }
}
