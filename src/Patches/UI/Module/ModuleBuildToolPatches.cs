using System.Collections.Generic;
using HarmonyLib;
using ProjectOrbitalRing.Patches.Logic.AssemblerModule;
using ProjectOrbitalRing.Utils;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.UI.Module
{
    /// <summary>
    /// 把原版拆除/升降级工具与“插件”勾选框接起来。
    /// 拆除模式：勾选插件且没有勾选“过滤设施”时，只把插件拆下放回背包，建筑和配方保持不动。
    /// 升降级模式：勾选插件时，按原版当前等级差把建筑内的插件换成相邻等级，建筑本身仍按原版逻辑处理。
    /// </summary>
    internal static class ModuleBuildToolPatches
    {
        private static readonly List<int> DismantleTargets = new List<int>();

        private static readonly List<int> UpgradeTargets = new List<int>();

        private static readonly HashSet<int> ProcessedUpgradeTargets = new HashSet<int>();

        private static bool IsModuleChecked => UIBuildMenuGroupPatch.IsModuleChecked;

        #region 拆除模式

        // 拆除模式下勾选插件、但取消勾选“过滤设施”时需要自己找光标下的制造台，
        // 因为原版此时根本不会把设施放进 buildPreviews。
        [HarmonyPatch(typeof(BuildTool_Dismantle), nameof(BuildTool_Dismantle.DeterminePreviews))]
        [HarmonyPostfix]
        public static void BuildTool_Dismantle_DeterminePreviews_Postfix(BuildTool_Dismantle __instance)
        {
            DismantleTargets.Clear();
            if (!IsModuleChecked || __instance.filterFacility) return;
            if (VFInput.onGUI || !VFInput.inScreen) return;

            CollectModuleTargets(__instance, __instance.cursorType, __instance.cursorSize, __instance.castGround,
                __instance.castGroundPos, 0, DismantleTargets);
            if (DismantleTargets.Count == 0) return;

            int vanillaPreviewCount = __instance.buildPreviews.Count;
            AddDismantlePreviews(__instance, DismantleTargets);
            string text = "拆除插件".TranslateFromJson() + FormatCount(DismantleTargets.Count);
            if (vanillaPreviewCount > 0) {
                __instance.actionBuild.model.cursorText += "\r\n" + text;
            } else {
                __instance.actionBuild.model.cursorText = text;
            }
            __instance.actionBuild.model.cursorState = 0;
        }

        [HarmonyPatch(typeof(BuildTool_Dismantle), nameof(BuildTool_Dismantle.DismantleAction))]
        [HarmonyPrefix]
        public static bool BuildTool_Dismantle_DismantleAction_Prefix(BuildTool_Dismantle __instance)
        {
            bool confirm = (VFInput._buildConfirm.onDown && __instance.cursorType == 0) ||
                (VFInput._buildConfirm.pressing && __instance.cursorType == 1);
            if (!confirm || !IsModuleChecked || __instance.filterFacility || DismantleTargets.Count == 0) return true;

            foreach (int objId in DismantleTargets) {
                if (!TryGetAssemblerModule(__instance, objId, out FactorySystem factorySystem, out int assemblerId, out _)) continue;
                // pop = true 表示按原版规则放回背包；联机时由 MultiplayerTransfers 交给主机确认。
                AssemblerModulePatches.SetEmpty(factorySystem, assemblerId, true);
            }

            // 这些预览只用于高亮插件所在建筑。移除后原版拆除逻辑只会处理它自己找到的
            // 传送带/分拣器，不会再拆掉建筑本身。
            __instance.buildPreviews.RemoveAll(preview => DismantleTargets.Contains(preview.objId));
            DismantleTargets.Clear();
            return true;
        }

        private static void AddDismantlePreviews(BuildTool_Dismantle tool, List<int> targets)
        {
            foreach (int objId in targets) {
                ItemProto itemProto = tool.GetItemProto(objId);
                PrefabDesc prefabDesc = tool.GetPrefabDesc(objId);
                if (itemProto == null || prefabDesc == null) continue;
                Pose pose = tool.GetObjectPose(objId);
                BuildPreview preview = new BuildPreview {
                    item = itemProto,
                    desc = prefabDesc,
                    lpos = pose.position,
                    lrot = pose.rotation,
                    lpos2 = pose.position,
                    lrot2 = pose.rotation,
                    objId = objId,
                    isConnNode = false,
                    needModel = prefabDesc.lodCount > 0 && prefabDesc.lodMeshes[0] != null,
                    condition = EBuildCondition.Ok
                };
                tool.buildPreviews.Add(preview);
            }
        }

        #endregion

        #region 升降级模式

        // 升降级模式只判断插件勾选框，不受“过滤设施”影响：原版过滤设施只决定建筑是否参与升级。
        [HarmonyPatch(typeof(BuildTool_Upgrade), nameof(BuildTool_Upgrade.DeterminePreviews))]
        [HarmonyPostfix]
        public static void BuildTool_Upgrade_DeterminePreviews_Postfix(BuildTool_Upgrade __instance)
        {
            UpgradeTargets.Clear();
            if (!IsModuleChecked || __instance.upgradeLevel == 0) return;
            if (VFInput.onGUI || !VFInput.inScreen) return;

            CollectModuleTargets(__instance, __instance.cursorType, __instance.cursorSize, __instance.castGround,
                __instance.castGroundPos, __instance.upgradeLevel, UpgradeTargets);
            if (UpgradeTargets.Count == 0) return;

            string text = (__instance.upgradeLevel > 0 ? "升级插件" : "降级插件").TranslateFromJson() +
                FormatCount(UpgradeTargets.Count);
            if (__instance.buildPreviews.Count > 0) {
                // 本帧原版刚写过 cursorText，可以安全追加；否则旧文本可能是上一帧残留，直接覆盖。
                __instance.actionBuild.model.cursorText += "\r\n" + text;
            } else {
                __instance.actionBuild.model.cursorText = text;
            }
            __instance.actionBuild.model.cursorState = 0;
        }

        [HarmonyPatch(typeof(BuildTool_Upgrade), nameof(BuildTool_Upgrade.UpgradeAction))]
        [HarmonyPrefix]
        public static bool BuildTool_Upgrade_UpgradeAction_Prefix(BuildTool_Upgrade __instance)
        {
            if (!VFInput._buildConfirm.pressing) {
                ProcessedUpgradeTargets.Clear();
                return true;
            }
            if (!IsModuleChecked || __instance.upgradeLevel == 0) return true;

            bool confirm = (VFInput._buildConfirm.onDown && __instance.cursorType == 0) ||
                (VFInput._buildConfirm.pressing && __instance.cursorType == 1);
            if (!confirm || UpgradeTargets.Count == 0) return true;

            foreach (int objId in UpgradeTargets) {
                // 区域模式按住鼠标会持续触发，同一栋建筑每次按下只处理一次，
                // 多级升级链以后也不会因为持续按住而连续跳级。
                if (!ProcessedUpgradeTargets.Add(objId)) continue;
                if (!TryGetAssemblerModule(__instance, objId, out FactorySystem factorySystem, out int assemblerId, out AssemblerModuleData data)) continue;
                TrySwapModule(factorySystem, assemblerId, __instance.upgradeLevel, data);
            }
            return true;
        }

        private static void TrySwapModule(FactorySystem factorySystem, int assemblerId, int levelDelta, AssemblerModuleData data)
        {
            if (data == null || data.ItemId == 0 || data.ItemCount != 1) return;
            if (!ModuleUpgradeTable.TryGetTarget(data.ItemId, levelDelta, out int targetItemId)) return;

            Player player = GameMain.mainPlayer;
            if (player == null) return;

            if (NebulaAPI.NebulaModAPI.IsMultiplayerActive) {
                MultiplayerTransfers.SwapModule(factorySystem, assemblerId, player, levelDelta);
                return;
            }

            // 背包里没有目标等级的插件时保持原状，不消耗也不提示；
            // 收集目标时已经按背包数量过滤，正常情况下不会走到这里。
            int newItemId = targetItemId;
            int newCount = 1;
            player.package.TakeTailItems(ref newItemId, ref newCount, out int newInc, false);
            if (newCount < 1) return;

            int oldItemId = data.ItemId;
            int oldItemCount = data.ItemCount;
            int oldItemInc = data.ItemInc;
            int needCount = data.NeedCount > 0 ? data.NeedCount : 1;

            AssemblerModulePatches.SetAssemblerModuleData(factorySystem, assemblerId, new AssemblerModuleData {
                ItemId = newItemId,
                ItemCount = 1,
                ItemInc = newInc,
                NeedCount = needCount
            });

            int upCount = player.TryAddItemToPackage(oldItemId, oldItemCount, oldItemInc, true, 0, false);
            UIItemup.Up(oldItemId, upCount);
        }

        #endregion

        #region 光标目标

        /// <summary>收集光标下满足条件的制造台实体编号。</summary>
        /// <param name="tool">当前使用的拆除或升降级工具。</param>
        /// <param name="cursorType">0 单体，1 区域。</param>
        /// <param name="cursorSize">区域模式的框边长。</param>
        /// <param name="castGround">区域模式是否命中地面。</param>
        /// <param name="castGroundPos">区域模式的地面中心点。</param>
        /// <param name="levelDelta">0 表示拆除插件，非 0 表示按该等级差升级/降级。</param>
        /// <param name="targets">收集结果。</param>
        private static void CollectModuleTargets(BuildTool tool, int cursorType, int cursorSize, bool castGround,
            Vector3 castGroundPos, int levelDelta, List<int> targets)
        {
            if (tool == null) return;

            if (cursorType == 1) {
                if (!castGround || tool.actionBuild == null || tool.actionBuild.planetAux == null) return;
                var grid = tool.actionBuild.planetAux.activeGrid;
                if (grid == null) return;

                // 原版区域模式的 DeterminePreviews 已经用同一个光标框调用过
                // GetOverlappedObjectsNonAlloc，这里直接复用 BuildTool 的静态结果，避免重复物理查询。
                Vector4 gratbox = grid.GratboxByCenterSize(castGroundPos, cursorSize);
                for (int i = 0; i < BuildTool._overlappedCount; i++) {
                    int objId = BuildTool._overlappedIds[i];
                    if (objId <= 0) continue;
                    Pose pose = tool.GetObjectPose(objId);
                    if (!grid.IsPointInGratbox(pose.position, gratbox)) continue;
                    if (!IsInBuildRange(tool, pose.position)) continue;
                    if (!IsModuleCandidate(tool, objId, levelDelta, out _, out _)) continue;
                    targets.Add(objId);
                }
                return;
            }

            if (tool.controller == null) return;
            RaycastLogic raycast = tool.controller.cmd.raycast;
            if (raycast == null || raycast.castAll == null) return;
            for (int i = 0; i < raycast.castAllCount; i++) {
                RaycastData cast = raycast.castAll[i];
                if (cast.objType != EObjectType.None && cast.objType != EObjectType.Prebuild) continue;
                int objId = cast.objType == EObjectType.None ? cast.objId : -cast.objId;
                if (objId <= 0) return;
                // 与原版一致：只处理光标命中的最近一个物体，不会隔着传送带拆到后面的建筑。
                if (!IsInBuildRange(tool, tool.GetObjectPose(objId).position)) return;
                if (IsModuleCandidate(tool, objId, levelDelta, out _, out _)) targets.Add(objId);
                return;
            }
        }

        private static bool IsModuleCandidate(BuildTool tool, int entityId, int levelDelta, out FactorySystem factorySystem, out int assemblerId)
        {
            if (!TryGetAssemblerModule(tool, entityId, out factorySystem, out assemblerId, out AssemblerModuleData data)) return false;
            if (levelDelta == 0) return true;
            // 只有背包里存在目标等级的插件时才把建筑算作升降级目标。
            if (!ModuleUpgradeTable.TryGetTarget(data.ItemId, levelDelta, out int targetItemId)) return false;
            Player player = GameMain.mainPlayer;
            return player != null && player.package != null && player.package.GetItemCount(targetItemId) > 0;
        }

        /// <summary>由实体编号取出制造台和插件状态；任一环节失效时返回 false。</summary>
        private static bool TryGetAssemblerModule(BuildTool tool, int entityId, out FactorySystem factorySystem, out int assemblerId, out AssemblerModuleData data)
        {
            factorySystem = null;
            assemblerId = 0;
            data = null;

            PlanetFactory factory = tool != null ? tool.factory : null;
            FactorySystem system = factory != null ? factory.factorySystem : null;
            if (system == null || entityId <= 0 || entityId >= factory.entityPool.Length) return false;

            EntityData entity = factory.entityPool[entityId];
            if (entity.id != entityId || entity.assemblerId <= 0 || entity.assemblerId >= system.assemblerPool.Length) return false;
            if (system.assemblerPool[entity.assemblerId].id != entity.assemblerId) return false;
            if (!AssemblerModulePatches.TryGetAssemblerModuleData(system, entity.assemblerId, out data)) return false;
            if (data == null || data.ItemId == 0 || data.ItemCount == 0) return false;

            factorySystem = system;
            assemblerId = entity.assemblerId;
            return true;
        }

        /// <summary>与拆除/升级工具一致，超出建造范围的目标不处理。</summary>
        private static bool IsInBuildRange(BuildTool tool, Vector3 position)
        {
            Player player = tool != null ? tool.player : null;
            if (player == null) return false;
            float range = player.mecha.buildArea;
            return (position - player.position).sqrMagnitude <= range * range;
        }

        private static string FormatCount(int count) => count > 1 ? " (" + count + ")" : "";

        #endregion
    }
}
