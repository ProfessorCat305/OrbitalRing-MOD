using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectOrbitalRing.Patches.UI.UIOrbitalRingStorageWindow;
using ProjectOrbitalRing.Utils;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectOrbitalRing.Patches.UI.OrbitalRingTechTree
{
    [HarmonyPatch]
    internal static class UIOrbitalRingTechTree
    {
        public const int OrbitalRingPage = 2;

        private sealed class StageCardUI
        {
            public Image Border;
            public Image Bg;
            public Image TopAccent;
            public Image Icon;
            public Text Title;
            public Text Status;
            public Text Desc;
            public Image BarFill;
            public Text Progress;
            public Image PaveBorder;
            public Image PaveBg;
            public Button PaveBtn;
            public Text PaveBtnText;
        }

        private sealed class SystemModuleUI
        {
            public Image Border;
            public Image Bg;
            public Image TopAccent;
            public Image Icon;
            public Text Title;
            public Text Status;
            public Text Detail;
        }

        private sealed class FacilityTileUI
        {
            public Image Border;
            public Image Bg;
            public Image Icon;
            public Text Name;
            public Text Count;
        }

        private static UITechTree _boundTree;
        private static Button _tabButton;
        private static Text _tabButtonText;
        private static Image _tabButtonBar;
        private static bool _sandboxBtnShifted;
        private static Vector2 _sandboxBtnOrigPos;
        private static int _lastRadarSignature = int.MinValue;

        private static GameObject _panelRoot;
        private static Font _titleFont;
        private static Font _bodyFont;

        // Header controls
        private static Text _consoleTitleText;
        private static Text _galaxyTelemetryText;
        private static Image _ringBadgeBg;
        private static Image _ringBadgeBorder;
        private static Text _ringBadgeText;
        private static Button _openStorageBtn;
        private static Image _openStorageBtnBg;
        private static Text _openStorageBtnText;
        private static Text _prevPlanetBtnText;
        private static Text _nextPlanetBtnText;
        private static Text _localPlanetBtnText;
        private static Text _planetNameText;
        private static Button _northRingBtn;
        private static Image _northRingBtnBg;
        private static Text _northRingBtnText;
        private static Button _southRingBtn;
        private static Image _southRingBtnBg;
        private static Text _southRingBtnText;
        private static Text _slotSummaryText;

        // Radar panel
        private static Text _radarHeaderText;
        private static Text _radarSubText;
        private static RawImage _radarRawImage;
        private static Texture2D _radarTexture;
        private static Color[] _radarPixels;
        private static Text _radarLegendTracksText;
        private static Text _radarLegendSlotsText;
        private static Text _storageBoxTitleText;
        private static Text _storageBoxStatusText;
        private static Text _storageBoxBodyText;

        // Stage cards & connectors
        private static readonly StageCardUI[] _stageCards = new StageCardUI[4];
        private static readonly Image[] _stageConnectors = new Image[3];
        private static readonly Text[] _stageConnectorHeads = new Text[3];

        // Global systems
        private static Text _globalSystemsHeaderText;
        private static readonly SystemModuleUI[] _systemModules = new SystemModuleUI[5];

        // Facility manifest
        private static Text _manifestHeaderText;
        private static readonly FacilityTileUI[] _facilityTiles = new FacilityTileUI[8];
        private static Text _footerHintText;

        // Selection state
        private static int _selectedPlanetId;
        private static int _selectedRingIndex;
        private static float _lastRefreshTime = -10f;
        private static bool _canOpenStorageNow;
        private static PlanetOrbitalOverviewSnapshot _lastPlanetSnap;
        private static OrbitalRingBandSnapshot _lastRingSnap;

        // One-click pave 2-step confirmation & feedback state
        private static int _pendingConfirmStage = -1;
        private static int _pendingConfirmPlanetId;
        private static int _pendingConfirmRingIndex;
        private static float _pendingConfirmExpireTime;
        private static string _feedbackMessage;
        private static Color _feedbackColor = ColEmerald;
        private static float _feedbackExpireTime;

        // Holographic sci-fi palette
        private static readonly Color ColBackdrop = new Color(0.02f, 0.05f, 0.09f, 0.72f);
        private static readonly Color ColFrameBg = new Color(0.04f, 0.08f, 0.14f, 0.94f);
        private static readonly Color ColPanelBg = new Color(0.06f, 0.11f, 0.18f, 0.95f);
        private static readonly Color ColCardIdle = new Color(0.07f, 0.12f, 0.19f, 0.94f);
        private static readonly Color ColCardActive = new Color(0.06f, 0.16f, 0.25f, 0.96f);
        private static readonly Color ColCardComplete = new Color(0.05f, 0.19f, 0.22f, 0.96f);
        private static readonly Color ColBorderIdle = new Color(0.22f, 0.34f, 0.46f, 0.75f);
        private static readonly Color ColBorderBright = new Color(0.24f, 0.76f, 0.98f, 0.92f);

        private static readonly Color ColCyan = new Color(0.22f, 0.83f, 1.00f, 1f);
        private static readonly Color ColAzure = new Color(0.32f, 0.60f, 1.00f, 1f);
        private static readonly Color ColGold = new Color(1.00f, 0.82f, 0.28f, 1f);
        private static readonly Color ColViolet = new Color(0.80f, 0.44f, 1.00f, 1f);
        private static readonly Color ColEmerald = new Color(0.24f, 0.94f, 0.64f, 1f);
        private static readonly Color ColAmber = new Color(1.00f, 0.62f, 0.26f, 1f);
        private static readonly Color ColCrimson = new Color(1.00f, 0.38f, 0.48f, 1f);

        private static readonly Color ColTextMain = new Color(0.92f, 0.97f, 1.00f, 1f);
        private static readonly Color ColTextSub = new Color(0.62f, 0.77f, 0.88f, 1f);
        private static readonly Color ColTextMuted = new Color(0.45f, 0.57f, 0.68f, 1f);

        private static readonly Color ColBtnNormal = new Color(0.11f, 0.22f, 0.34f, 0.95f);
        private static readonly Color ColBtnActive = new Color(0.11f, 0.39f, 0.54f, 0.98f);
        private static readonly Color ColBtnDisabled = new Color(0.12f, 0.16f, 0.22f, 0.75f);

        private static string T(string suffix)
        {
            return ("OrbitalRingTechTree" + suffix).TranslateFromJson();
        }

        private static string ItemName(int protoId, string fallbackKey)
        {
            ItemProto item = LDB.items != null ? LDB.items.Select(protoId) : null;
            if (item != null && !string.IsNullOrEmpty(item.name)) return item.name;
            return T(fallbackKey);
        }

        private static Sprite ItemSprite(int protoId)
        {
            ItemProto item = LDB.items != null ? LDB.items.Select(protoId) : null;
            return item != null ? item.iconSprite : null;
        }

        private static void EnsureInitialized(UITechTree tree)
        {
            if (tree == null || tree.tabButton0 == null || tree.tabButton1 == null || tree.graphGroup0 == null)
                return;

            if (ReferenceEquals(_boundTree, tree) && _tabButton != null && _panelRoot != null)
                return;

            CleanupUI();
            _boundTree = tree;
            _titleFont = tree.tabButtonText0 != null
                ? tree.tabButtonText0.font
                : Resources.GetBuiltinResource<Font>("Arial.ttf");
            _bodyFont = ResolveBodyFont(tree);

            CreateOrbitalRingTab(tree);
            CreateOrbitalRingPanel(tree);
            ApplyStaticLocalization();
            UpdateTabVisuals(tree);
        }

        private static Font ResolveBodyFont(UITechTree tree)
        {
            if (UIRoot.instance != null && UIRoot.instance.uiGame != null)
            {
                if (UIRoot.instance.uiGame.assemblerWindow != null &&
                    UIRoot.instance.uiGame.assemblerWindow.stateText != null &&
                    UIRoot.instance.uiGame.assemblerWindow.stateText.font != null)
                {
                    return UIRoot.instance.uiGame.assemblerWindow.stateText.font;
                }
            }
            if (tree != null)
            {
                if (tree.pauseText != null && tree.pauseText.font != null)
                    return tree.pauseText.font;
                if (tree.showPropertyText != null && tree.showPropertyText.font != null)
                    return tree.showPropertyText.font;
            }
            Font builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            return builtin != null ? builtin : _titleFont;
        }

        private static void CleanupUI()
        {
            if (_boundTree != null && _sandboxBtnShifted && _boundTree.sandbox1KeyUnlockButton != null)
            {
                RectTransform sRt = _boundTree.sandbox1KeyUnlockButton.GetComponent<RectTransform>();
                if (sRt != null) sRt.anchoredPosition = _sandboxBtnOrigPos;
            }
            _sandboxBtnShifted = false;
            _lastRadarSignature = int.MinValue;

            if (_tabButton != null)
            {
                UnityEngine.Object.Destroy(_tabButton.gameObject);
                _tabButton = null;
                _tabButtonText = null;
                _tabButtonBar = null;
            }
            if (_panelRoot != null)
            {
                UnityEngine.Object.Destroy(_panelRoot);
                _panelRoot = null;
            }
            if (_radarTexture != null)
            {
                UnityEngine.Object.Destroy(_radarTexture);
                _radarTexture = null;
                _radarPixels = null;
            }
            _boundTree = null;
        }

        private static void CreateOrbitalRingTab(UITechTree tree)
        {
            Transform tabParent = tree.tabButton1.transform.parent;
            GameObject clone = UnityEngine.Object.Instantiate(tree.tabButton1.gameObject, tabParent);
            clone.name = "tab-button-orbital-ring";
            _tabButton = clone.GetComponent<Button>();

            // Replace onClick completely so cloned persistent OnTab1ButtonClick listeners are cleared
            _tabButton.onClick = new Button.ButtonClickedEvent();
            _tabButton.onClick.AddListener(() =>
            {
                if (_boundTree != null)
                {
                    _boundTree.page = OrbitalRingPage;
                }
            });

            // Remove cloned Localizer components so they never overwrite the tab label back to "升级"
            Localizer[] localizers = clone.GetComponentsInChildren<Localizer>(true);
            for (int i = 0; i < localizers.Length; i++)
            {
                if (localizers[i] != null)
                {
                    localizers[i].enabled = false;
                    UnityEngine.Object.DestroyImmediate(localizers[i]);
                }
            }

            RectTransform rt0 = tree.tabButton0.GetComponent<RectTransform>();
            RectTransform rt1 = tree.tabButton1.GetComponent<RectTransform>();
            RectTransform rt2 = clone.GetComponent<RectTransform>();
            if (rt0 != null && rt1 != null && rt2 != null)
            {
                Vector2 delta = rt1.anchoredPosition - rt0.anchoredPosition;
                if (delta.sqrMagnitude < 10f)
                {
                    delta = new Vector2(160f, 0f);
                }
                rt2.anchoredPosition = rt1.anchoredPosition + delta;

                // Shift sandbox "1-Key Unlock" button to the right of our tab so they never overlap in sandbox mode
                if (tree.sandbox1KeyUnlockButton != null)
                {
                    RectTransform sRt = tree.sandbox1KeyUnlockButton.GetComponent<RectTransform>();
                    if (sRt != null && !_sandboxBtnShifted)
                    {
                        _sandboxBtnOrigPos = sRt.anchoredPosition;
                        sRt.anchoredPosition = _sandboxBtnOrigPos + delta;
                        _sandboxBtnShifted = true;
                    }
                }
            }

            _tabButtonText = clone.GetComponentInChildren<Text>(true);
            if (_tabButtonText != null)
            {
                _tabButtonText.text = T("Tab");
            }

            string barName = tree.tabButtonBar1 != null ? tree.tabButtonBar1.name : "";
            Image[] imgs = clone.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < imgs.Length; i++)
            {
                if (!string.IsNullOrEmpty(barName) && imgs[i].name == barName)
                {
                    _tabButtonBar = imgs[i];
                    break;
                }
            }
            if (_tabButtonBar == null && imgs.Length > 0)
            {
                _tabButtonBar = imgs[imgs.Length - 1];
            }
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreateImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size, Color color, bool raycast = false)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static Text CreateText(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size, string content, int fontSize, TextAnchor align,
            Color color, FontStyle style = FontStyle.Normal, bool useTitleFont = false)
        {
            RectTransform rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, pos, size);
            var txt = rt.gameObject.AddComponent<Text>();
            txt.font = useTitleFont ? _titleFont : _bodyFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = style;
            txt.supportRichText = true;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 pivot, Vector2 pos, Vector2 size, string label, int fontSize, Color bgColor,
            Action onClick, out Text labelText, out Image bgImage)
        {
            bgImage = CreateImage(name, parent, anchorMin, anchorMax, pivot, pos, size, bgColor, true);
            var btn = bgImage.gameObject.AddComponent<Button>();
            btn.targetGraphic = bgImage;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.18f, 1.24f, 1.32f, 1f);
            cb.pressedColor = new Color(0.80f, 0.86f, 0.92f, 1f);
            cb.disabledColor = new Color(0.55f, 0.60f, 0.66f, 0.7f);
            btn.colors = cb;
            btn.onClick.AddListener(() =>
            {
                if (onClick != null) onClick();
            });

            labelText = CreateText("Label", bgImage.transform, Vector2.zero, Vector2.one,
                new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, label, fontSize,
                TextAnchor.MiddleCenter, ColTextMain, FontStyle.Bold);
            return btn;
        }

        private static void AddCornerBrackets(Transform parent, Color color, float length = 18f, float thickness = 2.5f)
        {
            // Top-left
            CreateImage("CornerTL_H", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(length, thickness), color);
            CreateImage("CornerTL_V", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(thickness, length), color);
            // Top-right
            CreateImage("CornerTR_H", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(length, thickness), color);
            CreateImage("CornerTR_V", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(thickness, length), color);
            // Bottom-left
            CreateImage("CornerBL_H", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(length, thickness), color);
            CreateImage("CornerBL_V", parent, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f), Vector2.zero, new Vector2(thickness, length), color);
            // Bottom-right
            CreateImage("CornerBR_H", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(length, thickness), color);
            CreateImage("CornerBR_V", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(thickness, length), color);
        }

        private static RectTransform CreateStretchRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        private static Image CreateStretchImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 offsetMin, Vector2 offsetMax, Color color, bool raycast = false)
        {
            RectTransform rt = CreateStretchRect(name, parent, anchorMin, anchorMax, offsetMin, offsetMax);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        private static void CreateOrbitalRingPanel(UITechTree tree)
        {
            Transform parent = tree.graphGroup0.parent;
            _panelRoot = new GameObject("orbital-ring-tech-console");
            _panelRoot.transform.SetParent(parent, false);

            // Place right after graphGroup0/graphGroup1 so top tabs, pause bar, metadata, and ESC button remain above
            int graphIdx = tree.graphGroup0.GetSiblingIndex();
            if (tree.graphGroup1 != null && tree.graphGroup1.parent == parent)
            {
                graphIdx = Math.Max(graphIdx, tree.graphGroup1.GetSiblingIndex());
            }
            _panelRoot.transform.SetSiblingIndex(graphIdx + 1);

            var rootRt = _panelRoot.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            var rootBg = _panelRoot.AddComponent<Image>();
            rootBg.color = ColBackdrop;
            rootBg.raycastTarget = false;

            // Responsive full-screen holographic console frame (clears top tabs & bottom ESC bar)
            Image outerBorder = CreateStretchImage("ConsoleBorder", _panelRoot.transform,
                Vector2.zero, Vector2.one,
                new Vector2(24f, 46f), new Vector2(-24f, -72f),
                new Color(0.18f, 0.56f, 0.78f, 0.62f));
            Image frameBg = CreateStretchImage("ConsoleFrame", outerBorder.transform,
                Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f),
                ColFrameBg);
            AddCornerBrackets(outerBorder.transform, ColCyan, 28f, 3f);

            RectTransform content = CreateStretchRect("Content", frameBg.transform,
                Vector2.zero, Vector2.one,
                new Vector2(16f, 14f), new Vector2(-16f, -14f));

            BuildHeaderBar(content);

            RectTransform bodyArea = CreateStretchRect("BodyArea", content,
                Vector2.zero, Vector2.one,
                new Vector2(0f, 0f), new Vector2(0f, -126f));

            BuildRadarPanel(bodyArea);
            BuildRightWorkspace(bodyArea);

            _panelRoot.SetActive(false);
        }

        private static void BuildHeaderBar(Transform content)
        {
            Image headerBg = CreateStretchImage("HeaderBar", content,
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -114f), Vector2.zero, ColPanelBg);
            CreateImage("HeaderTopAccent", headerBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 3f), ColCyan);
            CreateStretchImage("HeaderDivider", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(18f, 44f), new Vector2(-18f, 45f),
                new Color(0.24f, 0.52f, 0.68f, 0.38f));

            _consoleTitleText = CreateText("ConsoleTitle", headerBg.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -10f), new Vector2(780f, 34f), "", 26, TextAnchor.MiddleLeft, ColCyan, FontStyle.Normal, true);

            _galaxyTelemetryText = CreateText("GalaxyTelemetry", headerBg.transform,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(22f, -44f), new Vector2(960f, 22f), "", 15, TextAnchor.MiddleLeft, ColTextSub);

            // Right-top status badge & shared storage shortcut
            _ringBadgeBorder = CreateImage("RingBadgeBorder", headerBg.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-224f, -16f), new Vector2(276f, 38f), ColBorderIdle);
            _ringBadgeBg = CreateImage("RingBadgeBg", _ringBadgeBorder.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-3f, -3f), ColCardIdle);
            _ringBadgeText = CreateText("RingBadgeText", _ringBadgeBg.transform,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, "", 15, TextAnchor.MiddleCenter, ColTextMain, FontStyle.Bold);

            _openStorageBtn = CreateButton("OpenStorageBtn", headerBg.transform,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-18f, -16f), new Vector2(194f, 38f), "", 15, ColBtnActive,
                OnOpenSharedStorageClicked, out _openStorageBtnText, out _openStorageBtnBg);

            // Bottom selector row
            Image dummyBg;
            CreateButton("PrevPlanetBtn", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(18f, 22f), new Vector2(104f, 30f), "", 14, ColBtnNormal,
                () => CyclePlanet(-1), out _prevPlanetBtnText, out dummyBg);

            _planetNameText = CreateText("PlanetName", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(130f, 22f), new Vector2(340f, 30f), "", 17, TextAnchor.MiddleCenter, ColTextMain, FontStyle.Bold);

            CreateButton("NextPlanetBtn", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(478f, 22f), new Vector2(104f, 30f), "", 14, ColBtnNormal,
                () => CyclePlanet(1), out _nextPlanetBtnText, out dummyBg);

            CreateButton("LocalPlanetBtn", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(590f, 22f), new Vector2(104f, 30f), "", 14, new Color(0.10f, 0.30f, 0.42f, 0.95f),
                SelectLocalPlanet, out _localPlanetBtnText, out dummyBg);

            _northRingBtn = CreateButton("NorthRingBtn", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(714f, 22f), new Vector2(164f, 30f), "", 14, ColBtnActive,
                () => SelectRing(0), out _northRingBtnText, out _northRingBtnBg);

            _southRingBtn = CreateButton("SouthRingBtn", headerBg.transform,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                new Vector2(886f, 22f), new Vector2(164f, 30f), "", 14, ColBtnNormal,
                () => SelectRing(1), out _southRingBtnText, out _southRingBtnBg);

            _slotSummaryText = CreateText("SlotSummary", headerBg.transform,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0.5f),
                new Vector2(-20f, 22f), new Vector2(460f, 30f), "", 15, TextAnchor.MiddleRight, ColCyan, FontStyle.Bold);
        }

        private static void BuildRadarPanel(Transform bodyArea)
        {
            Image panelBorder = CreateStretchImage("RadarPanelBorder", bodyArea,
                new Vector2(0f, 0f), new Vector2(0.335f, 1f),
                Vector2.zero, new Vector2(-12f, 0f), new Color(0.20f, 0.48f, 0.66f, 0.55f));
            Image panelBg = CreateStretchImage("RadarPanelBg", panelBorder.transform,
                Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f), ColPanelBg);
            CreateImage("RadarTopAccent", panelBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                Vector2.zero, new Vector2(0f, 2f), ColCyan);
            AddCornerBrackets(panelBg.transform, new Color(0.22f, 0.83f, 1f, 0.65f), 14f, 2f);

            _radarHeaderText = CreateText("RadarTitle", panelBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-32f, 28f), "", 19, TextAnchor.MiddleLeft, ColCyan, FontStyle.Bold);

            _radarSubText = CreateText("RadarSub", panelBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -44f), new Vector2(-32f, 22f), "", 14, TextAnchor.MiddleLeft, ColTextSub);

            const int texSize = 440;
            _radarTexture = new Texture2D(texSize, texSize, TextureFormat.ARGB32, false);
            _radarTexture.filterMode = FilterMode.Bilinear;
            _radarTexture.wrapMode = TextureWrapMode.Clamp;
            _radarPixels = new Color[texSize * texSize];

            // Aspect-locked viewport keeps radar circular and fills available space at any resolution
            RectTransform radarViewport = CreateStretchRect("RadarViewport", panelBg.transform,
                Vector2.zero, Vector2.one,
                new Vector2(22f, 174f), new Vector2(-22f, -74f));
            RectTransform radarRt = CreateStretchRect("RadarImage", radarViewport,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var arf = radarRt.gameObject.AddComponent<AspectRatioFitter>();
            arf.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            arf.aspectRatio = 1f;

            _radarRawImage = radarRt.gameObject.AddComponent<RawImage>();
            _radarRawImage.texture = _radarTexture;
            _radarRawImage.raycastTarget = false;

            _radarLegendTracksText = CreateText("LegendTracks", panelBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 142f), new Vector2(-24f, 24f), "", 13, TextAnchor.MiddleCenter, ColTextSub);

            _radarLegendSlotsText = CreateText("LegendSlots", panelBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 116f), new Vector2(-24f, 24f), "", 13, TextAnchor.MiddleCenter, ColTextSub);

            // Shared Storage inset card
            Image storageBorder = CreateStretchImage("StorageBoxBorder", panelBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(16f, 14f), new Vector2(-16f, 102f), new Color(0.20f, 0.44f, 0.60f, 0.55f));
            Image storageBg = CreateStretchImage("StorageBoxBg", storageBorder.transform,
                Vector2.zero, Vector2.one,
                new Vector2(1f, 1f), new Vector2(-1f, -1f), new Color(0.04f, 0.08f, 0.14f, 0.96f));

            _storageBoxTitleText = CreateText("StorageTitle", storageBg.transform,
                new Vector2(0f, 1f), new Vector2(0.58f, 1f), new Vector2(0f, 1f),
                new Vector2(16f, -12f), new Vector2(-16f, 24f), "", 15, TextAnchor.MiddleLeft, ColCyan, FontStyle.Bold);
            _storageBoxStatusText = CreateText("StorageStatus", storageBg.transform,
                new Vector2(0.58f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -12f), new Vector2(-16f, 24f), "", 14, TextAnchor.MiddleRight, ColEmerald, FontStyle.Bold);
            _storageBoxBodyText = CreateText("StorageBody", storageBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 12f), new Vector2(-32f, 38f), "", 13, TextAnchor.MiddleLeft, ColTextMain);
        }

        private static void BuildRightWorkspace(Transform bodyArea)
        {
            RectTransform rightRoot = CreateStretchRect("RightWorkspace", bodyArea,
                new Vector2(0.335f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero);

            // Row 1: 4 Megastructure Stage Cards (top 44.5% of height)
            RectTransform stageRow = CreateStretchRect("StageRow", rightRoot,
                new Vector2(0f, 0.555f), new Vector2(1f, 1f),
                new Vector2(0f, 6f), Vector2.zero);

            int[] stageIcons = new[]
            {
                ProtoID.I轨道连接组件,
                ProtoID.I太空电梯,
                ProtoID.I星环电网组件,
                ProtoID.I星环对撞机,
            };
            Color[] stageAccents = new[] { ColCyan, ColAzure, ColGold, ColViolet };
            float[] cardXMin = new[] { 0.000f, 0.254f, 0.508f, 0.762f };
            float[] cardXMax = new[] { 0.238f, 0.492f, 0.746f, 1.000f };

            for (int i = 0; i < 4; i++)
            {
                var card = new StageCardUI();
                card.Border = CreateStretchImage("StageBorder_" + i, stageRow,
                    new Vector2(cardXMin[i], 0f), new Vector2(cardXMax[i], 1f),
                    Vector2.zero, Vector2.zero, ColBorderIdle);
                card.Bg = CreateStretchImage("StageBg_" + i, card.Border.transform,
                    Vector2.zero, Vector2.one,
                    new Vector2(2f, 2f), new Vector2(-2f, -2f), ColCardIdle);
                card.TopAccent = CreateImage("StageTopAccent_" + i, card.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 3f), stageAccents[i]);

                Image iconFrame = CreateImage("IconBg", card.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(14f, -14f), new Vector2(52f, 52f), new Color(0.03f, 0.07f, 0.12f, 0.96f));
                card.Icon = CreateImage("Icon", iconFrame.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-6f, -6f), Color.white);
                Sprite sp = ItemSprite(stageIcons[i]);
                if (sp != null) card.Icon.sprite = sp;
                else card.Icon.color = stageAccents[i];

                card.Title = CreateText("Title", card.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(74f, -14f), new Vector2(-84f, 28f), "", 16, TextAnchor.MiddleLeft, stageAccents[i], FontStyle.Bold);
                card.Status = CreateText("Status", card.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(74f, -44f), new Vector2(-84f, 22f), "", 13, TextAnchor.MiddleLeft, ColTextSub, FontStyle.Normal);

                RectTransform descRt = CreateStretchRect("Desc", card.Bg.transform,
                    Vector2.zero, Vector2.one,
                    new Vector2(14f, 100f), new Vector2(-14f, -78f));
                card.Desc = descRt.gameObject.AddComponent<Text>();
                card.Desc.font = _bodyFont;
                card.Desc.fontSize = 14;
                card.Desc.alignment = TextAnchor.UpperLeft;
                card.Desc.color = ColTextSub;
                card.Desc.fontStyle = FontStyle.Normal;
                card.Desc.supportRichText = true;
                card.Desc.horizontalOverflow = HorizontalWrapMode.Wrap;
                card.Desc.verticalOverflow = VerticalWrapMode.Overflow;
                card.Desc.raycastTarget = false;
                card.Desc.lineSpacing = 1.22f;

                Image barBg = CreateStretchImage("BarBg", card.Bg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(14f, 78f), new Vector2(-14f, 90f), new Color(0.03f, 0.06f, 0.10f, 1f));
                card.BarFill = CreateImage("BarFill", barBg.transform,
                    new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                    Vector2.zero, Vector2.zero, stageAccents[i]);
                card.Progress = CreateText("Progress", card.Bg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 50f), new Vector2(-20f, 22f), "", 13, TextAnchor.MiddleCenter, ColTextMain, FontStyle.Normal);

                card.PaveBorder = CreateStretchImage("PaveBorder", card.Bg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(14f, 12f), new Vector2(-14f, 46f), ColBorderIdle);
                int capturedStage = i;
                card.PaveBtn = CreateButton("PaveBtn", card.PaveBorder.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-2f, -2f), "", 14, ColBtnDisabled,
                    () => OnPaveStageClicked(capturedStage), out card.PaveBtnText, out card.PaveBg);
                card.PaveBtnText.fontStyle = FontStyle.Normal;

                _stageCards[i] = card;
            }

            float[] arrowXAnchor = new[] { 0.246f, 0.500f, 0.754f };
            for (int i = 0; i < 3; i++)
            {
                _stageConnectors[i] = CreateImage("Connector_" + i, stageRow,
                    new Vector2(arrowXAnchor[i], 0.5f), new Vector2(arrowXAnchor[i], 0.5f), new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(18f, 4f), ColBorderIdle);
                _stageConnectorHeads[i] = CreateText("ArrowHead_" + i, _stageConnectors[i].transform,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(2f, 1f), new Vector2(24f, 26f), "▶", 16, TextAnchor.MiddleCenter, ColTextMuted, FontStyle.Bold);
            }

            // Row 2: Global Orbital Systems (Tianshu Throne & Star-level megastructures, middle 27.5%)
            Image globalBorder = CreateStretchImage("GlobalSystemsBorder", rightRoot,
                new Vector2(0f, 0.280f), new Vector2(1f, 0.555f),
                new Vector2(0f, 6f), new Vector2(0f, -6f), new Color(0.20f, 0.44f, 0.62f, 0.50f));
            Image globalBg = CreateStretchImage("GlobalSystemsBg", globalBorder.transform,
                Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f), ColPanelBg);

            _globalSystemsHeaderText = CreateText("GlobalSystemsHeader", globalBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-32f, 26f), "", 16, TextAnchor.MiddleLeft, ColGold, FontStyle.Bold);

            RectTransform modulesArea = CreateStretchRect("ModulesArea", globalBg.transform,
                Vector2.zero, Vector2.one,
                new Vector2(14f, 12f), new Vector2(-14f, -40f));

            int[] sysIcons = new[]
            {
                ProtoID.I伺服天穹组件,
                ProtoID.I星环护盾组件,
                ProtoID.I突触凝练机,
                ProtoID.I欺骗型广播塔,
                ProtoID.I超空间中继器核心,
            };

            for (int i = 0; i < 5; i++)
            {
                float xMin = i * 0.2025f;
                float xMax = Math.Min(1f, xMin + 0.190f);
                var mod = new SystemModuleUI();
                mod.Border = CreateStretchImage("SysModBorder_" + i, modulesArea,
                    new Vector2(xMin, 0f), new Vector2(xMax, 1f),
                    Vector2.zero, Vector2.zero, ColBorderIdle);
                mod.Bg = CreateStretchImage("SysModBg_" + i, mod.Border.transform,
                    Vector2.zero, Vector2.one,
                    new Vector2(1f, 1f), new Vector2(-1f, -1f), ColCardIdle);
                mod.TopAccent = CreateImage("SysModAccent_" + i, mod.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    Vector2.zero, new Vector2(0f, 3f), ColBorderIdle);

                Image iconBox = CreateImage("IconBox", mod.Bg.transform,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -10f), new Vector2(46f, 46f), new Color(0.03f, 0.07f, 0.12f, 0.96f));
                mod.Icon = CreateImage("Icon", iconBox.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-5f, -5f), Color.white);
                Sprite sp = ItemSprite(sysIcons[i]);
                if (sp != null) mod.Icon.sprite = sp;

                mod.Title = CreateText("Title", mod.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -62f), new Vector2(-12f, 22f), "", 15, TextAnchor.MiddleCenter, ColTextMain, FontStyle.Bold);
                mod.Status = CreateText("Status", mod.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -86f), new Vector2(-12f, 22f), "", 13, TextAnchor.MiddleCenter, ColTextMuted, FontStyle.Bold);
                mod.Detail = CreateText("Detail", mod.Bg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 10f), new Vector2(-14f, 34f), "", 12, TextAnchor.MiddleCenter, ColTextSub);

                _systemModules[i] = mod;
            }

            // Row 3: Orbital Facility Manifest (bottom 28%)
            Image manifestBorder = CreateStretchImage("ManifestBorder", rightRoot,
                new Vector2(0f, 0f), new Vector2(1f, 0.280f),
                Vector2.zero, new Vector2(0f, -6f), new Color(0.20f, 0.44f, 0.62f, 0.50f));
            Image manifestBg = CreateStretchImage("ManifestBg", manifestBorder.transform,
                Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f), ColPanelBg);

            _manifestHeaderText = CreateText("ManifestHeader", manifestBg.transform,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -10f), new Vector2(-32f, 26f), "", 16, TextAnchor.MiddleLeft, ColCyan, FontStyle.Bold);

            RectTransform tilesArea = CreateStretchRect("TilesArea", manifestBg.transform,
                Vector2.zero, Vector2.one,
                new Vector2(14f, 34f), new Vector2(-14f, -40f));

            int[] facilityIcons = new[]
            {
                ProtoID.I太空电梯,
                ProtoID.I太空物流港,
                ProtoID.I轨道熔炼站,
                ProtoID.I太空船坞,
                ProtoID.I星环对撞机,
                ProtoID.I轨道反物质堆核心,
                ProtoID.I重型电浆炮,
                ProtoID.I天枢座,
            };

            for (int i = 0; i < 8; i++)
            {
                int row = i / 4;
                int col = i % 4;
                float xMin = col * 0.2533f;
                float xMax = Math.Min(1f, xMin + 0.240f);
                float yMin = row == 0 ? 0.53f : 0.00f;
                float yMax = row == 0 ? 1.00f : 0.47f;

                var tile = new FacilityTileUI();
                tile.Border = CreateStretchImage("FacBorder_" + i, tilesArea,
                    new Vector2(xMin, yMin), new Vector2(xMax, yMax),
                    Vector2.zero, Vector2.zero, new Color(0.18f, 0.30f, 0.42f, 0.65f));
                tile.Bg = CreateStretchImage("FacBg_" + i, tile.Border.transform,
                    Vector2.zero, Vector2.one,
                    new Vector2(1f, 1f), new Vector2(-1f, -1f), ColCardIdle);

                Image iconBox = CreateImage("IconBox", tile.Bg.transform,
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(10f, 0f), new Vector2(42f, 42f), new Color(0.03f, 0.07f, 0.12f, 0.96f));
                tile.Icon = CreateImage("Icon", iconBox.transform,
                    Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(-4f, -4f), Color.white);
                Sprite sp = ItemSprite(facilityIcons[i]);
                if (sp != null) tile.Icon.sprite = sp;

                tile.Name = CreateText("Name", tile.Bg.transform,
                    new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(60f, -8f), new Vector2(-68f, 22f), "", 13, TextAnchor.MiddleLeft, ColTextSub);
                tile.Count = CreateText("Count", tile.Bg.transform,
                    new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
                    new Vector2(60f, 6f), new Vector2(-68f, 26f), "0", 17, TextAnchor.MiddleLeft, ColTextMain, FontStyle.Bold);

                _facilityTiles[i] = tile;
            }

            _footerHintText = CreateText("FooterHint", manifestBg.transform,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 7f), new Vector2(-28f, 24f), "", 13, TextAnchor.MiddleCenter, ColTextMuted);
        }

        private static void ApplyStaticLocalization()
        {
            if (_tabButtonText != null) _tabButtonText.text = T("Tab");
            if (_consoleTitleText != null) _consoleTitleText.text = T("ConsoleTitle");
            if (_openStorageBtnText != null) _openStorageBtnText.text = T("OpenStorage");
            if (_prevPlanetBtnText != null) _prevPlanetBtnText.text = T("PrevPlanet");
            if (_nextPlanetBtnText != null) _nextPlanetBtnText.text = T("NextPlanet");
            if (_localPlanetBtnText != null) _localPlanetBtnText.text = T("LocalPlanet");
            if (_radarHeaderText != null) _radarHeaderText.text = T("RadarTitle");
            if (_radarLegendTracksText != null) _radarLegendTracksText.text = T("LegendTracks");
            if (_radarLegendSlotsText != null) _radarLegendSlotsText.text = T("LegendSlots");
            if (_storageBoxTitleText != null) _storageBoxTitleText.text = T("SharedStorageTitle");
            if (_globalSystemsHeaderText != null) _globalSystemsHeaderText.text = T("GlobalSystemsTitle");
            if (_manifestHeaderText != null) _manifestHeaderText.text = T("ManifestTitle");
            if (_footerHintText != null) _footerHintText.text = T("FooterHint");

            string[] stageTitleKeys = { "Stage1Title", "Stage2Title", "Stage3Title", "Stage4Title" };
            string[] stageDescKeys = { "Stage1Desc", "Stage2Desc", "Stage3Desc", "Stage4Desc" };
            for (int i = 0; i < 4; i++)
            {
                if (_stageCards[i] != null)
                {
                    _stageCards[i].Title.text = T(stageTitleKeys[i]);
                    _stageCards[i].Desc.text = T(stageDescKeys[i]);
                }
            }

            if (_systemModules[0] != null) _systemModules[0].Title.text = T("SysGlobalInc");
            if (_systemModules[1] != null) _systemModules[1].Title.text = ItemName(ProtoID.I星环护盾组件, "SysShield");
            if (_systemModules[2] != null) _systemModules[2].Title.text = ItemName(ProtoID.I突触凝练机, "SysLathe");
            if (_systemModules[3] != null) _systemModules[3].Title.text = ItemName(ProtoID.I欺骗型广播塔, "SysDeceptive");
            if (_systemModules[4] != null) _systemModules[4].Title.text = T("SysHyperRelay");

            if (_facilityTiles[0] != null) _facilityTiles[0].Name.text = ItemName(ProtoID.I太空电梯, "FacElevator");
            if (_facilityTiles[1] != null) _facilityTiles[1].Name.text = T("FacLogistics");
            if (_facilityTiles[2] != null) _facilityTiles[2].Name.text = ItemName(ProtoID.I轨道熔炼站, "FacSmelter");
            if (_facilityTiles[3] != null) _facilityTiles[3].Name.text = T("FacDockHydro");
            if (_facilityTiles[4] != null) _facilityTiles[4].Name.text = ItemName(ProtoID.I星环对撞机, "FacCollider");
            if (_facilityTiles[5] != null) _facilityTiles[5].Name.text = T("FacReactor");
            if (_facilityTiles[6] != null) _facilityTiles[6].Name.text = T("FacDefense");
            if (_facilityTiles[7] != null) _facilityTiles[7].Name.text = ItemName(ProtoID.I天枢座, "FacTianshu");
        }

        private static void ClearPendingConfirm()
        {
            _pendingConfirmStage = -1;
            _pendingConfirmExpireTime = 0f;
        }

        private static void SetFeedback(string message, Color color, float durationSec = 6f)
        {
            _feedbackMessage = message;
            _feedbackColor = color;
            _feedbackExpireTime = Time.unscaledTime + durationSec;
            UpdateFooterText();
        }

        private static void UpdateFooterText()
        {
            if (_footerHintText == null) return;
            if (!string.IsNullOrEmpty(_feedbackMessage) && Time.unscaledTime < _feedbackExpireTime)
            {
                _footerHintText.text = _feedbackMessage;
                _footerHintText.color = _feedbackColor;
            }
            else
            {
                _feedbackMessage = null;
                _footerHintText.text = T("FooterHint");
                _footerHintText.color = ColTextMuted;
            }
        }

        private static void OnPaveStageClicked(int stageIndex)
        {
            if (_lastPlanetSnap == null || _lastRingSnap == null) return;

            TrackPavePlan plan = OrbitalTrackAutoPaver.EvaluateStage(_lastPlanetSnap, _lastRingSnap, stageIndex);
            if (plan.Status != TrackPaveStatus.Ready)
            {
                ClearPendingConfirm();
                RefreshPanel(true);
                return;
            }

            float now = Time.unscaledTime;
            bool isConfirmed = _pendingConfirmStage == stageIndex
                && _pendingConfirmPlanetId == plan.PlanetId
                && _pendingConfirmRingIndex == plan.RingIndex
                && now < _pendingConfirmExpireTime;

            if (!isConfirmed)
            {
                _pendingConfirmStage = stageIndex;
                _pendingConfirmPlanetId = plan.PlanetId;
                _pendingConfirmRingIndex = plan.RingIndex;
                _pendingConfirmExpireTime = now + 4.5f;

                string itemName = ItemName(plan.TrackItemId, "FacElevator");
                string prompt = plan.IsSandboxFree
                    ? string.Format(T("PaveConfirmHintFreeFmt"), itemName, plan.TotalSlots - plan.ExistingBuiltCount)
                    : string.Format(T("PaveConfirmHintFmt"), itemName, plan.RequiredItemCount);
                SetFeedback(prompt, ColGold, 4.5f);
                RefreshPanel(true);
                return;
            }

            ClearPendingConfirm();
            TrackPaveResult result = OrbitalTrackAutoPaver.ExecuteStagePave(_lastPlanetSnap, _lastRingSnap, stageIndex);
            string msg = result.MessageArgs != null && result.MessageArgs.Length > 0
                ? string.Format(T(result.MessageKey), result.MessageArgs)
                : T(result.MessageKey);
            SetFeedback(msg, result.Success ? ColEmerald : ColCrimson, 6.5f);

            if (result.Success)
            {
                try
                {
                    VFAudio.Create("ui-click-1", null, Vector3.zero, true);
                }
                catch
                {
                    // Ignore audio lookup failure
                }
            }

            RefreshPanel(true);
        }

        private static void SelectLocalPlanet()
        {
            ClearPendingConfirm();
            if (GameMain.localPlanet != null)
            {
                _selectedPlanetId = GameMain.localPlanet.id;
                _selectedRingIndex = 0;
            }
            RefreshPanel(true);
        }

        private static void CyclePlanet(int delta)
        {
            ClearPendingConfirm();
            List<PlanetData> planets = OrbitalRingOverviewData.GetInspectablePlanets();
            if (planets.Count == 0) return;

            int idx = planets.FindIndex(p => p.id == _selectedPlanetId);
            if (idx < 0) idx = 0;
            else idx = (idx + delta + planets.Count) % planets.Count;

            _selectedPlanetId = planets[idx].id;
            _selectedRingIndex = 0;
            RefreshPanel(true);
        }

        private static void SelectRing(int ringIndex)
        {
            ClearPendingConfirm();
            _selectedRingIndex = ringIndex;
            RefreshPanel(true);
        }

        private static void OnOpenSharedStorageClicked()
        {
            if (!_canOpenStorageNow) return;
            UIGame uiGame = UIRoot.instance != null ? UIRoot.instance.uiGame : null;
            if (uiGame == null) return;

            int planetId = _selectedPlanetId;
            int ringIndex = _selectedRingIndex;
            uiGame.ShutTechTree();
            UIOrbitalRingStorageDetailExpand.OpenStorageWindow(uiGame, planetId, ringIndex);
        }

        private static void UpdateTabVisuals(UITechTree tree)
        {
            if (tree == null || _tabButton == null) return;

            bool isOrbitalPage = tree.page == OrbitalRingPage;
            int activeFont = Localization.isCJK ? 40 : 26;
            int inactiveFont = Localization.isCJK ? 26 : 22;

            _tabButton.interactable = !isOrbitalPage;
            if (_tabButtonText != null)
            {
                _tabButtonText.text = T("Tab");
                _tabButtonText.raycastTarget = !isOrbitalPage;
                _tabButtonText.color = isOrbitalPage ? tree.pageActiveColor : tree.pageDeactiveColor;
                _tabButtonText.resizeTextMaxSize = isOrbitalPage ? activeFont : inactiveFont;
                _tabButtonText.fontSize = isOrbitalPage ? activeFont : inactiveFont;
            }
            if (_tabButtonBar != null)
            {
                _tabButtonBar.color = isOrbitalPage ? tree.pageActiveColor1 : tree.pageDeactiveColor1;
            }

            if (isOrbitalPage)
            {
                if (tree.tabButton0 != null) tree.tabButton0.interactable = true;
                if (tree.tabButton1 != null) tree.tabButton1.interactable = true;
                if (tree.tabButtonText0 != null)
                {
                    tree.tabButtonText0.raycastTarget = true;
                    tree.tabButtonText0.color = tree.pageDeactiveColor;
                    tree.tabButtonText0.resizeTextMaxSize = inactiveFont;
                    tree.tabButtonText0.fontSize = inactiveFont;
                }
                if (tree.tabButtonText1 != null)
                {
                    tree.tabButtonText1.raycastTarget = true;
                    tree.tabButtonText1.color = tree.pageDeactiveColor;
                    tree.tabButtonText1.resizeTextMaxSize = inactiveFont;
                    tree.tabButtonText1.fontSize = inactiveFont;
                }
                if (tree.tabButtonBar0 != null) tree.tabButtonBar0.color = tree.pageDeactiveColor1;
                if (tree.tabButtonBar1 != null) tree.tabButtonBar1.color = tree.pageDeactiveColor1;
                if (tree.graphGroup0 != null) tree.graphGroup0.gameObject.SetActive(false);
                if (tree.graphGroup1 != null) tree.graphGroup1.gameObject.SetActive(false);
                if (tree.dataValueGroup != null) tree.dataValueGroup.gameObject.SetActive(false);
                if (tree.propertyGroup != null) tree.propertyGroup.gameObject.SetActive(false);
                if (tree.showPropertyRect != null) tree.showPropertyRect.gameObject.SetActive(false);
                if (tree.sandbox1KeyUnlockButton != null) tree.sandbox1KeyUnlockButton.gameObject.SetActive(false);
                if (tree.quitButtonRect != null) tree.quitButtonRect.anchoredPosition = new Vector2(-60f, 10f);
            }
            else
            {
                if (tree.showPropertyRect != null) tree.showPropertyRect.gameObject.SetActive(true);
                if (tree.propertyGroup != null) tree.propertyGroup.gameObject.SetActive(UITechTree.showProperty);
                if (tree.sandbox1KeyUnlockButton != null)
                {
                    tree.sandbox1KeyUnlockButton.gameObject.SetActive(GameMain.sandboxToolsEnabled);
                }
            }

            if (_panelRoot != null)
            {
                _panelRoot.SetActive(isOrbitalPage);
            }
        }

        private static void RefreshPanel(bool force)
        {
            if (_panelRoot == null || !_panelRoot.activeSelf) return;

            float now = Time.unscaledTime;
            if (!force && now - _lastRefreshTime < 0.35f) return;
            _lastRefreshTime = now;

            GalaxyOrbitalSummary galaxySummary = OrbitalRingOverviewData.BuildGalaxySummary();
            if (_galaxyTelemetryText != null)
            {
                _galaxyTelemetryText.text = string.Format(
                    T("GalaxyTelemetryFmt"),
                    galaxySummary.CompletedRingPlanets,
                    galaxySummary.TotalPlanets,
                    galaxySummary.GlobalPowerPlanets,
                    galaxySummary.HyperRelayStars);
            }

            List<PlanetData> planets = OrbitalRingOverviewData.GetInspectablePlanets();
            PlanetData targetPlanet = null;
            if (_selectedPlanetId > 0)
            {
                targetPlanet = planets.Find(p => p.id == _selectedPlanetId);
            }
            if (targetPlanet == null && GameMain.localPlanet != null)
            {
                targetPlanet = planets.Find(p => p.id == GameMain.localPlanet.id) ?? GameMain.localPlanet;
            }
            if (targetPlanet == null && planets.Count > 0)
            {
                targetPlanet = planets[0];
            }

            if (targetPlanet == null)
            {
                RenderEmptyState();
                return;
            }

            _selectedPlanetId = targetPlanet.id;
            PlanetOrbitalOverviewSnapshot snap = OrbitalRingOverviewData.BuildPlanetSnapshot(targetPlanet);
            if (snap == null)
            {
                RenderEmptyState();
                return;
            }

            if (snap.Rings.Count == 0)
            {
                _selectedRingIndex = 0;
            }
            else if (_selectedRingIndex < 0 || _selectedRingIndex >= snap.Rings.Count)
            {
                _selectedRingIndex = 0;
            }

            OrbitalRingBandSnapshot activeRing = snap.Rings.Count > 0 ? snap.Rings[_selectedRingIndex] : null;
            _lastPlanetSnap = snap;
            _lastRingSnap = activeRing;
            if (_pendingConfirmStage >= 0 && Time.unscaledTime >= _pendingConfirmExpireTime)
            {
                ClearPendingConfirm();
            }

            RenderHeader(snap, activeRing);
            RenderRadar(snap, activeRing);
            RenderStageCards(snap, activeRing);
            RenderGlobalSystems(snap);
            RenderManifest(snap, activeRing);
            UpdateFooterText();
        }

        private static void RenderEmptyState()
        {
            _lastPlanetSnap = null;
            _lastRingSnap = null;
            ClearPendingConfirm();
            _canOpenStorageNow = false;
            if (_openStorageBtn != null) _openStorageBtn.interactable = false;
            if (_openStorageBtnBg != null) _openStorageBtnBg.color = ColBtnDisabled;
            if (_planetNameText != null) _planetNameText.text = T("NoPlanet");
            if (_ringBadgeText != null) _ringBadgeText.text = T("StatusIdle");
            if (_slotSummaryText != null) _slotSummaryText.text = "";
            if (_northRingBtn != null) _northRingBtn.gameObject.SetActive(false);
            if (_southRingBtn != null) _southRingBtn.gameObject.SetActive(false);
            DrawRadar(null, null);
        }

        private static void RenderHeader(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            string localTag = snap.IsLocalPlanet ? T("LocalTag") : "";
            string typeTag = snap.IsGasGiant
                ? T("PlanetTypeGas")
                : (snap.RingCount >= 2 ? T("PlanetTypeDual") : T("PlanetTypeSingle"));
            _planetNameText.text = string.Format("{0}{1}  <color=#8AB4CC>({2})</color>", snap.PlanetName, localTag, typeTag);

            // Ring switcher buttons
            if (snap.IsGasGiant)
            {
                _northRingBtn.gameObject.SetActive(true);
                _northRingBtn.interactable = false;
                _northRingBtnBg.color = ColBtnDisabled;
                _northRingBtnText.text = T("GasOrbitTag");
                _southRingBtn.gameObject.SetActive(false);
            }
            else if (snap.RingCount >= 2)
            {
                _northRingBtn.gameObject.SetActive(true);
                _southRingBtn.gameObject.SetActive(true);
                _northRingBtn.interactable = true;
                _southRingBtn.interactable = true;

                OrbitalRingBandSnapshot r0 = snap.Rings[0];
                OrbitalRingBandSnapshot r1 = snap.Rings[1];
                string dot0 = r0.IsAllFull ? "<color=#3DF0A3>●</color> " : (r0.IsOneFull ? "<color=#38D4FF>●</color> " : "<color=#6A7E90>○</color> ");
                string dot1 = r1.IsAllFull ? "<color=#3DF0A3>●</color> " : (r1.IsOneFull ? "<color=#38D4FF>●</color> " : "<color=#6A7E90>○</color> ");

                _northRingBtnText.text = dot0 + T("NorthRing");
                _southRingBtnText.text = dot1 + T("SouthRing");
                _northRingBtnBg.color = _selectedRingIndex == 0 ? ColBtnActive : ColBtnNormal;
                _southRingBtnBg.color = _selectedRingIndex == 1 ? ColBtnActive : ColBtnNormal;
            }
            else
            {
                _northRingBtn.gameObject.SetActive(true);
                _northRingBtn.interactable = false;
                _northRingBtnBg.color = ColBtnActive;
                _northRingBtnText.text = T("SingleRing");
                _southRingBtn.gameObject.SetActive(false);
            }

            // Completion badge
            if (snap.IsGasGiant)
            {
                bool relay = snap.HasHyperRelayOnPlanet || snap.HasHyperRelayInSystem;
                SetRingBadge(
                    relay ? T("BadgeGasRelayOnline") : T("BadgeGasRelayOffline"),
                    relay ? ColGold : ColBorderIdle,
                    relay ? ColGold : ColTextSub);
            }
            else if (ring != null)
            {
                if (ring.IsAllFull && ring.IsGlobalPowerRingActive && ring.IsColliderRingActive)
                {
                    SetRingBadge(T("BadgeApexComplete"), ColEmerald, ColEmerald);
                }
                else if (ring.IsAllFull)
                {
                    SetRingBadge(T("BadgeDualComplete"), ColCyan, ColCyan);
                }
                else if (ring.IsOneFull)
                {
                    SetRingBadge(T("BadgeSingleComplete"), ColAzure, ColCyan);
                }
                else if (ring.BestSingleConnDeg > 0 || ring.ElevatorCount > 0)
                {
                    SetRingBadge(string.Format(T("BadgeBuildingFmt"), ring.BestSingleConnDeg / 3.6f), ColAmber, ColAmber);
                }
                else
                {
                    SetRingBadge(T("StatusIdle"), ColBorderIdle, ColTextMuted);
                }
            }

            // Shared storage quick-open button
            _canOpenStorageNow = !snap.IsGasGiant && snap.IsLocalPlanet && ring != null && ring.IsOneFull;
            _openStorageBtn.interactable = _canOpenStorageNow;
            _openStorageBtnBg.color = _canOpenStorageNow ? new Color(0.08f, 0.44f, 0.50f, 0.98f) : ColBtnDisabled;

            // Slot summary
            if (snap.IsGasGiant)
            {
                _slotSummaryText.text = string.Format(T("GasRadiusFmt"), Mathf.RoundToInt(snap.PlanetRadius));
            }
            else if (ring != null)
            {
                int unlockedCap = ring.IsAllFull ? ring.Capacity : ring.ElevatorAnchorCount;
                _slotSummaryText.text = string.Format(
                    T("SlotSummaryFmt"),
                    ring.SpaceStationCount,
                    unlockedCap,
                    ring.Capacity,
                    ring.ElevatorCount,
                    ring.ElevatorAnchorCount);
            }
        }

        private static void SetRingBadge(string text, Color borderColor, Color textColor)
        {
            _ringBadgeText.text = text;
            _ringBadgeText.color = textColor;
            _ringBadgeBorder.color = borderColor;
            _ringBadgeBg.color = new Color(borderColor.r * 0.16f, borderColor.g * 0.16f, borderColor.b * 0.16f, 0.94f);
        }

        private static void RenderRadar(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            if (snap.IsGasGiant)
            {
                _radarSubText.text = string.Format(T("RadarSubGasFmt"), snap.StarName, Mathf.RoundToInt(snap.PlanetRadius));
                _storageBoxStatusText.text = snap.HasHyperRelayInSystem ? T("StatusOnline") : T("StatusStandby");
                _storageBoxStatusText.color = snap.HasHyperRelayInSystem ? ColGold : ColTextMuted;
                _storageBoxBodyText.text = snap.HasHyperRelayInSystem ? T("GasStorageHintActive") : T("GasStorageHintIdle");
            }
            else if (ring != null)
            {
                string ringLabel = snap.RingCount >= 2
                    ? (_selectedRingIndex == 0 ? T("NorthRing") : T("SouthRing"))
                    : T("SingleRing");
                _radarSubText.text = string.Format(
                    T("RadarSubFmt"),
                    ringLabel,
                    Mathf.RoundToInt(snap.PlanetRadius),
                    ring.Capacity);

                if (ring.IsOneFull)
                {
                    _storageBoxStatusText.text = T("StorageActive");
                    _storageBoxStatusText.color = ColEmerald;
                    _storageBoxBodyText.text = string.Format(
                        T("StorageStatsFmt"),
                        ring.StorageKindCount,
                        FormatCompactCount(ring.StorageTotalCount));
                }
                else
                {
                    _storageBoxStatusText.text = T("StorageLocked");
                    _storageBoxStatusText.color = ColTextMuted;
                    _storageBoxBodyText.text = T("StorageLockedHint");
                }
            }

            DrawRadar(snap, ring);
        }

        private static void RenderStageCards(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            if (snap.IsGasGiant || ring == null)
            {
                for (int i = 0; i < 4; i++)
                {
                    UpdateStageCard(i, 0f, false, false, T("StatusNA"), T("GasNAProgress"), ColBorderIdle);
                    UpdateStagePaveButton(i, snap, null, ColBorderIdle);
                }
                for (int i = 0; i < 3; i++)
                {
                    _stageConnectors[i].color = ColBorderIdle;
                    _stageConnectorHeads[i].color = ColTextMuted;
                }
                return;
            }

            // Stage I: Single connection ring complete
            float s1Pct = ring.IsOneFull ? 1f : Math.Min(1f, ring.BestSingleConnDeg / 360f);
            bool s1Done = ring.IsOneFull;
            bool s1Act = s1Done || ring.BestSingleConnDeg > 0;
            string s1Status = s1Done ? T("StatusComplete") : (s1Act ? string.Format(T("StatusBuildingFmt"), s1Pct * 100f) : T("StatusIdle"));
            string s1Prog = string.Format(T("Stage1ProgFmt"), ring.InsideConnDeg, ring.OutsideConnDeg);
            UpdateStageCard(0, s1Pct, s1Done, s1Act, s1Status, s1Prog, ColCyan);
            UpdateStagePaveButton(0, snap, ring, ColCyan);

            // Stage II: Dual connection rings complete (2x slots)
            float s2Pct = ring.IsAllFull ? 1f : Math.Min(1f, (ring.InsideConnDeg + ring.OutsideConnDeg) / 720f);
            bool s2Done = ring.IsAllFull;
            bool s2Act = s2Done || (ring.InsideConnDeg + ring.OutsideConnDeg > 0);
            string s2Status = s2Done ? T("StatusDualUnlocked") : (s2Act ? string.Format(T("StatusBuildingFmt"), s2Pct * 100f) : T("StatusIdle"));
            string s2Prog = string.Format(T("Stage2ProgFmt"), s2Done ? ring.Capacity : ring.ElevatorAnchorCount, ring.Capacity);
            UpdateStageCard(1, s2Pct, s2Done, s2Act, s2Status, s2Prog, ColAzure);
            UpdateStagePaveButton(1, snap, ring, ColAzure);

            // Stage III: Power Grid Loop (global wireless power)
            float s3Pct = ring.IsLowOutsideComplete ? 1f : Math.Min(1f, ring.PowerGridDeg / 360f);
            bool s3Done = ring.IsGlobalPowerRingActive;
            bool s3Act = s3Done || ring.PowerGridDeg > 0;
            string s3Status = s3Done
                ? T("StatusGlobalPowerOn")
                : (ring.IsLowOutsideComplete && !ring.IsOneFull
                    ? T("StatusNeedMainRing")
                    : (s3Act ? string.Format(T("StatusBuildingFmt"), s3Pct * 100f) : T("StatusIdle")));
            string s3Prog = string.Format(T("DegProgFmt"), ring.PowerGridDeg, s3Pct * 100f);
            UpdateStageCard(2, s3Pct, s3Done, s3Act, s3Status, s3Prog, ColGold);
            UpdateStagePaveButton(2, snap, ring, ColGold);

            // Stage IV: Particle Accelerator Orbit + Orbital Collider Control Station
            float s4Pct = ring.IsLowInsideComplete ? 1f : Math.Min(1f, ring.ColliderDeg / 360f);
            bool s4TrackReady = ring.IsColliderRingActive;
            bool s4Done = s4TrackReady && ring.HasParticleCollider;
            bool s4Act = s4Done || ring.ColliderDeg > 0 || ring.HasParticleCollider;
            string s4Status;
            if (s4Done) s4Status = T("StatusColliderOnline");
            else if (s4TrackReady && !ring.HasParticleCollider) s4Status = T("StatusNeedColliderStation");
            else if (ring.IsLowInsideComplete && !ring.IsOneFull) s4Status = T("StatusNeedMainRing");
            else if (s4Act) s4Status = string.Format(T("StatusBuildingFmt"), s4Pct * 100f);
            else s4Status = T("StatusIdle");
            string s4Prog = string.Format(T("DegProgFmt"), ring.ColliderDeg, s4Pct * 100f);
            UpdateStageCard(3, s4Pct, s4Done, s4Act, s4Status, s4Prog, ColViolet);
            UpdateStagePaveButton(3, snap, ring, ColViolet);

            // Connectors
            SetConnector(0, s1Done, s1Act, ColCyan);
            SetConnector(1, s2Done, s1Done, ColGold);
            SetConnector(2, s3Done || s4TrackReady, s1Done, ColViolet);
        }

        private static void UpdateStageCard(int index, float pct, bool done, bool active,
            string statusText, string progressText, Color accent)
        {
            StageCardUI card = _stageCards[index];
            if (card == null) return;

            card.Border.color = done ? accent : (active ? new Color(accent.r, accent.g, accent.b, 0.60f) : ColBorderIdle);
            card.Bg.color = done ? ColCardComplete : (active ? ColCardActive : ColCardIdle);
            card.TopAccent.color = done ? accent : (active ? new Color(accent.r, accent.g, accent.b, 0.72f) : ColBorderIdle);
            card.Status.text = statusText;
            card.Status.color = done ? accent : (active ? ColTextMain : ColTextMuted);
            card.Progress.text = progressText;

            RectTransform fillRt = card.BarFill.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(Mathf.Clamp01(pct), 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            card.BarFill.color = done ? accent : new Color(accent.r, accent.g, accent.b, 0.80f);
        }

        private static void UpdateStagePaveButton(int index, PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring, Color accent)
        {
            StageCardUI card = _stageCards[index];
            if (card == null || card.PaveBtn == null) return;

            TrackPavePlan plan = OrbitalTrackAutoPaver.EvaluateStage(snap, ring, index);
            bool isPendingConfirm = plan.Status == TrackPaveStatus.Ready
                && _pendingConfirmStage == index
                && _pendingConfirmPlanetId == plan.PlanetId
                && _pendingConfirmRingIndex == plan.RingIndex
                && Time.unscaledTime < _pendingConfirmExpireTime;

            switch (plan.Status)
            {
                case TrackPaveStatus.AlreadyComplete:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = new Color(ColEmerald.r, ColEmerald.g, ColEmerald.b, 0.55f);
                    card.PaveBg.color = new Color(0.05f, 0.20f, 0.17f, 0.90f);
                    card.PaveBtnText.text = T("PaveBtnDone");
                    card.PaveBtnText.color = ColEmerald;
                    break;
                case TrackPaveStatus.Ready:
                    card.PaveBtn.interactable = true;
                    if (isPendingConfirm)
                    {
                        card.PaveBorder.color = ColGold;
                        card.PaveBg.color = new Color(0.42f, 0.28f, 0.06f, 0.98f);
                        card.PaveBtnText.text = plan.IsSandboxFree
                            ? T("PaveBtnConfirmFree")
                            : string.Format(T("PaveBtnConfirmFmt"), plan.RequiredItemCount);
                        card.PaveBtnText.color = ColGold;
                    }
                    else
                    {
                        card.PaveBorder.color = accent;
                        card.PaveBg.color = new Color(accent.r * 0.22f, accent.g * 0.22f, accent.b * 0.22f, 0.96f);
                        card.PaveBtnText.text = plan.IsSandboxFree
                            ? T("PaveBtnFree")
                            : string.Format(T("PaveBtnFmt"), plan.RequiredItemCount);
                        card.PaveBtnText.color = ColTextMain;
                    }
                    break;
                case TrackPaveStatus.InsufficientItems:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = new Color(ColAmber.r, ColAmber.g, ColAmber.b, 0.55f);
                    card.PaveBg.color = new Color(0.18f, 0.13f, 0.08f, 0.90f);
                    card.PaveBtnText.text = string.Format(T("PaveBtnLackFmt"), plan.AvailableItemCount, plan.RequiredItemCount);
                    card.PaveBtnText.color = ColAmber;
                    break;
                case TrackPaveStatus.NotLocalPlanet:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = ColBorderIdle;
                    card.PaveBg.color = ColBtnDisabled;
                    card.PaveBtnText.text = T("PaveBtnNeedLocal");
                    card.PaveBtnText.color = ColTextMuted;
                    break;
                case TrackPaveStatus.GasGiant:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = ColBorderIdle;
                    card.PaveBg.color = ColBtnDisabled;
                    card.PaveBtnText.text = T("PaveBtnGasNA");
                    card.PaveBtnText.color = ColTextMuted;
                    break;
                case TrackPaveStatus.MultiplayerUnsupported:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = ColBorderIdle;
                    card.PaveBg.color = ColBtnDisabled;
                    card.PaveBtnText.text = T("PaveBtnMPDisabled");
                    card.PaveBtnText.color = ColTextMuted;
                    break;
                case TrackPaveStatus.ItemLocked:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = ColBorderIdle;
                    card.PaveBg.color = ColBtnDisabled;
                    card.PaveBtnText.text = T("PaveBtnLocked");
                    card.PaveBtnText.color = ColTextMuted;
                    break;
                default:
                    card.PaveBtn.interactable = false;
                    card.PaveBorder.color = ColBorderIdle;
                    card.PaveBg.color = ColBtnDisabled;
                    card.PaveBtnText.text = T("StatusNA");
                    card.PaveBtnText.color = ColTextMuted;
                    break;
            }
        }

        private static void SetConnector(int index, bool strong, bool dim, Color accent)
        {
            Color col = strong ? accent : (dim ? new Color(accent.r, accent.g, accent.b, 0.45f) : ColBorderIdle);
            _stageConnectors[index].color = col;
            _stageConnectorHeads[index].color = strong ? accent : (dim ? ColTextSub : ColTextMuted);
        }

        private static void RenderGlobalSystems(PlanetOrbitalOverviewSnapshot snap)
        {
            // Module 0: Planet-wide Proliferator Core (伺服天穹 / 智能方尖碑 / 亿万械国)
            int incLevel = snap.PlanetIncLevel;
            int incIconProto = incLevel >= 4
                ? ProtoID.I亿万械国
                : (incLevel >= 2 ? ProtoID.I智能方尖碑 : ProtoID.I伺服天穹组件);
            Sprite incSprite = ItemSprite(incIconProto);
            if (incSprite != null && _systemModules[0] != null) _systemModules[0].Icon.sprite = incSprite;

            if (incLevel >= 4)
                UpdateSystemModule(0, true, ColEmerald, ItemName(ProtoID.I亿万械国, "IncLv3"), T("IncLv3Detail"));
            else if (incLevel >= 2)
                UpdateSystemModule(0, true, ColCyan, ItemName(ProtoID.I智能方尖碑, "IncLv2"), T("IncLv2Detail"));
            else if (incLevel >= 1)
                UpdateSystemModule(0, true, ColAzure, ItemName(ProtoID.I伺服天穹组件, "IncLv1"), T("IncLv1Detail"));
            else
                UpdateSystemModule(0, false, ColBorderIdle, T("StatusOffline"), T("IncIdleDetail"));

            // Module 1: Orbital Ring Shield (星环护盾组件)
            if (snap.IsATFieldActive)
                UpdateSystemModule(1, true, ColCyan, T("StatusOnline"), T("ShieldActiveDetail"));
            else if (snap.HasATFieldInstalled)
                UpdateSystemModule(1, false, ColAmber, T("StatusNeedMainRing"), T("ShieldIdleDetail"));
            else
                UpdateSystemModule(1, false, ColBorderIdle, T("StatusNotBuilt"), T("ShieldIdleDetail"));

            // Module 2: Synaptic Lathe (突触凝练机)
            if (snap.SynapticLatheSpeed > 0)
            {
                float bonusPct = snap.SynapticLatheSpeed * 0.001f;
                UpdateSystemModule(2, true, ColViolet, string.Format("+{0:F1}%", bonusPct), T("LatheActiveDetail"));
            }
            else if (snap.HasSynapticLatheInstalled)
            {
                UpdateSystemModule(2, false, ColAmber, T("StatusNeedWetware"), T("LatheIdleDetail"));
            }
            else
            {
                UpdateSystemModule(2, false, ColBorderIdle, T("StatusNotBuilt"), T("LatheIdleDetail"));
            }

            // Module 3: Deceptive Broadcasting Tower (欺骗型广播塔)
            if (snap.IsDarkFogTinderBlocked)
                UpdateSystemModule(3, true, ColEmerald, T("TinderBlocked"), T("DeceptiveActiveDetail"));
            else if (snap.HasDeceptiveTowerInstalled)
                UpdateSystemModule(3, false, ColAmber, T("StatusStandby"), T("DeceptiveIdleDetail"));
            else
                UpdateSystemModule(3, false, ColBorderIdle, T("StatusNotBuilt"), T("DeceptiveIdleDetail"));

            // Module 4: Hyper Relay (超空间中继器)
            if (snap.HasHyperRelayInSystem)
                UpdateSystemModule(4, true, ColGold, T("RelayConnected"), T("RelayActiveDetail"));
            else
                UpdateSystemModule(4, false, ColBorderIdle, T("StatusNotBuilt"), T("RelayIdleDetail"));
        }

        private static void UpdateSystemModule(int index, bool active, Color accent, string status, string detail)
        {
            SystemModuleUI mod = _systemModules[index];
            if (mod == null) return;

            mod.Border.color = active ? accent : ColBorderIdle;
            mod.Bg.color = active ? ColCardComplete : ColCardIdle;
            mod.TopAccent.color = active ? accent : ColBorderIdle;
            mod.Status.text = status;
            mod.Status.color = active ? accent : ColTextMuted;
            mod.Detail.text = detail;
        }

        private static void RenderManifest(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            if (snap.IsGasGiant || ring == null)
            {
                for (int i = 0; i < 8; i++)
                {
                    SetFacilityTile(i, "—", false);
                }
                return;
            }

            SetFacilityTile(0, string.Format("{0} / {1}", ring.ElevatorCount, ring.ElevatorAnchorCount), ring.ElevatorCount > 0);
            SetFacilityTile(1, ring.LogisticsPortCount.ToString(), ring.LogisticsPortCount > 0);
            SetFacilityTile(2, ring.SmelterCount.ToString(), ring.SmelterCount > 0);
            SetFacilityTile(3, string.Format("{0} / {1}", ring.SpaceDockCount, ring.HydroponicCount), ring.SpaceDockCount + ring.HydroponicCount > 0);
            SetFacilityTile(4, string.Format("{0} / 1", ring.HasParticleCollider ? 1 : 0), ring.HasParticleCollider);
            SetFacilityTile(5, string.Format("{0} / {1}", ring.ReactorCoreCount, ring.ReactorBaseCount), ring.ReactorBaseCount > 0);
            SetFacilityTile(6, string.Format("{0} / {1}", ring.TurretCoreCount + ring.EjectorCoreCount, ring.DefenseBaseCount), ring.DefenseBaseCount > 0);
            SetFacilityTile(7, string.Format("{0} / {1}", ring.TianshuCoreCount, ring.TianshuBaseCount), ring.TianshuBaseCount > 0);
        }

        private static void SetFacilityTile(int index, string countText, bool hasAny)
        {
            FacilityTileUI tile = _facilityTiles[index];
            if (tile == null) return;
            tile.Count.text = countText;
            tile.Count.color = hasAny ? ColTextMain : ColTextMuted;
            tile.Border.color = hasAny ? new Color(0.24f, 0.62f, 0.82f, 0.85f) : new Color(0.16f, 0.25f, 0.35f, 0.55f);
            tile.Bg.color = hasAny ? ColCardActive : ColCardIdle;
        }

        private static int ComputeRadarSignature(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            unchecked
            {
                if (snap == null) return 0;
                int h = snap.PlanetId * 397 ^ (snap.IsGasGiant ? 1 : 0);
                h = h * 397 ^ (snap.HasHyperRelayInSystem ? 1 : 0);
                if (ring != null)
                {
                    h = h * 397 ^ ring.RingIndex;
                    h = h * 397 ^ ring.InsideConnDeg;
                    h = h * 397 ^ ring.OutsideConnDeg;
                    h = h * 397 ^ ring.PowerGridDeg;
                    h = h * 397 ^ ring.ColliderDeg;
                    h = h * 397 ^ ring.SpaceStationCount;
                    h = h * 397 ^ ring.ElevatorCount;
                    for (int i = 0; i < 360; i += 9)
                    {
                        int bits = (ring.InsideConnBuckets[i] ? 1 : 0)
                            | (ring.OutsideConnBuckets[i] ? 2 : 0)
                            | (ring.PowerGridBuckets[i] ? 4 : 0)
                            | (ring.ColliderBuckets[i] ? 8 : 0);
                        h = h * 31 ^ bits;
                    }
                    if (ring.Slots != null)
                    {
                        for (int i = 0; i < ring.Slots.Length; i++)
                        {
                            h = h * 31 ^ ((int)ring.Slots[i].Category * 17 + (ring.Slots[i].HasElevator ? 1 : 0));
                        }
                    }
                }
                return h;
            }
        }

        private static void DrawRadar(PlanetOrbitalOverviewSnapshot snap, OrbitalRingBandSnapshot ring)
        {
            if (_radarTexture == null || _radarPixels == null) return;

            int sig = ComputeRadarSignature(snap, ring);
            if (sig == _lastRadarSignature) return;
            _lastRadarSignature = sig;

            int size = _radarTexture.width;
            float cx = size * 0.5f;
            float cy = size * 0.5f;

            // Radii (normalized to size)
            float rOuterLimit = size * 0.488f;
            float rConnOutMax = size * 0.466f;
            float rConnOutMin = size * 0.440f;
            float rConnInMax = size * 0.426f;
            float rConnInMin = size * 0.400f;
            float rPowerMax = size * 0.372f;
            float rPowerMin = size * 0.350f;
            float rColliderMax = size * 0.336f;
            float rColliderMin = size * 0.314f;
            float rSlotOrbit = size * 0.258f;
            float rPlanetCore = size * 0.174f;
            float rAtmoHalo = size * 0.194f;

            Color bgDisk = new Color(0.03f, 0.07f, 0.12f, 0.96f);
            Color gridCol = new Color(0.16f, 0.33f, 0.46f, 0.38f);
            Color trackUnbuilt = new Color(0.12f, 0.19f, 0.27f, 0.85f);
            Color clear = new Color(0f, 0f, 0f, 0f);
            bool isGas = snap != null && snap.IsGasGiant;

            for (int y = 0; y < size; y++)
            {
                float dy = y - cy;
                int rowOffset = y * size;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    int idx = rowOffset + x;

                    if (dist > rOuterLimit)
                    {
                        _radarPixels[idx] = clear;
                        continue;
                    }

                    Color px = bgDisk;

                    // Outer viewport rim
                    if (Mathf.Abs(dist - rOuterLimit) < 1.25f)
                    {
                        px = new Color(0.24f, 0.68f, 0.88f, 0.65f);
                    }
                    else if (Mathf.Abs(dx) < 0.75f || Mathf.Abs(dy) < 0.75f)
                    {
                        px = Color.Lerp(px, gridCol, 0.55f);
                    }

                    // 12-sector ticks near rim
                    float deg = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (deg < 0f) deg += 360f;
                    int bucket = ((int)Math.Floor(deg)) % 360;

                    if (dist > rConnOutMax + 2f && dist < rOuterLimit - 1f)
                    {
                        float mod30 = deg % 30f;
                        if (mod30 < 0.8f || mod30 > 29.2f)
                        {
                            px = new Color(0.32f, 0.78f, 0.98f, 0.70f);
                        }
                    }

                    if (isGas)
                    {
                        // Gas giant Hyper Relay golden halo
                        if (dist >= rPowerMin && dist <= rConnOutMax)
                        {
                            bool relayOn = snap.HasHyperRelayInSystem;
                            float ringMid = (rPowerMin + rConnOutMax) * 0.5f;
                            float bandDist = Mathf.Abs(dist - ringMid);
                            if (bandDist < 7f)
                            {
                                float intensity = 1f - (bandDist / 7f);
                                Color halo = relayOn ? ColGold : new Color(0.32f, 0.38f, 0.46f, 0.55f);
                                px = Color.Lerp(px, halo, intensity * 0.88f);
                            }
                        }
                    }
                    else
                    {
                        // Subtle slot orbit guide ring
                        if (Mathf.Abs(dist - rSlotOrbit) < 0.9f)
                        {
                            px = Color.Lerp(px, new Color(0.26f, 0.52f, 0.70f, 0.55f), 0.75f);
                        }

                        // 4 concentric orbital tracks
                        if (dist >= rConnOutMin && dist <= rConnOutMax)
                        {
                            bool built = ring != null && ring.OutsideConnBuckets[bucket];
                            px = ShadeTrackBand(built ? ColCyan : trackUnbuilt, dist, rConnOutMin, rConnOutMax, built);
                        }
                        else if (dist >= rConnInMin && dist <= rConnInMax)
                        {
                            bool built = ring != null && ring.InsideConnBuckets[bucket];
                            px = ShadeTrackBand(built ? ColAzure : trackUnbuilt, dist, rConnInMin, rConnInMax, built);
                        }
                        else if (dist >= rPowerMin && dist <= rPowerMax)
                        {
                            bool built = ring != null && ring.PowerGridBuckets[bucket];
                            px = ShadeTrackBand(built ? ColGold : trackUnbuilt, dist, rPowerMin, rPowerMax, built);
                        }
                        else if (dist >= rColliderMin && dist <= rColliderMax)
                        {
                            bool built = ring != null && ring.ColliderBuckets[bucket];
                            px = ShadeTrackBand(built ? ColViolet : trackUnbuilt, dist, rColliderMin, rColliderMax, built);
                        }
                    }

                    // Planet sphere + atmospheric rim
                    if (dist <= rAtmoHalo)
                    {
                        if (dist <= rPlanetCore)
                        {
                            float nx = dx / rPlanetCore;
                            float ny = dy / rPlanetCore;
                            float nz = Mathf.Sqrt(Mathf.Max(0f, 1f - nx * nx - ny * ny));
                            float light = Mathf.Clamp01(0.30f + 0.70f * Mathf.Max(0f, -nx * 0.45f + ny * 0.55f + nz * 0.70f));
                            Color baseCore = isGas
                                ? new Color(0.68f, 0.48f, 0.24f, 1f)
                                : new Color(0.11f, 0.29f, 0.46f, 1f);
                            if (isGas)
                            {
                                float stripe = 0.85f + 0.15f * Mathf.Sin(ny * 14f);
                                baseCore *= stripe;
                            }
                            float rim = Mathf.Pow(1f - nz, 2.2f);
                            Color rimCol = isGas ? ColGold : ColCyan;
                            px = Color.Lerp(baseCore * light, rimCol, rim * 0.65f);
                            px.a = 1f;
                        }
                        else
                        {
                            float t = 1f - (dist - rPlanetCore) / (rAtmoHalo - rPlanetCore);
                            Color rimCol = isGas ? ColGold : ColCyan;
                            px = Color.Lerp(px, rimCol, t * t * 0.52f);
                        }
                    }

                    _radarPixels[idx] = px;
                }
            }

            // Stamp glowing orbital facility slot markers around rSlotOrbit
            if (!isGas && ring != null && ring.Slots != null)
            {
                for (int i = 0; i < ring.Slots.Length; i++)
                {
                    OrbitalSlotSnapshot slot = ring.Slots[i];
                    float rad = slot.AngleDeg * Mathf.Deg2Rad;
                    float sx = cx + Mathf.Cos(rad) * rSlotOrbit;
                    float sy = cy + Mathf.Sin(rad) * rSlotOrbit;

                    if (slot.Category == OrbitalSlotCategory.Empty)
                    {
                        // Show faint anchor pips on even slots (elevator anchor points)
                        if ((slot.SlotIndex & 1) == 0)
                        {
                            StampDot(size, sx, sy, 1.8f, new Color(0.32f, 0.48f, 0.62f, 0.55f), false);
                        }
                        continue;
                    }

                    Color dotColor;
                    float dotRadius = 3.8f;
                    bool halo = false;
                    switch (slot.Category)
                    {
                        case OrbitalSlotCategory.ElevatorOnly:
                            dotColor = new Color(0.84f, 0.92f, 0.98f, 0.95f);
                            dotRadius = 3.0f;
                            break;
                        case OrbitalSlotCategory.Logistics:
                            dotColor = ColCyan;
                            dotRadius = 4.0f;
                            break;
                        case OrbitalSlotCategory.Production:
                            dotColor = ColAmber;
                            dotRadius = 4.0f;
                            break;
                        case OrbitalSlotCategory.Power:
                        case OrbitalSlotCategory.Defense:
                            dotColor = ColCrimson;
                            dotRadius = 4.0f;
                            break;
                        case OrbitalSlotCategory.Tianshu:
                            dotColor = ColGold;
                            dotRadius = 5.0f;
                            halo = true;
                            break;
                        default:
                            dotColor = ColTextMain;
                            break;
                    }

                    StampDot(size, sx, sy, dotRadius, dotColor, halo);
                }
            }

            _radarTexture.SetPixels(_radarPixels);
            _radarTexture.Apply(false);
        }

        private static Color ShadeTrackBand(Color baseColor, float dist, float rMin, float rMax, bool luminous)
        {
            float mid = (rMin + rMax) * 0.5f;
            float half = (rMax - rMin) * 0.5f;
            float edge = Mathf.Clamp01(1f - Mathf.Abs(dist - mid) / Math.Max(0.01f, half));
            if (luminous)
            {
                float boost = 0.78f + 0.32f * edge;
                return new Color(
                    Mathf.Min(1f, baseColor.r * boost),
                    Mathf.Min(1f, baseColor.g * boost),
                    Mathf.Min(1f, baseColor.b * boost),
                    0.96f);
            }
            return new Color(baseColor.r, baseColor.g, baseColor.b, 0.55f + 0.35f * edge);
        }

        private static void StampDot(int size, float cx, float cy, float radius, Color color, bool withHalo)
        {
            float maxR = withHalo ? radius + 3.5f : radius + 1.2f;
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - maxR));
            int maxX = Mathf.Min(size - 1, Mathf.CeilToInt(cx + maxR));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - maxR));
            int maxY = Mathf.Min(size - 1, Mathf.CeilToInt(cy + maxR));

            for (int y = minY; y <= maxY; y++)
            {
                float dy = y - cy;
                int rowOffset = y * size;
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x - cx;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > maxR) continue;

                    int idx = rowOffset + x;
                    Color existing = _radarPixels[idx];
                    if (d <= radius)
                    {
                        float core = Mathf.Clamp01(1f - d / radius);
                        Color bright = Color.Lerp(color, Color.white, core * 0.45f);
                        _radarPixels[idx] = Color.Lerp(existing, bright, color.a);
                    }
                    else
                    {
                        float t = 1f - (d - radius) / (maxR - radius);
                        float alpha = withHalo ? t * t * 0.65f : t * 0.40f;
                        _radarPixels[idx] = Color.Lerp(existing, color, alpha);
                    }
                }
            }
        }

        private static string FormatCompactCount(long count)
        {
            if (count >= 1000000000L) return string.Format("{0:F2}B", count / 1000000000.0);
            if (count >= 1000000L) return string.Format("{0:F2}M", count / 1000000.0);
            if (count >= 10000L) return string.Format("{0:F1}K", count / 1000.0);
            return count.ToString("N0");
        }

        // --- Harmony Patches on UITechTree ---

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "_OnOpen")]
        private static void UITechTree_OnOpen_Postfix(UITechTree __instance)
        {
            EnsureInitialized(__instance);
            _lastRadarSignature = int.MinValue;
            if (GameMain.localPlanet != null)
            {
                _selectedPlanetId = GameMain.localPlanet.id;
                _selectedRingIndex = 0;
            }
            ApplyStaticLocalization();
            UpdateTabVisuals(__instance);
            RefreshPanel(true);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "OnPageChanged")]
        private static void UITechTree_OnPageChanged_Postfix(UITechTree __instance)
        {
            EnsureInitialized(__instance);
            UpdateTabVisuals(__instance);
            if (__instance.page == OrbitalRingPage)
            {
                RefreshPanel(true);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "_OnUpdate")]
        private static void UITechTree_OnUpdate_Postfix(UITechTree __instance)
        {
            if (__instance != null && __instance.page == OrbitalRingPage)
            {
                if (__instance.propertyGroup != null && __instance.propertyGroup.gameObject.activeSelf)
                {
                    __instance.propertyGroup.gameObject.SetActive(false);
                }
                if (__instance.showPropertyRect != null && __instance.showPropertyRect.gameObject.activeSelf)
                {
                    __instance.showPropertyRect.gameObject.SetActive(false);
                }
                if (__instance.sandbox1KeyUnlockButton != null && __instance.sandbox1KeyUnlockButton.gameObject.activeSelf)
                {
                    __instance.sandbox1KeyUnlockButton.gameObject.SetActive(false);
                }
                RefreshPanel(false);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "OnLanguageChange")]
        private static void UITechTree_OnLanguageChange_Postfix(UITechTree __instance)
        {
            ApplyStaticLocalization();
            if (__instance != null)
            {
                UpdateTabVisuals(__instance);
                if (__instance.page == OrbitalRingPage)
                {
                    RefreshPanel(true);
                }
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "_OnClose")]
        private static void UITechTree_OnClose_Postfix()
        {
            ClearPendingConfirm();
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UITechTree), "_OnDestroy")]
        private static void UITechTree_OnDestroy_Postfix(UITechTree __instance)
        {
            if (ReferenceEquals(_boundTree, __instance))
            {
                CleanupUI();
            }
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UITechTree), "UpdateDrag")]
        private static bool UITechTree_UpdateDrag_Prefix(UITechTree __instance)
        {
            return __instance == null || __instance.page != OrbitalRingPage;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UITechTree), "UpdateMove")]
        private static bool UITechTree_UpdateMove_Prefix(UITechTree __instance)
        {
            return __instance == null || __instance.page != OrbitalRingPage;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UITechTree), "UpdateScale")]
        private static bool UITechTree_UpdateScale_Prefix(UITechTree __instance)
        {
            return __instance == null || __instance.page != OrbitalRingPage;
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(UITechTree), "UpdateCenterView")]
        private static bool UITechTree_UpdateCenterView_Prefix(UITechTree __instance)
        {
            return __instance == null || __instance.page != OrbitalRingPage;
        }
    }
}
