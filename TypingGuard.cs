using System;
using System.Reflection;
using UnityEngine;

namespace ZedZone.FarmAreaTools
{
    /// <summary>
    /// 跨 mod 打字静默守卫：NearbyLootSearch 的输入框聚焦时（公开标志 BlockGameInput=true），
    /// 会向输入框注入文字的按键（字母 / 数字 / 标点，如 +/-）不应再触发本 mod 的热键，
    /// 否则在搜索框里输入 "-" / "=" 会误改农具范围。小键盘 +/- 等非文字键不受影响。
    /// 反射读取，NLS 未安装时恒为 false，不产生依赖。
    /// </summary>
    internal static class TypingGuard
    {
        private static FieldInfo _flag;
        private static bool _searched;

        /// <summary>该热键当前是否应被静默（NLS 打字中且是会产生文字的键）。</summary>
        public static bool ShouldSuppress(KeyCode key)
        {
            if (key == KeyCode.None) return false;
            try
            {
                if (!IsNlsTyping()) return false;
                return IsTextKey(key);
            }
            catch { return false; }
        }

        private static bool IsNlsTyping()
        {
            if (!_searched)
            {
                _searched = true;   // 各 mod 在同一加载批次完成，Update 前必然已加载；找不到即视为未安装
                try
                {
                    foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        Type t;
                        try { t = asm.GetType("ZedZone.NearbyLootSearch.Plugin", false); } catch { t = null; }
                        if (t == null) continue;
                        _flag = t.GetField("BlockGameInput", BindingFlags.Public | BindingFlags.Static);
                        break;
                    }
                }
                catch { }
            }
            try { return _flag != null && (bool)_flag.GetValue(null); }
            catch { return false; }
        }

        /// <summary>该键是否会向输入框注入文字（与 NearbyLootSearch.IsTextKey 保持一致）。</summary>
        private static bool IsTextKey(KeyCode k)
        {
            if (k >= KeyCode.A && k <= KeyCode.Z) return true;
            if (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9) return true;
            if (k >= KeyCode.Keypad0 && k <= KeyCode.Keypad9) return true;
            switch (k)
            {
                case KeyCode.Space:
                case KeyCode.Comma:
                case KeyCode.Period:
                case KeyCode.Slash:
                case KeyCode.Semicolon:
                case KeyCode.Quote:
                case KeyCode.LeftBracket:
                case KeyCode.RightBracket:
                case KeyCode.Backslash:
                case KeyCode.Minus:
                case KeyCode.Equals:
                case KeyCode.BackQuote:
                    return true;
            }
            return false;
        }
    }
}
