namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using GameLogic;
    using UnityEngine.Networking;
    using party.protocol;

    internal sealed partial class MapSummary
    {
        internal const int OpeningSize = 32768;
        // A pasted ID has no history row. Learn the mode from the running room.
        internal const int UnknownMode = 0;

        // Replay frames use big-endian command (2 bytes) and length (4 bytes).
        // Room setup may follow a variable number of pre-game messages.
        internal static MapSummary ReadOpening(byte[] bytes, int mode)
        {
            if (bytes == null || bytes.Length > OpeningSize || (mode != UnknownMode && !IsPve(mode))) return null;
            int pos = 0;
            for (int frame = 0; frame < 64 && pos <= bytes.Length - 6; ++frame)
            {
                int command = (bytes[pos] << 8) | bytes[pos + 1];
                int size = (bytes[pos + 2] << 24) | (bytes[pos + 3] << 16) |
                           (bytes[pos + 4] << 8) | bytes[pos + 5];
                pos += 6;
                if (size < 0 || size > bytes.Length - pos) return null;
                if (command == 1003 && size > 0)
                {
                    try
                    {
                        // Use the same decoder and Running state as the native
                        // ReplayLoader. The game already ships this instantiation.
                        var payload = new byte[size];
                        Array.Copy(bytes, pos, payload, 0, size);
                        var room = Core.Net.ByteBuf.ReadObject<RunningGameS2C>(payload)?.Room;
                        if (room != null && room.State == party.model.Room.Types.State.Running)
                        {
                            if (mode != UnknownMode && room.MapType != mode) return null;
                            return ReadRoom(room);
                        }
                    }
                    catch (Exception) { return null; }
                }
                pos += size;
            }
            return null;
        }
    }

    public sealed partial class ReplayController
    {
        private bool onlineRecordMap, warnedOpening;
        private readonly List<OpeningRequest> openings = new List<OpeningRequest>();
        private readonly Dictionary<string, long> openingBackoff = new Dictionary<string, long>();

        private sealed class OpeningRequest
        {
            internal string Code;
            internal int Mode;
            internal bool Seen;
            private long deadline;
            private UnityWebRequest request;
            private static readonly FieldInfo Cdn = typeof(ReplayLogic).GetField(
                "_cdnBaseUrl", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal bool Start()
            {
                var replay = CurrentGame()?.replay;
                string url = replay == null ? null : Cdn?.GetValue(replay) as string;
                if (url != "https://sereplaycn.feimogames.com/prod/" &&
                    url != "https://sereplayjp.feimogames.com/prod/") return false;
                request = UnityWebRequest.Get(url + Code);
                request.redirectLimit = 0;
                request.timeout = 6;
                request.SetRequestHeader("Range", "bytes=0-32767");
                deadline = DateTime.UtcNow.AddSeconds(8).Ticks;
                return request.SendWebRequest() != null;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal bool Poll(out MapSummary result)
            {
                result = null;
                bool done = request.isDone;
                long status = request.responseCode;
                if ((status != 0 && status != 206) || request.downloadedBytes > MapSummary.OpeningSize ||
                    DateTime.UtcNow.Ticks > deadline) return true;
                if (!done) return false;
                if (status == 206) result = MapSummary.ReadOpening(request.downloadHandler.data, Mode);
                return true;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Stop() { if (request != null && !request.isDone) request.Abort(); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Release() { request?.Dispose(); }

            internal void Close()
            {
                try { Stop(); } catch (Exception) { }
                try { Release(); } catch (Exception) { }
            }
        }

        private void OpeningFailed(string code, Exception error)
        {
            if (openingBackoff.Count >= 512) openingBackoff.Clear();
            openingBackoff[code] = DateTime.UtcNow.AddMinutes(2).Ticks;
            if (warnedOpening) return;
            warnedOpening = true;
            Log.Warn("暂时无法从官方回放读取地图。"
                + (error == null ? "" : " " + error.GetType().Name));
        }

        // True while waiting for a slot or a response. A failed lookup stays
        // in backoff so the editor never retries continuously on a bad code.
        private bool RequestOpening(string code, int mode)
        {
            if (!onlineRecordMap || (mode != MapSummary.UnknownMode && !MapSummary.IsPve(mode)) ||
                code == null || Rules.Parse(code) != code || mapSummaries.ContainsKey(code)) return false;
            foreach (var item in openings)
                if (item.Code == code) { item.Seen = true; return true; }
            long until;
            if (openingBackoff.TryGetValue(code, out until) && DateTime.UtcNow.Ticks < until) return false;
            if (openings.Count >= 2) return true;
            var work = new OpeningRequest { Code = code, Mode = mode, Seen = true };
            try
            {
                if (work.Start()) { openings.Add(work); return true; }
                OpeningFailed(code, null);
            }
            catch (Exception e) { OpeningFailed(code, e); }
            work.Close();
            return false;
        }

        private void UpdateOpeningRequests()
        {
            for (int i = openings.Count - 1; i >= 0; --i)
            {
                var work = openings[i];
                try
                {
                    if (!mapSummaries.ContainsKey(work.Code))
                    {
                        MapSummary summary;
                        if (!work.Poll(out summary)) continue;
                        if (summary == null) OpeningFailed(work.Code, null);
                        else
                        {
                            openingBackoff.Remove(work.Code);
                            StoreMap(work.Code, summary);
                        }
                    }
                }
                catch (Exception e) { OpeningFailed(work.Code, e); }
                openings.RemoveAt(i);
                work.Close();
            }
        }

        private void CancelOpeningRequests(bool unseenOnly = false)
        {
            for (int i = openings.Count - 1; i >= 0; --i)
            {
                var work = openings[i];
                if (unseenOnly && work.Seen) continue;
                openings.RemoveAt(i);
                work.Close();
            }
        }
    }
}
