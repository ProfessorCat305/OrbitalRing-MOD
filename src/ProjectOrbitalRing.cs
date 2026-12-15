using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using BepInEx;
using DSPCore;
using BepInEx.Logging;
using ProjectOrbitalRing.Compatibility;
using ProjectOrbitalRing.Rendering;
using ProjectOrbitalRing.Patches.Logic;
using ProjectOrbitalRing.Patches.Logic.AddVein;
using ProjectOrbitalRing.Patches.Logic.MegaAssembler;
using ProjectOrbitalRing.Patches.Logic.PlanetFocus;
using ProjectOrbitalRing.Patches.Logic.QuantumStorage;
using ProjectOrbitalRing.Patches.Logic.ModifyUpgradeTech;
using ProjectOrbitalRing.Patches.UI;
using ProjectOrbitalRing.Patches.UI.PlanetFocus;
using ProjectOrbitalRing.Utils;
using static ProjectOrbitalRing.Utils.JsonDataUtils;
using static ProjectOrbitalRing.Utils.CopyModelUtils;
using static ProjectOrbitalRing.Utils.TranslateUtils;
using static ProjectOrbitalRing.Patches.Logic.AddVein.AddVeinPatches;
using static ProjectOrbitalRing.Patches.Logic.AddVein.ModifyPlanetTheme;
using static ProjectOrbitalRing.Patches.Logic.LogisticsInterchangePatches;
using static ProjectOrbitalRing.Patches.UI.ChemicalRecipeFcolPatches;
using static ProjectOrbitalRing.Patches.Logic.BattleRelated.HPAdjust;
using static ProjectOrbitalRing.Patches.Logic.ModifyUpgradeTech.ModifyUpgradeTech;
using static ProjectOrbitalRing.Patches.Logic.SatellitePowerDistributionPatch;
using static ProjectOrbitalRing.Patches.Logic.OrbitalRing.PosTool;
using ProjectOrbitalRing.Patches.Logic.AssemblerModule;
using ProjectOrbitalRing.Patches.Logic.FullPowerMode;
using ProjectOrbitalRing.Patches.Logic.OrbitalRing;
using ProjectOrbitalRing.Patches.UI.UIOrbitalRingStorageWindow;
using ProjectOrbitalRing.Patches.Logic.MathematicalRateEngine;
using ProjectOrbitalRing.Patches.Logic.Farm;
//ProjectGenesis

// ReSharper disable UnusedVariable
// ReSharper disable UnusedMember.Local
// ReSharper disable InconsistentNaming
// ReSharper disable MemberCanBeInternal
// ReSharper disable MemberCanBePrivate.Global
// ReSharper disable ClassNeverInstantiated.Global
// ReSharper disable LoopCanBePartlyConvertedToQuery

namespace ProjectOrbitalRing
{
    [BepInPlugin(MODGUID, MODNAME, VERSION)]
    [BepInDependency(DSPCorePlugin.PluginGuid)]
    [BepInDependency(InstallationCheckPlugin.MODGUID, BepInDependency.DependencyFlags.SoftDependency)]
    public class ProjectOrbitalRing : BaseUnityPlugin, ICoreSaveHandler
    {
        public const string MODGUID = "org.ProfessorCat305.OrbitalRing";
        public const string MODNAME = "OrbitalRing";
        public const string VERSION = PluginVersion.Value;
        public const string DEBUGVERSION = "";


        public static int importVersion = 0;

        public static bool LoadCompleted;

        public static bool MoreMegaStructureCompatibility = false;
        public static bool GalacticScale2Compatibility = false;

        internal static ManualLogSource logger;
        internal static UIPlanetFocusWindow PlanetFocusWindow;
        internal static UIOrbitalRingStorageWindow OrbitalRingStorageWindow;

        internal static int[] TableID;

        internal static string ModPath;

        internal static OptionEntry<bool> ShowMessageBoxEntry;
        internal static OptionEntry<int> ProductOverflowEntry;

        private Harmony Harmony;
        private bool finishLoading;
        private IDisposable[] recipeMatchers = Array.Empty<IDisposable>();

