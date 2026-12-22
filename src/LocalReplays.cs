namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using UnityEngine;
    using GameLogic.Replay;

    internal static class LocalReplays
    {
        private static string Root
        {
            get
            {
                string root = Application.persistentDataPath;
                if (String.IsNullOrEmpty(root)) throw new IOException("Missing game data directory");
                return root;
            }
        }

        private static string NativeRoot { get { return Path.Combine(Root, "Temp", "Replay"); } }
        private static string ArchiveRoot { get { return Path.Combine(Root, "ReplayByCodeMod", "Replays"); } }

        private static string Valid(string code)
        {
            if (code == null || Rules.Parse(code) != code) throw new ArgumentException("Invalid replay ID");
            return code;
        }

        private static string ArchivePath(string code) { return Path.Combine(ArchiveRoot, Valid(code) + ".replay"); }
        private static string NativePath(string code) { return Path.Combine(NativeRoot, Valid(code), code); }

        internal static bool Archived(string code)
        {
            try { return File.Exists(ArchivePath(code)); }
            catch (Exception) { return false; }
        }

        // Read only the two fixed, numeric-ID paths. The native cache manager
        // also does cleanup on failure, which we do not want for legacy files.
        internal static byte[] Read(string code, bool backup = true)
        {
            string path = backup ? ArchivePath(code) : NativePath(code);
            if (!File.Exists(path)) return null;
            return ReplayLoader.LoadFromLocalFile(path);
        }

        internal static bool WriteNew(string code, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) throw new IOException("Empty replay");
            string file = ArchivePath(code);
            if (File.Exists(file)) return false;
            Directory.CreateDirectory(ArchiveRoot);
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".part";
            bool created = false;
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    created = true;
                    stream.Write(bytes, 0, bytes.Length);
                }
                File.Move(temp, file);
                created = false;
                return true;
            }
            finally
            {
                if (created) try { File.Delete(temp); } catch (IOException) { }
            }
        }

        internal static List<string> ListCodes()
        {
            var codes = new HashSet<string>();
            if (Directory.Exists(NativeRoot))
            {
                foreach (string dir in Directory.GetDirectories(NativeRoot))
                {
                    string code = Path.GetFileName(dir);
                    if (Rules.Parse(code) == code && File.Exists(NativePath(code))) codes.Add(code);
                }
            }
            if (Directory.Exists(ArchiveRoot))
            {
                foreach (string file in Directory.GetFiles(ArchiveRoot, "*.replay"))
                {
                    string code = Path.GetFileNameWithoutExtension(file);
                    if (Rules.Parse(code) == code && File.Exists(ArchivePath(code))) codes.Add(code);
                }
            }
            var list = new List<string>(codes);
            list.Sort(delegate(string a, string b) {
                int d = b.Length.CompareTo(a.Length);
                return d == 0 ? String.CompareOrdinal(b, a) : d;
            });
            return list;
        }

        internal static string Description(string code)
        {
            try
            {
                bool backup = Archived(code);
                string path = backup ? ArchivePath(code) : NativePath(code);
                return (backup ? "备份  " : "原生  ") + File.GetLastWriteTime(path).ToString("yy-MM-dd HH:mm");
            }
            catch (Exception) { return "本地回放"; }
        }
    }
}
