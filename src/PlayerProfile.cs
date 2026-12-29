using System;
using System.Runtime.CompilerServices;
using FairyGUI;
using GameLogic;
using Account = UI.AccountInfoWindow;

namespace ReplayByCodeMod
{
    public sealed partial class ReplayController
    {
        private sealed class PlayerAction
        {
            internal RecordUidLine Line;
            internal RecordRank Record;
            internal long Id, Deadline;
            internal bool Copy, Searching, Failed, Received;
            internal ProfileVisit Visit;
        }

        private PlayerAction pendingPlayer, openingPlayer;

        private void QueuePlayer(RecordUidLine line, bool copy)
        {
            if (disposed || !enabled || !showRecordUid || phase != Phase.Idle || panel != null ||
                pendingAction != DetailAction.None || (!copy && openingPlayer != null)) return;
            if (pendingPlayer != null)
            {
                if (!copy && pendingPlayer.Line == line) return;
                CancelPlayer();
            }
            pendingPlayer = new PlayerAction { Line = line, Id = line.Id, Record = line.Record, Copy = copy };
        }

        private void CancelPlayer()
        {
            var action = pendingPlayer;
            pendingPlayer = null;
            if (action != null && action.Searching && action.Line.Active) action.Line.Restore();
        }

        // Run after re-reading the native rows. Neither an old tap nor an
        // outstanding search may navigate from a different selection.
        private void HandlePlayer(Account window, GComponent content)
        {
            var action = pendingPlayer;
            if (action == null) return;
            var line = action.Line;
            if (!line.Active || line.Window != window || action.Id != line.Id || action.Record != line.Record ||
                !ProfileInteractive(content) || phase != Phase.Idle || panel != null ||
                (!action.Copy && !line.Selected()))
            {
                CancelPlayer();
                return;
            }
            if (action.Copy)
            {
                pendingPlayer = null;
                try
                {
                    CopyCode(action.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    line.Notice("已复制 UID");
                }
                catch (Exception e)
                {
                    Log.Warn("复制 UID 失败 " + e.GetType().Name);
                    line.Notice("复制失败");
                }
                return;
            }

            try { VisitPlayer(action); }
            catch (Exception e)
            {
                openingPlayer = pendingPlayer = null;
                Log.Warn("打开玩家资料失败 " + e.GetType().Name);
                line.Notice("资料暂不可用");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void VisitPlayer(PlayerAction action)
        {
            var line = action.Line;
            var career = RankSource.Career?.GetValue(line.Window) as PlayerCareer;
            var game = CurrentGame();
            if (career == null || game == null || game.account == null || game.friend == null ||
                !UI.UIManager.hasInstance || Core.GameSettings.IncoverMode)
            {
                pendingPlayer = null;
                line.Notice("资料暂不可用");
                return;
            }
            if (career.playerId == action.Id)
            {
                // Opening the current player's data should also leave their
                // selected battle intact. No additional request is needed.
                pendingPlayer = null;
                action.Visit = new ProfileVisit(line.Window, career, profileVisit);
                action.Received = true;
                openingPlayer = action;
                return;
            }
            if (!Core.Net.NetManager.hasInstance || !Core.Net.NetManager.inst.IsConnected ||
                action.Failed || (action.Searching && DateTime.UtcNow.Ticks >= action.Deadline))
            {
                pendingPlayer = null;
                line.Notice("资料加载失败");
                return;
            }
            // Same lookup as the game's guild application list. A battle nickname
            // can be outdated, so use the current profile for the card header.
            FriendData info;
            if (!game.friend.TryGetFriendData(action.Id, out info) || info == null)
            {
                if (action.Searching) return;
                action.Searching = true;
                action.Deadline = DateTime.UtcNow.AddSeconds(10).Ticks;
                line.Notice("查找玩家…", 10000);
                game.friend.RequestSearchPlayerC2S(action.Id, result => {
                    action.Failed = result == null || result.errId != 0;
                });
                return;
            }
            pendingPlayer = null;
            if (info.playerId != action.Id)
            {
                line.Notice("资料不匹配");
                return;
            }
            action.Deadline = DateTime.UtcNow.AddSeconds(12).Ticks;
            action.Visit = new ProfileVisit(line.Window, career, profileVisit);
            openingPlayer = action;
            line.Notice("打开资料…", 12000);
            // The game updates the shared career before this callback, then
            // applies the name, portrait and level and rebinds its cached window.
            // Wait for the next update before showing a second native window.
            game.account.RequestGetShowPlayerC2S(action.Id, info.Nick, info.LV, info.HeadURL, info.Label,
                () => action.Received = true);
        }
    }
}
