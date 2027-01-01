namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Text;
    using System.Threading;
    using CesiumLoader.SDK.Gameplay;
    using GameLogic;
    using GameLogic.Replay;
    using party.protocol;
    using SdkPath = CesiumLoader.SDK.IO.Path;

    // Only these numbers survive a lookup. Never keep a replay, room or player
    // object alive through the cache. Difficulty zero is valid for PVE.
    internal sealed partial class MapSummary
    {
        internal readonly int Map, Mode, Difficulty;

        internal MapSummary(int map, int mode, int difficulty)
        {
            Map = map;
            Mode = mode;
            Difficulty = difficulty;
        }

        internal static bool IsPve(int mode)
        {
            switch ((MapModeType)mode)
            {
                case MapModeType.Pve:
                case MapModeType.CampaignPve:
                case MapModeType.PracticePve:
                case MapModeType.Pvenovice:
                case MapModeType.MutatorPve: return true;
                default: return false;
            }
        }

        internal static MapSummary Read(ReplaySnapshotS2C snapshot)
        {
            var info = ReadRoom(snapshot?.Room);
            return info != null && IsPve(info.Mode) ? info : null;
        }

        internal static MapSummary ReadRoom(party.model.Room room)
        {
            if (room == null || room.MapId <= 0 || room.MapType <= 0) return null;
            bool pve = IsPve(room.MapType);
            if (pve && room.Difficulty < 0) return null;
            return new MapSummary(room.MapId, room.MapType, pve ? room.Difficulty : 0);
        }

        // Resolve the stored IDs in the current game's language.
        internal string Caption()
        {
            var map = UI.UIHelper.GetMapDataConfigure(Map);
            if (map == null) return null;
            var title = UI.UIHelper.GetLocal(map.MapName, UI.UIStringType.Map);
            if (String.IsNullOrWhiteSpace(title)) return null;
            if (!IsPve(Mode)) return title;
            string suffix = null;
            var difficulty = UI.UIHelper.GetChoosingTimeLimitDifficultyConfigure(Difficulty);
            if (difficulty != null && difficulty.DescriptionID > 0)
                suffix = UI.UIHelper.GetLocal(difficulty.DescriptionID, UI.UIStringType.ChoosingTimeLimit);
            return String.IsNullOrWhiteSpace(suffix) || suffix == title ? title : title + " · " + suffix;
        }

        internal static MapSummary FromFile(string code, string path)
        {
            var info = FromInputFile(code, path);
            return info != null && IsPve(info.Mode) ? info : null;
        }

        internal static MapSummary FromInputFile(string code, string path)
        {
            if (!File.Exists(path)) return null;
            var parsed = ReplayLoader.TryParseReplaySettlementOnly(ReplayLoader.LoadFromLocalFile(path));
            var finish = parsed.Item1;
            if (finish == null || finish.ReplayId != code) return null;
            var room = parsed.Item2?.Room;
            if (room == null || (finish.RoomId != 0 && room.Id != 0 && room.Id != finish.RoomId)) return null;
            var summary = ReadRoom(room);
            return summary != null && (finish.MapType == 0 || finish.MapType == summary.Mode) ? summary : null;
        }
    }

    public sealed partial class ReplayController
    {
        private bool showRecordMap, mapSubscribed, mapHistoryLoaded, warnedMaps;
        private const int HistoryLimit = 512;
        private readonly List<string> storedCodes = new List<string>();
        private long pendingMapSave;
        private readonly Dictionary<string, MapSummary> mapSummaries = new Dictionary<string, MapSummary>();
        private readonly Dictionary<string, long> mapMisses = new Dictionary<string, long>();
        private static string HistoryFile { get { return SdkPath.GetModDataPath("ReplayByCodeMod", "record-maps.tsv"); } }

        private static class MapSource
        {
            internal static readonly FieldInfo Snapshot = typeof(BattleShortRecord).GetField(
                "_lastSnapshot", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            internal static readonly FieldInfo Finish = typeof(BattleShortRecord).GetField(
                "_gf", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        }

        private sealed class FinishedMatch
        {
            internal string Code;
            internal long Room;
            internal int Mode;
        }

        private volatile FinishedMatch finished;
        private MapProbe probe;

        // A single short-lived pool job, with no reference to the controller or
        // FairyGUI. There is no download or replay playback path in this reader.
        private sealed class MapProbe
        {
            internal string Code;
            internal bool ForInput;
            internal string[] Paths;
            internal MapSummary Result;
            internal volatile bool Done;

            internal void Run(object ignored)
            {
                try
                {
                    foreach (string path in Paths)
                    {
                        try { Result = ForInput ? MapSummary.FromInputFile(Code, path) : MapSummary.FromFile(Code, path); }
                        catch (Exception) { continue; }
                        if (Result != null) break;
                    }
                }
                finally { Done = true; }
            }
        }

        private void MapWarning(Exception e)
        {
            if (!warnedMaps) Log.Warn("战绩地图信息暂不可用 " + e.GetType().Name + " / " + e.Message);
            warnedMaps = true;
        }

        private void ConfigureRecordMaps(bool show, bool online = false)
        {
            bool changed = showRecordMap != show || onlineRecordMap != (show && online);
            showRecordMap = show;
            onlineRecordMap = show && online;
            if (!onlineRecordMap) { CancelOpeningRequests(); FlushMapHistory(); openingBackoff.Clear(); }
            if (!show)
            {
                ClearMapLabels();
                probe = null;
                finished = null;
                mapMisses.Clear();
            }
            if (changed && play != null && input != null && !input.isDisposed)
            {
                RefreshSavedMaps();
                if (phase == Phase.Idle) EntryCodeChanged();
            }
            try
            {
                if (show && !mapSubscribed)
                {
                    GameEvents.GameFinishReceived += OnMapFinish;
                    mapSubscribed = true;
                    GameEvents.StartAutoHook();
                }
                else if (!show && mapSubscribed)
                {
                    GameEvents.GameFinishReceived -= OnMapFinish;
                    mapSubscribed = false;
                }
            }
            catch (Exception e) { MapWarning(e); }
        }

        // The RPC observer may run off the UI thread. Check the exact room ID
        // on the next update instead of inferring a game from time or hero.
        private void OnMapFinish(GameFinishS2C packet, int error)
        {
            if (error != 0 || packet == null || packet.RoomId <= 0 || !MapSummary.IsPve(packet.MapType)) return;
            var code = Rules.Parse(packet.ReplayId);
            if (code != null && code == packet.ReplayId)
                finished = new FinishedMatch { Code = code, Room = packet.RoomId, Mode = packet.MapType };
        }

        private void UpdateMapSummary()
        {
            if (openings.Count != 0) UpdateOpeningRequests();
            if (pendingMapSave != 0 && DateTime.UtcNow.Ticks >= pendingMapSave) FlushMapHistory();
            try
            {
                var work = probe;
                if (work != null && work.Done)
                {
                    probe = null;
                    if (!mapSummaries.ContainsKey(work.Code))
                    {
                        if (work.Result != null) CacheMap(work.Code, work.Result);
                        else
                        {
                            if (mapMisses.Count >= 512) mapMisses.Clear();
                            mapMisses[work.Code] = DateTime.UtcNow.AddSeconds(12).Ticks;
                        }
                    }
                }
                var match = finished;
                if (match == null) return;
                finished = null;
                var game = CurrentGame();
                var room = game?.room?.curRoomInfo;
                if (room == null || room.Id != match.Room || room.MapType != match.Mode || room.MapId <= 0 || room.Difficulty < 0 ||
                    game.replay?.Session?.IsReplay == true) return;
                StoreMap(match.Code, new MapSummary(room.MapId, room.MapType, room.Difficulty));
                FlushMapHistory();
            }
            catch (Exception e) { MapWarning(e); }
        }

        private void CacheMap(string code, MapSummary summary)
        {
            if (mapSummaries.Count >= HistoryLimit * 2 && !mapSummaries.ContainsKey(code))
            {
                var remove = new List<string>();
                foreach (var key in mapSummaries.Keys) if (!storedCodes.Contains(key)) remove.Add(key);
                foreach (var key in remove) mapSummaries.Remove(key);
            }
            mapMisses.Remove(code);
            mapSummaries[code] = summary;
        }

        private void RememberSnapshot(string code, ReplaySnapshotS2C snapshot)
        {
            if (!showRecordMap || snapshot == null || code == null) return;
            try
            {
                var summary = MapSummary.Read(snapshot);
                if (summary != null && Rules.Parse(code) == code) StoreMap(code, summary);
            }
            catch (Exception e) { MapWarning(e); }
        }

        private MapSummary LookupMap(string code, BattleShortRecord record, bool forInput = false)
        {
            if (code == null) return null;
            LoadMapHistory();
            MapSummary info;
            if (!mapSummaries.TryGetValue(code, out info))
            {
                if (record != null && record.Type == BattleShortRecordType.Replay && MapSource.Snapshot != null)
                {
                    info = MapSummary.Read(MapSource.Snapshot.GetValue(record) as ReplaySnapshotS2C);
                    if (info != null && info.Mode == record.MapType) CacheMap(code, info);
                }
                if (info == null && (record != null || forInput) && probe == null)
                {
                    long expiry;
                    if (!mapMisses.TryGetValue(code, out expiry) || DateTime.UtcNow.Ticks >= expiry)
                    {
                        try { StartMapProbe(code, forInput); }
                        catch (Exception e)
                        {
                            mapMisses[code] = DateTime.UtcNow.AddMinutes(1).Ticks;
                            MapWarning(e);
                        }
                    }
                }
            }
            return info != null && (forInput || MapSummary.IsPve(info.Mode)) &&
                (record == null || info.Mode == record.MapType) ? info : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void StartMapProbe(string code, bool forInput)
        {
            var job = new MapProbe { Code = code, ForInput = forInput, Paths = LocalReplays.SummaryPaths(code) };
            if (ThreadPool.QueueUserWorkItem(job.Run)) probe = job;
            else mapMisses[code] = DateTime.UtcNow.AddSeconds(12).Ticks;
        }

        // Keep only the four identifiers. Never serialize a player, the
        // response bytes or translated strings. Batch updates during scrolling.
        private void StoreMap(string code, MapSummary info)
        {
            LoadMapHistory();
            CacheMap(code, info);
            // A code can identify a PVP replay. Its title is only needed in the editor.
            if (!MapSummary.IsPve(info.Mode)) return;
            storedCodes.Remove(code);
            storedCodes.Add(code);
            if (storedCodes.Count > HistoryLimit) storedCodes.RemoveAt(0);
            if (pendingMapSave == 0) pendingMapSave = DateTime.UtcNow.AddMilliseconds(500).Ticks;
        }

        private void LoadMapHistory()
        {
            if (mapHistoryLoaded) return;
            mapHistoryLoaded = true;
            try
            {
                string path = HistoryFile;
                if (!File.Exists(path)) return;
                var lines = File.ReadAllText(path).Split('\n');
                for (int i = Math.Max(0, lines.Length - HistoryLimit - 1); i < lines.Length; ++i)
                {
                    var cells = lines[i].TrimEnd('\r').Split('\t');
                    int map, mode, difficulty;
                    if (cells.Length != 4 || Rules.Parse(cells[0]) != cells[0] ||
                        !Int32.TryParse(cells[1], out map) || map <= 0 ||
                        !Int32.TryParse(cells[2], out mode) || !MapSummary.IsPve(mode) ||
                        !Int32.TryParse(cells[3], out difficulty) || difficulty < 0) continue;
                    if (!mapSummaries.ContainsKey(cells[0])) CacheMap(cells[0], new MapSummary(map, mode, difficulty));
                    if (!storedCodes.Contains(cells[0]) && storedCodes.Count < HistoryLimit) storedCodes.Add(cells[0]);
                }
            }
            catch (Exception e) { MapWarning(e); }
        }

        private void FlushMapHistory()
        {
            if (pendingMapSave == 0) return;
            pendingMapSave = 0;
            try { SaveMapHistory(); }
            catch (Exception e) { MapWarning(e); }
        }

        private void SaveMapHistory()
        {
            var text = new StringBuilder();
            foreach (string code in storedCodes)
            {
                var info = mapSummaries[code];
                text.Append(code).Append('\t').Append(info.Map.ToString(CultureInfo.InvariantCulture))
                    .Append('\t').Append(info.Mode.ToString(CultureInfo.InvariantCulture))
                    .Append('\t').Append(info.Difficulty.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
            SdkPath.EnsureDirectoryExists(SdkPath.GetModDataDirectory("ReplayByCodeMod"));
            File.WriteAllText(HistoryFile, text.ToString());
        }
    }
}
