using System;
using HarmonyLib;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.Logic.FixMoonRadius
{
    // 网格经度分段数的唯一权威来源必须是原版 PlanetGrid.segmentTable：
    // PlatformSystem（地基网格 reformOffsets / GetReformIndexForSegment）、
    // 地形着色器（_SegmentTable 贴图）以及存档里已经写好的 reformOffsets 全都是按这张表来的。
    //
    // 之前这里沿用了 GalacticScale 的 LUT Rework（keyedLUTs）去覆盖
    // PlanetGrid.DetermineLongitudeSegmentCount。那个 LUT 是在“planet.radius 固定 200、只改
    // realRadius”的 GS 模型下算出来的：segment 200 时它恰好和原版表完全一致，所以半径 200 的
    // 星球看不出问题；但本 mod 的小卫星是真的把 radius 改成 100，此时 LUT 算出来的经度分段
    // （例如纬度 28.8° 处 84）和原版表（80）对不上，于是：
    //   · 地基刷子用 PlanetGrid 的分段数算位置（地形整平在这里）；
    //   · 地基格子/高亮/存档数据却按 PlatformSystem 的分段数取下标（地基显示在那里）；
    // 两者在纬向偏差最多接近一整格，表现就是地基实际建造位置和鼠标指向的地面位置错位。
    // r=100 卫星上 25 个纬度带里有 14 个对不上，所以错位非常明显。
    //
    // 本 mod 的星球半径就是真实半径，原版 segmentTable 本身会随 segment（=半径）缩放，
    // 不需要 GS 那套 LUT；去掉覆盖后三处自动一致，且不会改动存档里已有的 reformOffsets。
    // GS 装载时它自己会同时替换 PlanetGrid / PlatformSystem / UI 贴图，这里必须让路，
    // 否则两个 prefix 的先后顺序不同还会再制造一次不一致。
    public partial class PatchOnPlanetGrid
    {
        [HarmonyPrepare]
        public static bool Prepare()
        {
            return !ProjectOrbitalRing.GalacticScale2Compatibility;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(PlanetGrid), "CalcSegmentsAcross")]
        public static bool CalcSegmentsAcross(PlanetGrid __instance, Vector3 posR, Vector3 posA, Vector3 posB, ref float __result)
        {
            //No config check for Planet size change since this replicates vanilla in case of size 200
            posR.Normalize();
            posA.Normalize();
            posB.Normalize();
            var num = Mathf.Asin(posR.y);
            var f = num / ((float)Math.PI * 2f) * __instance.segment;
            var latitudeIndex = Mathf.FloorToInt(Mathf.Max(0f, Mathf.Abs(f) - 0.1f));
            float num2 = PlanetGrid.DetermineLongitudeSegmentCount(latitudeIndex, __instance.segment);
            //Replaced the fixed value 0.0048 with 1/segments * 0.96 [based on planet size 200: 1/200 = 0.005; 0.005 * 0.96 = 0.0048
            //since the value has to become smaller the larger the planet is, the inverse value (1/x) is used in the calculation
            var num3 = Mathf.Max(1.0f / __instance.segment * 0.96f, Mathf.Cos(num) * (float)Math.PI * 2f / (num2 * 5f));
            var num4 = (float)Math.PI * 2f / (__instance.segment * 5f);
            var num5 = Mathf.Asin(posA.y);
            var num6 = Mathf.Atan2(posA.x, 0f - posA.z);
            var num7 = Mathf.Asin(posB.y);
            var num8 = Mathf.Atan2(posB.x, 0f - posB.z);
            var num9 = Mathf.Abs(Mathf.DeltaAngle(num6 * 57.29578f, num8 * 57.29578f) * ((float)Math.PI / 180f));
            var num10 = Mathf.Abs(num5 - num7);
            var num11 = num10 + num9;
            var num12 = 0f;
            var num13 = 1f;
            if (num11 > 0f)
            {
                num12 = num9 / num11;
                num13 = num10 / num11;
            }

            var num14 = num3 * num12 + num4 * num13;
            __result = (posA - posB).magnitude / num14;
            return false;
        }
    }
}