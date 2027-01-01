namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.CompilerServices;
    using System.Text;
    using UnityEngine;
    using SdkPath = CesiumLoader.SDK.IO.Path;
    using Entry = System.Collections.Generic.KeyValuePair<string, string>;

    // PlayerPrefs is read once for upgrades. All changes stay in the mod's data folder.
    internal sealed class Bookmarks
    {
        private const string Key = "ReplayByCodeMod.Bookmarks.v1";
        private const string Empty = "v1\n.";
        private readonly string path = SdkPath.GetModDataPath("ReplayByCodeMod", "bookmarks.txt");
        private string snapshot;
        private List<Entry> entries = new List<Entry>();

        private Bookmarks() { }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string LegacyBookmarks() { return PlayerPrefs.GetString(Key, Empty); }

        internal static Bookmarks Open(bool readOnly = false)
        {
            var list = new Bookmarks();
            string path = list.path;
            // Recover a previous snapshot after an interrupted rename. Never
            // replace a present file, even if its contents are malformed.
            if (!File.Exists(path) && File.Exists(path + ".previous"))
            {
                if (readOnly) path += ".previous";
                else File.Move(path + ".previous", path);
            }
            bool legacy = !File.Exists(path);
            list.snapshot = legacy ? LegacyBookmarks() : File.ReadAllText(path);
            if (!list.ParseSnapshot()) return null;
            if (!readOnly && legacy && list.snapshot != Empty) list.WriteSnapshot(list.snapshot, false);
            return list;
        }

        private bool ParseSnapshot()
        {
            // Require the final marker so a truncated file cannot become an empty list.
            if (String.IsNullOrEmpty(snapshot)) return false;
            string[] lines = snapshot.Split('\n');
            if (lines.Length < 2 || lines[0] != "v1" || lines[lines.Length - 1] != ".")
                return false;
            var seen = new HashSet<string>();
            for (int i = 1; i < lines.Length - 1; ++i)
            {
                int split = lines[i].IndexOf('\t');
                if (split < 1) return false;
                string code = lines[i].Substring(0, split);
                string note = lines[i].Substring(split + 1);
                if (Rules.Parse(code) != code || !seen.Add(code) || !ValidNote(note))
                    return false;
                entries.Add(new Entry(code, note));
            }

            // v1 used an empty note for unnamed entries. Number those oldest
            // first in memory without changing the old preference.
            var used = new HashSet<string>();
            foreach (Entry entry in entries) used.Add(entry.Value);
            int next = 1;
            for (int i = entries.Count - 1; i >= 0; --i)
            {
                if (!String.IsNullOrWhiteSpace(entries[i].Value)) continue;
                entries[i] = new Entry(entries[i].Key, TakeUnusedName(used, ref next));
            }
            return true;
        }

        private static string TakeUnusedName(HashSet<string> used, ref int next)
        {
            string name;
            do
            {
                name = "回放" + next.ToString(System.Globalization.CultureInfo.InvariantCulture);
                ++next;
            }
            while (!used.Add(name));
            return name;
        }

        // The preview and the commit must choose exactly the same name.
        internal string DefaultNote(string code)
        {
            var used = new HashSet<string>();
            foreach (Entry entry in entries)
                if (entry.Key != code) used.Add(entry.Value);
            int next = 1;
            return TakeUnusedName(used, ref next);
        }

        internal int Count { get { return entries.Count; } }
        internal string Code(int index) { return entries[index].Key; }
        internal string Note(int index) { return entries[index].Value; }

        internal int Find(string code)
        {
            for (int i = 0; i < entries.Count; ++i)
                if (entries[i].Key == code) return i;
            return -1;
        }

        private static bool ValidNote(string note)
        {
            if (note.Length > 40) return false;
            for (int i = 0; i < note.Length; ++i)
            {
                char c = note[i];
                if (char.IsControl(c) || c == '\u2028' || c == '\u2029') return false;
                if (char.IsSurrogate(c))
                {
                    if (!char.IsSurrogatePair(note, i)) return false;
                    ++i;
                }
            }
            return true;
        }

        internal void Save(string code, string note)
        {
            code = Rules.Parse(code);
            if (code == null) throw new ArgumentException("Invalid replay code");
            note = (note ?? "").Trim();
            if (note.Length == 0) note = DefaultNote(code);
            if (!ValidNote(note)) throw new ArgumentException("Invalid note");
            var updated = new List<Entry>(entries);
            int i = Find(code);
            if (i >= 0) updated.RemoveAt(i);
            updated.Insert(0, new Entry(code, note));
            Commit(updated);
        }

        internal void Remove(string code)
        {
            int i = Find(code);
            if (i < 0) return;
            var updated = new List<Entry>(entries);
            updated.RemoveAt(i);
            Commit(updated);
        }

        private void Commit(List<Entry> updated)
        {
            bool exists = File.Exists(path);
            if ((exists ? File.ReadAllText(path) : Empty) != snapshot || (!exists && File.Exists(path + ".previous")))
                throw new InvalidOperationException("Bookmarks changed, reload first");
            var data = new StringBuilder("v1\n");
            foreach (var entry in updated)
                data.Append(entry.Key).Append('\t').Append(entry.Value).Append('\n');
            string next = data.Append('.').ToString();
            if (snapshot == next) return;
            WriteSnapshot(next, exists);
            snapshot = next;
            entries = updated;
        }

        private void WriteSnapshot(string next, bool replace)
        {
            SdkPath.EnsureDirectoryExists(SdkPath.GetModDataDirectory("ReplayByCodeMod"));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
            string previous = path + ".previous";
            try
            {
                File.WriteAllText(temp, next);
                if (File.ReadAllText(temp) != next) throw new IOException("Bookmark verification failed");
                if (replace)
                {
                    if (File.ReadAllText(path) != snapshot) throw new InvalidOperationException("Bookmarks changed");
                    if (File.Exists(previous)) File.Delete(previous);
                    File.Move(path, previous);
                }
                try { File.Move(temp, path); }
                catch
                {
                    if (replace && !File.Exists(path)) File.Move(previous, path);
                    throw;
                }
                // A completed deletion must not leave the old note in a second file.
                if (replace)
                {
                    try { File.Delete(previous); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
            }
        }
    }
}
