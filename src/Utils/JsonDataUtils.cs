using System.Collections.Generic;
using System.Linq;
using DSPCore;
using static ProjectOrbitalRing.Utils.JsonHelper;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Utils
{
    internal static class JsonDataUtils
    {
        private static readonly Dictionary<ItemProto, EItemType> ItemTypes = new Dictionary<ItemProto, EItemType>();
        private static readonly List<RecipeProto> CustomRecipes = new List<RecipeProto>();
        private static readonly Dictionary<int, PrefabDescJson> PrefabSettings =
            GetJsonContent<PrefabDescJson>("prefabDescs").ToDictionary(json => json.ModelID);

        internal static void ImportJson(ProtoPhaseContext data, int[] tableID)
        {
            foreach (TechProtoJson json in GetJsonContent<TechProtoJson>("techs")) {
                TechProto tech = LDB.techs.Select(json.ID);
                if (tech == null) tech = data.RegisterTech(json.ToProto());
                else json.ToProto(tech);
                tech.SetPage(TechPage.Technology);
            }

            foreach (ItemProtoJson json in GetJsonContent<ItemProtoJson>("items_mod")) {
                if (MoreMegaStructureCompatibility && json.ID >= 9480 && json.ID <= 9486) continue;
                ItemProto item = data.RegisterItem(json.ToProto());
                ConfigureItem(item, true);
                if (json.Type == 12 || json.Type == 14) ItemTypes.Add(item, item.Type);
            }
            foreach (var group in ItemTypes.Keys.GroupBy(item => item.Type)) {
                string id = MODGUID + ".item." + (int)group.Key;
                GameEnums.RegisterItemType(id, MODGUID, group.First().Name, group.Select(item => item.ID).ToArray());
            }

            foreach (ItemProtoJson json in GetJsonContent<ItemProtoJson>("items_vanilla")) {
                ItemProto item = LDB.items.Select(json.ID);
                bool changedIcon = item == null || item.IconPath != json.IconPath;
                ConfigureItem(item == null ? data.RegisterItem(json.ToProto()) : json.ToProto(item), changedIcon);
            }

            foreach (RecipeProtoJson json in GetJsonContent<RecipeProtoJson>("recipes")) {
                // 仅共享 530–536。奇点矩阵和有机晶体仍需占用星环固定编号 544、550。
                if (MoreMegaStructureCompatibility && json.ID >= 530 && json.ID <= 536) continue;
                json.GridIndex = GetTableID(json.GridIndex);
                RecipeProto recipe = LDB.recipes.Select(json.ID);
                if (recipe == null) recipe = data.RegisterRecipe(json.ToProto());
                else json.ToProto(recipe);
                if (json.Type > 8 && json.Type != (int)ERecipeType.Research) CustomRecipes.Add(recipe);
            }

            foreach (TutorialProtoJson json in GetJsonContent<TutorialProtoJson>("tutorials"))
                data.RegisterTutorial(json.ToProto());

            // 原版已加载过这些对象。登记原对象让 DSPCore 在合并新配方后重算原料、解锁和科技连线。
            foreach (ItemProto item in LDB.items.dataArray)
                ProtoRegistration.RegisterItem(item, MODGUID, CoreDataPhase.DataUpdates);
            foreach (RecipeProto recipe in LDB.recipes.dataArray)
                ProtoRegistration.RegisterRecipe(recipe, MODGUID, CoreDataPhase.DataUpdates);
            foreach (TechProto tech in LDB.techs.dataArray)
                ProtoRegistration.RegisterTech(tech, MODGUID, CoreDataPhase.DataUpdates);

            void ConfigureItem(ItemProto item, bool changedIcon)
            {
                item.GridIndex = GetTableID(item.GridIndex);
                if (changedIcon) item.SetCargoIconDesc(IconDescUtils.GetIconDesc(item.ID));
                int slot = item.BuildIndex % 100;
                if (slot == 0) return;
                // 数据表用 21–30 表示第二行，原版只识别第一行。
                int row = slot > 20 ? 2 : 1;
                int index = row == 2 ? slot - 20 : slot;
                if (!item.SetBuildBar(item.BuildIndex / 100, row, index))
                    LogWarning($"建造栏位置 {item.BuildIndex} 已占用，物品 {item.ID} 保留在物品选择器中");
            }

            int GetTableID(int gridIndex)
            {
                int tab = gridIndex / 1000;
                return tab >= 3 && tab <= 5 ? tableID[tab - 3] * 1000 + gridIndex % 1000 : gridIndex;
            }
        }

        internal static void RegisterRecipeTypes()
        {
            // 巨构兼容会在最终修正时调整部分配方的机器类型。
            foreach (var group in CustomRecipes.GroupBy(recipe => recipe.Type)) {
                string id = MODGUID + ".recipe." + (int)group.Key;
                GameEnums.RegisterRecipeType(id, MODGUID, ((ERecipeType)group.Key).ToString(),
                    group.Select(recipe => recipe.ID).ToArray(), customEnumValue: (int)group.Key);
            }
            CustomRecipes.Clear();
        }

        internal static void RestoreItemTypes()
        {
            // 1A 仍把自定义物品统一标记为 Custom，星环需要区分原有的 12 和 14。
            foreach (var pair in ItemTypes)
                if (GameEnums.IsCustomItemType(pair.Key)) pair.Key.Type = pair.Value;
        }

        internal static System.Action<PrefabDesc> BundlePrefabSettings(int modelId)
        {
            // 新模型在 DataUpdates 之后才创建，随模型描述符应用它们的设置。
            PrefabSettings.TryGetValue(modelId, out var settings);
            PrefabSettings.Remove(modelId);
            return prefab => {
                settings?.ToPrefabDesc(prefab);
                if (modelId == ProtoID.M天枢座) {
                    prefab.isPowerNode = true;
                    prefab.isPowerConsumer = false;
                }
            };
        }

        internal static void PrefabDescPostFix()
        {
            foreach (var json in PrefabSettings.Values)
                json.ToPrefabDesc(LDB.models.Select(json.ModelID).prefabDesc);

            PrefabDesc megaPumper = LDB.models.Select(ProtoID.M伺服天穹组件).prefabDesc;
            megaPumper.beaconSignalRadius = 0f;
            megaPumper = LDB.models.Select(ProtoID.M智能方尖碑).prefabDesc;
            megaPumper.beaconSignalRadius = 0f;
            megaPumper = LDB.models.Select(ProtoID.M亿万械国).prefabDesc;
            megaPumper.beaconSignalRadius = 0f;
            megaPumper = LDB.models.Select(ProtoID.M突触凝练机).prefabDesc;
            megaPumper.beaconSignalRadius = 0f;
            megaPumper = LDB.models.Select(ProtoID.M欺骗型广播塔).prefabDesc;
            megaPumper.beaconSignalRadius = 0f;

            megaPumper = LDB.models.Select(ProtoID.M超空间中继器).prefabDesc;
            megaPumper.isPowerNode = true;
            megaPumper.isPowerCharger = true;

            megaPumper = LDB.models.Select(ProtoID.M生态温室).prefabDesc;
            megaPumper.isLab = false;

            megaPumper = LDB.models.Select(ProtoID.M无尽水罐).prefabDesc;
            megaPumper.portPoses = new[] { megaPumper.portPoses[0], };

            megaPumper = LDB.models.Select(ProtoID.M射线接收站).prefabDesc;
            megaPumper.powerProductHeat = 12000000000;

            //PrefabDesc megaPumper = LDB.models.Select(ProtoID.M大抽水机).prefabDesc;
            //megaPumper.waterPoints = new[] { Vector3.zero, };
            //megaPumper.portPoses = new[] { megaPumper.portPoses[0], };
        }
    }
}
