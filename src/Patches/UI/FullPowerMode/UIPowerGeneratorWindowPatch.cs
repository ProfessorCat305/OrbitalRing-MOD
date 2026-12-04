using HarmonyLib;
using ProjectOrbitalRing.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine;
using ProjectOrbitalRing.Patches.Logic.FullPowerMode;
using ProjectOrbitalRing.Patches.UI.OrbitalRingStorage;
using static ProjectOrbitalRing.ProjectOrbitalRing;

namespace ProjectOrbitalRing.Patches.UI.FullPowerMode
{
    internal class UIPowerGeneratorWindowPatch
    {
        private static GameObject _obj;

        private static UIFullPowerMode _uiFullPowerMode;

        [HarmonyPatch(typeof(VFPreload), "InvokeOnLoadWorkEnded")]
        [HarmonyPostfix]
        [HarmonyPriority(0)]
        public static void VFPreload_InvokeOnLoadWorkEnded_Postfix()
        {
            bool flag = UIPowerGeneratorWindowPatch._obj == null;
            if (flag) {
                Transform transform = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Power Generator Window").transform;
                UIPowerGeneratorWindowPatch._obj = new GameObject {
                    name = "FullPowerMode"
                };
                UIPowerGeneratorWindowPatch._obj.transform.SetParent(transform, false);
                UIPowerGeneratorWindowPatch._obj.transform.localPosition = new Vector3(235f, 0f, 0f);
                Transform transform2 = UIPowerGeneratorWindowPatch._obj.transform;
                GameObject original = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Power Generator Window/boost-switch");

                GameObject gameObject1 = UnityEngine.Object.Instantiate<GameObject>(original, transform2);
                //GameObject gameObject2 = UnityEngine.Object.Instantiate<GameObject>(original2, transform2);
                gameObject1.transform.localScale = Vector3.one;
                gameObject1.SetActive(true);
                _uiFullPowerMode = new UIFullPowerMode(gameObject1);
            }
        }

        [HarmonyPatch(typeof(UIPowerGeneratorWindow), nameof(UIPowerGeneratorWindow._OnUpdate))]
        [HarmonyPostfix]
        public static void UIPowerGeneratorWindow_OnUpdate_Postfix(UIPowerGeneratorWindow __instance)
        {
            __instance.needInventory = false;
            if (__instance.generatorId == 0 || __instance.factory == null) {
                __instance._Close();
                return;
            }
            PowerGeneratorComponent powerGeneratorComponent = __instance.powerSystem.genPool[__instance.generatorId];
            if (powerGeneratorComponent.id != __instance.generatorId) {
                __instance._Close();
                return;
            }
            ItemProto itemProto = LDB.items.Select((int)__instance.factory.entityPool[powerGeneratorComponent.entityId].protoId);
            if (itemProto == null) {
                __instance._Close();
                return;
            }
            PowerNetwork powerNetwork = __instance.powerSystem.netPool[powerGeneratorComponent.networkId];
            __instance.powerNetworkDesc.powerNetwork = powerNetwork;
            Assert.NotNull(powerNetwork);
            if (powerNetwork == null) {
                __instance._Close();
                return;
            }
            if (_obj == null || _uiFullPowerMode == null) return;

            bool canToggle = FullPowerModePatches.IsSupported(powerGeneratorComponent);

            _uiFullPowerMode.LocalPowerGeneratorId = __instance.generatorId;
            _uiFullPowerMode.LocalPlanetId = __instance.factory.planetId;
            _uiFullPowerMode.Refresh(canToggle && FullPowerModePatches.IsFullPowerMode(__instance.factory.planetId, __instance.generatorId));
            _obj.SetActive(canToggle);
        }

        [HarmonyPatch(typeof(UIPowerGeneratorWindow), nameof(UIPowerGeneratorWindow.OnGeneratorIdChange))]
        [HarmonyPostfix]
        public static void UIPowerGeneratorWindow_OnGeneratorIdChange_Postfix(UIPowerGeneratorWindow __instance)
        {
            if (__instance.active) {
                if (__instance.generatorId == 0 || __instance.factory == null) {
                    __instance._Close();
                    return;
                }
                PowerGeneratorComponent powerGeneratorComponent = __instance.powerSystem.genPool[__instance.generatorId];
                if (powerGeneratorComponent.id != __instance.generatorId) {
                    __instance._Close();
                    return;
                }
                if (_obj == null || _uiFullPowerMode == null) return;

                _uiFullPowerMode.LocalPowerGeneratorId = __instance.generatorId;
                _uiFullPowerMode.LocalPlanetId = __instance.factory.planetId;

                bool canToggle = FullPowerModePatches.IsSupported(powerGeneratorComponent);

                _uiFullPowerMode.Refresh(canToggle && FullPowerModePatches.IsFullPowerMode(__instance.factory.planetId, __instance.generatorId));
                _obj.gameObject.SetActive(canToggle);
            }
        }

    }

    public class UIFullPowerMode
    {
        private const string LabelText = "全功率发电";

        private UIButton _uiButton;

        private UISwitch _uiSwitch;

        private Text _label;

        public int LocalPowerGeneratorId;
        public int LocalPlanetId;

        public UIFullPowerMode(GameObject gameObject1)
        {
            _uiButton = gameObject1.GetComponent<UIButton>();
            _uiSwitch = gameObject1.GetComponent<UISwitch>();

            _label = FindLabel(gameObject1.transform);

            if (_label != null) {
                // 克隆来的 boost-switch 文本上挂着 Localizer，它每次 OnEnable（窗口打开、按钮重新显示）
                // 都会按语言表把 Text.text 重新写回原文本“百倍发电”，覆盖我们的修改。
                // 这里把语言 key 清空（保留组件本身，不影响它的自适应宽度等逻辑），文本才会保留。
                Localizer localizer = _label.GetComponent<Localizer>();
                if (localizer != null) {
                    localizer.stringKey = "";
                    localizer.translation = "";
                }

                _label.text = LabelText.TranslateFromJson();
            } else {
                LogError("UIFullPowerMode: 未找到 boost-switch 的 label 文本组件");
            }

            _uiButton.onClick += OnFullPowerModeClick;
        }

        /// <summary>boost-switch 的子组件结构为 [0]=滑块、[1]=文本。</summary>
        private static Text FindLabel(Transform root)
        {
            if (root.childCount > 1) {
                Text text = root.GetChild(1).GetComponent<Text>();
                if (text != null) return text;
            }

            Text[] texts = root.GetComponentsInChildren<Text>(true);

            return texts.Length > 0 ? texts[0] : null;
        }

        public void OnFullPowerModeClick(int obj)
        {
            FullPowerModePatches.Toggle(LocalPlanetId, LocalPowerGeneratorId);

            bool isOn = FullPowerModePatches.IsFullPowerMode(LocalPlanetId, LocalPowerGeneratorId);

            Refresh(isOn);
            //LogInfo($"FullPowerMode planetId:{LocalPlanetId} generatorId:{LocalPowerGeneratorId} isOn:{isOn}");
        }

        /// <summary>按记录刷新按钮的开关显示。</summary>
        /// <param name="isOn">是否开启全功率发电。</param>
        public void Refresh(bool isOn)
        {
            if (_uiButton != null) _uiButton.highlighted = isOn;
            if (_uiSwitch != null) _uiSwitch.SetToggleNoEvent(isOn);

            // 兜底：万一还有别的东西把克隆来的文本改回去，这里重新写一次
            if (_label != null && _label.text != LabelText) _label.text = LabelText;
        }
    }
}
