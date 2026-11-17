using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 极简 HUD：范围、手持物、可执行数量，以及最近一次动作结果。
    /// 无输入框/按钮，因此不需要 EventSystem，也不封锁游戏输入。
    /// </summary>
    public static class FarmHud
    {
        private static GameObject _root;
        private static Text _primary;
        private static Text _result;
        private static Font _font;
        private static bool _fontApplied;
        private static float _fontRetry;
        private static float _resultUntil;
        private static string _lastPrimary;

        public static void UpdateHud(FarmArea area)
        {
            if (area == null || area.Kind == FarmHeldKind.None)
            {
                if (_resultUntil > 0f && Time.unscaledTime < _resultUntil)
                {
                    Ensure();
                    if (_root != null) _root.SetActive(true);
                }
                else hide();
                return;
            }

            Ensure();
            if (_root == null) return;
            _root.SetActive(true);
            EnsureFont();

            string verb;
            switch (area.Kind)
            {
                case FarmHeldKind.Hoe: verb = "可收获"; break;
                case FarmHeldKind.Seed: verb = "可播种"; break;
                case FarmHeldKind.Water: verb = "可浇水"; break;
                case FarmHeldKind.Fertilizer: verb = "可施肥"; break;
                default: verb = "可操作"; break;
            }

            string txt = "范围 " + area.Side + "×" + area.Side + "（+/- 调整 · R 执行）"
                         + "  ｜  手持：" + area.HeldLabel;

            if (area.Kind == FarmHeldKind.Hoe)
            {
                int harvest = Mathf.Max(0, area.TargetCount - area.UprootCount);
                txt += "  ｜  可收获 " + harvest;
                if (area.UprootCount > 0)
                    txt += " · 可拔除秸秆 " + area.UprootCount;
            }
            else
            {
                txt += "  ｜  " + verb + " " + area.TargetCount;
            }
            if (area.TargetCount > 0 && !area.HasMaterial)
                txt += "（缺材料）";
            if (!string.IsNullOrEmpty(area.MissingReason))
                txt += "  · " + area.MissingReason;

            if (_primary != null && txt != _lastPrimary)
            {
                _lastPrimary = txt;
                _primary.text = txt;
            }

            if (_result != null)
            {
                if (_resultUntil > 0f && Time.unscaledTime < _resultUntil)
                {
                    // 保留 ShowResult 设置的内容
                }
                else
                {
                    _result.text = "";
                    _resultUntil = 0f;
                }
            }
        }

        public static void ShowResult(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            Ensure();
            if (_root == null || _result == null) return;
            EnsureFont();
            _root.SetActive(true);
            _result.text = msg;
            _resultUntil = Time.unscaledTime + 3.5f;
        }

        public static void Hide()
        {
            hide();
        }

        private static void hide()
        {
            if (_root != null) _root.SetActive(false);
            _resultUntil = 0f;
            _lastPrimary = null;
            if (_result != null) _result.text = "";
        }

        // ------------------------------------------------------------ build

        private static void Ensure()
        {
            if (_root != null) return;

            _root = new GameObject("FarmAreaToolsHud");
            UnityEngine.Object.DontDestroyOnLoad(_root);
            var canvas = _root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;
            _root.AddComponent<CanvasScaler>();

            var panel = new GameObject("Panel");
            panel.transform.SetParent(_root.transform, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(14f, -14f);
            rt.sizeDelta = new Vector2(620f, 54f);
            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.09f, 0.82f);

            _primary = MakeText(panel.transform, "Primary", new Vector2(10f, -5f),
                new Vector2(600f, 22f), 14, new Color(0.95f, 0.97f, 1f));
            _result = MakeText(panel.transform, "Result", new Vector2(10f, -27f),
                new Vector2(600f, 22f), 13, new Color(0.55f, 1f, 0.7f));

            _root.SetActive(false);
            EnsureFont();
        }

        private static Text MakeText(Transform parent, string name, Vector2 pos, Vector2 size,
            int fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = TextAnchor.MiddleLeft;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        // ------------------------------------------------------------ font

        private static void EnsureFont()
        {
            if (_root == null || !_root.activeInHierarchy) return;
            if (_fontApplied && _font != null) return;
            _fontRetry -= Time.unscaledDeltaTime;
            if (_fontRetry > 0f) return;
            _fontRetry = 1f;

            if (_font == null) _font = GetFont();
            if (_font == null) return;
            try
            {
                if (_primary != null) _primary.font = _font;
                if (_result != null) _result.font = _font;
                _fontApplied = true;
            }
            catch { }
        }

        private static Font GetFont()
        {
            if (_font != null) return _font;
            try
            {
                foreach (var o in UnityEngine.Object.FindObjectsOfTypeAll(Il2CppType.Of<Text>()))
                {
                    var t = o as Text;
                    if (t == null || t.font == null) continue;
                    if (!string.IsNullOrEmpty(t.text) && HasCJK(t.text))
                        return t.font;
                }
            }
            catch { }

            try
            {
                foreach (var o in UnityEngine.Object.FindObjectsOfTypeAll(Il2CppType.Of<Font>()))
                {
                    var f = o as Font;
                    if (f == null) continue;
                    try
                    {
                        if (f.HasCharacter('农') && f.HasCharacter('范'))
                            return f;
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                foreach (var n in new[] { "LegacyRuntime.ttf", "Arial.ttf" })
                {
                    var f = Resources.GetBuiltinResource<Font>(n);
                    if (f != null) return f;
                }
            }
            catch { }
            return null;
        }

        private static bool HasCJK(string s)
        {
            foreach (var ch in s)
                if (ch >= 0x4E00 && ch <= 0x9FFF) return true;
            return false;
        }
    }
}
