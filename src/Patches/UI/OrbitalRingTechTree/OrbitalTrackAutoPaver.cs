using System;
using System.Collections.Generic;
using NebulaAPI;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;
using ProjectOrbitalRing.Utils;
using UnityEngine;
using static ProjectOrbitalRing.Patches.Logic.OrbitalRing.PosTool;

namespace ProjectOrbitalRing.Patches.UI.OrbitalRingTechTree
{
    internal enum TrackPaveStatus
    {
        Ready,
        AlreadyComplete,
        NotLocalPlanet,
        GasGiant,
        MultiplayerUnsupported,
        ItemLocked,
        InsufficientItems,
        Unavailable,
    }

    internal struct TrackPavePlan
    {
        public int PlanetId;
        public int RingIndex;
        public int RingBeltIndex; // 1 = inner, 2 = outer
        public int TrackItemId;
        public int TotalSlots;
        public int ExistingBuiltCount;
        public int ExistingPrebuildCount;
        public int MissingSlotCount;
        public int RequiredItemCount;
        public int AvailableItemCount;
        public bool IsSandboxFree;
        public TrackPaveStatus Status;
    }

    internal struct TrackPaveResult
    {
        public bool Success;
        public int BuiltCount;
        public int ConsumedItems;
        public bool RingCompleted;
        public string MessageKey;
        public object[] MessageArgs;
    }

    internal static class OrbitalTrackAutoPaver
    {
        /// <summary>
        /// Resolves which (trackItemId, ringBeltIndex) corresponds to a given stage card (0..3)
        /// on the currently inspected ring.
        /// </summary>
        public static bool ResolveStageTrackTarget(PlanetOrbitalOverviewSnapshot planetSnap, OrbitalRingBandSnapshot ringSnap,
            int stageIndex, out int trackItemId, out int ringBeltIndex)
        {
            trackItemId = 0;
            ringBeltIndex = 0;
            if (planetSnap == null || planetSnap.IsGasGiant || ringSnap == null)
            {
                return false;
            }

            switch (stageIndex)
            {
                case 0:
                    // Stage I: Primary Ring (Inner connection track; if inner already done, outer)
                    trackItemId = ProtoID.I轨道连接组件;
                    ringBeltIndex = ringSnap.IsInsideConnComplete && !ringSnap.IsOutsideConnComplete ? 2 : 1;
                    return true;
                case 1:
                    // Stage II: Dual-Track Expansion (Complete whichever connection track is missing; default outer)
                    trackItemId = ProtoID.I轨道连接组件;
                    if (!ringSnap.IsOutsideConnComplete)
                        ringBeltIndex = 2;
                    else if (!ringSnap.IsInsideConnComplete)
                        ringBeltIndex = 1;
                    else
                        ringBeltIndex = 2;
                    return true;
                case 2:
                    // Stage III: Global Power Loop (Outer low track, altitude 43)
                    trackItemId = ProtoID.I星环电网组件;
                    ringBeltIndex = 2;
                    return true;
                case 3:
                    // Stage IV: Particle Accelerator Track (Inner low track, altitude 43)
                    trackItemId = ProtoID.I粒子加速轨道;
                    ringBeltIndex = 1;
                    return true;
                default:
                    return false;
            }
        }

