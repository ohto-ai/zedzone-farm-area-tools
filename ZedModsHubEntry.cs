namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// ZedMods Hub 快捷操作行：循环范围 1×1 → … → 5×5 → 1×1。
    /// </summary>
    public static class ZedModsHubEntry
    {
        public static string Name => "农具范围操作";

        public static string Status =>
            "范围 " + FarmBootstrap.AreaSize + "×" + FarmBootstrap.AreaSize;

        public static void Toggle()
        {
            try
            {
                int n = FarmBootstrap.AreaSize % 5 + 1;
                FarmBootstrap.AreaSize = n;
                FarmHud.ShowResult("范围 " + n + "×" + n + "（ZedMods Hub）");
                Plugin.Log?.LogInfo("ZedMods Hub: 范围 " + n + "×" + n);
            }
            catch (System.Exception ex)
            {
                Plugin.Log?.LogWarning("ZedMods Hub 农具: " + ex.Message);
            }
        }

        // 没有独立面板；打开 Hub 时不要做任何事。
        public static void Close() { }
    }
}
