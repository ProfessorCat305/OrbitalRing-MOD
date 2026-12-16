using System;
using DSPCore;
using ProjectOrbitalRing.Utils;
using UnityEngine;

namespace ProjectOrbitalRing.Patches.Logic.AddVein
{
    internal static class OrbitalVeins
    {
        // 存档、出生星系分布和 GalacticScale 都使用这些编号。
        internal const EVeinType Graphite = (EVeinType)15;
        internal const EVeinType DeepMagma = (EVeinType)16;
        internal const EVeinType Radioactive = (EVeinType)17;
        internal const EVeinType IronPyrite = (EVeinType)18;
        internal const EVeinType Ice = (EVeinType)19;

        internal static bool IsSinglePoint(EVeinType type) => type is EVeinType.Oil or DeepMagma or Ice;

        internal static void Register(ModContext mod)
        {
            // DSPCore 会为重复申请的固定编号另选空位。提前检查，避免旧存档读成另一种矿。
            foreach (var (id, descriptor) in Veins.GetAll()) {
                if (id >= (int)Graphite && id <= (int)Ice && descriptor.PreferredVeinId == id && descriptor.OwnerModGuid != mod.Guid)
                    throw new InvalidOperationException($"星环存档使用的矿脉编号 {id} 已被 {descriptor.OwnerModGuid} 占用。请检查矿脉模组冲突。");
            }

            mod.AddVein(nameof(Graphite), "辉银矿脉", "I辉银矿", ProtoID.I辉银矿, Color.white,
                "Assets/texpack/铝矿脉", "yingkm", preferredVeinId: (int)Graphite,
                miningEffect: 34, modelIndex: 3, configure: ConfigureVein);
            mod.AddVein(nameof(DeepMagma), "深层熔岩", "I深层熔岩", ProtoID.I深层熔岩, new Color(0.538f, 0.538f, 0.538f),
                "Icons/Vein/oil-vein", "scrykm", preferredVeinId: (int)DeepMagma,
                miningEffect: 0, modelIndex: 6, configure: ConfigureVein);
            mod.AddVein(nameof(Radioactive), "铀矿脉", "I铀矿", ProtoID.I放射性矿物, new Color(0.685f, 0.792f, 0f),
                "Assets/texpack/V铀矿脉", "youkm", preferredVeinId: (int)Radioactive,
                miningTime: 90, miningEffect: 35, modelIndex: 2, showInSandbox: false, configure: ConfigureVein);
            mod.AddVein(nameof(IronPyrite), "硫磺矿脉", "I硫磺矿", ProtoID.I硫磺矿, new Color(0.965f, 0.867f, 0.352f),
                "Assets/texpack/V黄铁矿脉", "liukm", preferredVeinId: (int)IronPyrite,
                miningEffect: 36, showInSandbox: false, configure: ConfigureVein);
            mod.AddVein(nameof(Ice), "地下冰层", "I地下冰层", ProtoID.I水, Color.black,
                "Icons/Vein/oil-vein", "shuikm", preferredVeinId: (int)Ice,
                miningEffect: 0, modelIndex: 6, showInSandbox: false, configure: ConfigureVein);
        }

        private static void ConfigureVein(VeinProto vein)
        {
            if (IsSinglePoint((EVeinType)vein.ID)) {
                vein.MinerBaseModelIndex = 0;
                vein.MinerCircleModelIndex = 0;
                vein.CircleRadius = 1.5f;
            }
            // DSPCore 在原版矿脉预加载结束后才创建自定义原型。
            vein.Preload();
        }
    }
}