        public static TrackPavePlan EvaluateStage(PlanetOrbitalOverviewSnapshot planetSnap, OrbitalRingBandSnapshot ringSnap, int stageIndex)
        {
            var plan = new TrackPavePlan
            {
                PlanetId = planetSnap != null ? planetSnap.PlanetId : 0,
                RingIndex = ringSnap != null ? ringSnap.RingIndex : 0,
                Status = TrackPaveStatus.Unavailable,
            };

            if (planetSnap == null || GameMain.galaxy == null || GameMain.mainPlayer == null)
            {
                return plan;
            }
            if (planetSnap.IsGasGiant)
            {
                plan.Status = TrackPaveStatus.GasGiant;
                return plan;
            }
            if (ringSnap == null || !ResolveStageTrackTarget(planetSnap, ringSnap, stageIndex, out int itemId, out int beltIndex))
            {
                return plan;
            }

            plan.TrackItemId = itemId;
            plan.RingBeltIndex = beltIndex;

            bool stageComplete = false;
            if (stageIndex == 0) stageComplete = ringSnap.IsOneFull;
            else if (stageIndex == 1) stageComplete = ringSnap.IsAllFull;
            else if (stageIndex == 2) stageComplete = ringSnap.IsLowOutsideComplete;
            else if (stageIndex == 3) stageComplete = ringSnap.IsLowInsideComplete;

            if (stageComplete)
            {
                plan.Status = TrackPaveStatus.AlreadyComplete;
                return plan;
            }

            if (NebulaModAPI.IsMultiplayerActive)
            {
                plan.Status = TrackPaveStatus.MultiplayerUnsupported;
                return plan;
            }

            PlanetData localPlanet = GameMain.localPlanet;
            if (localPlanet == null || localPlanet.id != planetSnap.PlanetId || localPlanet.factory == null)
            {
                plan.Status = TrackPaveStatus.NotLocalPlanet;
                return plan;
            }

            PlanetFactory factory = localPlanet.factory;
            OrbitalRingLayout layout = GetLayout(localPlanet);
            int segmentCount = GetRingSegmentCount(layout);
            plan.TotalSlots = segmentCount;

            ScanExistingBandSlots(factory, layout, plan.RingIndex, beltIndex, itemId, segmentCount,
                out _, out int builtCount, out int prebuildCount, out int missingCount, out int requiredItems);

            plan.ExistingBuiltCount = builtCount;
            plan.ExistingPrebuildCount = prebuildCount;
            plan.MissingSlotCount = missingCount;
            plan.RequiredItemCount = requiredItems;
            plan.IsSandboxFree = GameMain.sandboxToolsEnabled;
            plan.AvailableItemCount = CountPlayerItems(GameMain.mainPlayer, itemId);

            bool itemUnlocked = GameMain.history != null && GameMain.history.ItemUnlocked(itemId);
            if (!plan.IsSandboxFree && !itemUnlocked && plan.AvailableItemCount <= 0)
            {
                plan.Status = TrackPaveStatus.ItemLocked;
                return plan;
            }

            if (!plan.IsSandboxFree && plan.AvailableItemCount < plan.RequiredItemCount)
            {
                plan.Status = TrackPaveStatus.InsufficientItems;
                return plan;
            }

            plan.Status = TrackPaveStatus.Ready;
            return plan;
        }

