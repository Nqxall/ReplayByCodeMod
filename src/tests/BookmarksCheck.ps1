# Run in a fresh PowerShell 7 process. Only the in-memory test double is used.
$ErrorActionPreference = 'Stop'
$rules = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Rules.cs') -Raw -Encoding UTF8
$bookmarks = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..\Bookmarks.cs') -Raw -Encoding UTF8
$tests = @'
namespace UnityEngine
{
    internal static class PlayerPrefs
    {
        internal static string Value, Disk;
        internal static bool Fail;
        internal static string GetString(string key, string fallback)
        {
            if (key != "ReplayByCodeMod.Bookmarks.v1") throw new Exception("Unexpected key");
            return Value ?? fallback;
        }
        internal static void SetString(string key, string value)
        {
            if (key != "ReplayByCodeMod.Bookmarks.v1") throw new Exception("Unexpected key");
            Value = value;
        }
        internal static void Save()
        {
            if (Fail) throw new InvalidOperationException("Simulated I/O failure");
            Disk = Value;
        }
    }
}

namespace ReplayByCodeMod.Tests
{
    using UnityEngine;

    public static class BookmarkChecks
    {
        private static int count;
        private static void Check(bool ok, string test)
        {
            if (!ok) throw new Exception(test);
            ++count;
        }
        private static void Expect<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { ++count; return; }
            throw new Exception("Missing " + typeof(T).Name);
        }
        public static int Run()
        {
            const string id = "009007199254740993";
            const string note = " 测试 📖 | #1 ";
            var list = new Bookmarks();
            Check(list.Count == 0 && list.Find(id) == -1, "empty");
            list.Save(" " + id, note);
            list.Save("123", null);
            PlayerPrefs.Value = PlayerPrefs.Disk;
            list = new Bookmarks();
            Check(list.Count == 2 && list.Code(1) == id && list.Note(1) == note.Trim(), "restart");
            Check(list.Note(0) == "回放1" && list.Find("123") == 0, "blank name persists after restart");
            string full = new string('好', 40);
            list.Save(id, full);
            Check(list.Count == 2 && list.Note(0) == full && list.Find(id) == 0, "update");
            Expect<ArgumentException>(() => list.Save("0", ""));
            Expect<ArgumentException>(() => list.Save("12.3", ""));
            Expect<ArgumentException>(() => list.Save(id, full + "1"));
            Expect<ArgumentException>(() => list.Save(id, "a\nb"));
            Expect<ArgumentException>(() => list.Save(id, "a\tb"));
            Expect<ArgumentException>(() => list.Save(id, "\uD83D"));
            string before = PlayerPrefs.Disk;
            PlayerPrefs.Fail = true;
            Expect<InvalidOperationException>(() => list.Save("333", "discard"));
            Expect<InvalidOperationException>(() => list.Remove("123"));
            Check(list.Count == 2 && list.Code(0) == id && PlayerPrefs.Value == before &&
                PlayerPrefs.Disk == before, "rollback");
            PlayerPrefs.Fail = false;
            var stale = new Bookmarks();
            list.Remove("123");
            list.Remove("123");
            Check(list.Count == 1 && new Bookmarks().Find("123") == -1, "remove");
            Expect<InvalidOperationException>(() => stale.Save("222", "old"));
            list.Remove(id);
            Check(new Bookmarks().Count == 0, "remove last");
            Check(list.DefaultNote("100") == "回放1", "first name preview");
            list.Save("100", "   "); list.Save("101", "");
            Check(list.Note(1) == "回放1" && list.Note(0) == "回放2", "name sequence");
            list.Save("102", "回放3");
            list.Save("103", "   ");
            Check(list.Note(0) == "回放4", "avoid manually occupied name");
            list.Save("100", null);
            Check(list.Note(0) == "回放1" && list.Count == 4, "resave same code");
            list.Remove("101");
            Check(list.DefaultNote("200") == "回放2", "reuse free number");
            list.Save("200", "");
            Check(new Bookmarks().Note(0) == "回放2", "number stable on reload");
            string legacy = "v1\n99\t\n98\t回放1\n97\t旧备注\n96\t\n.";
            PlayerPrefs.Value = PlayerPrefs.Disk = legacy;
            list = new Bookmarks();
            Check(list.Note(0) == "回放3" && list.Note(1) == "回放1" &&
                list.Note(2) == "旧备注" && list.Note(3) == "回放2", "old blank notes get names oldest first");
            Check(PlayerPrefs.Value == legacy, "open never rewrites old data");
            list.Save("1234", "");
            Check(new Bookmarks().Note(0) == "回放4" && new Bookmarks().Note(4) == "回放2", "migration persists on next edit");
            foreach (string damaged in new string[] { "", "v2\n.", "v1\n2\tabc\n", "v1\nx\tok\n.",
                "v1\n2\tabc\n2\tdef\n.", "v1\n123\n.", "v1\n123\tabc\tdef\n." })
            {
                PlayerPrefs.Value = damaged;
                Expect<FormatException>(() => new Bookmarks());
                Check(PlayerPrefs.Value == damaged, "preserve invalid data");
            }
            return count;
        }
    }
}
'@
Add-Type -TypeDefinition ($rules + [Environment]::NewLine + $bookmarks + [Environment]::NewLine + $tests)
$n = [ReplayByCodeMod.Tests.BookmarkChecks]::Run()
Write-Output "Offline bookmark checks passed: $n"
