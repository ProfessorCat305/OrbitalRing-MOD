using HarmonyLib;
using ProjectOrbitalRing.Utils;
using System.Collections.Generic;
using UnityEngine;
using static ProjectOrbitalRing.Patches.Logic.OrbitalRing.EquatorRing;
using static ProjectOrbitalRing.Patches.Logic.OrbitalRing.PosTool;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Patches.Logic.OrbitalRing
{
    internal class OrbitalBuild
    {
        private static readonly int Orbit_Building_Lifting_Height = 40;
        private static readonly int Orbit_Building_Core_Lifting_Height = 72;

        private static readonly HashSet<string> LoggedThemeCheckFailures = new HashSet<string>();

        private static void LogThemeCheckFailure(PlanetData planet, int previewItem, int resolvedTheme, string reason)
        {
            if (planet == null) return;

            string key = planet.id + ":" + previewItem + ":" + resolvedTheme + ":" + reason;
            if (!LoggedThemeCheckFailures.Add(key)) return;

            global::ProjectOrbitalRing.ProjectOrbitalRing.LogWarning($"[{reason}] itemId={previewItem}, {PlanetThemeUtils.GetThemeDebugInfo(planet)}");
        }

        private static bool IsBuildingItemIdisOrbitalCore(int itemId)
        {
            switch (itemId) {
                case ProtoID.I轨道反物质堆核心: // 轨道反物质堆核心
                //case 6511: // 超空间中继器核心
                case ProtoID.I重型电浆炮: // 重型电浆炮
                case ProtoID.I重型电磁弹射器: // 重型电磁弹射器
                case ProtoID.I星环护盾组件: // 重型电磁弹射器
                case ProtoID.I伺服天穹组件: // 伺服天穹组件
                case ProtoID.I智能方尖碑:
                case ProtoID.I亿万械国:
                case ProtoID.I突触凝练机:
                case ProtoID.I欺骗型广播塔:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsBuildingItemIdisOrbitalStation(int itemId, bool isContainElevator)
        {
            switch (itemId) {
                case ProtoID.I太空物流港:
                case ProtoID.I深空物流港:
                case ProtoID.I太空船坞:
                case ProtoID.I轨道熔炼站:
                case ProtoID.I轨道反物质堆基座:
                case ProtoID.I天枢座:
                case ProtoID.I星环对撞机:
                case ProtoID.I轨道观测站:
                case ProtoID.I轨道水培舱:
                    return true;
                case ProtoID.I太空电梯:
                    return isContainElevator;
                default:
                    return Compatibility.MoreMegaStructure.IsExchangeStation(itemId);
            }
        }

        private static Dictionary<int, HashSet<(int, int, bool)>> PreBuild = new Dictionary<int, HashSet<(int, int, bool)>>();

        [HarmonyPostfix]
        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.AddPrebuildData))]
        public static void AddPrebuildDataPatch(PlanetFactory __instance, PrebuildData prebuild)
        {
            // 当protoId是轨道设施时，记录预建造的pos，下面CheckBuildConditionsPrePatch时检查pos有无重合，有重叠的就不让建造
            bool flag1 = IsBuildingItemIdisOrbitalStation(prebuild.protoId, false);
            bool flag2 = IsBuildingItemIdisOrbitalCore(prebuild.protoId);
            if (flag1 || flag2) {
                int planetId = __instance.planet.id;
                var layout = GetLayout(__instance.planet);
                OrbitalStationManager.Instance.AddPlanetId(planetId, layout);
                var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
                int ringIndex = isBuildingPosYCorrect(prebuild.pos, layout);
                if (planetOrbitalRingData != null) {
                    int position = -1;
                    if (ringIndex != -1) {
                        bool flag = planetOrbitalRingData.Rings[ringIndex].IsAllFull() && prebuild.protoId != ProtoID.I太空电梯;
                        position = IsBuildingPosXZCorrect(prebuild.pos.x, prebuild.pos.z, flag, layout);
                    }
                    if (!PreBuild.ContainsKey(planetId)) {
                        PreBuild[planetId] = new HashSet<(int, int, bool)>();
                    }
                    if (flag2) {
                        PreBuild[planetId].Add((ringIndex, position, true));
                    } else {
                        PreBuild[planetId].Add((ringIndex, position, false));
                    }
                }
                if (prebuild.protoId == ProtoID.I星环对撞机) { // 星环对撞机，从点击建造，建设无人机还在飞开始，就不许再建 
                    if (planetOrbitalRingData != null) {
                        planetOrbitalRingData.Rings[ringIndex].isParticleCollider = true;
                    }
                }
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.RemovePrebuildWithComponents))]
        public static void RemovePrebuildWithComponentsPatch(PlanetFactory __instance, int id)
        {
            if (id != 0 && __instance.prebuildPool[id].id != 0) {
                bool flag1 = IsBuildingItemIdisOrbitalStation(__instance.prebuildPool[id].protoId, false);
                bool flag2 = IsBuildingItemIdisOrbitalCore(__instance.prebuildPool[id].protoId);
                if (flag1 || flag2) {
                    PrebuildData data = __instance.prebuildPool[id];
                    var layout = GetLayout(__instance.planet);
                    int position = IsBuildingPosXZCorrect(data.pos.x, data.pos.z, true, layout);
                    int ringIndex = isBuildingPosYCorrect(data.pos, layout);
                    if (PreBuild.TryGetValue(__instance.planetId, out var values)) {
                        if (flag2) {
                            values.Remove((ringIndex, position, true));
                        } else {
                            values.Remove((ringIndex, position, false));
                        }
                    }
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(BuildTool_Click), "DeterminePreviews")]
        [HarmonyPatch(typeof(BuildTool_Addon), "DeterminePreviews")]
        public static void DeterminePreviewsPatch(BuildTool_Click __instance)
        {

            int count = __instance.buildPreviews.Count;
            OrbitalRingLayout? layout = null;
            for (int i = 0; i < count; i++) {
                BuildPreview preview = __instance.buildPreviews[i];
                if (IsBuildingItemIdisOrbitalStation(preview.item.ID, true) || IsBuildingItemIdisOrbitalCore(preview.item.ID)) {
                    if (!layout.HasValue)
                    {
                        layout = GetLayout(__instance.planet);
                    }
                    var orbitalLayout = layout.Value;
                    double vanillaY = preview.lpos.y;
                    var (pos, flag) = ShouldBeAdsorb(preview.lpos, orbitalLayout);
                    if (flag) {
                        preview.lpos = pos;
                        int planetId = __instance.planet.id;
                        OrbitalStationManager.Instance.AddPlanetId(planetId, orbitalLayout);
                        var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
                        int ringIndex = isBuildingPosYCorrect(preview.lpos, orbitalLayout);
                        if (planetOrbitalRingData != null) {
                            if (ringIndex != -1) {
                                bool flag1 = planetOrbitalRingData.Rings[ringIndex].IsAllFull() && preview.item.ID != ProtoID.I太空电梯;
                                preview.lpos = ShouldBeXZAdsorb(preview.lpos, flag1, orbitalLayout);
                            }
                        }
                        preview.lrot = Maths.SphericalRotation(preview.lpos, __instance.yaw);
                    }
                }
                if (IsBuildingItemIdisOrbitalStation(preview.item.ID, false) || IsBuildingItemIdisOrbitalCore(preview.item.ID)) {
                    // 计算原向量长度
                    float originalMagnitude = preview.lpos.magnitude;
                    if (originalMagnitude == 0 || originalMagnitude - __instance.planet.realRadius > Orbit_Building_Lifting_Height) {
                        continue; // 避免除以零
                    }
                    // 获取单位向量（原方向）
                    Vector3 normalized = preview.lpos.normalized;
                    // 计算新长度并返回结果
                    preview.lpos = normalized * (originalMagnitude +
                        (IsBuildingItemIdisOrbitalCore(preview.item.ID) ? Orbit_Building_Core_Lifting_Height : Orbit_Building_Lifting_Height));
                }

                if (preview.item.ID == ProtoID.I超空间中继器核心) { // 超空间中继器核心
                    float originalMagnitude = preview.lpos.magnitude;
                    if (originalMagnitude == 0 || originalMagnitude - __instance.planet.realRadius > 30) {
                        continue; // 避免除以零
                    }
                    // 获取单位向量（原方向）
                    Vector3 normalized = preview.lpos.normalized;
                    // 计算新长度并返回结果，超空间中继器核心抬升33
                    preview.lpos = normalized * (originalMagnitude + 33);
                }
            }
        }

        // ===== 蓝图粘贴时的整张蓝图吸附 =====
        // 原版是把整张蓝图当刚体投影到球面上（只有跨回归线时 SnapTropic 才修一下纬度），
        // 所以粘贴出来的轨道设施/太空电梯/核心既不在设施圈纬度上，也不在经度标记上，
        // 结果要么被 CheckBuildConditions 判成不可建造，要么歪在环旁边。
        // 这里不单独挪某一栋建筑，而是先按"最近槽位"算出整张蓝图还差多少经度/纬度，
        // 直接平移蓝图锚点 dotsSnapped，再让原版按新锚点重算一遍：
        // 预览、虚影、格子框、地基数据全部一起走，蓝图内部各建筑的相对位置由原版算法保证不变。
        private static bool adsorbingBlueprintAnchor;

        [HarmonyPostfix]
        [HarmonyPatch(typeof(BuildTool_BlueprintPaste), nameof(BuildTool_BlueprintPaste.DeterminePreviewsPrestage))]
        public static void BlueprintPaste_DeterminePreviewsPrestagePostPatch(BuildTool_BlueprintPaste __instance)
        {
            if (adsorbingBlueprintAnchor) {
                return; // 重算时不要再套一层，避免递归
            }
            if (__instance.planet == null || __instance.bpPool == null || __instance.dotsSnapped == null || __instance.bpCursor <= 0) {
                return;
            }
            if (!TryGetBlueprintOrbitalSlotOffset(__instance, out float latOffsetDeg, out float lonOffsetDeg)) {
                return;
            }
            // 已经在槽位上就不要再挪，避免每帧反复重算（0.01° 在半径 250 的星球上不到 5 厘米，判定容差是 0.25°）
            if (Mathf.Abs(latOffsetDeg) < 0.01f && Mathf.Abs(lonOffsetDeg) < 0.01f) {
                return;
            }

            adsorbingBlueprintAnchor = true;
            try {
                for (int i = 0; i < __instance.dotsSnapped.Length; i++) {
                    Vector3 dot = __instance.dotsSnapped[i];
                    if (dot.sqrMagnitude < 1f) {
                        continue;
                    }
                    __instance.dotsSnapped[i] = ShiftDirection(dot, latOffsetDeg, lonOffsetDeg);
                }
                // 锚点变了，格子框和区域判定要一起重算
                __instance.GenerateBlueprintGratBoxes();
                // 用修正后的锚点重算整张蓝图：预览位置、虚影、地基数据都会跟着刷新
                __instance.DeterminePreviewsPrestage(false, true);
            } finally {
                adsorbingBlueprintAnchor = false;
            }
        }

        private static Vector3 ShiftDirection(Vector3 dot, float latOffsetDeg, float lonOffsetDeg)
        {
            float longitude = 0f;
            float latitude = 0f;
            BlueprintUtils.GetLongitudeLatitudeRad(dot.normalized, ref longitude, ref latitude);
            latitude = Mathf.Clamp(latitude + latOffsetDeg * Mathf.Deg2Rad, -1.5707964f, 1.5707964f);
            longitude += lonOffsetDeg * Mathf.Deg2Rad;
            return BlueprintUtils.GetDir(longitude, latitude) * dot.magnitude;
        }

        // 从蓝图里找到需要吸附的轨道设施/核心，算出整张蓝图还需要往哪个方向挪多少度。
        // 只取第一栋能算出槽位偏差的建筑：同一张蓝图里这些建筑的偏差是一致的，
        // 用它的偏差整体平移锚点即可让全部建筑落在各自槽位上。
        private static bool TryGetBlueprintOrbitalSlotOffset(BuildTool_BlueprintPaste __instance, out float latOffsetDeg, out float lonOffsetDeg)
        {
            latOffsetDeg = 0f;
            lonOffsetDeg = 0f;
            int planetId = __instance.planet.id;
            OrbitalRingLayout? layout = null;
            PlanetOrbitalRingData ringData = null;
            int count = Mathf.Min(__instance.bpCursor, __instance.bpPool.Length);
            for (int i = 0; i < count; i++) {
                BuildPreview buildPreview = __instance.bpPool[i];
                if (buildPreview == null || buildPreview.item == null || buildPreview.desc == null) {
                    continue;
                }
                int itemId = buildPreview.item.ID;
                if (!IsBuildingItemIdisOrbitalStation(itemId, true) && !IsBuildingItemIdisOrbitalCore(itemId)) {
                    continue;
                }
                if (!layout.HasValue) {
                    layout = GetLayout(__instance.planet);
                    OrbitalStationManager.Instance.AddPlanetId(planetId, layout.Value);
                    ringData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
                }
                OrbitalRingLayout orbitalLayout = layout.Value;
                // 上下设施圈由纬度正负决定，和 isBuildingPosYCorrect 的判定一致
                int ringIndex = buildPreview.lpos.y >= 0f ? 0 : 1;
                if (ringData != null && ringIndex >= ringData.Rings.Count) {
                    ringIndex = ringData.Rings.Count - 1;
                }
                bool isFullRing = itemId != ProtoID.I太空电梯
                    && ringData != null && ringIndex >= 0 && ringIndex < ringData.Rings.Count
                    && ringData.Rings[ringIndex].IsAllFull();
                if (!TryGetStationSlotOffset(buildPreview.lpos, orbitalLayout, isFullRing, out latOffsetDeg, out lonOffsetDeg)) {
                    continue; // 不在星环纬度带里，不吸附
                }
                return true;
            }
            return false;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BuildTool_BlueprintPaste), "CheckBuildConditions")]
        public static bool BlueprintPaste_CheckBuildConditionsPrePatch(BuildTool_BlueprintPaste __instance, ref bool __result)
        {
            int count = __instance.bpPool.Length;
            OrbitalRingLayout? layout = null;
            BuildPreview buildPreview;
            int previewItem;
            for (int i = 0; i < count; i++) {
                buildPreview = __instance.bpPool[i];
                if (buildPreview == null || buildPreview.item == null) continue;
                previewItem = buildPreview.item.ID;
                bool flag1 = IsBuildingItemIdisOrbitalStation(previewItem, true);
                bool flag2 = IsBuildingItemIdisOrbitalCore(previewItem);
                if (!layout.HasValue && (flag1 || flag2 || previewItem == ProtoID.I轨道连接组件
                    || previewItem == ProtoID.I星环电网组件 || previewItem == ProtoID.I粒子加速轨道))
                {
                    layout = GetLayout(__instance.planet);
                }
                var orbitalLayout = layout.GetValueOrDefault();
                bool flag = false;
                if (flag1 || flag2) {

                    int planetId = __instance.planet.id;
                    OrbitalStationManager.Instance.AddPlanetId(planetId, orbitalLayout);
                    var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
                    int ringIndex = isBuildingPosYCorrect(buildPreview.lpos, orbitalLayout);
                    if (planetOrbitalRingData != null) {
                        int position = -1;
                        if (ringIndex != -1) {
                            bool flag3 = planetOrbitalRingData.Rings[ringIndex].IsAllFull() && buildPreview.item.ID != ProtoID.I太空电梯;
                            position = IsBuildingPosXZCorrect(buildPreview.lpos.x, buildPreview.lpos.z, flag3, orbitalLayout);
                        }
                        if (position == -1 || ringIndex == -1) {
                            buildPreview.condition = (EBuildCondition)99;
                            __instance.AddErrorMessage((EBuildCondition)99, buildPreview);
                            continue;
                            //__result = false;
                            //return false;
                        }

                        OrbitalStationManager.Instance.AddPlanetId(__instance.planet.id, orbitalLayout);
                        if (previewItem != ProtoID.I太空电梯) { // 太空电梯不检查重合
                            flag = false;

                            if (flag2) {
                                if (PreBuild.TryGetValue(__instance.planet.id, out var values) && values.Contains((ringIndex, position, true))) {
                                    flag = true;
                                }
                                if (planetOrbitalRingData != null) {
                                    var pair = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                                    if (pair.OrbitalCorePoolId != -1) {
                                        flag = true;
                                    }
                                }
                            } else {
                                if (PreBuild.TryGetValue(__instance.planet.id, out var values) && values.Contains((ringIndex, position, false))) {
                                    flag = true;
                                }
                                if (planetOrbitalRingData != null) {
                                    var pair = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                                    if (pair.OrbitalStationPoolId != -1) {
                                        flag = true;
                                    }
                                }
                            }
                            if (flag) {
                                buildPreview.condition = EBuildCondition.Collide;
                                __instance.AddErrorMessage(EBuildCondition.Collide, buildPreview);
                                continue;
                                //__result = false;
                                //return false;
                            }
                        } else {
                            continue;
                        }
                        if (IsBuildingItemIdisOrbitalCore(previewItem)) {
                            flag = false;
                            if (planetOrbitalRingData == null) {
                                buildPreview.condition = (EBuildCondition)98;
                                __instance.AddErrorMessage((EBuildCondition)98, buildPreview);
                                continue;
                            }
                            var result = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                            if (previewItem == ProtoID.I轨道反物质堆核心) {
                                if (result.stationType != StationType.PowerGenBase) {
                                    flag = true;
                                }
                            } else if (previewItem == ProtoID.I重型电浆炮 || previewItem == ProtoID.I重型电磁弹射器) {
                                if (result.stationType != StationType.TurretBase) {
                                    flag = true;
                                }
                            } else if (previewItem == ProtoID.I星环护盾组件) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    flag = true;
                                }
                            } else if (previewItem == ProtoID.I伺服天穹组件 || previewItem == ProtoID.I智能方尖碑 || previewItem == ProtoID.I亿万械国) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    flag = true;
                                }
                            } else if (previewItem == ProtoID.I突触凝练机) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    flag = true;
                                }
                            } else if (previewItem == ProtoID.I欺骗型广播塔) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    flag = true;
                                }
                            }
                            if (flag) {
                                buildPreview.condition = (EBuildCondition)98;
                                __instance.AddErrorMessage((EBuildCondition)98, buildPreview);
                                continue;
                            }
                        }

                        if (buildPreview.item.ID == ProtoID.I星环对撞机) { // 星环对撞机，检查该圈有无
                            if (planetOrbitalRingData.Rings[ringIndex].isParticleCollider) {
                                buildPreview.condition = (EBuildCondition)97;
                                __instance.AddErrorMessage((EBuildCondition)97, buildPreview);
                                continue;
                                //__result = false;
                                //return false;
                            }
                        }
                    }
                    // 继续原可否建造判断流程
                    continue;
                    //return true;
                }
                flag = false;
                if (previewItem == ProtoID.I轨道连接组件) {
                    int beltYPosition = isBeltBuildingPosYCorrect(buildPreview.lpos, 0, orbitalLayout);
                    if (beltYPosition == -1) {
                        flag = true;
                    }
                }
                if (previewItem == ProtoID.I星环电网组件) {
                    int beltYPosition = isBeltBuildingPosYCorrect(buildPreview.lpos, 2, orbitalLayout);
                    if (beltYPosition == -1) {
                        flag = true;
                    }
                }
                if (previewItem == ProtoID.I粒子加速轨道) {
                    int beltYPosition = isBeltBuildingPosYCorrect(buildPreview.lpos, 1, orbitalLayout);
                    if (beltYPosition == -1) {
                        flag = true;
                    }
                }
                if (flag) {
                    buildPreview.condition = (EBuildCondition)99;
                    __instance.AddErrorMessage((EBuildCondition)99, buildPreview);
                    continue;
                }

                if (previewItem == 2311) {
                    // 电磁轨道弹射器
                    if (PlanetThemeUtils.GetVanillaThemeId(__instance.planet) != 11) { // 贫瘠荒漠
                        LogThemeCheckFailure(__instance.planet, previewItem, PlanetThemeUtils.GetVanillaThemeId(__instance.planet), "电磁轨道弹射器建造条件失败");
                        buildPreview.condition = (EBuildCondition)96;
                        __instance.AddErrorMessage((EBuildCondition)96, buildPreview);
                    }
                }
                if (previewItem == ProtoID.I低温工厂) {
                    int vanillaTheme = PlanetThemeUtils.GetVanillaThemeId(__instance.planet);
                    if (!(vanillaTheme == 7 || vanillaTheme == 10 || vanillaTheme == 20 || vanillaTheme == 24))
                    { // 冰星
                        LogThemeCheckFailure(__instance.planet, previewItem, vanillaTheme, "低温工厂建造条件失败");
                        buildPreview.condition = (EBuildCondition)94;
                        __instance.AddErrorMessage((EBuildCondition)94, buildPreview);
                    }
                }
            }
            return true;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(BuildTool_Click), "CheckBuildConditions")]
        [HarmonyPatch(typeof(BuildTool_Addon), "CheckBuildConditions")]
        public static bool CheckBuildConditionsPrePatch(BuildTool_Click __instance, ref bool __result)
        {
            int count = __instance.buildPreviews.Count;
            if (count == 0) {
                __result = false;
                return false;
            }
            BuildPreview buildPreview;
            int previewItem;
            for (int i = 0; i < __instance.buildPreviews.Count; i++) {
                buildPreview = __instance.buildPreviews[i];
                previewItem = buildPreview.item.ID;
                bool flag1 = IsBuildingItemIdisOrbitalStation(previewItem, true);
                bool flag2 = IsBuildingItemIdisOrbitalCore(previewItem);
                if (flag1 || flag2) {
                    if (count > 1) {
                        buildPreview.condition = EBuildCondition.Failure;
                        __result = false;
                        return false;
                    }
                    int planetId = __instance.planet.id;
                    var layout = GetLayout(__instance.planet);
                    OrbitalStationManager.Instance.AddPlanetId(planetId, layout);
                    var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planetId);
                    int ringIndex = isBuildingPosYCorrect(buildPreview.lpos, layout);
                    if (planetOrbitalRingData != null) {
                        int position = -1;
                        if (ringIndex != -1) {
                            bool flag3 = planetOrbitalRingData.Rings[ringIndex].IsAllFull() && previewItem != ProtoID.I太空电梯;
                            position = IsBuildingPosXZCorrect(buildPreview.lpos.x, buildPreview.lpos.z, flag3, layout);
                        }
                        if (position == -1 || ringIndex == -1) {
                            buildPreview.condition = (EBuildCondition)99;
                            __result = false;
                            return false;
                        }

                        if (previewItem != ProtoID.I太空电梯) { // 太空电梯不检查重合
                            bool flag = false;

                            if (flag2) {
                                if (PreBuild.TryGetValue(__instance.planet.id, out var values) && values.Contains((ringIndex, position, true))) {
                                    flag = true;
                                }
                                if (planetOrbitalRingData != null) {
                                    var pair = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                                    if (pair.OrbitalCorePoolId != -1) {
                                        flag = true;
                                    }
                                }
                            } else {
                                if (PreBuild.TryGetValue(__instance.planet.id, out var values) && values.Contains((ringIndex, position, false))) {
                                    flag = true;
                                }
                                if (planetOrbitalRingData != null) {
                                    var pair = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                                    if (pair.OrbitalStationPoolId != -1) {
                                        flag = true;
                                    }
                                }
                            }
                            if (flag) {
                                buildPreview.condition = EBuildCondition.Collide;
                                __result = false;
                                return false;
                            }
                        }

                        if (IsBuildingItemIdisOrbitalCore(previewItem)) {
                            if (planetOrbitalRingData == null) {
                                buildPreview.condition = (EBuildCondition)98;
                                __result = false;
                                return false;
                            }
                            var result = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                            if (previewItem == ProtoID.I轨道反物质堆核心) {
                                if (result.stationType != StationType.PowerGenBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            } else if (previewItem == ProtoID.I重型电浆炮 || previewItem == ProtoID.I重型电磁弹射器) {
                                if (result.stationType != StationType.TurretBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            } else if (previewItem == ProtoID.I星环护盾组件) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            } else if (previewItem == ProtoID.I伺服天穹组件 || previewItem == ProtoID.I智能方尖碑 || previewItem == ProtoID.I亿万械国) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            } else if (previewItem == ProtoID.I突触凝练机) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            } else if (previewItem == ProtoID.I欺骗型广播塔) {
                                if (result.stationType != StationType.GlobalSupportBase) {
                                    buildPreview.condition = (EBuildCondition)98;
                                    __result = false;
                                    return false;
                                }
                            }
                        }

                        if (buildPreview.item.ID == ProtoID.I星环对撞机) { // 星环对撞机，检查该圈有无
                            if (planetOrbitalRingData.Rings[ringIndex].isParticleCollider) {
                                buildPreview.condition = (EBuildCondition)97;
                                __result = false;
                                return false;
                            }
                        }
                    }
                    // 继续原可否建造判断流程
                    return true;
                }

                if (previewItem == 2311) {
                    // 电磁轨道弹射器
                    if (PlanetThemeUtils.GetVanillaThemeId(__instance.planet) != 11) { // 贫瘠荒漠
                        LogThemeCheckFailure(__instance.planet, previewItem, PlanetThemeUtils.GetVanillaThemeId(__instance.planet), "电磁轨道弹射器建造条件失败");
                        buildPreview.condition = (EBuildCondition)96;
                        __result = false;
                        return false;
                    }
                }
                if (previewItem == ProtoID.I低温工厂) {
                    int vanillaTheme = PlanetThemeUtils.GetVanillaThemeId(__instance.planet);
                    if (!(vanillaTheme == 7 || vanillaTheme == 10 || vanillaTheme == 20 || vanillaTheme == 24))
                    { // 冰星
                        LogThemeCheckFailure(__instance.planet, previewItem, vanillaTheme, "低温工厂建造条件失败");
                        buildPreview.condition = (EBuildCondition)94;
                        __result = false;
                        return false;
                    }
                }
            }
            return true;
        }

        [HarmonyPatch(typeof(BuildTool_BlueprintPaste), "CheckBuildConditions")]
        [HarmonyPostfix]
        public static void BlueprintPaste_CheckBuildConditionsPostPatch(BuildTool_BlueprintPaste __instance, ref bool __result)
        {
            int count = __instance.bpPool.Length;
            if (count == 0) {
                return;
            }
            for (int i = 0; i < count; i++) {
                BuildPreview buildPreview = __instance.bpPool[i];
                if (buildPreview.item == null) continue;
                if (IsBuildingItemIdisOrbitalStation(buildPreview.item.ID, false) || IsBuildingItemIdisOrbitalCore(buildPreview.item.ID)) {
                    if (buildPreview.condition == EBuildCondition.OutOfReach || buildPreview.condition == EBuildCondition.OutOfVerticalConstructionHeight ||
                        buildPreview.condition == EBuildCondition.NeedGround) {
                        buildPreview.condition = EBuildCondition.Ok;
                        __instance.actionBuild.model.cursorState = 0;
                        __result = true;
                    }
                }
            }
        }


        [HarmonyPatch(typeof(BuildTool_Click), "CheckBuildConditions")]
        [HarmonyPatch(typeof(BuildTool_Addon), "CheckBuildConditions")]
        //[HarmonyPatch(typeof(BuildTool_BlueprintPaste), "CheckBuildConditions")]
        [HarmonyPostfix]
        public static void CheckBuildConditionsPostPatch(BuildTool_Click __instance, ref bool __result)
        {
            int count = __instance.buildPreviews.Count;
            if (count == 0) {
                return;
            }
            for (int i = 0; i < __instance.buildPreviews.Count; i++) {
                BuildPreview buildPreview = __instance.buildPreviews[i];
                if (IsBuildingItemIdisOrbitalStation(buildPreview.item.ID, false) || IsBuildingItemIdisOrbitalCore(buildPreview.item.ID)) {
                    if (buildPreview.condition == EBuildCondition.OutOfReach || buildPreview.condition == EBuildCondition.OutOfVerticalConstructionHeight ||
                        buildPreview.condition == EBuildCondition.NeedGround) {
                        buildPreview.condition = EBuildCondition.Ok;
                        __result = true;
                        __instance.actionBuild.model.cursorState = 0;
                        string text = ((__instance.dotCount > 1) ? ("    (" + __instance.dotCount + ")") : "");
                        __instance.actionBuild.model.cursorText = "点击鼠标建造".Translate() + text;
                    }
                }
            }
        }

        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.DismantleFinally))]
        [HarmonyPrefix]
        public static void PlanetFactory_DismantleFinally_Patch(PlanetFactory __instance, int objId, ref int protoId)
        {
            if (objId <= 0) {
                if (protoId == ProtoID.I星环对撞机) { // 星环对撞机，拆除，放开再建
                    PrebuildData preBuildData = __instance.prebuildPool[-objId];
                    int preBuildringIndex = isBuildingPosYCorrect(preBuildData.pos, GetLayout(__instance.planet));
                    var data = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(__instance.planet.id);
                    data.Rings[preBuildringIndex].isParticleCollider = false;
                }
                return;
            }
        }

        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.RemoveEntityWithComponents))]
        [HarmonyPrefix]
        public static void PlanetFactory_RemoveEntityWithComponents_Patch(PlanetFactory __instance, int id)
        {
            int protoId = __instance.entityPool[id].protoId;
            bool flag1 = IsBuildingItemIdisOrbitalStation(protoId, true);
            bool flag2 = IsBuildingItemIdisOrbitalCore(protoId);
            if ((flag1 || flag2)) {
                Vector3 thisPos = __instance.entityPool[id].pos;
                var layout = GetLayout(__instance.planet);
                int position = IsBuildingPosXZCorrect(thisPos.x, thisPos.z, true, layout);
                int ringIndex = isBuildingPosYCorrect(thisPos, layout);
                if (ringIndex == -1 || position == -1) {
                    return;
                }
                var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(__instance.planet.id);
                if (protoId == ProtoID.I太空电梯) {
                    if (planetOrbitalRingData == null)
                        return;
                    planetOrbitalRingData.Rings[ringIndex].RemoveElevator(position);
                } else if (flag1) {
                    if (planetOrbitalRingData == null || planetOrbitalRingData.Rings.Count == 0)
                        return;
                    planetOrbitalRingData.Rings[ringIndex].RemoveOrbitalStation(position);
                } else if (flag2) {
                    if (planetOrbitalRingData == null)
                        return;
                    planetOrbitalRingData.Rings[ringIndex].RemoveOrbitalCore(position);
                }
                // 每秒都会重新判断并更新，所以拆除时直接删除，有第二个突触凝练机会自己补充回来的
                if (protoId == ProtoID.I突触凝练机) {
                    if (OrbitalBeacon.SynapticLathePlanet.ContainsKey(__instance.factorySystem)) {
                        OrbitalBeacon.SynapticLathePlanet.Remove(__instance.factorySystem);
                    }
                }
                if (protoId == ProtoID.I欺骗型广播塔) {
                    BanDFTinderDispatchFromHive.DFTinderShouldNotDispatchStarId.Remove(__instance.planet.star.id);
                }
                if (protoId == ProtoID.I星环对撞机) { // 星环对撞机，拆除，放开再建
                    if (planetOrbitalRingData == null)
                        return;
                    planetOrbitalRingData.Rings[ringIndex].isParticleCollider = false;
                }
            }
            if (protoId == ProtoID.I轨道连接组件 || protoId == ProtoID.I粒子加速轨道 || protoId == ProtoID.I星环电网组件) {
                var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(__instance.planet.id);
                if (planetOrbitalRingData == null)
                    return;
                (int ringBeltIndex, int beltRingIndex) = CalculateRingPosMark(__instance.entityPool[id].pos, GetLayout(__instance.planet));
                if (protoId == ProtoID.I轨道连接组件) {
                    planetOrbitalRingData.Rings[beltRingIndex].DelRing(ringBeltIndex, false);
                } else if (protoId == ProtoID.I粒子加速轨道 || protoId == ProtoID.I星环电网组件) {
                    planetOrbitalRingData.Rings[beltRingIndex].DelRing(ringBeltIndex, true);
                }
            }
        }

        // 拆除核心时，把基座一并拆除
        [HarmonyPatch(typeof(BuildTool_Dismantle), nameof(BuildTool_Dismantle.DismantleAction))]
        [HarmonyPrefix]
        public static bool DismantleActionPatch(BuildTool_Dismantle __instance)
        {
            var planetOrbitalRingData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(__instance.planet.id);
            if (planetOrbitalRingData == null) return true;
            var layout = GetLayout(__instance.planet);

            if (((VFInput._buildConfirm.onDown && __instance.cursorType == 0) || (VFInput._buildConfirm.pressing && __instance.cursorType == 1)) && __instance.buildPreviews.Count > 0) {
                foreach (BuildPreview buildPreview in __instance.buildPreviews) {
                    if (buildPreview.condition == EBuildCondition.Ok) {
                        if (BuildTool_Dismantle.showDemolishContainerQuery) {
                            if (buildPreview.objId > 0 && buildPreview.item.ID == ProtoID.I轨道反物质堆基座 || buildPreview.item.ID == ProtoID.I轨道观测站 ||
                                buildPreview.item.ID == ProtoID.I天枢座) {
                                int ringIndex = isBuildingPosYCorrect(buildPreview.lpos, layout);
                                int position = IsBuildingPosXZCorrect(buildPreview.lpos.x, buildPreview.lpos.z, true, layout);
                                var pair = planetOrbitalRingData.Rings[ringIndex].GetPair(position);
                                if (!OrbitalStationManager.StationTypeIsBase(pair.stationType)) {
                                    if (pair.OrbitalCorePoolId == -1)
                                        return true;
                                    if (pair.stationType == StationType.PowerGenCore) {
                                        int colId = __instance.factory.entityPool[__instance.factory.powerSystem.genPool[pair.OrbitalCorePoolId].entityId].colliderId;
                                        ColliderData colliderData = __instance.actionBuild.planetPhysics.GetColliderData(colId);

                                        __instance.actionBuild.DoDismantleObject(colliderData.objId);
                                    }

                                    if (pair.stationType == StationType.TurretCore) {
                                        int colId = __instance.factory.entityPool[__instance.factory.defenseSystem.turrets.buffer[pair.OrbitalCorePoolId].entityId].colliderId;
                                        ColliderData colliderData = __instance.actionBuild.planetPhysics.GetColliderData(colId);
                                        __instance.actionBuild.DoDismantleObject(colliderData.objId);
                                    }

                                    if (pair.stationType == StationType.EjectorCore) {
                                        int colId = __instance.factory.entityPool[__instance.factory.factorySystem.ejectorPool[pair.OrbitalCorePoolId].entityId].colliderId;
                                        ColliderData colliderData = __instance.actionBuild.planetPhysics.GetColliderData(colId);
                                        __instance.actionBuild.DoDismantleObject(colliderData.objId);
                                    }

                                    if (pair.stationType == StationType.ATFeildCore) {
                                        int colId = __instance.factory.entityPool[__instance.factory.defenseSystem.fieldGenerators.buffer[pair.OrbitalCorePoolId].entityId].colliderId;
                                        ColliderData colliderData = __instance.actionBuild.planetPhysics.GetColliderData(colId);
                                        __instance.actionBuild.DoDismantleObject(colliderData.objId);
                                    }

                                    if (pair.stationType == StationType.GlobalIncCore || pair.stationType == StationType.SynapticLathe || pair.stationType == StationType.BanDFTinderDispatch) {
                                        int colId = __instance.factory.entityPool[__instance.factory.defenseSystem.beacons.buffer[pair.OrbitalCorePoolId].entityId].colliderId;
                                        ColliderData colliderData = __instance.actionBuild.planetPhysics.GetColliderData(colId);
                                        __instance.actionBuild.DoDismantleObject(colliderData.objId);
                                    }

                                    //__instance.actionBuild.DoDismantleObject(pair.OrbitalCorePoolId);
                                    //__instance.dismantleQueryBox = UIMessageBox.Show("拆除基座标题".Translate(), "拆除基座文字".Translate(), "确定".Translate(), 1, new UIMessageBox.Response(__instance.DismantleQueryCancel));
                                    //return false;
                                }
                            }
                        }
                    }
                }
            }
            return true;
        }
    }
}
