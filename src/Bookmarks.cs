namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.Text;
    using UnityEngine;
    using Entry = System.Collections.Generic.KeyValuePair<string, string>;

    // One local, mod-specific preference. Never touch the game's replay files.
    internal sealed class Bookmarks
    {
        private const string Key = "ReplayByCodeMod.Bookmarks.v1";
        private const string Empty = "v1\n.";
        private string snapshot;
        private List<Entry> entries = new List<Entry>();

        internal Bookmarks()
        {
            snapshot = PlayerPrefs.GetString(Key, Empty);
            // Require the final marker too, so a truncated record is never
            // mistaken for a shorter list and overwritten on the next save.
            string[] lines = snapshot.Split('\n');
            if (lines.Length < 2 || lines[0] != "v1" || lines[lines.Length - 1] != ".")
                throw new FormatException("Invalid bookmark list");
            var seen = new HashSet<string>();
            for (int i = 1; i < lines.Length - 1; ++i)
            {
                int split = lines[i].IndexOf('\t');
                if (split < 1) throw new FormatException("Invalid bookmark entry");
                string code = lines[i].Substring(0, split);
                string note = lines[i].Substring(split + 1);
                if (Rules.Parse(code) != code || !seen.Add(code) || !ValidNote(note))
                    throw new FormatException("Invalid bookmark data");
                entries.Add(new Entry(code, note));
            }

            // v1 used an empty note for unnamed entries. Number those oldest
            // first in memory; opening the list never writes preferences.
            var used = new HashSet<string>();
            foreach (Entry entry in entries) used.Add(entry.Value);
            int next = 1;
            for (int i = entries.Count - 1; i >= 0; --i)
            {
                if (!String.IsNullOrWhiteSpace(entries[i].Value)) continue;
                entries[i] = new Entry(entries[i].Key, TakeUnusedName(used, ref next));
            }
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
            if (PlayerPrefs.GetString(Key, Empty) != snapshot)
                throw new InvalidOperationException("Bookmarks changed, reload first");
            var data = new StringBuilder("v1\n");
            foreach (var entry in updated)
                data.Append(entry.Key).Append('\t').Append(entry.Value).Append('\n');
            string next = data.Append('.').ToString();
            if (snapshot == next) return;
            PlayerPrefs.SetString(Key, next);
            try
            {
                if (PlayerPrefs.GetString(Key, Empty) != next)
                    throw new InvalidOperationException("Bookmark write failed");
                PlayerPrefs.Save();
            }
            catch
            {
                // Restore the in-memory preference before Unity's next auto-save.
                PlayerPrefs.SetString(Key, snapshot);
                throw;
            }
            snapshot = next;
            entries = updated;
        }
    }
}
