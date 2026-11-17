using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>当前鼠标范围（1×1–5×5）与区域内的种植盆/可执行目标。</summary>
    public sealed class FarmArea
    {
        public FarmHeldKind Kind;
        public int Side;
        public float TileSize;
        public Vector2 Center;
        public Vector2 Min;
        public Vector2 Max;
        public readonly List<TerrainObject_PlantingPot> Pots = new List<TerrainObject_PlantingPot>();
        public int TargetCount;
        /// <summary>农具动作中可拔除的秸秆数量（TargetCount 的子集）。</summary>
        public int UprootCount;
        public bool HasMaterial;
        public string MissingReason = "";
        public string HeldLabel = "";
    }

    public static class FarmTargeting
    {
        /// <summary>鼠标世界坐标（2D 平面 z=0；失败返回 false）。</summary>
        public static bool TryGetMouseWorld(out Vector3 world)
        {
            world = Vector3.zero;
            try
            {
                var cam = Camera.main;
                if (cam == null)
                {
                    var cams = Camera.allCameras;
                    if (cams != null && cams.Length > 0) cam = cams[0];
                }
                if (cam == null) return false;

                var mp = Input.mousePosition;
                // 2D 俯视：向 z=0 平面投射
                var ray = cam.ScreenPointToRay(new Vector3(mp.x, mp.y, 0f));
                var plane = new Plane(Vector3.forward, Vector3.zero);
                if (plane.Raycast(ray, out float enter))
                {
                    world = ray.GetPoint(enter);
                    return true;
                }

                float z = -cam.transform.position.z;
                if (Mathf.Abs(z) < 0.01f) z = 10f;
                world = cam.ScreenToWorldPoint(new Vector3(mp.x, mp.y, z));
                return true;
            }
            catch (Exception ex)
            {
                FarmApi.LogOnce("MouseWorld", "鼠标世界坐标失败: " + ex.Message);
                return false;
            }
        }

        public static bool TryBuildArea(List<TerrainObject_PlantingPot> pots, out FarmArea area)
        {
            area = null;
            var kind = FarmApi.GetHeldKind();
            if (kind == FarmHeldKind.None) return false;
            if (!FarmApi.PlayerInWorld()) return false;

            var pc = FarmApi.Player;
            if (pc == null) return false;
            Vector3 playerPos;
            try { playerPos = pc.transform.position; }
            catch { return false; }

            if (!TryGetMouseWorld(out var mouse)) return false;

            float tile = FarmApi.GetTileSize(pots);
            if (tile <= 0.05f) tile = 1f;

            // 鼠标靠近种植盆时以该盆为中心（保证方块与盆对齐），否则吸附到格心。
            Vector2 center;
            var nearest = FindNearestPot(pots, mouse, playerPos, tile * 1.6f);
            if (nearest != null)
                center = new Vector2(FarmApi.GetPotPosition(nearest).x, FarmApi.GetPotPosition(nearest).y);
            else
                center = new Vector2(
                    (Mathf.Floor(mouse.x / tile) + 0.5f) * tile,
                    (Mathf.Floor(mouse.y / tile) + 0.5f) * tile);

            int side = Mathf.Clamp(FarmBootstrap.AreaSize, 1, 5);
            float half = side * tile * 0.5f;
            var a = new FarmArea
            {
                Kind = kind,
                Side = side,
                TileSize = tile,
                Center = center,
                Min = center - new Vector2(half, half),
                Max = center + new Vector2(half, half)
            };

            var held = FarmApi.ActiveHeldItem;
            a.HeldLabel = FarmApi.SafeItemName(held);
            if (kind == FarmHeldKind.Water && held != null)
                a.HeldLabel += "（剩余 " + Mathf.RoundToInt(FarmApi.GetWaterVolume(held)) + "ml）";

            if (pots != null)
            {
                foreach (var pot in pots)
                {
                    if (pot == null) continue;
                    if (!FarmApi.IsPotAtPlayerLevel(pot, playerPos)) continue;
                    var p = FarmApi.GetPotPosition(pot);
                    if (p.x < a.Min.x - 0.01f || p.x > a.Max.x + 0.01f) continue;
                    if (p.y < a.Min.y - 0.01f || p.y > a.Max.y + 0.01f) continue;
                    a.Pots.Add(pot);
                }
            }

            a.TargetCount = CountTargets(a);
            if (kind == FarmHeldKind.Hoe) a.UprootCount = CountUprootTargets(a);
            FarmMaterials.CheckMaterial(a.Kind, out bool has, out string why);
            a.HasMaterial = has;
            a.MissingReason = why;
            area = a;
            return true;
        }

        private static TerrainObject_PlantingPot FindNearestPot(
            List<TerrainObject_PlantingPot> pots, Vector3 mouse, Vector3 playerPos, float maxDist)
        {
            if (pots == null) return null;
            TerrainObject_PlantingPot best = null;
            float bestDist = maxDist;
            foreach (var pot in pots)
            {
                if (pot == null) continue;
                if (!FarmApi.IsPotAtPlayerLevel(pot, playerPos)) continue;
                var p = FarmApi.GetPotPosition(pot);
                float d = Vector2.Distance(new Vector2(p.x, p.y), new Vector2(mouse.x, mouse.y));
                if (d < bestDist) { bestDist = d; best = pot; }
            }
            return best;
        }

        public static int CountTargets(FarmArea area)
        {
            if (area == null) return 0;
            int n = 0;
            foreach (var pot in area.Pots)
                if (IsTargetPot(pot, area.Kind)) n++;
            return n;
        }

        private static int CountUprootTargets(FarmArea area)
        {
            if (area == null) return 0;
            int n = 0;
            foreach (var pot in area.Pots)
                if (IsUprootTarget(pot)) n++;
            return n;
        }

        /// <summary>秸秆（收获后留下的枯萎残株）——只有这种状态允许拔除。</summary>
        public static bool IsUprootTarget(TerrainObject_PlantingPot pot)
        {
            var info = FarmApi.GetHoverInfo(pot);
            if (info == null) return false;
            try { return info.state == TerrainObject_PlantingPot.PotHoverState.Stubble; }
            catch { return false; }
        }

        public static bool IsTargetPot(TerrainObject_PlantingPot pot, FarmHeldKind kind)
        {
            var info = FarmApi.GetHoverInfo(pot);
            if (info == null) return false;
            try
            {
                var state = info.state;
                bool growing = state == TerrainObject_PlantingPot.PotHoverState.Growing
                               || state == TerrainObject_PlantingPot.PotHoverState.Mature;
                switch (kind)
                {
                    case FarmHeldKind.Hoe:
                        // 成熟可收获；秸秆（枯萎残株）可拔除。Growing 未成熟，绝不算目标。
                        return state == TerrainObject_PlantingPot.PotHoverState.Mature
                               || state == TerrainObject_PlantingPot.PotHoverState.Stubble;
                    case FarmHeldKind.Seed:
                        return state == TerrainObject_PlantingPot.PotHoverState.Empty;
                    case FarmHeldKind.Water:
                        return growing && !info.watered;
                    case FarmHeldKind.Fertilizer:
                        return growing && !info.fertilized;
                }
            }
            catch { }
            return false;
        }
    }
}