        public void Awake()
        {
        #region Logger

            logger = Logger;
            logger.Log(LogLevel.Info, "OrbitalRing Awake");

        #endregion Logger

        #region Configs

            var mod = DspCore.Bind(this);
            mod.ClaimExclusiveDomain(ExclusiveDomains.VanillaOverhaul,
                "ProjectOrbitalRing total overhaul of vanilla items, recipes, planets, and tech tree");
            RegisterStrings();
            StructuralTrackPolicy.Configure(mod.OptionsSection("Orbital tracks", MODNAME));
            RemodelSettings.Configure(mod.OptionsSection("Remodels", MODNAME));
            var settings = mod.OptionsSection("config", MODNAME);
            ShowMessageBoxEntry = settings.BindBool("ShowMessageBox", true, "ShowMessageBoxAdditionalText".TranslateFromJson(),
                new OptionUi(DisplayName: "ShowMessageBox".TranslateFromJson()));
            ProductOverflowEntry = settings.BindInt("ProductOverflow", 0, "多产物配方的停产条件");

        #endregion Configs

        #region ResourceData

            var executingAssembly = Assembly.GetExecutingAssembly();

            ModPath = Path.GetDirectoryName(executingAssembly.Location);

            mod.MountResourceAssembly(executingAssembly, "ProjectOrbitalRing.assets.sprite.", "Assets/texpack/");
            mod.MountAssetBundle("genesis-models", "Assets/genesis-models/", "assets/genesis-models/");
            mod.MountAssetBundle("genesis-models-lab", "Assets/genesis-models-lab/", "assets/genesis-models/");
            mod.MountAssetBundle("orbitalrings-models", "Assets/orbitalrings-models/", "assets/orbitalrings-models/");

            Shader stoneVeinShader = Resources.Load<Shader>("Assets/genesis-models/shaders/PBR Standard Vein Stone COLOR");
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vein Stone", stoneVeinShader);
            Shader metalVeinShader = Resources.Load<Shader>("Assets/genesis-models/shaders/PBR Standard Vein Metal COLOR");
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vein Metal", metalVeinShader);
            Shader labToggleShader = Resources.Load<Shader>("Assets/genesis-models-lab/shaders/PBR Standard Vertex Toggle Lab REPLACE");
            SwapShaderPatches.AddSwapShaderMapping("VF Shaders/Forward/PBR Standard Vertex Toggle Lab", labToggleShader);

            Shader courierShader = Resources.Load<Shader>("Assets/orbitalrings-models/shaders/LogisticCourier");
            Shader courierEffectShader = Resources.Load<Shader>("Assets/orbitalrings-models/shaders/LogisticCourierEffect");
            LogisticCourierHeightFix.SetShaders(courierShader, courierEffectShader);

            if (File.Exists(mod.Resources.ResolvePath("atfield-shader"))) {
                try {
                    mod.MountAssetBundle("atfield-shader", "Assets/orbitalrings-atfield/", "assets/");
                    var shader = Resources.Load<Shader>("Assets/orbitalrings-atfield/planet_atfield_shape");
                    if (shader != null) SwapShaderPatches.AddSwapShaderMapping("Unlit/Planet ATField Shape", shader);
                    else LogWarning("未找到 planet_atfield_shape.shader，护盾显示仍用原版 Shader");
                } catch (Exception e) {
                    LogError($"加载护盾显示 Shader 失败: {e}");
                }
            }

        #endregion ResourceData

            MultiplayerSync.Initialize();

            Harmony = new Harmony(MODGUID);
            Harmony.PatchAll(typeof(OrbitalConstructionOrientation));
            Harmony.PatchAll(typeof(TrackRenderPatches));
            Harmony.PatchAll(typeof(AirBeltAppearance));
            Harmony.PatchAll(typeof(AirBeltPowerRenderer));

            ResearchLabPatches.ApplyPatch(Harmony);
            MoonPatch.ApplyPatch(Harmony);

            foreach (Type type in executingAssembly.GetTypes())
            {
                if (type.Namespace?.StartsWith("ProjectOrbitalRing.Patches", StringComparison.Ordinal) == true) { Harmony.PatchAll(type); }
            }

            TableID = new[]
            {
                AddTab(1, "精炼页面", "矿物处理"),
                AddTab(2, "化工页面", "化工科技"),
                AddTab(3, "防御页面", "防御"),
            };

            ModifyVeinData();
            Saves.Register(MODGUID, this, CoreLoadOrder.Preload, new DspModSaveImport(Import) {
                MaxBlockBytes = 64L * 1024 * 1024,
            });
            MegaAssemblerPatches.RegisterBlueprints();
            recipeMatchers = MegaAssemblerPatches.RegisterRecipeMatchers();
            MegaStructures.OnAssigned += EnergyCalculate.OnAssigned;
            SiloAndEjector.Register();
            // 先登记星环固定编号，后续动态分配会避开这些编号。
            mod.Data(RegisterContent, priority: -100);
            mod.DataUpdates(UpdateContent);
            mod.DataFinalFixes(FinalizeContent, after: new[] { InstallationCheckPlugin.MODGUID });
            mod.DataFinalFixes(_ => UIAssemblerWindowPatch.CreateModuleSlot());
            mod.DataFinalFixes(_ => Patches.UI.Module.UIBuildMenuGroupPatch.CreateModuleCheckbox());
            mod.DataFinalFixes(_ => Patches.UI.FullPowerMode.UIPowerGeneratorWindowPatch.CreatePowerSwitch());
            mod.DataFinalFixes(_ => Patches.UI.OrbitalRingStorage.UIStationWindowPatch.CreateShareControls());
            mod.DataFinalFixes(_ => HarmonyLogPatches.ShowErrors());
            Harmony.Patch(AccessTools.Method(typeof(ItemProto), nameof(ItemProto.InitTurretNeeds)),
                postfix: new HarmonyMethod(typeof(CopyModelUtils), nameof(UpdateTurretNeeds)));

            LoadCompleted = true;
        }

