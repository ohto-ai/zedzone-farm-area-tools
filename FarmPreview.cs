using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 鼠标范围方块 + 区域内种植盆描边。
    /// 方块使用运行时生成的 1×1 白色 Sprite，世界空间高排序层。
    /// </summary>
    public static class FarmPreview
    {
        private static GameObject _root;
        private static SpriteRenderer _sr;
        private static Sprite _sprite;
        private static Texture2D _tex;

        private static readonly List<TerrainObject_PlantingPot> _outlined = new List<TerrainObject_PlantingPot>();
        private static readonly HashSet<IntPtr> _outlinedPtrs = new HashSet<IntPtr>();
        private static readonly Dictionary<IntPtr, List<Color>> _origColors = new Dictionary<IntPtr, List<Color>>();

        private static readonly Color Green = new Color(0.3f, 1f, 0.45f, 0.22f);
        private static readonly Color Yellow = new Color(1f, 0.85f, 0.25f, 0.20f);
        private static readonly Color Red = new Color(1f, 0.30f, 0.25f, 0.22f);
        private static readonly Color Gray = new Color(0.6f, 0.65f, 0.7f, 0.16f);
        private static readonly Color TintTarget = new Color(0.3f, 1f, 0.45f);
        private static readonly Color TintUproot = new Color(1f, 0.62f, 0.22f);
        private static readonly Color TintOther = new Color(0.35f, 0.75f, 1f);

        public static void Update(FarmArea area)
        {
            if (area == null || area.Kind == FarmHeldKind.None)
            {
                Hide();
                return;
            }

            Ensure();
            if (_root == null || _sr == null) return;

            _root.SetActive(true);
            _root.transform.position = new Vector3(area.Center.x, area.Center.y, 0f);
            float size = Mathf.Max(0.1f, area.Side * area.TileSize);
            _root.transform.localScale = new Vector3(size, size, 1f);

            Color c;
            if (area.Pots.Count == 0) c = Gray;
            else if (area.TargetCount == 0) c = Yellow;
            else if (!area.HasMaterial) c = Red;
            else c = Green;
            _sr.color = c;

            if (Plugin.ShowOutlines.Value) RefreshOutlines(area);
            else HideOutlines();
        }

        public static void Hide()
        {
            if (_root != null) _root.SetActive(false);
            HideOutlines();
        }

        // ------------------------------------------------------------ setup

        private static void Ensure()
        {
            if (_root != null && _sr != null && _sprite != null) return;

            if (_tex == null)
            {
                _tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                _tex.SetPixel(0, 0, Color.white);
                _tex.Apply();
            }
            if (_sprite == null)
                _sprite = Sprite.Create(_tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);

            if (_root == null)
            {
                _root = new GameObject("FarmAreaToolsPreview");
                UnityEngine.Object.DontDestroyOnLoad(_root);
                _sr = _root.AddComponent<SpriteRenderer>();
                _sr.sprite = _sprite;
                _sr.sortingOrder = 32000;
                _root.SetActive(false);
            }
        }

        // ------------------------------------------------------------ outlines

        private static void RefreshOutlines(FarmArea area)
        {
            var want = new HashSet<IntPtr>();
            foreach (var pot in area.Pots)
            {
                if (pot == null) continue;
                want.Add(pot.Pointer);
            }

            for (int i = _outlined.Count - 1; i >= 0; i--)
            {
                var p = _outlined[i];
                if (p == null || !want.Contains(p.Pointer))
                {
                    RestoreTint(p);
                    try { p?.HideOutline(); } catch { }
                    if (p != null) _outlinedPtrs.Remove(p.Pointer);
                    _outlined.RemoveAt(i);
                }
            }

            foreach (var pot in area.Pots)
            {
                if (pot == null) continue;
                if (!_outlinedPtrs.Contains(pot.Pointer))
                {
                    try
                    {
                        pot.ShowOutline();
                        _outlined.Add(pot);
                        _outlinedPtrs.Add(pot.Pointer);
                    }
                    catch { continue; }
                }
                bool target = FarmTargeting.IsTargetPot(pot, area.Kind);
                Color tint = target ? TintTarget : TintOther;
                if (target && area.Kind == FarmHeldKind.Hoe && FarmTargeting.IsUprootTarget(pot))
                    tint = TintUproot;   // 秸秆：会拔除，不会收获
                Tint(pot, tint);
            }
        }

        private static void HideOutlines()
        {
            foreach (var p in _outlined)
            {
                RestoreTint(p);
                try { p?.HideOutline(); } catch { }
            }
            _outlined.Clear();
            _outlinedPtrs.Clear();
        }

        private static void Tint(TerrainObject_PlantingPot pot, Color c)
        {
            if (pot == null) return;
            try
            {
                var go = pot.outlineGO;
                if (go == null) return;
                var srs = go.GetComponentsInChildren<SpriteRenderer>();
                if (srs == null || srs.Length == 0) return;
                if (!_origColors.ContainsKey(pot.Pointer))
                {
                    var orig = new List<Color>();
                    for (int i = 0; i < srs.Length; i++)
                        orig.Add(srs[i] != null ? srs[i].color : Color.white);
                    _origColors[pot.Pointer] = orig;
                }
                for (int i = 0; i < srs.Length; i++)
                    if (srs[i] != null) srs[i].color = c;
            }
            catch { }
        }

        private static void RestoreTint(TerrainObject_PlantingPot pot)
        {
            if (pot == null) return;
            try
            {
                if (!_origColors.TryGetValue(pot.Pointer, out var orig)) return;
                var go = pot.outlineGO;
                if (go != null)
                {
                    var srs = go.GetComponentsInChildren<SpriteRenderer>();
                    for (int i = 0; i < srs.Length && i < orig.Count; i++)
                        if (srs[i] != null) srs[i].color = orig[i];
                }
                _origColors.Remove(pot.Pointer);
            }
            catch { }
        }
    }
}
