using System;

namespace ReplayByCodeMod
{
    internal static class Rules
    {
        // Keep the ID as an opaque decimal string, including leading zeroes.
        internal static string Parse(string raw)
        {
            if (String.IsNullOrEmpty(raw)) return null;
            string s = raw.Trim();
            if (s.Length == 0 || s.Length > 32) return null;
            bool positive = false;
            foreach (char ch in s)
            {
                if (ch < '0' || ch > '9') return null;
                if (ch != '0') positive = true;
            }
            return positive ? s : null;
        }

        internal static string CheckHeader(string requested, string actual, string recorded, string app, string res)
        {
            if (String.IsNullOrEmpty(actual) || !String.Equals(requested, actual, StringComparison.Ordinal))
                return "回放中的对局码与输入不符，已停止。";
            if (String.IsNullOrEmpty(recorded) || String.IsNullOrEmpty(app) || String.IsNullOrEmpty(res))
                return "无法确认回放或游戏的版本。";
            if (String.IsNullOrWhiteSpace(recorded) || recorded.Length > 64)
                return "无法确认回放的版本。";
            return null;
        }

        internal static bool SameVersion(string recorded, string app, string res)
        {
            return recorded == app + "-" + res;
        }

        internal static string ShortVersion(string version)
        {
            if (version.Length > 18) return "版本未知";
            foreach (char c in version)
                if ((c < '0' || c > '9') && c != '-' && c != '.') return "版本未知";
            return version;
        }
    }
}
