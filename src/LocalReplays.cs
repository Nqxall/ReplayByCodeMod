namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.CompilerServices;
    using UnityEngine;
    using GameLogic.Replay;
    using SdkPath = CesiumLoader.SDK.IO.Path;

    internal static class LocalReplays
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string GameData()
        {
            string root = Application.persistentDataPath;
            if (String.IsNullOrEmpty(root)) throw new IOException("Missing game data directory");
            return root;
        }

        private static string NativeRoot { get { return SdkPath.Combine(GameData(), "Temp", "Replay"); } }
        private static string OldRoot { get { return SdkPath.Combine(GameData(), "ReplayByCodeMod", "Replays"); } }
        private static string ArchiveRoot { get { return SdkPath.GetModDataPath("ReplayByCodeMod", "Replays"); } }

        private static string Valid(string code)
        {
            if (code == null || Rules.Parse(code) != code) throw new ArgumentException("Invalid replay ID");
            return code;
        }

        private static string ArchivePath(string code) { return SdkPath.Combine(ArchiveRoot, Valid(code) + ".replay"); }
        private static string NativePath(string code) { return SdkPath.Combine(NativeRoot, Valid(code), code); }

        // Resolve Unity / SDK paths on the main thread. Only these three validated
        // local files may be inspected by the background settlement reader.
        internal static string[] SummaryPaths(string code)
        {
            return new[] { NativePath(code), ArchivePath(code), SdkPath.Combine(OldRoot, Valid(code) + ".replay") };
        }

        private static string ExistingBackup(string code)
        {
            string path = ArchivePath(code);
            if (File.Exists(path)) return path;
            string old = SdkPath.Combine(OldRoot, code + ".replay");
            return File.Exists(old) ? old : null;
        }

        internal static bool Archived(string code)
        {
            try { return ExistingBackup(code) != null; }
            catch (Exception) { return false; }
        }

        // Only the numeric ID can vary. Both paths outside mods/ are read-only.
        internal static byte[] Read(string code, bool backup = true)
        {
            bool legacy;
            return Read(code, backup, out legacy);
        }

        internal static byte[] Read(string code, bool backup, out bool legacy)
        {
            string path = backup ? ExistingBackup(code) : NativePath(code);
            legacy = backup && path != null && path != ArchivePath(code);
            if (path == null || !File.Exists(path)) return null;
            return ReplayLoader.LoadFromLocalFile(path);
        }

        internal static bool WriteNew(string code, byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) throw new IOException("Empty replay");
            string file = ArchivePath(code);
            if (File.Exists(file)) return false;
            SdkPath.EnsureDirectoryExists(ArchiveRoot);
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, file);
                return true;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch (IOException) { }
            }
        }

        internal static List<string> ListCodes()
        {
            var codes = new HashSet<string>();
            if (Directory.Exists(NativeRoot))
            {
                foreach (string dir in Directory.GetDirectories(NativeRoot))
                {
                    string code = SdkPath.GetFileName(dir);
                    if (Rules.Parse(code) == code && File.Exists(NativePath(code))) codes.Add(code);
                }
            }
            foreach (string root in new[] { ArchiveRoot, OldRoot })
            {
                if (!Directory.Exists(root)) continue;
                foreach (string file in Directory.GetFiles(root, "*.replay"))
                {
                    string code = SdkPath.GetFileNameWithoutExtension(file);
                    if (Rules.Parse(code) == code && File.Exists(SdkPath.Combine(root, code + ".replay"))) codes.Add(code);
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
                string backup = ExistingBackup(code);
                return (backup != null ? "备份  " : "原生  ") +
                    File.GetLastWriteTime(backup ?? NativePath(code)).ToString("yy-MM-dd HH:mm");
            }
            catch (Exception) { return "本地回放"; }
        }
    }
}