        public static TrackPaveResult ExecuteStagePave(PlanetOrbitalOverviewSnapshot planetSnap, OrbitalRingBandSnapshot ringSnap, int stageIndex)
        {
            TrackPavePlan plan = EvaluateStage(planetSnap, ringSnap, stageIndex);
            if (plan.Status != TrackPaveStatus.Ready)
            {
                return new TrackPaveResult
                {
                    Success = false,
                    MessageKey = "PaveErrUnavailable",
                };
            }

            PlanetData planet = GameMain.localPlanet;
            Player player = GameMain.mainPlayer;
            if (planet == null || planet.id != plan.PlanetId || planet.factory == null || player == null)
            {
                return new TrackPaveResult
                {
                    Success = false,
                    MessageKey = "PaveErrNotLocal",
                };
            }

            ItemProto itemProto = LDB.items != null ? LDB.items.Select(plan.TrackItemId) : null;
            if (itemProto == null)
            {
                return new TrackPaveResult
                {
                    Success = false,
                    MessageKey = "PaveErrUnavailable",
                };
            }

            if (!TryGetTrackPlacement(plan.TrackItemId, out _, out int altitude))
            {
                return new TrackPaveResult
                {
                    Success = false,
                    MessageKey = "PaveErrUnavailable",
                };
            }

            PlanetFactory factory = planet.factory;
            OrbitalRingLayout layout = GetLayout(planet);
            int segmentCount = GetRingSegmentCount(layout);

            // Re-scan right before mutating factory
            ScanExistingBandSlots(factory, layout, plan.RingIndex, plan.RingBeltIndex, plan.TrackItemId, segmentCount,
                out int[] slotObjIds, out _, out _, out _, out int requiredItems);

            bool isSandboxFree = GameMain.sandboxToolsEnabled;
            int consumedItems = 0;
            if (!isSandboxFree && requiredItems > 0)
            {
                int avail = CountPlayerItems(player, plan.TrackItemId);
                if (avail < requiredItems)
                {
                    return new TrackPaveResult
                    {
                        Success = false,
                        MessageKey = "PaveErrInsufficient",
                        MessageArgs = new object[] { avail, requiredItems },
                    };
                }
                if (!TryConsumePlayerItems(player, plan.TrackItemId, requiredItems))
                {
                    return new TrackPaveResult
                    {
                        Success = false,
                        MessageKey = "PaveErrInsufficient",
                        MessageArgs = new object[] { CountPlayerItems(player, plan.TrackItemId), requiredItems },
                    };
                }
                consumedItems = requiredItems;
            }

            // Ensure planet orbital ring data exists before OnBeltBuilt fires
            OrbitalStationManager.Instance.AddPlanetId(planet.id, layout);

            double targetLatDeg = GetTargetLatitudeDeg(layout, plan.RingIndex, plan.RingBeltIndex);
            double radius = planet.realRadius + 0.2d + altitude * 1.3333333d;
            double latRad = targetLatDeg * Math.PI / 180d;
            double height = Math.Sin(latRad) * radius;
            double horizontalRadius = Math.Sqrt(Math.Max(0d, radius * radius - height * height));

            // Step 1: Create prebuilds for empty slots, and clear itemRequired on pre-existing prebuilds we just paid for
            var prebuildsToFinish = new List<int>(segmentCount);
            for (int i = 0; i < segmentCount; i++)
            {
                int existing = slotObjIds[i];
                if (existing > 0)
                {
                    continue;
                }
                if (existing < 0)
                {
                    int preId = -existing;
                    if (preId > 0 && preId < factory.prebuildCursor && factory.prebuildPool[preId].id == preId)
                    {
                        factory.prebuildPool[preId].itemRequired = 0;
                        prebuildsToFinish.Add(preId);
                        continue;
                    }
                }

                double lon = 2d * Math.PI * i / segmentCount;
                Vector3 pos = new Vector3(
                    (float)(Math.Sin(lon) * horizontalRadius),
                    (float)height,
                    (float)(Math.Cos(lon) * horizontalRadius));
                Quaternion rot = TrackRotation(pos, Quaternion.identity, Vector3.zero);

                PrebuildData prebuild = default(PrebuildData);
                prebuild.protoId = (short)plan.TrackItemId;
                prebuild.modelIndex = (short)itemProto.ModelIndex;
                prebuild.pos = pos;
                prebuild.pos2 = pos;
                prebuild.rot = rot;
                prebuild.rot2 = rot;
                prebuild.tilt = 0f;
                prebuild.itemRequired = 0;

                int newPreId = factory.AddPrebuildDataWithComponents(prebuild);
                slotObjIds[i] = -newPreId;
                prebuildsToFinish.Add(newPreId);
            }

            // Step 2: Reset existing belt connections on our ring slots so all N nodes stitch cleanly into one closed loop
            CargoTraffic traffic = factory.cargoTraffic;
            for (int i = 0; i < segmentCount; i++)
            {
                int objId = slotObjIds[i];
                if (objId > 0 && objId < factory.entityCursor && factory.entityPool[objId].id == objId)
                {
                    int beltId = factory.entityPool[objId].beltId;
                    if (beltId > 0 && traffic != null && beltId < traffic.beltCursor && traffic.beltPool[beltId].id == beltId)
                    {
                        traffic.AlterBeltConnections(beltId, 0, 0, 0, 0);
                    }
                    factory.ClearObjectConn(objId);
                }
                else if (objId < 0)
                {
                    factory.ClearObjectConn(objId);
                }
            }

            // Step 3: Write canonical circular connections (slot 0 output -> next slot 1 input)
            for (int i = 0; i < segmentCount; i++)
            {
                int curr = slotObjIds[i];
                int next = slotObjIds[(i + 1) % segmentCount];
                if (curr != 0 && next != 0)
                {
                    factory.WriteObjectConn(curr, 0, true, next, 1);
                }
            }

            // Step 4: Finalize all prebuilds into real entities
            int builtCount = 0;
            for (int i = 0; i < prebuildsToFinish.Count; i++)
            {
                int preId = prebuildsToFinish[i];
                if (preId > 0 && preId < factory.prebuildCursor && factory.prebuildPool[preId].id == preId)
                {
                    factory.BuildFinally(player, preId, true, false);
                    builtCount++;
                }
            }

            // Step 5: Re-collect built entityIds on the band & normalize/close the loop deterministically
            int firstBuiltEntity = FindFirstBandEntity(factory, layout, plan.RingIndex, plan.RingBeltIndex, plan.TrackItemId);
            if (firstBuiltEntity > 0)
            {
                if (StructuralTrackPolicy.Enabled)
                {
                    StructuralTrackConstruction.NormalizeComponent(factory, firstBuiltEntity);
                }
                else
                {
                    RelinkNonStructuralBand(factory, layout, plan.RingIndex, plan.RingBeltIndex, plan.TrackItemId, segmentCount);
                }
                OrbitalConnect.OnBeltBuiltPostPatch(ref factory, firstBuiltEntity);
            }

            PlanetOrbitalRingData ringData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planet.id);
            bool ringCompleted = false;
            if (ringData != null && plan.RingIndex >= 0 && plan.RingIndex < ringData.Rings.Count)
            {
                EquatorRing eq = ringData.Rings[plan.RingIndex];
                if (plan.TrackItemId == ProtoID.I轨道连接组件)
                {
                    ringCompleted = plan.RingBeltIndex == 1 ? eq.isInsideRingComplete : eq.isOutsideRingComplete;
                }
                else if (plan.TrackItemId == ProtoID.I星环电网组件)
                {
                    ringCompleted = eq.isLowOutsideRingComplete;
                }
                else if (plan.TrackItemId == ProtoID.I粒子加速轨道)
                {
                    ringCompleted = eq.isLowInsideRingComplete;
                }
            }

