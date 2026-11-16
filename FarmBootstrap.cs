using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 农具范围操作的引导组件：
    /// 维护范围大小（+/-）、扫描附近种植盆、刷新鼠标范围预览/HUD；
    /// 手持对应物品按 R（ActionKey，可配置）调用 FarmActions 执行范围动作。
    /// </summary>
    public class FarmBootstrap : MonoBehaviour
    {
        public FarmBootstrap(System.IntPtr ptr) : base(ptr) { }
        public FarmBootstrap() : base(ClassInjector.DerivedConstructorPointer<FarmBootstrap>())
            => ClassInjector.DerivedConstructorBody(this);

        /// <summary>当前范围边长：1..5（供 FarmActions/FarmPreview 读取）</summary>
        public static int AreaSize = 1;

        /// <summary>是否处于可操作的存档世界（供 Harmony 前缀判断）</summary>
        public static bool InWorld = false;

        public static FarmBootstrap Instance;

        private bool _wasInWorld;
        private float _scanTimer;
        private List<TerrainObject_PlantingPot> _pots = new List<TerrainObject_PlantingPot>();
        private int _lastLoggedSize = -1;
        private bool _loggedWorld;
        private int _lastHeldId = int.MinValue;
        private FarmHeldKind _lastHeldKind = FarmHeldKind.None;
        private int _lastPotCount = -1;

        private void Awake()
        {
            Instance = this;
            AreaSize = Mathf.Clamp(Plugin.DefaultSize.Value, 1, 5);
            Plugin.Log?.LogInfo("FarmAreaTools: 初始范围 " + AreaSize + "×" + AreaSize);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            InWorld = false;
            FarmPreview.Hide();
            FarmHud.Hide();
        }

        private void Update()
        {
            try
            {
                bool inWorld = FarmApi.PlayerInWorld();
                InWorld = inWorld;
                if (!inWorld)
                {
                    if (_wasInWorld)
                    {
                        _wasInWorld = false;
                        _loggedWorld = false;
                        FarmPreview.Hide();
                        FarmHud.Hide();
                        Plugin.Log?.LogInfo("FarmAreaTools: 离开世界");
                    }
                    return;
                }
                if (!_wasInWorld)
                {
                    _wasInWorld = true;
                    _pots.Clear();
                    _scanTimer = 0f;
                    _lastHeldId = int.MinValue;
                    _lastPotCount = -1;
                    if (!_loggedWorld)
                    {
                        _loggedWorld = true;
                        Plugin.Log?.LogInfo("FarmAreaTools: 进入世界，开始扫描种植盆");
                    }
                }

                HandleRangeKeys();

                var kind = FarmApi.GetHeldKind();
                var held = FarmApi.ActiveHeldItem;
                int heldId = held != null ? held.itemId : 0;
                if (heldId != _lastHeldId || kind != _lastHeldKind)
                {
                    _lastHeldId = heldId;
                    _lastHeldKind = kind;
                    Plugin.Log?.LogInfo("FarmAreaTools: 手持 id=" + heldId
                                        + " name=" + FarmApi.SafeItemName(held)
                                        + " kind=" + kind);
                }

                if (kind == FarmHeldKind.None)
                {
                    FarmPreview.Hide();
                    FarmHud.UpdateHud(null);
                    return;
                }

                _scanTimer -= Time.unscaledDeltaTime;
                if (_scanTimer <= 0f)
                {
                    _scanTimer = 0.25f;
                    _pots = FarmApi.FindPots();
                    if (_pots.Count != _lastPotCount)
                    {
                        _lastPotCount = _pots.Count;
                        Plugin.Log?.LogInfo("FarmAreaTools: 扫描到种植盆 " + _pots.Count);
                    }
                }

                if (!FarmTargeting.TryBuildArea(_pots, out var area))
                {
                    FarmPreview.Hide();
                    FarmHud.UpdateHud(null);
                    return;
                }

                if (Plugin.ShowArea.Value) FarmPreview.Update(area);
                else FarmPreview.Hide();
                FarmHud.UpdateHud(area);

                // 手持对应物品按 R（可配置）直接执行范围动作；原版 F 单盆交互不受影响
                if (Plugin.ActionKey.Value != KeyCode.None
                    && !TypingGuard.ShouldSuppress(Plugin.ActionKey.Value)
                    && Plugin.RawKeyDown(Plugin.ActionKey.Value))
                {
                    var r = FarmActions.Execute(area);
                    FarmHud.ShowResult(r.Message);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("FarmBootstrap.Update: " + ex);
            }
        }

        private void HandleRangeKeys()
        {
            // NLS 打字中时，会产生文字的 +/- 键不触发（防止在搜索框输入 - /= 误改范围）；小键盘键不受影响
            bool plus = (!TypingGuard.ShouldSuppress(Plugin.IncreaseKey.Value)
                         && Plugin.RawKeyDown(Plugin.IncreaseKey.Value))
                        || (!TypingGuard.ShouldSuppress(KeyCode.KeypadPlus)
                            && Plugin.RawKeyDown(KeyCode.KeypadPlus));
            bool minus = (!TypingGuard.ShouldSuppress(Plugin.DecreaseKey.Value)
                          && Plugin.RawKeyDown(Plugin.DecreaseKey.Value))
                         || (!TypingGuard.ShouldSuppress(KeyCode.KeypadMinus)
                             && Plugin.RawKeyDown(KeyCode.KeypadMinus));

            if (plus)
            {
                AreaSize = Mathf.Min(5, AreaSize + 1);
                LogSizeChange();
            }
            if (minus)
            {
                AreaSize = Mathf.Max(1, AreaSize - 1);
                LogSizeChange();
            }
        }

        private void LogSizeChange()
        {
            if (_lastLoggedSize != AreaSize)
            {
                _lastLoggedSize = AreaSize;
                Plugin.Log?.LogInfo("FarmAreaTools: 范围 " + AreaSize + "×" + AreaSize);
            }
        }
    }
}
