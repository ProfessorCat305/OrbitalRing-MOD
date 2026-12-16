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
        public const string VERSION = "1.0.28";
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
        private IDisposable[] recipeMatchers = Array.Empty<IDisposable>();

        public void Awake()
        {
        #region Logger

            logger = Logger;
            logger.Log(LogLevel.Info, "OrbitalRing Awake");

        #endregion Logger

        #region Configs

            var mod = DspCore.Bind(this);
            RegisterStrings();
            if (!InstallationCheckPlugin.PreloaderInstalled) {
                enabled = false;
                return;
            }

            OrbitalVeins.Register(mod);
            mod.ModifyAllPlanetThemes(ModifyThemeVanilla);
            // 7 是近程炮的需求槽。氘核轨道弹仍属于共享的 Plasma 类，供两种炮使用。
            mod.RegisterAmmoType(mod.Guid + ":LocalPlasma", "轨道弹", customEnumValue: (int)LocalPlasma);
            mod.BlockCompetitiveUpload();
            mod.ClaimExclusiveDomain(ExclusiveDomains.VanillaOverhaul,
                "ProjectOrbitalRing total overhaul of vanilla items, recipes, planets, and tech tree");

            StructuralTrackPolicy.Configure(mod.OptionsSection("Orbital tracks", MODNAME).ForSettingsPage());
            RemodelSettings.Configure(mod.OptionsSection("Remodels", MODNAME).ForSettingsPage());
            var settings = mod.OptionsSection("config", MODNAME).ForSettingsPage();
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

            MultiplayerSync.Initialize(mod);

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
                AddTab(mod, 1, "精炼页面", "矿物处理"),
                AddTab(mod, 2, "化工页面", "化工科技"),
                AddTab(mod, 3, "防御页面", "防御"),
            };

            mod.Save(this, CoreLoadOrder.Preload, new DspModSaveImport(Import) {
                MaxBlockBytes = 64L * 1024 * 1024,
            });
            MegaAssemblerPatches.RegisterBlueprints(mod);
            recipeMatchers = MegaAssemblerPatches.RegisterRecipeMatchers();
            MegaStructures.OnAssigned += EnergyCalculate.OnAssigned;
            SiloAndEjector.Register(mod);
            // 先登记星环固定编号，后续动态分配会避开这些编号。
            mod.Data(RegisterContent, priority: -100);
            mod.DataUpdates(UpdateContent);
            mod.DataFinalFixes(FinalizeContent, after: new[] { InstallationCheckPlugin.MODGUID });
            mod.DataFinalFixes(_ => UIAssemblerWindowPatch.CreateModuleSlot());
            mod.DataFinalFixes(_ => Patches.UI.Module.UIBuildMenuGroupPatch.CreateModuleCheckbox());
            mod.DataFinalFixes(_ => Patches.UI.FullPowerMode.UIPowerGeneratorWindowPatch.CreatePowerSwitch());
            mod.DataFinalFixes(_ => Patches.UI.OrbitalRingStorage.UIStationWindowPatch.CreateShareControls());
            mod.DataFinalFixes(_ => HarmonyLogPatches.ShowErrors());
            mod.DataPostLoad(_ => FinishLoading(), after: new[] { InstallationCheckPlugin.MODGUID });
            Harmony.Patch(AccessTools.Method(typeof(ItemProto), nameof(ItemProto.InitTurretNeeds)),
                postfix: new HarmonyMethod(typeof(CopyModelUtils), nameof(UpdateTurretNeeds)));

            LoadCompleted = true;
        }

        private void Update()
        {
            StructuralTrackConstruction.Update();
            OrbitalTrackVisuals.Update();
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

        private static int AddTab(ModContext mod, int number, string title, string icon)
        {
            string id = $"{mod.Guid}:{mod.Guid}Tab{number}";
            Icons.FromResources(id, mod.Guid, "Assets/texpack/" + icon);
            return mod.AddTab(id, title, id, number).Value;
        }

        private static void RegisterContent(ProtoPhaseContext data)
        {
            InitializeMarkerAngles();
            LDB.items.OnAfterDeserialize();
            var fractal = LDB.veins.Select((int)EVeinType.Fractal);
            if (fractal?.Name == "分形硅矿") {
                fractal.Name = "莫桑石矿";
                fractal.Description = "I莫桑石";
            }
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

            PrefabDescPostFix();
            OurSideHPAdjust();
            ModelPostFix();
        }

        private static void FinalizeContent(ProtoPhaseContext data)
        {
            RegisterRecipeTypes();
            foreach (var tech in VanillaAndOrbitalRing(data.Access.Techs())) {
                // 原版只有批量建造 2701..2706 额外检查元数据产量。
                if (tech.ID is >= 2701 and <= 2706) tech.PrerequisiteWhen(_ => false);
                tech.PreTechsImplicit = (tech.PreTechsImplicit ?? Array.Empty<int>()).Except(tech.PreTechs ?? Array.Empty<int>()).ToArray();
                tech.UnlockRecipes = (tech.UnlockRecipes ?? Array.Empty<int>()).Distinct().ToArray();
            }
            data.RefreshVanillaProtos();
        }

        private static void FinishLoading()
        {
            Patches.Logic.ModelLoadingPatches.ResolveLegacyModels();
            RestoreItemTypes();
            StationPrefabDescPostAdd810();
            // 到此时其他模组的模型也已经完成 Preload。
            if (GameMain.instance != null) {
                GameMain.instance.CreateGPUInstancing();
                GameMain.instance.CreateBPGPUInstancing();
            }

            ModifyEnemyHpUpgrade();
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