            return new TrackPaveResult
            {
                Success = true,
                BuiltCount = builtCount,
                ConsumedItems = consumedItems,
                RingCompleted = ringCompleted,
                MessageKey = isSandboxFree ? "PaveSuccessFree" : "PaveSuccess",
                MessageArgs = isSandboxFree
                    ? new object[] { builtCount }
                    : new object[] { builtCount, itemProto.name, consumedItems },
            };
        }

        private static int GetRingSegmentCount(OrbitalRingLayout layout)
        {
            double longitudeStep = layout.AngleUnit * (layout.HasLowerStationRing ? 1d : 2d);
            if (longitudeStep <= 0.0001d) longitudeStep = 0.36d;
            return Math.Max(16, Mathf.RoundToInt((float)(360d / longitudeStep)));
        }

        private static double GetTargetLatitudeDeg(OrbitalRingLayout layout, int ringIndex, int ringBeltIndex)
        {
            if (!layout.HasLowerStationRing)
            {
                return ringBeltIndex == 2 ? 3d * layout.AngleUnit : -3d * layout.AngleUnit;
            }
            double sign = ringIndex == 0 ? 1d : -1d;
            return ringBeltIndex == 2 ? sign * 12d * layout.AngleUnit : sign * 8d * layout.AngleUnit;
        }

        private static int LongitudeToSlot(Vector3 pos, int segmentCount)
        {
            double lon = Math.Atan2(pos.x, pos.z);
            if (lon < 0d) lon += 2d * Math.PI;
            int idx = (int)Math.Round(lon / (2d * Math.PI) * segmentCount);
            idx %= segmentCount;
            if (idx < 0) idx += segmentCount;
            return idx;
        }

        private static void ScanExistingBandSlots(PlanetFactory factory, OrbitalRingLayout layout,
            int targetRingIndex, int targetBeltIndex, int trackItemId, int segmentCount,
            out int[] slotObjIds, out int builtCount, out int prebuildCount, out int missingCount, out int requiredItems)
        {
            slotObjIds = new int[segmentCount];
            builtCount = 0;
            prebuildCount = 0;

            if (factory.entityPool != null)
            {
                int cursor = Math.Min(factory.entityCursor, factory.entityPool.Length);
                for (int id = 1; id < cursor; id++)
                {
                    ref EntityData ent = ref factory.entityPool[id];
                    if (ent.id != id || ent.protoId != trackItemId || ent.beltId <= 0) continue;
                    var mark = CalculateRingPosMark(ent.pos, layout);
                    if (mark.ringIndex != targetRingIndex || mark.ringBeltIndex != targetBeltIndex) continue;

                    int slot = LongitudeToSlot(ent.pos, segmentCount);
                    if (slotObjIds[slot] == 0)
                    {
                        slotObjIds[slot] = id;
                        builtCount++;
                    }
                }
            }

            int prebuildRequiredItems = 0;
            if (factory.prebuildPool != null)
            {
                int cursor = Math.Min(factory.prebuildCursor, factory.prebuildPool.Length);
                for (int id = 1; id < cursor; id++)
                {
                    ref PrebuildData pre = ref factory.prebuildPool[id];
                    if (pre.id != id || pre.protoId != trackItemId) continue;
                    var mark = CalculateRingPosMark(pre.pos, layout);
                    if (mark.ringIndex != targetRingIndex || mark.ringBeltIndex != targetBeltIndex) continue;

                    int slot = LongitudeToSlot(pre.pos, segmentCount);
                    if (slotObjIds[slot] == 0)
                    {
                        slotObjIds[slot] = -id;
                        prebuildCount++;
                        if (pre.itemRequired > 0)
                        {
                            prebuildRequiredItems += pre.itemRequired;
                        }
                    }
                }
            }

            missingCount = segmentCount - builtCount - prebuildCount;
            requiredItems = missingCount + prebuildRequiredItems;
        }

