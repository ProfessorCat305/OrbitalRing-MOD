using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Bootstrap;
using DSPCore;
using HarmonyLib;
using UnityEngine;

namespace ProjectOrbitalRing.Compatibility
{
    internal static class MoreMegaStructure
    {
        internal const string GUID = "Gnimaerd.DSP.plugin.MoreMegaStructure";
        private const BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        private const long ComponentHeat = 22500000000L;
        private static readonly Harmony HarmonyPatch = new Harmony("ProjectOrbitalRing.Compatibility." + GUID);
        private static readonly Dictionary<int, ItemProto> Items = new Dictionary<int, ItemProto>();
        private static Func<int, double> warpRatio;
        private static FieldInfo warpEnabled;
        private static int sorterRecipeId;

        internal static void Awake()
        {
            if (!Chainloader.PluginInfos.TryGetValue(GUID, out var plugin) || plugin?.Instance == null) return;
            ProjectOrbitalRing.MoreMegaStructureCompatibility = true;
            Protos.DataFinalFixes(InstallationCheckPlugin.MODGUID, UpdateRecipes, after: new[] { GUID });

            Assembly assembly = plugin.Instance.GetType().Assembly;
            void Patch(string type, string method, Type[] args, Type result, string prefix = null, string transpiler = null, string postfix = null)
            {
                Optional(type + "." + method, () => {
                    var target = assembly.GetType("MoreMegaStructure." + type)?.GetMethod(method, StaticMembers, null, args, null);
                    if (target == null || target.ReturnType != result || target.ContainsGenericParameters) return;
                    HarmonyMethod Hook(string name) => name == null ? null : new HarmonyMethod(typeof(MoreMegaStructure), name);
                    HarmonyPatch.Patch(target, Hook(prefix), Hook(postfix), Hook(transpiler));
                });
            }

            // Structures.cs 是插件主类的分部实现。研究和概览共用 HashRate，组件热值已编译进各自的计算方法。
            Patch("MoreMegaStructure", "Research", new[] { typeof(DysonSphere), typeof(long) }, typeof(void), prefix: nameof(CanResearch));
            Patch("MoreMegaStructure", "HashRate", new[] { typeof(DysonSphere) }, typeof(long), transpiler: nameof(BalanceHashRate));
            Patch("StarAssembly", "Import", new[] { typeof(BinaryReader), typeof(int[]) }, typeof(void), transpiler: nameof(BalanceAssembly));
            Patch("StarAssembly", "IntoOtherSave", Type.EmptyTypes, typeof(void), transpiler: nameof(BalanceAssembly));
            Patch("StarAssembly", "GetConsumeProduceSpeedRatio", new[] { typeof(int), typeof(int), typeof(double).MakeByRefType() },
                typeof(double), transpiler: nameof(BalanceComponentHeat));
            Patch("MMSProtos", "ReceiverProduct", new[] { typeof(int) }, typeof(ValueTuple<int, long>), postfix: nameof(BalanceReceiver));

            Optional("StarCannon.energyPerTickRequiredByLevel", () => {
                var field = assembly.GetType("MoreMegaStructure.StarCannon")?.GetField("energyPerTickRequiredByLevel", StaticMembers);
                if (field?.FieldType != typeof(List<long>) || field.IsLiteral || field.IsInitOnly) return;
                field.SetValue(null, new List<long> { 0, 500000000, 2500000000, 10000000000, 20000000000, 45000000000, 45000000000 });
            });
            Optional("WarpArray.GetStarTripEnergyCostRatio", () => {
                var type = assembly.GetType("MoreMegaStructure.WarpArray");
                var method = type?.GetMethod("GetStarTripEnergyCostRatio", StaticMembers, null, new[] { typeof(int) }, null);
                var enabled = type?.GetField("enabled", StaticMembers);
                if (method?.ReturnType != typeof(double) || enabled?.FieldType != typeof(bool)) return;
                warpEnabled = enabled;
                warpRatio = (Func<int, double>)method.CreateDelegate(typeof(Func<int, double>));
            });
        }

        private static void Optional(string member, Action apply)
        {
            try { apply(); }
            catch (Exception ex) {
                InstallationCheckPlugin.logger?.LogWarning($"跳过 MoreMegaStructure.{member} 兼容调整，{ex.Message}");
            }
        }

        internal static double TripEnergyRatio(int starIndex)
        {
            if (starIndex < 0 || warpRatio == null) return 1;
            try {
                if (warpEnabled?.GetValue(null) is true) {
                    double ratio = warpRatio(starIndex);
                    if (ratio >= 0 && ratio < 1) return ratio;
                }
            } catch (Exception ex) {
                warpRatio = null;
                InstallationCheckPlugin.logger?.LogWarning($"读取折跃场能耗失败，后续仅计算星门减免。{ex.Message}");
            }
            return 1;
        }

        private static bool CanResearch(DysonSphere __0)
        {
            int id = GameMain.history?.currentTech ?? 0;
            if (__0?.starData == null || id <= 0) return false;
            var tech = LDB.techs?.Select(id);
            return tech?.IsLabTech == true && tech.Items != null;
        }

