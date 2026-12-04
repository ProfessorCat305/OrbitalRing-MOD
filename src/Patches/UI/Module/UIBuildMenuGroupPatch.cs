using HarmonyLib;
using ProjectOrbitalRing.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectOrbitalRing.Patches.UI.Module
{
    internal class UIBuildMenuGroupPatch
    {
        private static GameObject _obj;
        private static UIMoudleCheckbox _uiMoudleCheckbox;

        /// <summary>拆除/升降级工具使用的“插件”勾选框状态；勾选框尚未创建时视为未勾选。</summary>
        public static bool IsModuleChecked => _uiMoudleCheckbox != null && _uiMoudleCheckbox.IsChecked;

        [HarmonyPatch(typeof(VFPreload), "InvokeOnLoadWorkEnded")]
        [HarmonyPostfix]
        [HarmonyPriority(0)]
        public static void VFPreload_InvokeOnLoadWorkEnded_Postfix()
        {
            bool flag = UIBuildMenuGroupPatch._obj == null;
            if (flag) {
                Transform transform = GameObject.Find("UI Root/Overlay Canvas/In Game/Function Panel/Build Menu/ux-group").transform;
                UIBuildMenuGroupPatch._obj = new GameObject {
                    name = "MoudleCheckbox"
                };
                UIBuildMenuGroupPatch._obj.transform.SetParent(transform, false);
                UIBuildMenuGroupPatch._obj.transform.localPosition = new Vector3(1000f, 90f, 0f);
                Transform transform2 = UIBuildMenuGroupPatch._obj.transform;
                GameObject original = GameObject.Find("UI Root/Overlay Canvas/In Game/Function Panel/Build Menu/ux-group/checkbox-facilities");

                GameObject gameObject1 = UnityEngine.Object.Instantiate<GameObject>(original, transform2);
                gameObject1.transform.localScale = Vector3.one;
                _uiMoudleCheckbox = new UIMoudleCheckbox(gameObject1);
            }
        }
    }

    public class UIMoudleCheckbox
    {
        private Image _image;
        private UIButton _button;
        public bool IsChecked = true;

        public UIMoudleCheckbox(GameObject gameObject1)
        {
            _image = gameObject1.transform.GetChild(0).GetComponent<Image>();
            _image.enabled = IsChecked;
            _button = gameObject1.GetComponent<UIButton>();
            _button.onClick += OnMoudleCheckboxClick;
            Text text = gameObject1.transform.GetChild(1).GetComponent<Text>();
            text.text = "插件".TranslateFromJson();
        }

        public void OnMoudleCheckboxClick(int obj)
        {
            IsChecked = !IsChecked;
            _image.enabled = IsChecked;
        }
    }
}
