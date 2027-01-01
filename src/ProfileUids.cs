using System;
using System.Runtime.CompilerServices;
using FairyGUI;
using GameLogic;

namespace ReplayByCodeMod
{
    using System.Collections.Generic;
    using System.Reflection;
    using RankRow = UI.UIAccountInfo_Button_RankInfo;

    public sealed partial class ReplayController
    {
        private bool showRecordUid = true, warnedRecordUid;
        private readonly RecordUidLine[] recordUids = new RecordUidLine[4];

        // AccountInfoWindow renders both online and local results from this ordered
        // list. No extra request, lookup by nickname, or persistent player index.
        private static class RankSource
        {
            internal static readonly FieldInfo Rows = typeof(UI.AccountInfoWindow).GetField(
                "rankData", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            internal static readonly FieldInfo Career = typeof(UI.AccountInfoWindow).GetField(
                "playerCareer", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            internal static readonly FieldInfo CoverName = typeof(RecordRank).GetField(
                "coverName", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        }

        private sealed class RecordUidLine
        {
            private readonly ReplayController controller;
            private readonly GTextField hero, player, uid;
            private readonly RankRow row;
            private readonly GComponent copy, icon;
            private readonly float heroY, playerY;
            private long restore;
            internal readonly UI.AccountInfoWindow Window;
            internal long Id { get; private set; }
            internal RecordRank Record { get; private set; }
            internal bool Active { get { return Record?.data != null && Record.data.PlayerId == Id && Drawn(row) && Drawn(copy); } }

            internal RecordUidLine(ReplayController owner, UI.AccountInfoWindow window, RankRow row)
            {
                controller = owner;
                this.row = row;
                Window = window;
                hero = row.txt_HeroNick;
                player = row.txt_PlayerNick;
                heroY = hero.y;
                playerY = player.y;
                // The native row is 368 x 116. Keep its text widths, fonts and
                // auto-shrink, and fit the third line inside the dark name area.
                copy = new GComponent { name = "CopyRecordUid", opaque = true, tooltips = "复制 UID" };
                copy.SetXY(player.x - 2, playerY + 14);
                copy.SetSize(player.width + 6, 34);
                uid = Label(copy, 2, 2, player.width - 17, 23, "", 17, 0x91E6D6, true, false);
                uid.name = "ReplayByCodeUid";
                uid.autoSize = AutoSizeType.Shrink;
                // Two page outlines, independent of the available symbol fonts.
                icon = new GComponent { touchable = false };
                icon.SetSize(15, 16);
                icon.SetXY(player.width - 13, 6);
                copy.AddChild(icon);
                for (int i = 0; i < 2; ++i)
                {
                    var page = new GGraph { touchable = false };
                    page.SetXY(i * 4, i * 4);
                    page.DrawRect(10, 12, 1, Ink(0x91E6D6), Ink(0x36394D));
                    icon.AddChild(page);
                }
                row.AddChild(copy);
                // The game replaces row.onClick on each selection. Capture the
                // display click before the native handler changes its target.
                row.displayObject.onClick.AddCapture(OnClick);
            }

            internal bool Selected()
            {
                var detail = row.parent as UI.UIAccountInfo_Com_FightInfo;
                return Record != null && detail != null && Drawn(detail.btn_Accuse) && Drawn(detail.btn_Block) &&
                       detail.btn_Accuse.data is long target && target == Id &&
                       ReferenceEquals(detail.btn_Block.data, Record.data);
            }

            private void OnClick(EventContext evt)
            {
                if (!Active) return;
                var target = evt.initiator as GObject ?? (evt.initiator as DisplayObject)?.gOwner;
                while (target != null && target != copy && target != row) target = target.parent;
                bool copyOnly = target == copy || evt.initiator == copy.displayObject;
                // A first click or a different player stays completely native.
                if (!copyOnly && !Selected()) return;
                evt.StopPropagation();
                controller.QueuePlayer(this, copyOnly);
            }

            internal bool Matches(UI.AccountInfoWindow window, RankRow row)
            {
                return Window == window && this.row == row &&
                       !copy.isDisposed && copy.parent == row && !uid.isDisposed && uid.parent == copy &&
                       hero == row.txt_HeroNick && player == row.txt_PlayerNick;
            }

            internal void Notice(string text, int milliseconds = 1500)
            {
                if (!Active) return;
                uid.text = text;
                icon.visible = false;
                uid.SetSize(player.width, 23);
                restore = DateTime.UtcNow.AddMilliseconds(milliseconds).Ticks;
            }

            internal void Restore()
            {
                if (uid.isDisposed) return;
                uid.text = "UID " + Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
                icon.visible = true;
                uid.SetSize(player.width - 17, 23);
                restore = 0;
            }

            internal void Show(RecordRank record)
            {
                if (Record != record || Id != record.data.PlayerId ||
                    (restore != 0 && DateTime.UtcNow.Ticks >= restore))
                {
                    Id = record.data.PlayerId;
                    Record = record;
                    Restore();
                }
                if (hero.y != heroY - 8) hero.SetXY(hero.x, heroY - 8);
                if (player.y != playerY - 17) player.SetXY(player.x, playerY - 17);
                if (!copy.visible) copy.visible = true;
            }

            internal void Hide()
            {
                Record = null;
                if (!copy.isDisposed && copy.visible) copy.visible = false;
            }

            internal void Remove()
            {
                if (!row.isDisposed) row.displayObject.onClick.RemoveCapture(OnClick);
                if (!copy.isDisposed)
                {
                    copy.RemoveFromParent();
                    copy.Dispose();
                }
                if (!hero.isDisposed && hero.y == heroY - 8) hero.SetXY(hero.x, heroY);
                if (!player.isDisposed && player.y == playerY - 17) player.SetXY(player.x, playerY);
            }
        }

        private void RemoveRecordUid(int index)
        {
            var line = recordUids[index];
            if (line == null) return;
            recordUids[index] = null;
            try { line.Remove(); }
            catch (Exception e) { Log.Warn("清理战绩 UID 失败 " + e.GetType().Name); }
        }

        private void ClearRecordUids()
        {
            pendingPlayer = null;
            for (int i = 0; i < recordUids.Length; ++i) RemoveRecordUid(i);
        }

        private void SyncRecordUids(UI.AccountInfoWindow account, UI.UIAccountInfo_Com_FightInfo detail, bool busy)
        {
            if (!showRecordUid) return;
            if (account == null || detail == null) { ClearRecordUids(); return; }
            try { UpdateRecordUids(account, detail, busy); }
            catch (Exception e)
            {
                ClearRecordUids();
                if (!warnedRecordUid) Log.Warn("战绩 UID 暂不可用 " + e.GetType().Name);
                warnedRecordUid = true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void UpdateRecordUids(UI.AccountInfoWindow account, UI.UIAccountInfo_Com_FightInfo detail, bool busy)
        {
            if (Core.GameSettings.IncoverMode || RankSource.Rows == null) { ClearRecordUids(); return; }
            if (busy)
            {
                pendingPlayer = null;
                // Don't show an old number while the game is changing the selection.
                // Leave the two native labels in place until the response arrives.
                foreach (var line in recordUids) line?.Hide();
                return;
            }
            var rows = RankSource.Rows.GetValue(account) as List<RecordRank>;
            SyncRecordUid(0, account, detail.com_FirstLabel, rows);
            SyncRecordUid(1, account, detail.com_SecondLabel, rows);
            SyncRecordUid(2, account, detail.com_ThirdLabel, rows);
            SyncRecordUid(3, account, detail.com_ForthLabel, rows);
        }

        // RendererRand and its click handler use the same rankData index. The
        // rendered nickname can be older than data.Name or have extra markup.
        // Check for a hidden identity, never require two public names to match.
        private static bool CanDisplayRank(RecordRank record, string displayed)
        {
            var data = record?.data;
            if (data == null || data.PlayerId <= 100000 || string.IsNullOrWhiteSpace(data.Name) ||
                string.IsNullOrWhiteSpace(displayed)) return false;
            if (displayed == data.Name) return true;
            return displayed != "匿名" && displayed != "匿名玩家" &&
                   displayed != (RankSource.CoverName?.GetValue(record) as string);
        }

        private void SyncRecordUid(int index, UI.AccountInfoWindow account, RankRow row, List<RecordRank> rows)
        {
            var record = rows != null && index < rows.Count ? rows[index] : null;
            if (!Drawn(row) || !Drawn(row.txt_PlayerNick) || !Drawn(row.txt_HeroNick) ||
                !CanDisplayRank(record, row.txt_PlayerNick.text))
            {
                RemoveRecordUid(index);
                return;
            }
            var line = recordUids[index];
            if (line == null || !line.Matches(account, row))
            {
                RemoveRecordUid(index);
                recordUids[index] = line = new RecordUidLine(this, account, row);
            }
            line.Show(record);
        }
    }
}