        private static int FindFirstBandEntity(PlanetFactory factory, OrbitalRingLayout layout,
            int targetRingIndex, int targetBeltIndex, int trackItemId)
        {
            if (factory == null || factory.entityPool == null) return 0;
            int cursor = Math.Min(factory.entityCursor, factory.entityPool.Length);
            for (int id = 1; id < cursor; id++)
            {
                ref EntityData ent = ref factory.entityPool[id];
                if (ent.id != id || ent.protoId != trackItemId || ent.beltId <= 0) continue;
                var mark = CalculateRingPosMark(ent.pos, layout);
                if (mark.ringIndex == targetRingIndex && mark.ringBeltIndex == targetBeltIndex)
                {
                    return id;
                }
            }
            return 0;
        }

        private static void RelinkNonStructuralBand(PlanetFactory factory, OrbitalRingLayout layout,
            int targetRingIndex, int targetBeltIndex, int trackItemId, int segmentCount)
        {
            CargoTraffic traffic = factory.cargoTraffic;
            if (traffic == null || factory.entityPool == null) return;

            int[] entities = new int[segmentCount];
            int cursor = Math.Min(factory.entityCursor, factory.entityPool.Length);
            for (int id = 1; id < cursor; id++)
            {
                ref EntityData ent = ref factory.entityPool[id];
                if (ent.id != id || ent.protoId != trackItemId || ent.beltId <= 0) continue;
                var mark = CalculateRingPosMark(ent.pos, layout);
                if (mark.ringIndex != targetRingIndex || mark.ringBeltIndex != targetBeltIndex) continue;
                int slot = LongitudeToSlot(ent.pos, segmentCount);
                if (entities[slot] == 0) entities[slot] = id;
            }

            for (int i = 0; i < segmentCount; i++)
            {
                int curr = entities[i];
                if (curr <= 0) continue;
                int beltId = factory.entityPool[curr].beltId;
                if (beltId > 0) traffic.AlterBeltConnections(beltId, 0, 0, 0, 0);
                factory.ClearObjectConn(curr);
            }
            for (int i = 0; i < segmentCount; i++)
            {
                int curr = entities[i];
                int next = entities[(i + 1) % segmentCount];
                if (curr > 0 && next > 0)
                {
                    factory.WriteObjectConn(curr, 0, true, next, 1);
                }
            }
            for (int i = 0; i < segmentCount; i++)
            {
                int curr = entities[i];
                int prev = entities[(i - 1 + segmentCount) % segmentCount];
                int next = entities[(i + 1) % segmentCount];
                if (curr <= 0) continue;
                int beltId = factory.entityPool[curr].beltId;
                int prevBelt = prev > 0 ? factory.entityPool[prev].beltId : 0;
                int nextBelt = next > 0 ? factory.entityPool[next].beltId : 0;
                if (beltId > 0)
                {
                    traffic.AlterBeltConnections(beltId, nextBelt, 0, prevBelt, 0);
                }
            }
        }

        public static int CountPlayerItems(Player player, int itemId)
        {
            if (player == null || itemId <= 0) return 0;
            int total = 0;
            if (player.package != null)
            {
                total += player.package.GetItemCount(itemId);
            }
            if (player.deliveryPackage != null && player.deliveryPackage.unlocked)
            {
                total += player.deliveryPackage.GetItemCount(itemId);
            }
            return total;
        }

        private static bool TryConsumePlayerItems(Player player, int itemId, int count)
        {
            if (count <= 0) return true;
            if (player == null || CountPlayerItems(player, itemId) < count) return false;

            int remaining = count;
            if (player.package != null && remaining > 0)
            {
                int inPkg = player.package.GetItemCount(itemId);
                if (inPkg > 0)
                {
                    int take = Math.Min(remaining, inPkg);
                    int inc;
                    int taken = player.package.TakeItem(itemId, take, out inc);
                    remaining -= taken;
                }
            }

            if (player.deliveryPackage != null && player.deliveryPackage.unlocked && remaining > 0)
            {
                int takeItemId = itemId;
                int takeCount = remaining;
                int inc;
                player.deliveryPackage.TakeItems(ref takeItemId, ref takeCount, out inc);
                remaining -= takeCount;
            }

            return remaining <= 0;
        }
    }
}
