using System.Collections.Generic;

namespace ProjectOrbitalRing.Patches.Logic.AssemblerModule
{
    /// <summary>
    /// 插件升降级关系表。
    /// 每条数组是一条完整的升级链，按等级从低到高排列，相邻等级之间可以互相升级/降级。
    /// 后续新增可升降级插件时，只需在 <see cref="UpgradeChains"/> 里追加一条链，
    /// 或者把新插件按等级顺序追加到已有链的末尾，不需要修改升降级补丁。
    /// 例：当前 7617(低级) 与 7618(高级) 构成一条两级链，升级 +1、降级 -1。
    /// </summary>
    internal static class ModuleUpgradeTable
    {
        // 插件升级链：数组下标即等级，数组内容为对应等级的插件物品编号。
        private static readonly int[][] UpgradeChains =
        {
            new int[] { 7617, 7618 }
        };

        private struct ModuleTier
        {
            public int Chain;

            public int Level;
        }

        private static readonly Dictionary<int, ModuleTier> Tiers = BuildTiers();

        private static Dictionary<int, ModuleTier> BuildTiers()
        {
            var tiers = new Dictionary<int, ModuleTier>();
            for (int chain = 0; chain < UpgradeChains.Length; chain++) {
                int[] items = UpgradeChains[chain];
                for (int level = 0; level < items.Length; level++) {
                    int itemId = items[level];
                    if (itemId > 0 && !tiers.ContainsKey(itemId)) {
                        tiers.Add(itemId, new ModuleTier { Chain = chain, Level = level });
                    }
                }
            }
            return tiers;
        }

        /// <summary>按等级差查询同一条升级链上的目标插件。</summary>
        /// <param name="itemId">建筑内当前的插件物品编号。</param>
        /// <param name="levelDelta">等级差：正数升级，负数降级，0 不处理。</param>
        /// <param name="targetItemId">目标插件物品编号；没有对应等级时为 0。</param>
        /// <returns>目标等级存在时返回 true。</returns>
        internal static bool TryGetTarget(int itemId, int levelDelta, out int targetItemId)
        {
            targetItemId = 0;
            if (levelDelta == 0 || !Tiers.TryGetValue(itemId, out ModuleTier tier)) return false;
            int targetLevel = tier.Level + levelDelta;
            int[] chain = UpgradeChains[tier.Chain];
            if (targetLevel < 0 || targetLevel >= chain.Length) return false;
            targetItemId = chain[targetLevel];
            return targetItemId > 0;
        }
    }
}
