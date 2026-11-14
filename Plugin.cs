using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using ISKey = UnityEngine.InputSystem.Key;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 农具范围操作：
    /// 手持锄头 / 种子 / 含水容器 / 肥料，对种植盆按 F 时，把单盆操作扩展到鼠标为中心的
    /// 1×1–5×5 区域；+ / - 调整范围。
    ///
    /// 注意：游戏 1.0 农耕 API 未公开，FarmApi / FarmPatches / FarmProbe 的具体实现
    /// 需要在 Phase 0（interop 反编译 + 运行时探针）确认后补全。
    /// </summary>
    [BepInPlugin("zedzone.farmareatools", "Farm Area Tools", "0.1.1")]
    public class Plugin : BasePlugin
    {
        internal static new ManualLogSource Log;

        /// <summary>初始范围边长（1–5）</summary>
        internal static ConfigEntry<int> DefaultSize;
        /// <summary>增大范围（默认 = / +）</summary>
        internal static ConfigEntry<KeyCode> IncreaseKey;
        /// <summary>减小范围（默认 -）</summary>
        internal static ConfigEntry<KeyCode> DecreaseKey;

        internal static ConfigEntry<bool> ShowArea;
        internal static ConfigEntry<bool> ShowOutlines;

        internal static ConfigEntry<bool> AutoPullFromContainers;
        internal static ConfigEntry<float> ContainerRadius;

        internal static ConfigEntry<bool> RequireHoe;
        internal static ConfigEntry<KeyCode> FallbackHotkey;

        internal static ConfigEntry<bool> LogApiProbe;
        internal static ConfigEntry<int> HoeItemId;

        /// <summary>补丁前捕获的原始键盘读取（仅 legacy 兜底）</summary>
        internal static Func<KeyCode, bool> RawGetKeyDown;

        public override void Load()
        {
            Log = BepInEx.Logging.Logger.CreateLogSource("FarmAreaTools");
            Log.LogInfo("FarmAreaTools: 加载中……");

            DefaultSize = Config.Bind("Range", "DefaultSize", 1,
                new ConfigDescription("初始范围边长，1×1 到 5×5。", new AcceptableValueRange<int>(1, 5)));
            IncreaseKey = Config.Bind("Range", "IncreaseKey", KeyCode.Equals,
                new ConfigDescription("增大范围。默认 = / +（小键盘 + 始终可用）。"));
            DecreaseKey = Config.Bind("Range", "DecreaseKey", KeyCode.Minus,
                new ConfigDescription("减小范围。默认 -（小键盘 - 始终可用）。"));

            ShowArea = Config.Bind("Preview", "ShowArea", true,
                new ConfigDescription("显示鼠标为中心的范围方块。"));
            ShowOutlines = Config.Bind("Preview", "ShowOutlines", true,
                new ConfigDescription("描边标记区域内的种植盆。"));

            AutoPullFromContainers = Config.Bind("Materials", "AutoPullFromContainers", true,
                new ConfigDescription("背包材料不足时，自动从附近容器取用。"));
            ContainerRadius = Config.Bind("Materials", "ContainerRadius", 10f,
                new ConfigDescription("附近容器搜索半径（米）。", new AcceptableValueRange<float>(2f, 40f)));

            RequireHoe = Config.Bind("Harvest", "RequireHoe", true,
                new ConfigDescription("范围收菜必须手持锄头。"));

            FallbackHotkey = Config.Bind("Input", "FallbackHotkey", KeyCode.None,
                new ConfigDescription("原生交互拦截失效时的兜底范围操作键；None = 关闭。"));

            LogApiProbe = Config.Bind("Debug", "LogApiProbe", false,
                new ConfigDescription("输出农耕 API 勘察日志（Phase 0 调试用）。"));
            HoeItemId = Config.Bind("Debug", "HoeItemId", 780001,
                new ConfigDescription("锄头数据 mod 的 runtimeId 覆盖值。"));

            ClassInjector.RegisterTypeInIl2Cpp<FarmBootstrap>();
            var go = new GameObject("FarmAreaToolsBootstrap");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.AddComponent<FarmBootstrap>();

            // 补丁前捕获原始委托（仅 InputSystem 不可用时的兜底）
            RawGetKeyDown = k => Input.GetKeyDown(k);

            var harmony = new Harmony("zedzone.farmareatools");
            FarmPatches.Install(harmony);

            Log.LogInfo("FarmAreaTools: 就绪。范围=" + DefaultSize.Value
                        + "，增大=" + IncreaseKey.Value + "，减小=" + DecreaseKey.Value
                        + "，锄头 ID=" + HoeItemId.Value);
        }

        /// <summary>读取按键（InputSystem 或 legacy 任一看到即可）。</summary>
        internal static bool RawKeyDown(KeyCode key)
        {
            try
            {
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    var ik = ToInputKey(key);
                    if (ik.HasValue && kb[ik.Value].wasPressedThisFrame) return true;
                }
            }
            catch { }
            return RawGetKeyDown != null && RawGetKeyDown(key);
        }

        /// <summary>UnityEngine.KeyCode → InputSystem.Key 映射（无法映射的走 legacy 兜底）。</summary>
        private static ISKey? ToInputKey(KeyCode k)
        {
            switch (k)
            {
                case KeyCode.None: return null;
                case KeyCode.Equals: return ISKey.Equals;
                case KeyCode.Minus: return ISKey.Minus;
                case KeyCode.KeypadPlus: return ISKey.NumpadPlus;
                case KeyCode.KeypadMinus: return ISKey.NumpadMinus;
                case KeyCode.Return: return ISKey.Enter;
                case KeyCode.KeypadEnter: return ISKey.NumpadEnter;
                case KeyCode.Alpha0: return ISKey.Digit0;
                case KeyCode.Alpha1: return ISKey.Digit1;
                case KeyCode.Alpha2: return ISKey.Digit2;
                case KeyCode.Alpha3: return ISKey.Digit3;
                case KeyCode.Alpha4: return ISKey.Digit4;
                case KeyCode.Alpha5: return ISKey.Digit5;
                case KeyCode.Alpha6: return ISKey.Digit6;
                case KeyCode.Alpha7: return ISKey.Digit7;
                case KeyCode.Alpha8: return ISKey.Digit8;
                case KeyCode.Alpha9: return ISKey.Digit9;
                case KeyCode.Keypad0: return ISKey.Numpad0;
                case KeyCode.Keypad1: return ISKey.Numpad1;
                case KeyCode.Keypad2: return ISKey.Numpad2;
                case KeyCode.Keypad3: return ISKey.Numpad3;
                case KeyCode.Keypad4: return ISKey.Numpad4;
                case KeyCode.Keypad5: return ISKey.Numpad5;
                case KeyCode.Keypad6: return ISKey.Numpad6;
                case KeyCode.Keypad7: return ISKey.Numpad7;
                case KeyCode.Keypad8: return ISKey.Numpad8;
                case KeyCode.Keypad9: return ISKey.Numpad9;
                case KeyCode.KeypadPeriod: return ISKey.NumpadPeriod;
                case KeyCode.KeypadDivide: return ISKey.NumpadDivide;
                case KeyCode.KeypadMultiply: return ISKey.NumpadMultiply;
                case KeyCode.LeftControl: return ISKey.LeftCtrl;
                case KeyCode.RightControl: return ISKey.RightCtrl;
                case KeyCode.BackQuote: return ISKey.Backquote;
            }

            var name = k.ToString();
            if (Enum.TryParse<ISKey>(name, out var parsed)) return parsed;   // A-Z / F1-F12 等同名
            return null;
        }
    }
}