        private void Update()
        {
            // DSPCore 在最终修正回调返回后创建模型并重建物品缓存。
            if (finishLoading) {
                finishLoading = false;
                FinishLoading();
            }
            MultiplayerSync.Update();
            StructuralTrackConstruction.Update();
            OrbitalTrackVisuals.Update();
            if (VFInput.inputing) return;
        }

        private void OnDestroy()
        {
            MegaStructures.OnAssigned -= EnergyCalculate.OnAssigned;
            foreach (var matcher in recipeMatchers) matcher.Dispose();
            MultiplayerSync.Shutdown();
            OrbitalTrackVisuals.Dispose();
        }

        private void LateUpdate()
        {
            PlanetFactory factory = GameMain.localPlanet?.factory;
            Camera camera = GameCamera.main;
            if (factory == null || camera == null || !RemodelSettings.AnyTrack)
            {
                return;
            }

            OrbitalRenderBounds.Prepare(camera);
            TrackRenderer.Draw(factory, camera);
            OrbitalRingBraces.Draw(factory, camera);
            OrbitalFacilityAttachments.Draw(factory, camera);
        }

        public void Export(BinaryWriter w)
        {
            w.Write(VersionNumber());
            MegaAssemblerPatches.Export(w);
            PlanetFocusPatches.Export(w);
            QuantumStoragePatches.Export(w);
            AdvancedLaserPatches.Export(w);
            GlobalPowerSupplyPatches.Export(w);
            Unlock_Save_Load.Export(w);
            StarGate.Export(w);
            OrbitalStationManager.Export(w);
            AssemblerModulePatches.Export(w);
            MoonPatch.Export(w);
            EnergyCalculate.Export(w);
            FarmAssembler.Export(w);
            InfiniteTank.Export(w);
            FullPowerModePatches.Export(w);
        }

        public void Import(BinaryReader r)
        {
            OrbitalTrackVisuals.Reset();
            int version = r.ReadInt32();
            importVersion = version;
            MegaAssemblerPatches.Import(r);
            PlanetFocusPatches.Import(r);
            QuantumStoragePatches.Import(r);
            AdvancedLaserPatches.Import(r);
            GlobalPowerSupplyPatches.Import(r);
            Unlock_Save_Load.Import(r);
            StarGate.Import(r);
            OrbitalStationManager.Import(r);
            AssemblerModulePatches.Import(r);
            MoonPatch.Import(r);
            EnergyCalculate.Import(r);
            FarmAssembler.Import(r);
            InfiniteTank.Import(r);
            FullPowerModePatches.Import(r);
        }

        public void IntoOtherSave()
        {
            MultiplayerTransfers.Reset();
            OrbitalTrackVisuals.Reset();
            MegaAssemblerPatches.IntoOtherSave();
            PlanetFocusPatches.IntoOtherSave();
            QuantumStoragePatches.IntoOtherSave();
            AdvancedLaserPatches.IntoOtherSave();
            GlobalPowerSupplyPatches.IntoOtherSave();
            Unlock_Save_Load.IntoOtherSave();
            StarGate.IntoOtherSave();
            OrbitalStationManager.IntoOtherSave();
            AssemblerModulePatches.IntoOtherSave();
            MoonPatch.IntoOtherSave();
            EnergyCalculate.IntoOtherSave();
            FarmAssembler.IntoOtherSave();
            InfiniteTank.IntoOtherSave();
            FullPowerModePatches.IntoOtherSave();
            OrbitalBeacon.IntoOtherSave();
        }

        private static int AddTab(int number, string title, string icon)
        {
            string id = $"{MODGUID}:{MODGUID}Tab{number}";
            Icons.FromResources(id, MODGUID, "Assets/texpack/" + icon);
            return Tabs.AddTab(id, MODGUID, title, id, number).Value;
        }

