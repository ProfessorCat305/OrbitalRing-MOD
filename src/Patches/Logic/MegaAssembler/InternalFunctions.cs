using System.Collections.Generic;
using System.IO;
using DSPCore;
using RecipeType = ProjectOrbitalRing.Utils.ERecipeType;

namespace ProjectOrbitalRing.Patches.Logic.MegaAssembler
{
    internal static partial class MegaAssemblerPatches
    {
        internal static void Export(BinaryWriter w)
        {
            lock (Slotdata)
            {
                w.Write(Slotdata.Count);

                foreach (KeyValuePair<(int, int), SlotData[]> pair in Slotdata)
                {
                    w.Write(pair.Key.Item1);
                    w.Write(pair.Key.Item2);
                    w.Write(pair.Value.Length);

                    for (var i = 0; i < pair.Value.Length; i++)
                    {
                        w.Write((int)pair.Value[i].dir);
                        w.Write(pair.Value[i].beltId);
                        w.Write(pair.Value[i].storageIdx);
                        w.Write(pair.Value[i].counter);
                    }
                }
            }
        }

        internal static void Import(BinaryReader r)
        {
            ReInitAll();

            int slotdatacount = r.ReadInt32();

            for (var j = 0; j < slotdatacount; j++)
            {
                int planetId = r.ReadInt32();
                int entityId = r.ReadInt32();
                int length = r.ReadInt32();
                var datas = new SlotData[length];

                for (var i = 0; i < length; i++)
                {
                    datas[i] = new SlotData
                    {
                        dir = (IODir)r.ReadInt32(),
                        beltId = r.ReadInt32(),
                        storageIdx = r.ReadInt32(),
                        counter = r.ReadInt32(),
                    };
                }

                Slotdata.TryAdd((planetId, entityId), datas);
            }
        }

        internal static void IntoOtherSave() => ReInitAll();

        private static void ReInitAll() => Slotdata.Clear();

        internal static System.IDisposable[] RegisterRecipeMatchers() => new[] {
            GameEnums.RegisterRecipeTypeMatcher((ERecipeType)RecipeType.低温工厂, type => type == ERecipeType.Chemical),
            GameEnums.RegisterRecipeTypeMatcher((ERecipeType)RecipeType.等离子熔炼, type => type == ERecipeType.Smelt),
            GameEnums.RegisterRecipeTypeMatcher((ERecipeType)RecipeType.粒子打印, type => type == ERecipeType.Assemble),
            GameEnums.RegisterRecipeTypeMatcher((ERecipeType)RecipeType.物质重组,
                type => (RecipeType)type is RecipeType.Assemble or RecipeType.粒子打印),
            GameEnums.RegisterRecipeTypeMatcher((ERecipeType)RecipeType.黑盒,
                type => (RecipeType)type is RecipeType.粒子打印 or RecipeType.Assemble or RecipeType.等离子熔炼
                    or RecipeType.Smelt or RecipeType.Refine or RecipeType.Chemical or RecipeType.Particle),
        };
    }
}
