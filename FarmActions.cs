using System;
using System.Text;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    public sealed class FarmActionResult
    {
        public string Kind = "";
        public int Success;
        /// <summary>农具动作中拔除的秸秆（枯萎残株）数量。</summary>
        public int Uprooted;
        public int Skipped;
        public int Failed;
        public int PulledSeeds;
        public int PulledFertilizer;
        public int PulledWater;
        public string MissingReason = "";
        public string Message = "";

        public bool AnyAttempt => Success + Uprooted + Skipped + Failed > 0;
    }

    /// <summary>
    /// 四种范围动作。所有动作都直接调用游戏自己的原版方法，保留消耗/动画/技能。
    /// </summary>
    public static class FarmActions
    {
        public static FarmActionResult Execute(FarmArea area)
        {
            if (area == null) return new FarmActionResult { Message = "没有范围目标" };
            switch (area.Kind)
            {
                case FarmHeldKind.Hoe: return Harvest(area);
                case FarmHeldKind.Seed: return Sow(area);
                case FarmHeldKind.Water: return Water(area);
                case FarmHeldKind.Fertilizer: return Fertilize(area);
                default: return new FarmActionResult { Message = "手持物不参与农耕" };
            }
        }

        // ------------------------------------------------------------ 收获 / 拔除秸秆（锄头）

        public static FarmActionResult Harvest(FarmArea area)
        {
            var r = new FarmActionResult { Kind = "收获" };
            foreach (var pot in area.Pots)
            {
                var info = FarmApi.GetHoverInfo(pot);
                if (info == null) continue;
                bool mature;
                bool stubble;
                try
                {
                    var st = info.state;
                    mature = st == TerrainObject_PlantingPot.PotHoverState.Mature;
                    stubble = st == TerrainObject_PlantingPot.PotHoverState.Stubble;
                }
                catch { continue; }

                // 枯萎秸秆：只拔除 Stubble。Growing（未成熟）与 Mature（待收获）都不会走到这里。
                if (stubble)
                {
                    try
                    {
                        pot.UprootStubble(null);
                        var after = FarmApi.GetHoverInfo(pot);
                        bool changed = after == null
                                       || after.state != TerrainObject_PlantingPot.PotHoverState.Stubble;
                        if (changed) r.Uprooted++; else r.Skipped++;
                    }
                    catch (Exception ex)
                    {
                        r.Failed++;
                        FarmApi.LogOnce("Uproot", "范围拔除秸秆失败: " + ex.Message);
                    }
                    continue;
                }
                if (!mature) continue;

                int beforeCount = 0;
                try { beforeCount = info.harvestDone; } catch { }
                try
                {
                    pot.Harvest(null);
                    var after = FarmApi.GetHoverInfo(pot);
                    bool changed = after == null
                                   || after.state != TerrainObject_PlantingPot.PotHoverState.Mature
                                   || after.harvestDone != beforeCount;
                    if (changed) r.Success++; else r.Skipped++;
                }
                catch (Exception ex)
                {
                    r.Failed++;
                    FarmApi.LogOnce("Harvest", "范围收获失败: " + ex.Message);
                }
            }
            if (!r.AnyAttempt) r.MissingReason = "范围内没有成熟作物或待拔除秸秆";
            r.Message = BuildMessage(r);
            return r;
        }

        // ------------------------------------------------------------ 播种（手上种子）

        public static FarmActionResult Sow(FarmArea area)
        {
            var r = new FarmActionResult { Kind = "播种" };
            int seedId = FarmApi.GetHeldSeedId();
            if (seedId == 0)
            {
                r.MissingReason = "手持物品不是可播种种子";
                r.Message = BuildMessage(r);
                return r;
            }

            foreach (var pot in area.Pots)
            {
                var info = FarmApi.GetHoverInfo(pot);
                if (info == null) continue;
                try
                {
                    if (info.state != TerrainObject_PlantingPot.PotHoverState.Empty) continue;
                }
                catch { continue; }

                if (FarmMaterials.CountInPlayer(seedId) < 1f)
                {
                    if (!FarmMaterials.EnsureItem(seedId, 1f, out int pulled))
                    {
                        r.MissingReason = "附近没有这种种子";
                        break;
                    }
                    r.PulledSeeds += pulled;
                }
                if (FarmMaterials.CountInPlayer(seedId) < 1f)
                {
                    r.MissingReason = "附近没有这种种子";
                    break;
                }

                float before = FarmMaterials.CountInPlayer(seedId);
                try
                {
                    pot.PlantSeedById(seedId);
                }
                catch (Exception ex)
                {
                    r.Failed++;
                    FarmApi.LogOnce("Sow", "范围播种失败: " + ex.Message);
                    continue;
                }
                float after = FarmMaterials.CountInPlayer(seedId);
                if (after < before - 0.01f) r.Success++; else r.Skipped++;
            }

            if (!r.AnyAttempt) r.MissingReason = "范围内没有空盆";
            r.Message = BuildMessage(r);
            return r;
        }

        // ------------------------------------------------------------ 浇水（含水容器）

        public static FarmActionResult Water(FarmArea area)
        {
            var r = new FarmActionResult { Kind = "浇水" };
            var container = FarmApi.HeldItem;
            if (!FarmApi.IsWaterContainer(container))
                container = FarmMaterials.FindWaterContainerInPlayer();

            bool missing = false;
            foreach (var pot in area.Pots)
            {
                var info = FarmApi.GetHoverInfo(pot);
                if (info == null) continue;
                bool growing;
                bool watered;
                try
                {
                    var st = info.state;
                    growing = st == TerrainObject_PlantingPot.PotHoverState.Growing
                              || st == TerrainObject_PlantingPot.PotHoverState.Mature;
                    watered = info.watered;
                }
                catch { continue; }
                if (!growing || watered) continue;

                float cost = 1f;
                try { cost = Mathf.Max(1f, pot.CurrentWaterCostMl()); } catch { }

                int guard = 0;
                while (container == null
                       || !FarmApi.IsWaterContainer(container)
                       || FarmApi.GetWaterVolume(container) < cost)
                {
                    container = FarmMaterials.FindWaterContainerInPlayer();
                    if (container != null && FarmApi.IsWaterContainer(container)
                        && FarmApi.GetWaterVolume(container) >= cost)
                        break;

                    var nearby = FarmMaterials.FindWaterContainerNearby(out bool pulled);
                    if (nearby == null) { missing = true; break; }
                    container = nearby;
                    if (pulled) r.PulledWater++;
                    if (++guard > 8) { missing = true; break; }
                }
                if (missing) break;

                try
                {
                    if (pot.WaterFromContainer(container)) r.Success++;
                    else r.Skipped++;
                }
                catch (Exception ex)
                {
                    r.Failed++;
                    FarmApi.LogOnce("Water", "范围浇水失败: " + ex.Message);
                }
            }

            if (!r.AnyAttempt) r.MissingReason = "范围内没有需要浇水的作物";
            if (missing) r.MissingReason = "附近没有含水的容器";
            r.Message = BuildMessage(r);
            return r;
        }

        // ------------------------------------------------------------ 施肥（堆肥/肥料）

        public static FarmActionResult Fertilize(FarmArea area)
        {
            var r = new FarmActionResult { Kind = "施肥" };
            int fertId = FarmApi.GetHeldFertilizerId();
            var data = FarmApi.GetFertilizerData(fertId);
            if (data == null)
            {
                r.MissingReason = "手持物品不是肥料";
                r.Message = BuildMessage(r);
                return r;
            }
            int need = Mathf.Max(1, data.consumeNumber);

            foreach (var pot in area.Pots)
            {
                var info = FarmApi.GetHoverInfo(pot);
                if (info == null) continue;
                bool growing;
                bool fertilized;
                try
                {
                    var st = info.state;
                    growing = st == TerrainObject_PlantingPot.PotHoverState.Growing
                              || st == TerrainObject_PlantingPot.PotHoverState.Mature;
                    fertilized = info.fertilized;
                }
                catch { continue; }
                if (!growing || fertilized) continue;

                if (FarmMaterials.CountInPlayer(fertId) < need)
                {
                    if (!FarmMaterials.EnsureItem(fertId, need, out int pulled))
                    {
                        r.MissingReason = "附近没有足够肥料";
                        break;
                    }
                    r.PulledFertilizer += pulled;
                }
                if (FarmMaterials.CountInPlayer(fertId) < need)
                {
                    r.MissingReason = "附近没有足够肥料";
                    break;
                }

                var item = FarmMaterials.FindPlayerItem(fertId) ?? FarmApi.HeldItem;
                if (item == null)
                {
                    r.MissingReason = "找不到肥料物品";
                    break;
                }

                var tool = new ToolData();
                tool.itemData = item;
                tool.character = FarmApi.Player;
                float before = FarmMaterials.CountInPlayer(fertId);
                try
                {
                    pot.OnSelectFertilizer(tool);
                }
                catch (Exception ex)
                {
                    r.Failed++;
                    FarmApi.LogOnce("Fertilize", "范围施肥失败: " + ex.Message);
                    continue;
                }
                float after = FarmMaterials.CountInPlayer(fertId);
                if (after <= before - need + 0.01f) r.Success++; else r.Skipped++;
            }

            if (!r.AnyAttempt) r.MissingReason = "范围内没有可施肥的作物";
            r.Message = BuildMessage(r);
            return r;
        }

        // ------------------------------------------------------------ 结果文案

        private static string BuildMessage(FarmActionResult r)
        {
            var sb = new StringBuilder();
            if (r.Kind == "收获")
            {
                bool wroteHarvest = r.Success > 0 || r.Uprooted == 0;
                if (wroteHarvest) sb.Append("收获 ").Append(r.Success).Append(" 株");
                if (r.Uprooted > 0)
                {
                    if (wroteHarvest) sb.Append("，");
                    sb.Append("拔除秸秆 ").Append(r.Uprooted).Append(" 处");
                }
            }
            else
            {
                sb.Append(r.Kind).Append(' ').Append(r.Success).Append(" 盆");
            }

            if (r.Skipped > 0) sb.Append("，跳过 ").Append(r.Skipped);
            if (r.Failed > 0) sb.Append("，失败 ").Append(r.Failed);
            if (r.PulledSeeds > 0) sb.Append("（附近容器补种子 ").Append(r.PulledSeeds).Append("）");
            if (r.PulledFertilizer > 0) sb.Append("（附近容器补肥料 ").Append(r.PulledFertilizer).Append("）");
            if (r.PulledWater > 0) sb.Append("（附近容器补水容器 ").Append(r.PulledWater).Append("）");
            if (!string.IsNullOrEmpty(r.MissingReason)) sb.Append("；").Append(r.MissingReason);
            return sb.ToString();
        }
    }
}