        private static IEnumerable<CodeInstruction> BalanceHashRate(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions) {
                if (code.opcode == OpCodes.Ldc_I4 && Equals(code.operand, 40000000)) code.operand = 200000000;
                yield return code;
            }
        }

        private static IEnumerable<CodeInstruction> BalanceComponentHeat(IEnumerable<CodeInstruction> instructions)
        {
            foreach (var code in instructions) {
                if (code.opcode == OpCodes.Ldc_R8 && Equals(code.operand, 4500000000d)) code.operand = (double)ComponentHeat;
                yield return code;
            }
        }

        private static IEnumerable<CodeInstruction> BalanceAssembly(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            int speed = codes.FindIndex(c => c.opcode == OpCodes.Ldc_R8 && Equals(c.operand, 20000d));
            int fallback = codes.FindIndex(c => c.opcode == OpCodes.Ldc_I4 && Equals(c.operand, 100000));
            if (speed >= 0 && fallback > speed && fallback + 1 < codes.Count && codes[fallback + 1].opcode == OpCodes.Stsfld &&
                codes[fallback + 1].operand is FieldInfo field && field.Name == "tickEnergyForFullSpeed" && field.FieldType == typeof(int)) {
                codes[speed].operand = 100000d;
                codes[fallback].operand = 500000;
            }
            return codes;
        }

        private static (int item, long heat) ReceiverProduct(int item, long heat)
        {
            return (item, heat) switch {
                (1126, 120000000) => (1127, 9000000000L),
                (1014, 12000000) => (1014, 1000000000L),
                (1016, 6000000) => (1016, 3000000000L),
                (_, 5000000 or 6000000 or 12000000) => (item, heat * 10),
                _ => (item, heat)
            };
        }

        private static void BalanceReceiver(int __0, ref (int item, long heat) __result)
        {
            if (__0 == 9499) __result = (__result.item, ComponentHeat);
            else if (__0 is >= 9493 and <= 9498 or 9501 or 9502) __result = ReceiverProduct(__result.item, __result.heat);
        }

        private static void BalanceReceiverProducts()
        {
            // 建筑预制体和 DSPCore 接收器菜单分别保存产物和热值。MMS 用数组登记这两种巨构的产物。
            foreach (var type in MegaStructures.GetAll()) {
                if (type?.OwnerModGuid != GUID || type.Key != GUID + ":matter_decompressor" && type.Key != GUID + ":crystal_reconstructor") continue;
                if (!(type.ReceiverProducts is MegaStructureReceiverProduct[] products)) continue;
                for (int i = 0; i < products.Length; i++) {
                    var product = products[i];
                    if (product == null) continue;
                    var (item, heat) = ReceiverProduct(product.ItemId, product.ProductHeat);
                    if (heat != product.ProductHeat)
                        products[i] = new MegaStructureReceiverProduct(item, heat, product.AllowAutoPile,
                            item == product.ItemId ? product.ResolveItemId : null);
                }
            }
        }

        internal static int ItemId(int preferred)
        {
            if (!ProjectOrbitalRing.MoreMegaStructureCompatibility) return preferred;
            return Items.TryGetValue(preferred, out var item) ? item.ID : 0;
        }

        internal static bool IsExchangeStation(int id) => ProjectOrbitalRing.MoreMegaStructureCompatibility && id > 0 && id == ItemId(9512);

        private static int OriginalId(int preferred, string tag, char prefix, string path)
        {
            if (preferred > 0) return preferred;
            if (!string.IsNullOrEmpty(tag) && tag[0] == prefix && int.TryParse(tag.Substring(1), out int id)) return id;
            if (path == null) return 0;
            if (path.EndsWith("/integratedcomponents", StringComparison.OrdinalIgnoreCase)) return 9500;
            if (path.EndsWith("/iacomponent", StringComparison.OrdinalIgnoreCase)) return 9487;
            if (path.EndsWith("/quantumcomputer3", StringComparison.OrdinalIgnoreCase)) return 9486;
            if (path.EndsWith("/exchangels", StringComparison.OrdinalIgnoreCase)) return 9512;
            return 0;
        }

