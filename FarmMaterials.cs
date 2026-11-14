using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 材料规则：优先玩家背包/手持；不足时从附近容器搬入（可配置）。
    /// 复用 NearbyLootSearch 的 NearbyStorageLocator + AddItemToPlayer/RemoveItem 模式。
    /// </summary>
    public static class FarmMaterials
    {
        public static float CountInPlayer(int itemId)
        {
            try
            {
                var pc = FarmApi.Player;
                return pc != null ? pc.GetTotalItemNumberByID(itemId) : 0f;
            }
            catch { return 0f; }
        }

        public static ItemData FindPlayerItem(int itemId)
        {
            try
            {
                var pc = FarmApi.Player;
                if (pc == null) return null;
                var held = pc.holdingItemData;
                if (held != null && held.itemId == itemId) return held;

                var cd = pc.characterData;
                var inv = cd != null ? cd.inventoryData : null;
                var list = inv != null ? inv.itemList : null;
                if (list == null) return null;
                foreach (var it in list)
                    if (it != null && it.itemId == itemId) return it;
            }
            catch { }
            return null;
        }

        /// <summary>HUD 预览用：是否“看起来”有材料（开启自动补料时乐观显示）。</summary>
        public static void CheckMaterial(FarmHeldKind kind, out bool has, out string why)
        {
            has = true;
            why = "";
            bool autoPull = Plugin.AutoPullFromContainers.Value;
            switch (kind)
            {
                case FarmHeldKind.Hoe:
                    return;
                case FarmHeldKind.Seed:
                {
                    int seedId = FarmApi.GetHeldSeedId();
                    if (seedId == 0) { has = false; why = "手持物品不是种子"; return; }
                    if (CountInPlayer(seedId) >= 1f) return;
                    if (autoPull) { why = "背包无种子，将尝试附近容器"; return; }
                    has = false; why = "背包中没有这种种子";
                    return;
                }
                case FarmHeldKind.Fertilizer:
                {
                    int id = FarmApi.GetHeldFertilizerId();
                    var data = FarmApi.GetFertilizerData(id);
                    int need = data != null ? Mathf.Max(1, data.consumeNumber) : 1;
                    if (CountInPlayer(id) >= need) return;
                    if (autoPull) { why = "背包肥料不足，将尝试附近容器"; return; }
                    has = false; why = "背包中没有足够肥料";
                    return;
                }
                case FarmHeldKind.Water:
                {
                    var held = FarmApi.HeldItem;
                    if (FarmApi.IsWaterContainer(held)) return;
                    if (autoPull) { why = "手持容器无水，将尝试附近容器"; return; }
                    has = false; why = "手持容器没有水";
                    return;
                }
            }
        }

        /// <summary>确保玩家持有足够 itemId；不足时自动从附近容器补。返回是否满足。</summary>
        public static bool EnsureItem(int itemId, float need, out int pulled)
        {
            pulled = 0;
            if (CountInPlayer(itemId) >= need) return true;
            if (!Plugin.AutoPullFromContainers.Value) return false;

            var invs = GetNearbyInventories(Plugin.ContainerRadius.Value);
            if (invs.Count == 0) return false;

            bool bagFull = false;
            foreach (var inv in invs)
            {
                if (bagFull) break;
                if (inv == null) continue;
                List<ItemData> snapshot;
                try
                {
                    snapshot = new List<ItemData>();
                    var list = inv.itemList;
                    if (list == null) continue;
                    foreach (var it in list)
                        if (it != null && it.itemId == itemId) snapshot.Add(it);
                }
                catch { continue; }

                foreach (var item in snapshot)
                {
                    if (CountInPlayer(itemId) >= need) break;
                    try
                    {
                        int n = Mathf.Max(1, Mathf.RoundToInt(item.itemNumberFloat));
                        var gc = GameController.instance;
                        if (gc == null || !gc.AddItemToPlayer(item, false))
                        {
                            bagFull = true;
                            break;
                        }
                        try { inv.RemoveItem(item, true); } catch { }
                        pulled += n;
                    }
                    catch (Exception ex)
                    {
                        FarmApi.LogOnce("PullItem", "附近容器取物失败: " + ex.Message);
                        bagFull = true;
                        break;
                    }
                }
            }
            return CountInPlayer(itemId) >= need;
        }

        /// <summary>玩家背包/手持中第一个含水容器。</summary>
        public static ItemData FindWaterContainerInPlayer()
        {
            try
            {
                var pc = FarmApi.Player;
                if (pc == null) return null;
                var held = pc.holdingItemData;
                if (FarmApi.IsWaterContainer(held)) return held;

                var cd = pc.characterData;
                var inv = cd != null ? cd.inventoryData : null;
                var list = inv != null ? inv.itemList : null;
                if (list != null)
                {
                    foreach (var it in list)
                        if (FarmApi.IsWaterContainer(it)) return it;
                }
            }
            catch { }
            return null;
        }

        /// <summary>从附近容器找含水容器；优先搬入背包，背包满则直接返回该物品使用。</summary>
        public static ItemData FindWaterContainerNearby(out bool pulled)
        {
            pulled = false;
            if (!Plugin.AutoPullFromContainers.Value) return null;

            var invs = GetNearbyInventories(Plugin.ContainerRadius.Value);
            foreach (var inv in invs)
            {
                if (inv == null) continue;
                List<ItemData> snapshot;
                try
                {
                    snapshot = new List<ItemData>();
                    var list = inv.itemList;
                    if (list == null) continue;
                    foreach (var it in list)
                        if (FarmApi.IsWaterContainer(it)) snapshot.Add(it);
                }
                catch { continue; }

                foreach (var item in snapshot)
                {
                    try
                    {
                        var gc = GameController.instance;
                        if (gc != null && gc.AddItemToPlayer(item, false))
                        {
                            try { inv.RemoveItem(item, true); } catch { }
                            pulled = true;
                            return item;
                        }
                    }
                    catch { }
                    // 背包放不下时仍可直接使用容器里的水（WaterFromContainer 只改 ItemData）。
                    return item;
                }
            }
            return null;
        }

        /// <summary>
        /// 玩家周围容器列表（不含玩家自己的背包）。
        /// 与 NearbyLootSearch 使用同一套 NearbyStorageLocator 扫描。
        /// </summary>
        public static List<InventoryData> GetNearbyInventories(float radius)
        {
            var result = new List<InventoryData>();
            try
            {
                var gc = GameController.instance;
                if (gc == null) return result;
                var p3 = gc.playerWorldPosition;
                var p2 = new Vector2(p3.x, p3.y);

                IntPtr playerInvPtr = IntPtr.Zero;
                try
                {
                    var pc = gc.playerCharacter;
                    var cd = pc != null ? pc.characterData : null;
                    var pinv = cd != null ? cd.inventoryData : null;
                    if (pinv != null) playerInvPtr = pinv.Pointer;
                }
                catch { }

                var list = new Il2CppSystem.Collections.Generic.List<TerrainObject>();
                NearbyStorageLocator.Collect(p2, 0, radius, list, null, false, 0);
                if (list == null) return result;

                foreach (var to in list)
                {
                    try
                    {
                        if (to == null) continue;
                        InventoryData inv;
                        if (!NearbyStorageLocator.TryGetInventoryNoRoll(to, out inv) || inv == null)
                            continue;
                        if (playerInvPtr != IntPtr.Zero && inv.Pointer == playerInvPtr)
                            continue;
                        result.Add(inv);
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                FarmApi.LogOnce("NearbyContainers", "附近容器扫描失败: " + ex.Message);
            }
            return result;
        }
    }
}
