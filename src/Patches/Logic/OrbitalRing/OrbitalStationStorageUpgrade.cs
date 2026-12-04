using HarmonyLib;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.Logic.OrbitalRing
{
    /// <summary>
    /// 修复太空电梯与其轨道物流港共用 storage 时，仓储容量升级科技（UnlockFunction 30/31）被重复放大的问题。
    ///
    /// 原版 <see cref="PlanetTransport.OnTechFunctionUnlocked"/> 对 func 30/31 的处理是“按比例缩放”：
    ///     func 30: max = round50(max * (base + localExtraNew) / (base + localExtraOld))
    ///     func 31: max = round100(max * (base + remoteExtraNew) / (base + remoteExtraOld))
    /// 它不直接赋 base+extra，是为了保留玩家在上限滑条里手动调低的槽位上限
    /// （见 UIStationStorage.OnMaxSliderValueChange / UIControlPanelStationStorage.OnMaxSliderValueChange）。
    ///
    /// 但原版是按“站”遍历的，隐含假设每个 StationStore[] 只属于一个站；太空电梯（行星站）和物流港（星际站）
    /// 在 <see cref="OrbitalSpaceStation.BuildElevator"/> / <see cref="OrbitalSpaceStation.BuildOrbitalStation"/>
    /// 中被指向同一个数组后，同一份 storage 会被 30、31 各乘一次：
    ///     15000 --func30 +1000--> 16000 --func31 +1000（按 16000 乘比例）--> 17066.67 --取整到 100--> 17100
    /// 两次 +1000 本应只到 17000（+2000），实际到 17100（+2100），多出的 100 正是 func 31 的取整造成的；
    /// 误差还会随多次升级继续累积（15000/17100/19300/.../26800）。
    ///
    /// 修复方式：保留原版的比例缩放（不破坏玩家手动设置的上限），但共用 storage 的数组只由 func 30
    /// （行星站/太空电梯一侧）缩放一次，func 31 对共用数组直接跳过；缩放后若仍超过新上限
    /// （旧存档里已经被放大坏掉的值），则把上限收回新上限。
    /// </summary>
    internal static class OrbitalStationStorageUpgrade
    {
        [HarmonyPatch(typeof(PlanetTransport), nameof(PlanetTransport.OnTechFunctionUnlocked))]
        [HarmonyPrefix]
        public static bool OnTechFunctionUnlocked_Prefix(PlanetTransport __instance, int _funcId, double _valuelf)
        {
            // 30 = 行星物流站仓储上限，31 = 星际物流站仓储上限；其他解锁函数交还原版处理
            if (_funcId != 30 && _funcId != 31) {
                return true;
            }
            UpdateStationStorageMax(__instance, _funcId == 30, _valuelf);
            return false;
        }

        /// <summary>
        /// 读档时把共用 storage 中“超过新上限”的槽位上限收回新上限，修正旧存档里被重复放大坏掉的值。
        /// 只降不升，不会覆盖玩家用滑条调低的正常上限。调用时机：<see cref="OrbitalSpaceStation.ImportPatch"/>
        /// 中星环配对和 storage 引用恢复之后。
        /// </summary>
        internal static void RepairSharedStorageMax(PlanetTransport transport)
        {
            if (transport == null || transport.factory == null || transport.stationPool == null) {
                return;
            }
            int localExtra = GameMain.history.localStationExtraStorage;
            for (int i = 1; i < transport.stationCursor; i++) {
                StationComponent station = transport.stationPool[i];
                // 共用 storage 的所有者是行星侧的太空电梯
                if (station == null || station.id != i || station.isStellar) {
                    continue;
                }
                StationStore[] storage = station.storage;
                if (storage == null || !IsStorageShared(transport, station)) {
                    continue;
                }
                ModelProto modelProto = LDB.models.Select((int)transport.factory.entityPool[station.entityId].modelIndex);
                if (modelProto == null || modelProto.prefabDesc == null) {
                    continue;
                }
                int cap = modelProto.prefabDesc.stationMaxItemCount + localExtra;
                for (int j = 0; j < storage.Length; j++) {
                    if (storage[j].max > cap) {
                        storage[j].max = cap;
                    }
                }
            }
        }

        /// <summary>按原版的“当前上限 × 新上限/旧上限”比例缩放槽位上限；共用 storage 只允许缩放一次。</summary>
        private static void UpdateStationStorageMax(PlanetTransport transport, bool local, double valuelf)
        {
            if (transport == null || transport.factory == null || transport.stationPool == null) {
                return;
            }
            int extraStorage = local
                ? GameMain.history.localStationExtraStorage
                : GameMain.history.remoteStationExtraStorage;

            for (int i = 1; i < transport.stationCursor; i++) {
                StationComponent station = transport.stationPool[i];
                if (station == null || station.id != i) {
                    continue;
                }
                // 与原版过滤条件保持一致：func 30 作用于行星物流站（含采集站/矿脉采集站），func 31 作用于星际物流站
                bool isLocalStation = !station.isStellar || station.isCollector || station.isVeinCollector;
                if (isLocalStation != local) {
                    continue;
                }
                StationStore[] storage = station.storage;
                if (storage == null) {
                    continue;
                }
                // 太空电梯与物流港共用同一份 storage：只由 func 30 缩放一次，
                // func 31 若再乘一次就会变成 +2100 并持续累积
                bool sharedStorage = IsStorageShared(transport, station);
                if (!local && sharedStorage) {
                    continue;
                }
                ModelProto modelProto = LDB.models.Select((int)transport.factory.entityPool[station.entityId].modelIndex);
                if (modelProto == null || modelProto.prefabDesc == null) {
                    continue;
                }
                int baseCount = modelProto.prefabDesc.stationMaxItemCount;
                int newCap = baseCount + extraStorage;
                double oldCap = (double)newCap - valuelf;
                if (oldCap <= 0.0) {
                    continue;
                }
                double ratio = (double)newCap / oldCap;
                for (int j = 0; j < storage.Length; j++) {
                    // 未配置物品的槽位 max 为 0，保持原版行为不参与升级
                    if (storage[j].max <= 0) {
                        continue;
                    }
                    int scaled = local
                        ? Mathf.RoundToInt((float)((double)storage[j].max * ratio / 50.0)) * 50
                        : Mathf.RoundToInt((float)((double)storage[j].max * ratio / 100.0)) * 100;
                    // 旧存档里被重复放大过的值可能超过新上限，往回收紧
                    if (sharedStorage && scaled > newCap) {
                        scaled = newCap;
                    }
                    storage[j].max = scaled;
                }
            }
        }

        /// <summary>判断该物流站的 storage 是否被同星球的另一个物流站引用（太空电梯与其轨道物流港）。</summary>
        private static bool IsStorageShared(PlanetTransport transport, StationComponent station)
        {
            StationStore[] storage = station.storage;
            for (int i = 1; i < transport.stationCursor; i++) {
                StationComponent other = transport.stationPool[i];
                if (other == null || other.id != i || ReferenceEquals(other, station)) {
                    continue;
                }
                if (ReferenceEquals(other.storage, storage)) {
                    return true;
                }
            }
            return false;
        }
    }
}
