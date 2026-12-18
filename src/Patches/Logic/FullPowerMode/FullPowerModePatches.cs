using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using ProjectOrbitalRing.Utils;

// ReSharper disable InconsistentNaming
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable MemberCanBeInternal

namespace ProjectOrbitalRing.Patches.Logic.FullPowerMode
{
    /// <summary>
    /// 全功率发电模式的数据侧实现：按（星球id，发电设施id）记录开启了满功率燃烧的燃料发电设施。
    /// 记录随存档保存（读档后行为不变），并在联机时同步给其它玩家。
    /// </summary>
    public static class FullPowerModePatches
    {
        /// <summary>火力发电厂使用的燃料类型，PrefabDesc.fuelMask。</summary>
        private const short ThermalPowerFuelMask = 1;

        /// <summary>星球id -> 该星球上开启了全功率燃烧的发电设施id集合。</summary>
        private static readonly ConcurrentDictionary<int, ConcurrentDictionary<int, bool>> FullPowerGenerators =
            new ConcurrentDictionary<int, ConcurrentDictionary<int, bool>>();

        /// <summary>读取指定星球上开启了全功率燃烧的发电设施集合；没有记录时返回 false。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generators">该星球的发电设施id集合。</param>
        internal static bool TryGetGenerators(int planetId, out ConcurrentDictionary<int, bool> generators)
        {
            generators = null;

            return planetId > 0 && FullPowerGenerators.TryGetValue(planetId, out generators) && !generators.IsEmpty;
        }

        /// <summary>指定的发电设施是否被记录为全功率燃烧。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generatorId">发电设施id（PowerSystem.genPool 下标）。</param>
        internal static bool IsFullPowerMode(int planetId, int generatorId) =>
            planetId > 0 && generatorId > 0 &&
            FullPowerGenerators.TryGetValue(planetId, out ConcurrentDictionary<int, bool> generators) &&
            generators.ContainsKey(generatorId);

        /// <summary>需要燃料的发电设施（火力发电厂、微型聚变发电站等），排除风电、光伏、射线接收与地热。</summary>
        /// <param name="component">发电设施组件。</param>
        internal static bool IsFuelGenerator(PowerGeneratorComponent component) =>
            component.useFuelPerTick > 0L && component.productId == 0 && !component.wind &&
            !component.photovoltaic && !component.gamma && !component.geothermal;

        /// <summary>
        /// 该发电设施是否支持全功率燃烧。目前只开放火力发电厂；
        /// 若要放开微型聚变发电站等其它燃料设施，在此追加对应的 fuelMask 判断即可。
        /// </summary>
        /// <param name="component">发电设施组件。</param>
        internal static bool IsSupported(PowerGeneratorComponent component) =>
            IsFuelGenerator(component) && component.fuelMask == ThermalPowerFuelMask;

        /// <summary>切换指定发电设施的全功率燃烧状态，返回切换后的状态；无法切换时返回 false。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generatorId">发电设施id。</param>
        internal static bool Toggle(int planetId, int generatorId)
        {
            if (!TryGetGenerator(planetId, generatorId, out PowerGeneratorComponent component)) return false;
            if (!IsSupported(component)) return false;

            bool isOn = !IsFullPowerMode(planetId, generatorId);
            Set(planetId, generatorId, isOn);

            return isOn;
        }

        /// <summary>本地修改记录并同步给其它玩家。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generatorId">发电设施id。</param>
        /// <param name="isOn">是否开启全功率燃烧。</param>
        internal static void Set(int planetId, int generatorId, bool isOn)
        {
            SetLocal(planetId, generatorId, isOn);
            MultiplayerSync.SendFullPower(planetId, generatorId, isOn);
        }

        /// <summary>应用其它玩家同步过来的记录，不再回发数据包。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generatorId">发电设施id。</param>
        /// <param name="isOn">是否开启全功率燃烧。</param>
        internal static void ApplySync(int planetId, int generatorId, bool isOn) =>
            SetLocal(planetId, generatorId, isOn);

        /// <summary>发电设施被拆除时清除记录，避免复用的设施id继承旧记录。</summary>
        /// <param name="planetId">星球id。</param>
        /// <param name="generatorId">发电设施id。</param>
        internal static void RemoveLocal(int planetId, int generatorId) => SetLocal(planetId, generatorId, false);

        private static void SetLocal(int planetId, int generatorId, bool isOn)
        {
            if (planetId <= 0 || generatorId <= 0) return;

            if (isOn) {
                FullPowerGenerators.GetOrAdd(planetId, _ => new ConcurrentDictionary<int, bool>())[generatorId] = true;
            } else if (FullPowerGenerators.TryGetValue(planetId, out ConcurrentDictionary<int, bool> generators)) {
                generators.TryRemove(generatorId, out _);

                if (generators.IsEmpty) FullPowerGenerators.TryRemove(planetId, out _);
            }
        }

        /// <summary>取指定星球上的发电设施组件，槽位不合法或已被回收时返回 false。</summary>
        private static bool TryGetGenerator(int planetId, int generatorId, out PowerGeneratorComponent component)
        {
            component = default;

            if (planetId <= 0 || generatorId <= 0) return false;

            PlanetData planet = GameMain.galaxy == null ? null : GameMain.galaxy.PlanetById(planetId);
            PlanetFactory factory = planet == null ? null : planet.factory;
            if (factory == null) return false;

            PowerSystem powerSystem = factory.powerSystem;
            PowerGeneratorComponent[] genPool = powerSystem == null ? null : powerSystem.genPool;
            if (genPool == null || generatorId >= genPool.Length) return false;

            component = genPool[generatorId];

            return component.id == generatorId;
        }

        /// <summary>存档：写入所有开启了全功率燃烧的（星球id，发电设施id）。</summary>
        /// <param name="w">存档写入器。</param>
        internal static void Export(BinaryWriter w)
        {
            int planetCount = 0;

            foreach (KeyValuePair<int, ConcurrentDictionary<int, bool>> pair in FullPowerGenerators) {
                if (!pair.Value.IsEmpty) planetCount++;
            }

            w.Write(planetCount);

            foreach (KeyValuePair<int, ConcurrentDictionary<int, bool>> pair in FullPowerGenerators) {
                ConcurrentDictionary<int, bool> generators = pair.Value;
                if (generators.IsEmpty) continue;

                w.Write(pair.Key);
                w.Write(generators.Count);

                foreach (KeyValuePair<int, bool> generator in generators) w.Write(generator.Key);
            }
        }

        /// <summary>读档：恢复开启了全功率燃烧的（星球id，发电设施id）。旧存档没有这段数据。</summary>
        /// <param name="r">存档读取器。</param>
        internal static void Import(BinaryReader r)
        {
            IntoOtherSave();

            try {
                int planetCount = r.ReadInt32();

                for (var i = 0; i < planetCount; i++) {
                    int planetId = r.ReadInt32();
                    int count = r.ReadInt32();

                    var generators = new ConcurrentDictionary<int, bool>();

                    for (var j = 0; j < count; j++) generators[r.ReadInt32()] = true;

                    if (!generators.IsEmpty) FullPowerGenerators[planetId] = generators;
                }
            } catch (EndOfStreamException) {
                // 旧版本存档没有全功率发电记录
            }
        }

        /// <summary>切换到其它存档前清空记录。</summary>
        internal static void IntoOtherSave() => FullPowerGenerators.Clear();
    }
}