        private static void UpdateRecipes(ProtoPhaseContext data)
        {
            Items.Clear();
            var recipes = new Dictionary<int, RecipeProto>();
            var entries = Protos.GetAll();
            foreach (var entry in entries) {
                if (entry?.OwnerModGuid != GUID) continue;
                int preferred = entry.StableId?.PreferredId ?? 0;
                string key = entry.StableId == null ? null : ProtoStableId.Qualify(GUID, entry.StableId.Key);
                if (entry.Proto is ItemProto item) {
                    int original = OriginalId(preferred, item.IconTag, 'i', item.IconPath);
                    if (key != null) item = data.FindItem(key) ?? item;
                    if (original is >= 9480 and <= 9512 && item.ID > 0) Items[original] = item;
                } else if (entry.Proto is RecipeProto recipe) {
                    int original = OriginalId(preferred, recipe.IconTag, 'r', null);
                    if (key != null) recipe = data.FindRecipe(key) ?? recipe;
                    if (original > 0 && recipe.ID > 0) recipes[original] = recipe;
                } else if (entry.Proto is TechProto tech && (preferred == 1918 || tech.IconTag == "tstarcannon")) {
                    if (key != null) tech = data.FindTech(key) ?? tech;
                    tech.Position = new Vector2(80, 8);
                }
            }

            foreach (var pair in recipes) AdjustRecipe(pair.Key, pair.Value);
            if (Items.TryGetValue(9500, out var component)) {
                component.recipes = null;
                component.rawMats = null;
                component.isRaw = true;
                if (recipes.TryGetValue(550, out var self) && self.Results?.Length == 1 && self.Results[0] == component.ID)
                    self.Handcraft = false;
            }
            if (Items.TryGetValue(9486, out var server)) {
                server.Name = "量子服务器群集";
                server.RefreshTranslation();
            }

            // 星环 JSON 使用共享物品和配方的首选编号，只改星环自己登记的引用。
            var adjusted = new HashSet<object>();
            foreach (var entry in entries) {
                if (entry?.OwnerModGuid != ProjectOrbitalRing.MODGUID || !adjusted.Add(entry.Proto)) continue;
                if (entry.Proto is RecipeProto recipe && recipe.Items != null) {
                    for (int i = 0; i < recipe.Items.Length; i++)
                        if (recipe.Items[i] is >= 9480 and <= 9486 && Items.TryGetValue(recipe.Items[i], out var item))
                            recipe.Items[i] = item.ID;
                } else if (entry.Proto is TechProto tech && tech.UnlockRecipes != null) {
                    for (int i = 0; i < tech.UnlockRecipes.Length; i++)
                        if (tech.UnlockRecipes[i] is >= 530 and <= 536 && recipes.TryGetValue(tech.UnlockRecipes[i], out var unlock))
                            tech.UnlockRecipes[i] = unlock.ID;
                }
            }

            var logistics = data.FindTech(1963);
            if (logistics != null && recipes.TryGetValue(352, out var sorter)) {
                sorterRecipeId = sorter.ID;
                logistics.UnlockRecipes = (logistics.UnlockRecipes ?? Array.Empty<int>()).Union(new[] { 120, 160, sorter.ID }).ToArray();
                // DSPCore 在最终修正后才执行 UnlockByTech，需在科技预加载时移除 MMS 追加到 1607 的解锁。
                Optional("quick_sorter4", () => {
                    var preload = typeof(TechProto).GetMethod(nameof(TechProto.Preload), Type.EmptyTypes);
                    if (preload != null) HarmonyPatch.Patch(preload, prefix: new HarmonyMethod(typeof(MoreMegaStructure), nameof(RemoveSorterUnlock)));
                });
            }
            BalanceReceiverProducts();
        }

        private static void RemoveSorterUnlock(TechProto __instance)
        {
            if (__instance?.ID == 1607 && __instance.UnlockRecipes != null)
                __instance.UnlockRecipes = __instance.UnlockRecipes.Where(id => id != sorterRecipeId).ToArray();
        }

        private static void AdjustRecipe(int id, RecipeProto recipe)
        {
            if (id is not (>= 530 and <= 542 or 565 or 571 or 572)) return;
            if (id is >= 538 and <= 542 or 572) {
                var (inputs, counts) = id switch {
                    538 => (new[] { ItemId(9482), ItemId(9484), 1802, 6277 }, new[] { 2, 1, 2, 4 }),
                    539 => (new[] { ItemId(9481), ItemId(9486), 1802, 6277 }, new[] { 3, 1, 2, 4 }),
                    540 => (new[] { ItemId(9480), ItemId(9484), 1802, 6277 }, new[] { 1, 4, 2, 4 }),
                    541 => (new[] { ItemId(9487), 1802, 6277 }, new[] { 2, 2, 4 }),
                    542 => (new[] { ItemId(9485), 7805, 1802, 6277 }, new[] { 1, 2, 2, 4 }),
                    _ => (new[] { ItemId(9509), 7805, 1802, 6277 }, new[] { 2, 2, 2, 4 })
                };
                if (Array.IndexOf(inputs, 0) >= 0) return;
                recipe.Type = (ERecipeType)9;
                recipe.Items = inputs;
                recipe.ItemCounts = counts;
                return;
            }
            recipe.Type = (ERecipeType)10;
            if (recipe.Items == null || recipe.ItemCounts?.Length != recipe.Items.Length) return;
            switch (id) {
                case 533 when recipe.Items.Length >= 2:
                    recipe.Items[0] = 1206;
                    recipe.Items[1] = 1404;
                    recipe.ItemCounts[1] = 1;
                    break;
                case 534 when recipe.Items.Length >= 3:
                    recipe.Items[2] = 7805;
                    break;
                case 536 when recipe.Items.Length >= 2:
                    recipe.Items[0] = 7805;
                    recipe.Items[1] = 7019;
                    recipe.ItemCounts[1] = 8;
                    break;
            }
        }
    }
}
