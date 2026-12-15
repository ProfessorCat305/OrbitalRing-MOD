using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using ProjectOrbitalRing.Utils;

// ReSharper disable MemberCanBeInternal

namespace ProjectOrbitalRing.Patches.Logic.PlanetFocus
{
    public static partial class PlanetFocusPatches
    {
        internal const int FocusMaxCount = 1;

        private static readonly ConcurrentDictionary<int, int[]> PlanetFocuses = new ConcurrentDictionary<int, int[]>();

        internal static readonly Dictionary<int, string> FocusIds = new Dictionary<int, string>
        {
            { 0, "" },
            { 6522, "工厂电力需求 -10%" },
            { 6523, "研究上传速度 +10%" },
            { 6524, "所有需要水的生产建筑水自动填满" },
            { 6525, "伺服器需要的能耗-50%" },
            { 6526, "可以从树木采集种子和本土菌种" },
            { 6527, "执行生物配方的建筑自动获得3级增产状态" },
            { 6528, "熔炉产物抓出时自带3级增产" },
            { 6529, "手动砍树或挖石头有概率掉落隐藏以解锁隐藏科技" },
            { 6530, "配送物流速度 +25%" },
            { 6531, "电力威胁增长 -20%" },
            { 6532, "太空威胁增长 -20%" },
            { 6533, "部队建造速度 -20%" },
            { 6534, "无星球特质" },
        };

        internal static void SetPlanetFocus(int planetId, int index, int focusId)
        {
            if (!PlanetFocuses.ContainsKey(planetId)) PlanetFocuses[planetId] = new int[FocusMaxCount];

            PlanetFocuses[planetId][index] = focusId;
            MultiplayerSync.SendFocus(planetId, index, focusId);
        }

        internal static void SyncPlanetFocus(int planetId, int index, int focusId)
        {
            if (!PlanetFocuses.ContainsKey(planetId)) PlanetFocuses[planetId] = new int[FocusMaxCount];

            PlanetFocuses[planetId][index] = focusId;
        }

        internal static int[] GetPlanetFocus(int planetId)
        {
            if (!PlanetFocuses.ContainsKey(planetId)) PlanetFocuses[planetId] = new int[FocusMaxCount];

            return PlanetFocuses[planetId];
        }

        public static void ExportPlanetFocus(int planetId, BinaryWriter w)
        {
            if (!PlanetFocuses.ContainsKey(planetId)) PlanetFocuses[planetId] = new int[FocusMaxCount];

            int[] datas = PlanetFocuses[planetId];

            w.Write(datas.Length);
            w.Write(planetId);

            foreach (int id in datas) w.Write(id);
        }

        public static void ImportPlanetFocus(BinaryReader r)
        {
            int count = r.ReadInt32();
            int planetId = r.ReadInt32();

            var arr = new int[count];

            for (var j = 0; j < count; j++) arr[j] = r.ReadInt32();

            PlanetFocuses[planetId] = arr;
        }
    }
}
