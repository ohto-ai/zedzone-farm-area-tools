using System;
using HarmonyLib;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 拦截种植盆的原版 F 交互入口：
    /// - OpenSeedSelectPanel：空盆 → 范围播种
    /// - OpenCarePanel：生长中 → 范围浇水/施肥
    /// - Harvest：成熟 → 锄头范围收获
    /// 只有至少成功处理一个目标时才阻止原方法；否则交还原版行为。
    /// </summary>
    public static class FarmPatches
    {
        private static readonly Type ObjType = typeof(Il2CppSystem.Object);
        private static readonly Type[] ObjArgs = { ObjType };
        private static Harmony _harmony;
        private static float _lastPatchLog;

        public static void Install(Harmony harmony)
        {
            _harmony = harmony;
            Patch(harmony, "OpenSeedSelectPanel", nameof(SeedPanelPrefix));
            Patch(harmony, "OpenCarePanel", nameof(CarePanelPrefix));
            Patch(harmony, "Harvest", nameof(HarvestPrefix));
        }

        private static void Patch(Harmony harmony, string methodName, string prefixName)
        {
            try
            {
                var target = AccessTools.Method(typeof(TerrainObject_PlantingPot), methodName, ObjArgs);
                if (target == null)
                {
                    Plugin.Log?.LogWarning("FarmPatches: 找不到 TerrainObject_PlantingPot." + methodName);
                    return;
                }
                var prefix = AccessTools.Method(typeof(FarmPatches), prefixName);
                if (prefix == null)
                {
                    Plugin.Log?.LogWarning("FarmPatches: 找不到前缀 " + prefixName);
                    return;
                }
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                Plugin.Log?.LogInfo("FarmPatches: 已挂 " + methodName);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("FarmPatches: 挂载 " + methodName + " 失败 - " + ex);
            }
        }

        // ------------------------------------------------------------ prefixes

        public static bool SeedPanelPrefix(TerrainObject_PlantingPot __instance, Il2CppSystem.Object obj)
        {
            try
            {
                LogPrefix("OpenSeedSelectPanel");
                if (!ShouldHandle(FarmHeldKind.Seed, __instance, out var area)) return true;
                var r = FarmActions.Sow(area);
                if (r.Success > 0)
                {
                    FarmHud.ShowResult(r.Message);
                    return false;
                }
                if (!string.IsNullOrEmpty(r.MissingReason)) FarmHud.ShowResult(r.Message);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("SeedPanelPrefix: " + ex);
                return true;
            }
        }

        public static bool CarePanelPrefix(TerrainObject_PlantingPot __instance, Il2CppSystem.Object obj)
        {
            try
            {
                LogPrefix("OpenCarePanel");
                var kind = FarmApi.GetHeldKind();
                if (kind != FarmHeldKind.Water && kind != FarmHeldKind.Fertilizer) return true;
                if (!ShouldHandle(kind, __instance, out var area)) return true;

                var r = kind == FarmHeldKind.Water ? FarmActions.Water(area) : FarmActions.Fertilize(area);
                if (r.Success > 0)
                {
                    FarmHud.ShowResult(r.Message);
                    return false;
                }
                if (!string.IsNullOrEmpty(r.MissingReason)) FarmHud.ShowResult(r.Message);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("CarePanelPrefix: " + ex);
                return true;
            }
        }

        public static bool HarvestPrefix(TerrainObject_PlantingPot __instance, Il2CppSystem.Object obj)
        {
            try
            {
                LogPrefix("Harvest");
                if (FarmActions.BatchSuppressed) return true;
                if (FarmBootstrap.AreaSize <= 1) return true; // 1×1 交还原版收获
                if (FarmApi.GetHeldKind() != FarmHeldKind.Hoe) return true;
                if (!ShouldHandle(FarmHeldKind.Hoe, __instance, out var area)) return true;

                var r = FarmActions.Harvest(area);
                if (r.Success > 0)
                {
                    FarmHud.ShowResult(r.Message);
                    return false;
                }
                if (!string.IsNullOrEmpty(r.MissingReason)) FarmHud.ShowResult(r.Message);
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("HarvestPrefix: " + ex);
                return true;
            }
        }

        // ------------------------------------------------------------ helpers

        private static void LogPrefix(string name)
        {
            if (Time.unscaledTime - _lastPatchLog < 1f) return;
            _lastPatchLog = Time.unscaledTime;
            var kind = FarmApi.GetHeldKind();
            Plugin.Log?.LogInfo("FarmPatches: " + name + " 被调用，held=" + kind
                                + " name=" + FarmApi.SafeItemName(FarmApi.HeldItem)
                                + " area=" + FarmBootstrap.AreaSize);
        }

        private static bool ShouldHandle(FarmHeldKind expected, TerrainObject_PlantingPot clicked, out FarmArea area)
        {
            area = null;
            if (FarmActions.BatchSuppressed) return false;
            if (!FarmBootstrap.InWorld) return false;
            if (FarmApi.GetHeldKind() != expected) return false;

            // 只处理玩家自己触发的交互：被点的盆必须在玩家交互范围内。
            try
            {
                var pc = FarmApi.Player;
                if (pc == null || clicked == null) return false;
                if (!clicked.IsPlayerInInteractRange(pc.transform.position))
                {
                    FarmApi.LogOnce("NotInRange", "FarmPatches: 被点种植盆不在玩家交互范围内");
                    return false;
                }
            }
            catch { return false; }

            var pots = FarmApi.FindPots();
            if (pots.Count == 0) return false;
            if (!FarmTargeting.TryBuildArea(pots, out area)) return false;
            if (area.Pots.Count == 0) return false;
            return true;
        }
    }
}
