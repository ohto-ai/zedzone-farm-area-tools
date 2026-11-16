using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>手持物品类别（决定范围动作）。</summary>
    public enum FarmHeldKind
    {
        None = 0,
        Hoe = 1,
        Seed = 2,
        Water = 3,
        Fertilizer = 4
    }

    /// <summary>
    /// Phase 0 确认过的游戏 API 包装：
    /// - 手持物：HumanCharacterController.holdingItemData
    /// - 种植盆：TerrainObject_PlantingPot（GetHoverInfo / TryPlantHeldSeed / PlantSeedById /
    ///   WaterFromContainer / OnSelectFertilizer / Harvest）
    /// - 种子判定：CropManager.IsCropSeed
    /// - 肥料判定：FertilizerManager.GetFertilizerData
    /// - 含水容器：ItemData.properties[0] = 1200/1201（脏水/净水），properties[1] = 剩余毫升
    /// </summary>
    public static class FarmApi
    {
        public const float LiquidTypeContaminated = 1200f;
        public const float LiquidTypeClean = 1201f;

        private static readonly HashSet<string> _loggedOnce = new HashSet<string>();

        public static void LogOnce(string key, string msg)
        {
            if (_loggedOnce.Contains(key)) return;
            _loggedOnce.Add(key);
            Plugin.Log?.LogWarning(msg);
        }

        // ------------------------------------------------------------ 玩家 / 世界

        public static HumanCharacterController Player
        {
            get
            {
                try
                {
                    var gc = GameController.instance;
                    return gc != null ? gc.playerCharacter : null;
                }
                catch { return null; }
            }
        }

        public static CharacterData CharacterData
        {
            get
            {
                try
                {
                    var pc = Player;
                    return pc != null ? pc.characterData : null;
                }
                catch { return null; }
            }
        }

        public static bool PlayerInWorld()
        {
            try
            {
                var gc = GameController.instance;
                return gc != null && gc.playerCharacter != null;
            }
            catch { return false; }
        }

        public static ItemData HeldItem
        {
            get
            {
                try
                {
                    var pc = Player;
                    return pc != null ? pc.holdingItemData : null;
                }
                catch { return null; }
            }
        }

        /// <summary>
        /// 武器槽（拔出的近战武器，铁质柴刀等）：游戏把武器与道具分两条路径，
        /// 拿武器时 holdingItemData 为 null，武器在 pc.meleeWeapon 上（interop 元数据确认）。
        /// 未拔出（收起/隐藏）时视为没有。
        /// </summary>
        public static ItemData WeaponHeldItem
        {
            get
            {
                try
                {
                    var pc = Player;
                    var mw = pc != null ? pc.meleeWeapon : null;
                    if (mw == null) return null;
                    try { if (!mw.gameObject.activeInHierarchy) return null; } catch { }
                    return mw.weaponData;
                }
                catch { return null; }
            }
        }

        /// <summary>当前农耕场景下的手持物：道具槽优先；道具槽为空时看武器槽（农具）。</summary>
        public static ItemData ActiveHeldItem
        {
            get
            {
                var prop = HeldItem;
                if (prop != null) return prop;
                var w = WeaponHeldItem;
                return w != null && IsHoe(w) ? w : null;
            }
        }

        public static string SafeItemName(ItemData item)
        {
            if (item == null) return "物品";
            try
            {
                var n = item.GetItemName();
                return string.IsNullOrWhiteSpace(n) ? "物品" : n;
            }
            catch { return "物品"; }
        }

        // ------------------------------------------------------------ 手持物分类

        /// <summary>农具 = 原版 铁质柴刀（可配）：HoeItemId > 0 时按精确 id，否则按名字关键字匹配。</summary>
        public static bool IsHoe(ItemData item)
        {
            if (item == null) return false;
            try
            {
                if (Plugin.HoeItemId.Value > 0 && item.itemId == Plugin.HoeItemId.Value) return true;
                var key = (Plugin.HoeItemName.Value ?? "").Trim();
                if (key.Length == 0) return false;
                var n = SafeItemName(item);
                return n.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch { return false; }
        }

        public static bool IsSeed(ItemData item)
        {
            if (item == null) return false;
            try
            {
                var cm = CropManager.instance;
                return cm != null && cm.IsCropSeed(item.itemId);
            }
            catch (Exception ex)
            {
                LogOnce("IsCropSeed", "CropManager.IsCropSeed 失败: " + ex.Message);
                return false;
            }
        }

        public static FertilizerData GetFertilizerData(int itemId)
        {
            try
            {
                var fm = FertilizerManager.instance;
                return fm != null ? fm.GetFertilizerData(itemId) : null;
            }
            catch (Exception ex)
            {
                LogOnce("GetFertilizerData", "FertilizerManager.GetFertilizerData 失败: " + ex.Message);
                return null;
            }
        }

        public static bool IsFertilizer(ItemData item)
        {
            return item != null && GetFertilizerData(item.itemId) != null;
        }

        /// <summary>含水容器：ItemData.properties[0] 是液体类型（1200 脏水 / 1201 净水），[1] 是剩余毫升。</summary>
        public static bool IsWaterContainer(ItemData item)
        {
            if (item == null) return false;
            try
            {
                var props = item.properties;
                if (props == null || props.Length < 2) return false;
                int type = Mathf.RoundToInt(props[0]);
                return (type == (int)LiquidTypeContaminated || type == (int)LiquidTypeClean)
                       && props[1] > 0.01f;
            }
            catch { return false; }
        }

        public static float GetWaterVolume(ItemData item)
        {
            if (item == null) return 0f;
            try
            {
                var props = item.properties;
                if (props == null || props.Length < 2) return 0f;
                int type = Mathf.RoundToInt(props[0]);
                if (type != (int)LiquidTypeContaminated && type != (int)LiquidTypeClean) return 0f;
                return Mathf.Max(0f, props[1]);
            }
            catch { return 0f; }
        }

        /// <summary>
        /// 手持物分类。道具槽（holdingItemData：种子/含水容器/肥料）优先——槽里有任何道具时
        /// 只按道具判断；道具槽为空才看武器槽（meleeWeapon：铁质柴刀等农具）。
        /// </summary>
        public static FarmHeldKind GetHeldKind()
        {
            var prop = HeldItem;
            if (prop != null)
            {
                if (IsHoe(prop)) return FarmHeldKind.Hoe;
                if (IsSeed(prop)) return FarmHeldKind.Seed;
                if (IsFertilizer(prop)) return FarmHeldKind.Fertilizer;
                if (IsWaterContainer(prop)) return FarmHeldKind.Water;
                return FarmHeldKind.None;
            }
            var w = WeaponHeldItem;
            if (w != null && IsHoe(w)) return FarmHeldKind.Hoe;
            return FarmHeldKind.None;
        }

        public static int GetHeldSeedId()
        {
            var item = HeldItem;
            return IsSeed(item) ? item.itemId : 0;
        }

        public static int GetHeldFertilizerId()
        {
            var item = HeldItem;
            return IsFertilizer(item) ? item.itemId : 0;
        }

        // ------------------------------------------------------------ 种植盆

        public static List<TerrainObject_PlantingPot> FindPots()
        {
            var result = new List<TerrainObject_PlantingPot>();
            try
            {
                System.Collections.Generic.IEnumerable<TerrainObject_PlantingPot> pots;
                try { pots = UnityEngine.Object.FindObjectsOfType<TerrainObject_PlantingPot>(true); }
                catch { pots = UnityEngine.Object.FindObjectsOfType<TerrainObject_PlantingPot>(); }

                if (pots == null) return result;
                foreach (var pot in pots)
                {
                    try
                    {
                        if (pot == null) continue;
                        if (!pot.gameObject.activeInHierarchy) continue;
                        result.Add(pot);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                LogOnce("FindPots", "查找种植盆失败: " + ex.Message);
            }
            return result;
        }

        /// <summary>种植盆占地尺寸（世界单位）；用于范围方块的格宽。</summary>
        public static float GetTileSize(List<TerrainObject_PlantingPot> pots)
        {
            if (pots != null)
            {
                foreach (var pot in pots)
                {
                    try
                    {
                        var size = TerrainObject_PlantingPot.GetPotFootprintSize(pot);
                        float t = Mathf.Max(size.x, size.y);
                        if (t > 0.05f) return t;
                    }
                    catch { }
                }
            }
            return 1f;
        }

        public static Vector3 GetPotPosition(TerrainObject_PlantingPot pot)
        {
            if (pot == null) return Vector3.zero;
            try
            {
                var c = TerrainObject_PlantingPot.GetPotFootprintCenter(pot);
                var p = pot.transform.position;
                return new Vector3(c.x, c.y, p.z);
            }
            catch
            {
                try { return pot.transform.position; }
                catch { return Vector3.zero; }
            }
        }

        /// <summary>返回 PotHoverInfo；失败返回 null。</summary>
        public static TerrainObject_PlantingPot.PotHoverInfo GetHoverInfo(TerrainObject_PlantingPot pot)
        {
            if (pot == null) return null;
            try { return pot.GetHoverInfo(); }
            catch (Exception ex)
            {
                LogOnce("GetHoverInfo", "GetHoverInfo 失败: " + ex.Message);
                return null;
            }
        }

        public static bool IsPotAtPlayerLevel(TerrainObject_PlantingPot pot, Vector3 playerPos)
        {
            try
            {
                var p = pot.transform.position;
                return Mathf.Abs(p.z - playerPos.z) <= 1.5f;
            }
            catch { return false; }
        }
    }
}