        private static void RegisterContent(ProtoPhaseContext data)
        {
            InitializeMarkerAngles();
            LDB.items.OnAfterDeserialize();
            ModifyPlanetThemeDataVanilla();
            StationPrefabDescPostAdd();
            AddCopiedModelProto();
            AddEffectEmitterProto();
            ImportJson(data, TableID);
            ModifyUpgradeTeches(data);
        }

        private static void UpdateContent(ProtoPhaseContext data)
        {
            //飞行舱拆除
            VegeProto vegeProto = LDB.veges.Select(9999);
            vegeProto.MiningItem = new[] { 2303, 2001, 2011, 7609, 2204 }; // 4黄台，500黄带，300黄爪，1零素矢，1火电
            vegeProto.MiningCount = new[] { 4, 500, 300, 1, 1 };
            vegeProto.MiningChance = new float[] { 1, 1, 1, 1, 1 };
            vegeProto.Preload();

            LabComponent.matrixPoints = new int[8];
            LabComponent.matrixIds = new[]
            {
                ProtoID.I电气矩阵, ProtoID.I能量矩阵, ProtoID.I结构矩阵, ProtoID.I粒子矩阵,
                ProtoID.I引力矩阵, ProtoID.I宇宙矩阵, ProtoID.I信息矩阵, ProtoID.I电磁矩阵,
                //ProtoID.I奇点矩阵,
            };

            LabComponent.matrixShaderStates = new[]
            {
                0.0f, 11111.2f, 22222.2f, 33333.2f,
                44444.2f, 55555.2f, 66666.2f, 77777.2f,
                88888.2f, 99999.2f,
            };

            LDB.milestones.OnAfterDeserialize();
            LDB.journalPatterns.OnAfterDeserialize();
            LDB.themes.OnAfterDeserialize();
            LDB.veins.OnAfterDeserialize();

            PrefabDescPostFix();
            OurSideHPAdjust();
            ModelPostFix();

            foreach (MilestoneProto milestone in LDB.milestones.dataArray) milestone.Preload();
            foreach (JournalPatternProto pattern in LDB.journalPatterns.dataArray) pattern.Preload();
            foreach (VeinProto vein in LDB.veins.dataArray) vein.Preload();
        }

        private void FinalizeContent(ProtoPhaseContext data)
        {
            RegisterRecipeTypes();
            // 在其他模组完成原型声明后清除旧派生数据，让 DSPCore 按最终配方重新预加载。
            foreach (var entry in ProtoRegistration.GetAll()) {
                if (entry.OwnerModGuid != MODGUID) continue;
                if (entry.Proto is ItemProto item) {
                    item.recipes = null;
                    item.rawMats = null;
                }
                if (!(entry.Proto is TechProto tech)) continue;
                IconSetPatches.RegisterTech(tech);
                tech.PreTechsImplicit = (tech.PreTechsImplicit ?? Array.Empty<int>()).Except(tech.PreTechs ?? Array.Empty<int>()).ToArray();
                tech.UnlockRecipes = (tech.UnlockRecipes ?? Array.Empty<int>()).Distinct().ToArray();
            }
            finishLoading = true;
        }

        private static void FinishLoading()
        {
            RestoreItemTypes();
            StationPrefabDescPostAdd810();
            // 到此时其他模组的模型也已经完成 Preload。
            if (GameMain.instance != null) {
                GameMain.instance.CreateGPUInstancing();
                GameMain.instance.CreateBPGPUInstancing();
            }

            ModifyEnemyHpUpgrade();
            SetMinerMk2Color();
            SetChemicalRecipeFcol();
            SetEffectEmitterProto();

            ChangeWeiXinPowerPoint();

            VFEffectEmitter.Init();

            ItemProto.stationCollectorId = ProtoID.I轨道采集器;

            ItemPostFix();
            OrbitalTrackVisuals.Register();

            StorageComponent.staticLoaded = false;
            StorageComponent.LoadStatic();

            UIBuildMenu.staticLoaded = false;
            UIBuildMenu.StaticLoad();

            ref MechaMaterialSetting material = ref Configs.builtin.mechaArmorMaterials[21];
            material.itemId = ProtoID.I钨块;
            material.density = 19.35f;
            material.durability = 4.35f;

            // JsonHelper.ExportAsJson(@"D:\Git\ProjectOrbitalRing\data");
        }

        internal static void LogInfo(object data) => logger.LogInfo(data);
        internal static void LogWarning(object data) => logger.LogWarning(data);
        internal static void LogError(object data) => logger.LogError(data);

        internal static int VersionNumber()
        {
            var version = new Version();
            version.FromFullString(VERSION);
            return version.sig;
        }
    }
}
