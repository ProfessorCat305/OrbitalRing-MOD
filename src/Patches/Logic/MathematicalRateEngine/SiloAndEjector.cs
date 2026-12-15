using DSPCore;
using HarmonyLib;
using ProjectOrbitalRing.Compatibility;

namespace ProjectOrbitalRing.Patches.Logic.MathematicalRateEngine
{
    internal class SiloAndEjector
    {
        internal static void Register()
        {
            const string id = ProjectOrbitalRing.MODGUID + ".mathematical-rate-engine";
            MegaStructures.RegisterSiloAmmoOverride(id, SiloAmmo, priority: 1000);
            MegaStructures.RegisterEjectorAmmoOverride(id, EjectorAmmo, priority: 1000);
        }

        private static PlanetFactory Factory(StarData star, int planetId, int entityId)
        {
            int index = planetId % 100 - 1;
            if (star.planets == null || (uint)index >= star.planets.Length) return null;
            var planet = star.planets[index];
            if (planet?.id != planetId) return null;
            var factory = planet.factory;
            var entities = factory?.entityPool;
            return entities != null && entityId > 0 && entityId < entities.Length && entities[entityId].id == entityId ? factory : null;
        }

        private static int SiloAmmo(DysonSphere sphere, int planetId, int entityId)
        {
            if (!EnergyCalculate.IsEngine(sphere?.starData)) return 0;
            var factory = Factory(sphere.starData, planetId, entityId);
            var history = GameMain.history;
            if (factory == null || factory.entityPool[entityId].protoId != 2312 || history == null) return 0;
            if (!history.TechUnlocked(1952)) return 6228;
            bool third = history.TechUnlocked(1960);
            if (ProjectOrbitalRing.MoreMegaStructureCompatibility) return third ? 6502 : 6504;
            return third ? 6504 : 6502;
        }

        private static int EjectorAmmo(DysonSphere sphere, int planetId, int entityId)
        {
            // 其他巨构使用自身的 ResolveSailItemId，包括科学枢纽的宇宙矩阵。
            if (!EnergyCalculate.IsEngine(sphere?.starData)) return 0;
            var factory = Factory(sphere.starData, planetId, entityId);
            var history = GameMain.history;
            if (factory == null || history == null) return 0;
            ref var entity = ref factory.entityPool[entityId];
            if (entity.protoId != 2311 && entity.protoId != 6513) return 0;
            if (!history.TechUnlocked(1802)) return 6228;
            if (!history.TechUnlocked(1952)) return MoreMegaStructure.ItemId(9480);
            if (history.TechUnlocked(1960)) return MoreMegaStructure.ItemId(9482);
            var pool = factory.factorySystem?.ejectorPool;
            int id = entity.ejectorId;
            return pool != null && id > 0 && id < pool.Length && pool[id].bulletId == 1804 ? 1804 : 1803;
        }

        // 电梯和共享仓库直接写入弹射器。跟随 DSPCore 的换料规则，让旧存量先耗尽。
        internal static bool CanRefill(DysonSwarm swarm, ref EjectorComponent ejector)
        {
            var sphere = swarm?.dysonSphere;
            var star = sphere?.starData;
            if (star == null) return false;
            if (EnergyCalculate.IsEngine(star))
                return ejector.bulletId == EjectorAmmo(sphere, ejector.planetId, ejector.entityId);
            var type = MegaStructures.GetAssigned(star.index);
            if (type.Key == MegaStructures.VanillaDysonSphereKey) return ejector.bulletId == 1501;
            return type.OwnerModGuid != MoreMegaStructure.GUID || ejector.bulletId == type.ResolveSailItemId?.Invoke();
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(EjectorComponent), nameof(EjectorComponent.InternalUpdate))]
        public static void EjectorUpdatePatch(ref EjectorComponent __instance, DysonSwarm swarm)
        {
            if (__instance.needs == null || __instance.needs.Length < 2) return;
            // 原版每帧只更新第一格，切换巨构或装填后要撤销第二种燃料的需求。
            if (__instance.needs[1] == 1804) __instance.needs[1] = 0;
            if (__instance.bulletCount != 0 || __instance.bulletId is not (1803 or 1804) ||
                !EnergyCalculate.IsEngine(swarm?.dysonSphere?.starData)) return;
            var history = GameMain.history;
            if (history?.TechUnlocked(1952) != true || history.TechUnlocked(1960)) return;
            __instance.needs[0] = 1803;
            __instance.needs[1] = 1804;
        }

        private static void SelectFuel(PlanetFactory factory, int ejectorId, int itemId)
        {
            var pool = factory?.factorySystem?.ejectorPool;
            if (pool == null || ejectorId <= 0 || ejectorId >= pool.Length) return;
            ref var ejector = ref pool[ejectorId];
            if (ejector.id != ejectorId || ejector.bulletCount != 0 || ejector.bulletId is not (1803 or 1804) ||
                ejector.needs == null || ejector.needs.Length < 2 || ejector.needs[1] != 1804 ||
                !EnergyCalculate.IsEngine(factory.planet?.star)) return;
            int entity = ejector.entityId;
            if (factory.entityNeeds == null || (uint)entity >= factory.entityNeeds.Length ||
                factory.entityNeeds[entity] is not { Length: > 0 } needs) return;
            ejector.bulletId = itemId;
            ejector.needs[0] = needs[0] = itemId;
        }

        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto), new[]
        {
            typeof(int), typeof(int), typeof(int), typeof(byte),
            typeof(byte), typeof(byte),
        }, new[]
        {
            ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal,
            ArgumentType.Normal, ArgumentType.Out,
        })]
        [HarmonyPrefix]
        public static void InsertFuel(PlanetFactory __instance, int entityId, int itemId)
        {
            if (itemId is not (1803 or 1804) || __instance?.entityPool == null || (uint)entityId >= __instance.entityPool.Length) return;
            SelectFuel(__instance, __instance.entityPool[entityId].ejectorId, itemId);
        }

        [HarmonyPatch(typeof(PlanetFactory), nameof(PlanetFactory.InsertInto), new[]
        {
            typeof(uint), typeof(int), typeof(int), typeof(byte),
            typeof(byte), typeof(byte),
        }, new[]
        {
            ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal,
            ArgumentType.Normal, ArgumentType.Out,
        })]
        [HarmonyPrefix]
        public static void InsertFuelByTarget(PlanetFactory __instance, uint ioTargetTypedId, int itemId)
        {
            if (itemId is not (1803 or 1804) || (EFactoryIOTargetType)(ioTargetTypedId & 0xff000000U) != EFactoryIOTargetType.Ejector) return;
            SelectFuel(__instance, (int)(ioTargetTypedId & 0x00ffffffU), itemId);
        }
    }
}
