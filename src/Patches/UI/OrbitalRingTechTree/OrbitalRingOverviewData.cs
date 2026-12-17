using System;
using System.Collections.Generic;
using ProjectOrbitalRing.Patches.Logic;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;
using ProjectOrbitalRing.Utils;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.UI.OrbitalRingTechTree
{
    internal enum OrbitalSlotCategory
    {
        Empty = 0,
        ElevatorOnly = 1,
        Logistics = 2,
        Production = 3,
        Power = 4,
        Defense = 5,
        Tianshu = 6,
    }

    internal struct OrbitalSlotSnapshot
    {
        public int SlotIndex;
        public float AngleDeg;
        public bool HasElevator;
        public OrbitalSlotCategory Category;
        public EquatorRing.StationType StationType;
        public int ProtoId;
    }

    internal sealed class OrbitalRingBandSnapshot
    {
        public int RingIndex;
        public int Capacity;
        public int ElevatorAnchorCount;
        public int SpaceStationCount;

        public readonly bool[] InsideConnBuckets = new bool[360];
        public readonly bool[] OutsideConnBuckets = new bool[360];
        public readonly bool[] PowerGridBuckets = new bool[360];
        public readonly bool[] ColliderBuckets = new bool[360];

        public int InsideConnDeg;
        public int OutsideConnDeg;
        public int PowerGridDeg;
        public int ColliderDeg;

        public bool IsInsideConnComplete;
        public bool IsOutsideConnComplete;
        public bool IsLowInsideComplete;
        public bool IsLowOutsideComplete;

        public bool IsOneFull { get { return IsInsideConnComplete || IsOutsideConnComplete; } }
        public bool IsAllFull { get { return IsInsideConnComplete && IsOutsideConnComplete; } }
        public bool IsGlobalPowerRingActive { get { return IsOneFull && IsLowOutsideComplete; } }
        public bool IsColliderRingActive { get { return IsOneFull && IsLowInsideComplete; } }

        public bool HasParticleCollider;
        public bool HasTianshu;
        public bool HasATFieldCore;
        public bool HasGlobalIncCore;
        public bool HasSynapticLatheCore;
        public bool HasDeceptiveTowerCore;

        public int ElevatorCount;
        public int LogisticsPortCount;
        public int SmelterCount;
        public int SpaceDockCount;
        public int HydroponicCount;
        public int ColliderCount;
        public int ReactorBaseCount;
        public int ReactorCoreCount;
        public int DefenseBaseCount;
        public int TurretCoreCount;
        public int EjectorCoreCount;
        public int TianshuBaseCount;
        public int TianshuCoreCount;

        public int StorageKindCount;
        public long StorageTotalCount;

        public OrbitalSlotSnapshot[] Slots = new OrbitalSlotSnapshot[0];

        public int BestSingleConnDeg
        {
            get { return Math.Max(InsideConnDeg, OutsideConnDeg); }
        }

        public int StageCompletedCount
        {
            get
            {
                int stages = 0;
                if (IsOneFull) stages++;
                if (IsAllFull) stages++;
                if (IsGlobalPowerRingActive) stages++;
                if (IsColliderRingActive && HasParticleCollider) stages++;
                return stages;
            }
        }
    }

    internal sealed class PlanetOrbitalOverviewSnapshot
    {
        public int PlanetId;
        public int StarId;
        public string PlanetName;
        public string StarName;
        public bool IsGasGiant;
        public bool IsLocalPlanet;
        public float PlanetRadius;
        public int RingCount;
        public int PlanetIncLevel;
        public bool IsAnyRingFull;
        public bool IsGlobalPowerActive;
        public bool HasATFieldInstalled;
        public bool IsATFieldActive;
        public bool HasSynapticLatheInstalled;
        public int SynapticLatheSpeed;
        public bool HasDeceptiveTowerInstalled;
        public bool IsDarkFogTinderBlocked;
        public bool HasHyperRelayInSystem;
        public bool HasHyperRelayOnPlanet;

        public readonly List<OrbitalRingBandSnapshot> Rings = new List<OrbitalRingBandSnapshot>();
    }

    internal sealed class GalaxyOrbitalSummary
    {
        public int TotalPlanets;
        public int CompletedRingPlanets;
        public int GlobalPowerPlanets;
        public int HyperRelayStars;
    }

    internal static class OrbitalRingOverviewData
    {
        internal static GalaxyOrbitalSummary BuildGalaxySummary()
        {
            var summary = new GalaxyOrbitalSummary();
            GalaxyData galaxy = GameMain.galaxy;
            GameData data = GameMain.data;
            if (galaxy == null || data == null) return summary;

            var visitedPlanets = new HashSet<int>();
            var relayStars = new HashSet<int>();

            if (data.factories != null)
            {
                int count = Math.Min(data.factoryCount, data.factories.Length);
                for (int i = 0; i < count; i++)
                {
                    PlanetFactory factory = data.factories[i];
                    PlanetData planet = factory != null ? factory.planet : null;
                    if (planet == null || !visitedPlanets.Add(planet.id)) continue;

                    if (planet.type != EPlanetType.Gas)
                    {
                        summary.TotalPlanets++;
                        PlanetOrbitalRingData ringData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planet.id);
                        if (ringData != null)
                        {
                            if (ringData.IsRingFull()) summary.CompletedRingPlanets++;
                            if (ringData.IsGlobalPowerActive()) summary.GlobalPowerPlanets++;
                        }
                    }

                    if (planet.star != null && StarGate.StarGateExit(planet.id))
                    {
                        relayStars.Add(planet.star.id);
                    }
                }
            }

            if (galaxy.stars != null)
            {
                for (int s = 0; s < galaxy.stars.Length; s++)
                {
                    StarData star = galaxy.stars[s];
                    if (star == null) continue;
                    if (StarGate.StarGateExit(star.id * 100 + 1))
                    {
                        relayStars.Add(star.id);
                    }
                }
            }

            summary.HyperRelayStars = relayStars.Count;
            return summary;
        }

        internal static List<PlanetData> GetInspectablePlanets()
        {
            var result = new List<PlanetData>();
            var seen = new HashSet<int>();

            GameData data = GameMain.data;
            if (data != null && data.factories != null)
            {
                int count = Math.Min(data.factoryCount, data.factories.Length);
                for (int i = 0; i < count; i++)
                {
                    PlanetFactory factory = data.factories[i];
                    PlanetData planet = factory != null ? factory.planet : null;
                    if (planet != null && seen.Add(planet.id))
                    {
                        result.Add(planet);
                    }
                }
            }

            PlanetData local = GameMain.localPlanet;
            if (local != null && seen.Add(local.id))
            {
                result.Add(local);
            }

            result.Sort((a, b) =>
            {
                if (local != null)
                {
                    if (a.id == local.id && b.id != local.id) return -1;
                    if (b.id == local.id && a.id != local.id) return 1;
                }
                return a.id.CompareTo(b.id);
            });

            return result;
        }

        internal static PlanetOrbitalOverviewSnapshot BuildPlanetSnapshot(PlanetData planet)
        {
            if (planet == null) return null;

            var snapshot = new PlanetOrbitalOverviewSnapshot
            {
                PlanetId = planet.id,
                StarId = planet.star != null ? planet.star.id : planet.id / 100,
                PlanetName = !string.IsNullOrEmpty(planet.displayName) ? planet.displayName : planet.name,
                StarName = planet.star != null
                    ? (!string.IsNullOrEmpty(planet.star.displayName) ? planet.star.displayName : planet.star.name)
                    : "",
                IsGasGiant = planet.type == EPlanetType.Gas,
                IsLocalPlanet = GameMain.localPlanet != null && GameMain.localPlanet.id == planet.id,
                PlanetRadius = PosTool.GetSurfaceRadius(planet),
                HasHyperRelayInSystem = StarGate.StarGateExit(planet.id),
                IsDarkFogTinderBlocked = planet.star != null &&
                    BanDFTinderDispatchFromHive.DFTinderShouldNotDispatchStarId.Contains(planet.star.id),
            };

            PlanetFactory factory = planet.factory;
            if (snapshot.IsGasGiant)
            {
                snapshot.HasHyperRelayOnPlanet = HasEntityOfProto(factory, ProtoID.I超空间中继器核心);
                snapshot.RingCount = 0;
                return snapshot;
            }

            PosTool.OrbitalRingLayout layout = PosTool.GetLayout(planet);
            PlanetOrbitalRingData ringData = OrbitalStationManager.Instance.GetPlanetOrbitalRingData(planet.id);
            int ringCount = (ringData != null && ringData.Rings.Count > 0) ? ringData.Rings.Count : layout.StationRingCount;
            snapshot.RingCount = ringCount;

            if (ringData != null)
            {
                snapshot.PlanetIncLevel = ringData.planetIncLevel;
                snapshot.IsAnyRingFull = ringData.IsRingFull();
                snapshot.IsGlobalPowerActive = ringData.IsGlobalPowerActive();
            }

            int latheSpeed;
            if (factory != null && factory.factorySystem != null &&
                OrbitalBeacon.SynapticLathePlanet.TryGetValue(factory.factorySystem, out latheSpeed))
            {
                snapshot.SynapticLatheSpeed = latheSpeed;
            }

            for (int r = 0; r < ringCount; r++)
            {
                EquatorRing eqRing = (ringData != null && r < ringData.Rings.Count) ? ringData.Rings[r] : null;
                OrbitalRingBandSnapshot band = BuildBandSnapshot(factory, layout, eqRing, r);
                snapshot.Rings.Add(band);

                if (band.HasATFieldCore)
                {
                    snapshot.HasATFieldInstalled = true;
                    if (band.IsOneFull) snapshot.IsATFieldActive = true;
                }
                if (band.HasSynapticLatheCore) snapshot.HasSynapticLatheInstalled = true;
                if (band.HasDeceptiveTowerCore) snapshot.HasDeceptiveTowerInstalled = true;
            }

            ScanTrackCoverage(factory, layout, snapshot);

            for (int r = 0; r < snapshot.Rings.Count; r++)
            {
                FinalizeBandTrackStats(snapshot.Rings[r]);
            }

            return snapshot;
        }

        private static OrbitalRingBandSnapshot BuildBandSnapshot(
            PlanetFactory factory,
            PosTool.OrbitalRingLayout layout,
            EquatorRing ring,
            int ringIndex)
        {
            int capacity = ring != null ? ring.Capacity : layout.StationCapacity;
            var band = new OrbitalRingBandSnapshot
            {
                RingIndex = ringIndex,
                Capacity = capacity,
                ElevatorAnchorCount = capacity / 2,
                SpaceStationCount = ring != null ? ring.SpaceStationCount : 0,
                IsInsideConnComplete = ring != null && ring.isInsideRingComplete,
                IsOutsideConnComplete = ring != null && ring.isOutsideRingComplete,
                IsLowInsideComplete = ring != null && ring.isLowInsideRingComplete,
                IsLowOutsideComplete = ring != null && ring.isLowOutsideRingComplete,
                HasParticleCollider = ring != null && ring.isParticleCollider,
                Slots = new OrbitalSlotSnapshot[capacity],
            };

            for (int slot = 0; slot < capacity; slot++)
            {
                var slotSnap = new OrbitalSlotSnapshot
                {
                    SlotIndex = slot,
                    AngleDeg = (float)layout.GetStationAngle(slot),
                    HasElevator = false,
                    Category = OrbitalSlotCategory.Empty,
                    StationType = EquatorRing.StationType.None,
                    ProtoId = 0,
                };

                if (ring != null)
                {
                    ValueTuple<int, int, EquatorRing.StationType, int> pair = ring.GetPair(slot);
                    slotSnap.HasElevator = pair.Item1 != -1;
                    slotSnap.StationType = pair.Item3;

                    if (slotSnap.HasElevator)
                    {
                        band.ElevatorCount++;
                        slotSnap.Category = OrbitalSlotCategory.ElevatorOnly;
                        slotSnap.ProtoId = ProtoID.I太空电梯;
                    }

                    ClassifySlot(factory, pair.Item2, pair.Item4, pair.Item3, band, ref slotSnap);
                }

                band.Slots[slot] = slotSnap;
            }

            if (ring != null && ring.orbitalRingStorage != null && ring.orbitalRingStorage.storageItem != null)
            {
                Dictionary<int, int[]> items = ring.orbitalRingStorage.storageItem;
                lock (items)
                {
                    int kinds = 0;
                    long total = 0;
                    foreach (KeyValuePair<int, int[]> kv in items)
                    {
                        int cnt = (kv.Value != null && kv.Value.Length > 0) ? kv.Value[0] : 0;
                        if (cnt > 0)
                        {
                            kinds++;
                            total += cnt;
                        }
                    }
                    band.StorageKindCount = kinds;
                    band.StorageTotalCount = total;
                }
            }

            return band;
        }

        private static void ClassifySlot(
            PlanetFactory factory,
            int stationPoolId,
            int corePoolId,
            EquatorRing.StationType stationType,
            OrbitalRingBandSnapshot band,
            ref OrbitalSlotSnapshot slotSnap)
        {
            switch (stationType)
            {
                case EquatorRing.StationType.None:
                    return;

                case EquatorRing.StationType.Station:
                {
                    band.LogisticsPortCount++;
                    slotSnap.Category = OrbitalSlotCategory.Logistics;
                    int protoId = ResolveStationProtoId(factory, stationPoolId);
                    slotSnap.ProtoId = protoId > 0 ? protoId : ProtoID.I太空物流港;
                    return;
                }

                case EquatorRing.StationType.Assembler:
                {
                    slotSnap.Category = OrbitalSlotCategory.Production;
                    int protoId = ResolveAssemblerProtoId(factory, stationPoolId);
                    slotSnap.ProtoId = protoId > 0 ? protoId : ProtoID.I轨道熔炼站;
                    if (protoId == ProtoID.I星环对撞机)
                    {
                        band.ColliderCount++;
                        band.HasParticleCollider = true;
                    }
                    else if (protoId == ProtoID.I太空船坞)
                    {
                        band.SpaceDockCount++;
                    }
                    else if (protoId == ProtoID.I轨道水培舱)
                    {
                        band.HydroponicCount++;
                    }
                    else
                    {
                        band.SmelterCount++;
                    }
                    return;
                }

                case EquatorRing.StationType.PowerGenBase:
                {
                    band.ReactorBaseCount++;
                    slotSnap.Category = OrbitalSlotCategory.Power;
                    slotSnap.ProtoId = ProtoID.I轨道反物质堆基座;
                    return;
                }

                case EquatorRing.StationType.PowerGenCore:
                {
                    band.ReactorBaseCount++;
                    band.ReactorCoreCount++;
                    slotSnap.Category = OrbitalSlotCategory.Power;
                    slotSnap.ProtoId = ProtoID.I轨道反物质堆核心;
                    return;
                }

                case EquatorRing.StationType.TurretBase:
                {
                    band.DefenseBaseCount++;
                    slotSnap.Category = OrbitalSlotCategory.Defense;
                    slotSnap.ProtoId = ProtoID.I轨道观测站;
                    return;
                }

                case EquatorRing.StationType.TurretCore:
                {
                    band.DefenseBaseCount++;
                    band.TurretCoreCount++;
                    slotSnap.Category = OrbitalSlotCategory.Defense;
                    slotSnap.ProtoId = ProtoID.I重型电浆炮;
                    return;
                }

                case EquatorRing.StationType.EjectorCore:
                {
                    band.DefenseBaseCount++;
                    band.EjectorCoreCount++;
                    slotSnap.Category = OrbitalSlotCategory.Defense;
                    slotSnap.ProtoId = ProtoID.I重型电磁弹射器;
                    return;
                }

                case EquatorRing.StationType.GlobalSupportBase:
                {
                    band.TianshuBaseCount++;
                    band.HasTianshu = true;
                    slotSnap.Category = OrbitalSlotCategory.Tianshu;
                    slotSnap.ProtoId = ProtoID.I天枢座;
                    return;
                }

                case EquatorRing.StationType.ATFeildCore:
                {
                    band.TianshuBaseCount++;
                    band.TianshuCoreCount++;
                    band.HasTianshu = true;
                    band.HasATFieldCore = true;
                    slotSnap.Category = OrbitalSlotCategory.Tianshu;
                    slotSnap.ProtoId = ProtoID.I星环护盾组件;
                    return;
                }

                case EquatorRing.StationType.GlobalIncCore:
                {
                    band.TianshuBaseCount++;
                    band.TianshuCoreCount++;
                    band.HasTianshu = true;
                    band.HasGlobalIncCore = true;
                    slotSnap.Category = OrbitalSlotCategory.Tianshu;
                    int protoId = ResolveBeaconProtoId(factory, corePoolId);
                    slotSnap.ProtoId = protoId > 0 ? protoId : ProtoID.I伺服天穹组件;
                    return;
                }

                case EquatorRing.StationType.SynapticLathe:
                {
                    band.TianshuBaseCount++;
                    band.TianshuCoreCount++;
                    band.HasTianshu = true;
                    band.HasSynapticLatheCore = true;
                    slotSnap.Category = OrbitalSlotCategory.Tianshu;
                    slotSnap.ProtoId = ProtoID.I突触凝练机;
                    return;
                }

                case EquatorRing.StationType.BanDFTinderDispatch:
                {
                    band.TianshuBaseCount++;
                    band.TianshuCoreCount++;
                    band.HasTianshu = true;
                    band.HasDeceptiveTowerCore = true;
                    slotSnap.Category = OrbitalSlotCategory.Tianshu;
                    slotSnap.ProtoId = ProtoID.I欺骗型广播塔;
                    return;
                }
            }
        }

        private static void ScanTrackCoverage(PlanetFactory factory, PosTool.OrbitalRingLayout layout, PlanetOrbitalOverviewSnapshot snapshot)
        {
            if (factory == null || factory.entityPool == null || snapshot.Rings.Count == 0) return;

            int cursor = Math.Min(factory.entityCursor, factory.entityPool.Length);
            double stepDeg = layout.AngleUnit * (layout.HasLowerStationRing ? 1d : 2d);
            int halfSpread = stepDeg > 1.05d ? (int)Math.Ceiling(stepDeg * 0.55d) : 0;

            for (int id = 1; id < cursor; id++)
            {
                EntityData entity = factory.entityPool[id];
                if (entity.id != id) continue;

                int protoId = entity.protoId;
                if (protoId != ProtoID.I轨道连接组件 &&
                    protoId != ProtoID.I粒子加速轨道 &&
                    protoId != ProtoID.I星环电网组件)
                {
                    continue;
                }

                ValueTuple<int, int> posMark = PosTool.CalculateRingPosMark(entity.pos, layout);
                int ringBeltIndex = posMark.Item1;
                int ringIndex = posMark.Item2;
                if (ringIndex < 0 || ringIndex >= snapshot.Rings.Count) continue;

                double lonDeg = (Math.Atan2(entity.pos.z, entity.pos.x) * 180.0 / Math.PI + 360.0) % 360.0;
                int bucket = ((int)Math.Floor(lonDeg)) % 360;
                OrbitalRingBandSnapshot band = snapshot.Rings[ringIndex];

                bool[] targetBuckets = null;
                if (protoId == ProtoID.I轨道连接组件)
                {
                    targetBuckets = ringBeltIndex == 2 ? band.OutsideConnBuckets : band.InsideConnBuckets;
                }
                else if (protoId == ProtoID.I粒子加速轨道)
                {
                    targetBuckets = band.ColliderBuckets;
                }
                else if (protoId == ProtoID.I星环电网组件)
                {
                    targetBuckets = band.PowerGridBuckets;
                }

                if (targetBuckets == null) continue;
                targetBuckets[bucket] = true;
                for (int d = 1; d <= halfSpread; d++)
                {
                    targetBuckets[(bucket + d) % 360] = true;
                    targetBuckets[(bucket - d + 360) % 360] = true;
                }
            }
        }

        private static void FinalizeBandTrackStats(OrbitalRingBandSnapshot band)
        {
            band.InsideConnDeg = FinalizeSingleTrack(band.InsideConnBuckets, band.IsInsideConnComplete);
            band.OutsideConnDeg = FinalizeSingleTrack(band.OutsideConnBuckets, band.IsOutsideConnComplete);
            band.PowerGridDeg = FinalizeSingleTrack(band.PowerGridBuckets, band.IsLowOutsideComplete);
            band.ColliderDeg = FinalizeSingleTrack(band.ColliderBuckets, band.IsLowInsideComplete);
        }

        private static int FinalizeSingleTrack(bool[] buckets, bool isComplete)
        {
            if (isComplete)
            {
                for (int i = 0; i < 360; i++) buckets[i] = true;
                return 360;
            }
            int count = 0;
            for (int i = 0; i < 360; i++)
            {
                if (buckets[i]) count++;
            }
            return count;
        }

        private static bool HasEntityOfProto(PlanetFactory factory, int targetProtoId)
        {
            if (factory == null || factory.entityPool == null) return false;
            int cursor = Math.Min(factory.entityCursor, factory.entityPool.Length);
            for (int id = 1; id < cursor; id++)
            {
                if (factory.entityPool[id].id == id && factory.entityPool[id].protoId == targetProtoId) return true;
            }
            return false;
        }

        private static int ResolveStationProtoId(PlanetFactory factory, int stationPoolId)
        {
            if (factory == null || factory.transport == null || factory.transport.stationPool == null || factory.entityPool == null) return 0;
            if (stationPoolId <= 0 || stationPoolId >= factory.transport.stationCursor) return 0;
            StationComponent st = factory.transport.stationPool[stationPoolId];
            if (st == null || st.id != stationPoolId) return 0;
            int entityId = st.entityId;
            if (entityId <= 0 || entityId >= factory.entityPool.Length) return 0;
            return factory.entityPool[entityId].protoId;
        }

        private static int ResolveAssemblerProtoId(PlanetFactory factory, int assemblerPoolId)
        {
            if (factory == null || factory.factorySystem == null || factory.factorySystem.assemblerPool == null || factory.entityPool == null) return 0;
            if (assemblerPoolId <= 0 || assemblerPoolId >= factory.factorySystem.assemblerCursor) return 0;
            AssemblerComponent asm = factory.factorySystem.assemblerPool[assemblerPoolId];
            if (asm.id != assemblerPoolId) return 0;
            int entityId = asm.entityId;
            if (entityId <= 0 || entityId >= factory.entityPool.Length) return 0;
            return factory.entityPool[entityId].protoId;
        }

        private static int ResolveBeaconProtoId(PlanetFactory factory, int beaconPoolId)
        {
            if (factory == null || factory.defenseSystem == null || factory.defenseSystem.beacons == null ||
                factory.defenseSystem.beacons.buffer == null || factory.entityPool == null) return 0;
            BeaconComponent[] buffer = factory.defenseSystem.beacons.buffer;
            if (beaconPoolId <= 0 || beaconPoolId >= buffer.Length) return 0;
            BeaconComponent beacon = buffer[beaconPoolId];
            if (beacon.id != beaconPoolId) return 0;
            int entityId = beacon.entityId;
            if (entityId <= 0 || entityId >= factory.entityPool.Length) return 0;
            return factory.entityPool[entityId].protoId;
        }
    }
}
