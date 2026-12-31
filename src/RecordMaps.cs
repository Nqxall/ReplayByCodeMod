namespace ReplayByCodeMod
{
    using System;
    using System.Collections.Generic;
    using FairyGUI;
    using GameLogic;
    using UnityEngine;
    using FightRow = UI.UIAccount_Button_FightData;
    using FightCard = UI.UIAccountInfo_Com_FightInfo;

    public sealed partial class ReplayController
    {
        // Only borrow the native mode text. The list owns its pool, itemRenderer,
        // selection, animations, hit area, ranking and character labels.
        private sealed class ModeLabel
        {
            internal GTextField Field;
            internal string Original, Applied;
            internal bool SingleLine, Seen;
            internal AutoSizeType Size;

            internal void Restore()
            {
                if (Field == null || Field.isDisposed) return;
                // The game may already have written the next record into this slot.
                if (Field.text == Applied) Field.text = Original;
                if (Field.autoSize == AutoSizeType.Shrink) Field.autoSize = Size;
                if (Field.singleLine) Field.singleLine = SingleLine;
            }
        }

        private readonly List<ModeLabel> mapLabels = new List<ModeLabel>();
        private readonly Dictionary<GTextField, ModeLabel> labelsByField = new Dictionary<GTextField, ModeLabel>();
        private readonly Dictionary<MapSummary, string> mapCaptions = new Dictionary<MapSummary, string>();
        private GTextField detailMap;

        private string MapCaption(MapSummary info)
        {
            if (info == null) return null;
            string text;
            if (mapCaptions.TryGetValue(info, out text)) return text;
            try
            {
                text = info.Caption();
                if (!String.IsNullOrEmpty(text))
                {
                    if (mapCaptions.Count >= 512) mapCaptions.Clear();
                    mapCaptions.Add(info, text);
                }
                return text;
            }
            catch (Exception e) { MapWarning(e); return null; }
        }

        private void UpdateModeLabel(FightRow row, string caption)
        {
            var field = row.txt_MapMode;
            ModeLabel existing;
            if (!labelsByField.TryGetValue(field, out existing))
            {
                existing = new ModeLabel
                {
                    Field = field, Original = field.text,
                    Size = field.autoSize, SingleLine = field.singleLine
                };
                mapLabels.Add(existing);
                labelsByField.Add(field, existing);
            }
            else if (field.text != existing.Applied) existing.Original = field.text;
            existing.Applied = caption;
            existing.Seen = true;
            if (field.autoSize != AutoSizeType.Shrink) field.autoSize = AutoSizeType.Shrink;
            if (!field.singleLine) field.singleLine = true;
            if (field.text != caption) field.text = caption;
        }

        private void ReleaseModeLabels(bool all)
        {
            for (int i = mapLabels.Count - 1; i >= 0; --i)
            {
                var label = mapLabels[i];
                if (!all && label.Seen) continue;
                mapLabels.RemoveAt(i);
                labelsByField.Remove(label.Field);
                try { label.Restore(); }
                catch (Exception e) { MapWarning(e); }
            }
        }

        private void RemoveDetailMap()
        {
            var old = detailMap;
            detailMap = null;
            if (old == null || old.isDisposed) return;
            old.RemoveFromParent();
            old.Dispose();
        }

        private void ClearMapLabels()
        {
            FlushMapHistory();
            ReleaseModeLabels(true);
            try { RemoveDetailMap(); }
            catch (Exception e) { MapWarning(e); }
            mapCaptions.Clear();
        }

        private void ShowDetailMap(FightCard detail, string text)
        {
            if (detailMap != null && (detailMap.isDisposed || detailMap.parent != detail)) RemoveDetailMap();
            if (detail == null || String.IsNullOrEmpty(text))
            {
                if (detailMap != null) detailMap.visible = false;
                return;
            }
            // Fit the white strip between the code and the first player in
            // card coordinates. Do not move the player, UID or copy button.
            var number = detail.txt_ReplayId;
            var first = detail.com_FirstLabel;
            float top = number.TransformPoint(new Vector2(0, number.height), detail).y;
            float bottom = first.TransformPoint(new Vector2(0, 0), detail).y;
            float height = Math.Min(24f, bottom - top);
            float width = detail.width - 28f;
            if (height < 12f || width <= 0)
            {
                if (detailMap != null) detailMap.visible = false;
                return;
            }
            // The outer component also contains the right-hand pointer and
            // operation controls. The date bar is centered on the card itself.
            var date = detail.txt_Time;
            GObject anchor = Drawn(date) && date.width > 0 ? (GObject)date : first;
            float center = anchor.TransformPoint(new Vector2(anchor.width * .5f, 0), detail).x;
            width = Math.Min(width, anchor.width - 12f);
            if (width <= 0) { if (detailMap != null) detailMap.visible = false; return; }
            float x = center - width * .5f;
            float y = (top + bottom - height) * .5f;
            if (detailMap == null)
            {
                detailMap = Label(detail, x, y, width, height, text, 17, 0x38384B, true, true);
                detailMap.name = "ReplayByCodeRecordMap";
                detailMap.autoSize = AutoSizeType.Shrink;
            }
            if (detailMap.width != width || detailMap.height != height) detailMap.SetSize(width, height);
            if (detailMap.x != x || detailMap.y != y) detailMap.SetXY(x, y);
            if (detailMap.touchable) detailMap.touchable = false;
            if (detailMap.text != text) detailMap.text = text;
            if (!detailMap.visible) detailMap.visible = true;
        }

        private MapSummary ResolveRecordMap(BattleShortRecord record, string code, bool history)
        {
            var info = LookupMap(code, record);
            if (history && info == null && record.Type == BattleShortRecordType.Battle && mapMisses.ContainsKey(code))
                RequestOpening(code, record.MapType);
            return info;
        }

        // The profile already contains the game's time-sorted history. Use the
        // same visibility rule as AccountInfoWindow.RefreshFightRecord without
        // selecting a tab, creating rows or fetching a second player profile.
        private const int PrefetchRows = 8;
        private void PrefetchRecordMaps(UI.AccountInfoWindow account)
        {
            var career = RankSource.Career?.GetValue(account) as PlayerCareer;
            var records = career?.Records;
            if (records == null || records.Count == 0 || career.playerId <= 0) return;
            if (!career.isShowFight && CurrentGame()?.account?.IsSelf(career.playerId) != true) return;
            int count = Math.Min(PrefetchRows, records.Count);
            for (int i = 0; i < count; ++i)
            {
                var record = records[i];
                if (record == null || record.Type != BattleShortRecordType.Battle || !MapSummary.IsPve(record.MapType)) continue;
                string code = Rules.Parse(record.ReplayId);
                if (code == null || code != record.ReplayId) continue;
                ResolveRecordMap(record, code, true);
            }
        }

        private void SyncRecordMaps(UI.AccountInfoWindow account, UI.UIAccountInfoWindow window)
        {
            try
            {
                var main = window?.com_Main;
                var list = main?.list_FightData;
                int tab = main?.dataType?.selectedIndex ?? -1;
                bool showingProfile = account != null && Drawn(main);
                foreach (var work in openings) work.Seen = false;
                // During the switch to history the native list may still be
                // empty or hidden. Keep the same in-flight requests alive.
                if (showingProfile && (tab == 0 || (tab == 1 && (!Drawn(list) || list.numChildren == 0))))
                {
                    if (mapLabels.Count != 0 || detailMap != null) ClearMapLabels();
                    PrefetchRecordMaps(account);
                    CancelOpeningRequests(true);
                    return;
                }
                if ((tab != 1 && tab != 2) || !showingProfile || !Drawn(list))
                {
                    CancelOpeningRequests();
                    FlushMapHistory();
                    if (mapLabels.Count != 0 || detailMap != null) ClearMapLabels();
                    return;
                }
                bool busy;
                var detail = VisibleFight(window, out busy);
                var selected = !busy && detail != null && Drawn(detail.txt_ReplayId) && Drawn(detail.com_FirstLabel)
                    ? Rules.Parse(detail.txt_ReplayId.text) : null;
                foreach (var label in mapLabels) label.Seen = false;
                // A virtual list can recycle the selected row while the card is still
                // open. Its own decimal replay code remains the identity of the card.
                bool inList = false;
                string detailCaption = null;
                for (int i = 0; i < list.numChildren; ++i)
                {
                    var row = list.GetChildAt(i) as FightRow;
                    if (!Drawn(row) || row.Record == null || !Drawn(row.txt_MapMode)) continue;
                    var record = row.Record;
                    if (!MapSummary.IsPve(record.MapType))
                    {
                        if (selected != null && record.ReplayId == selected) inList = true;
                        continue;
                    }
                    string code = Rules.Parse(record.ReplayId);
                    if (code == null || code != record.ReplayId) continue;
                    if (selected != code && !list.IsChildInView(row)) continue;
                    string caption = MapCaption(ResolveRecordMap(record, code, tab == 1));
                    if (selected == code) { inList = true; detailCaption = caption; }
                    if (caption != null) UpdateModeLabel(row, caption);
                }
                if (!inList && selected != null)
                {
                    detailCaption = MapCaption(LookupMap(selected, null));
                    if (tab == 1)
                        foreach (var work in openings) if (work.Code == selected) work.Seen = true;
                }
                CancelOpeningRequests(true);
                ReleaseModeLabels(false);
                ShowDetailMap(detail, detailCaption);
            }
            catch (Exception e)
            {
                CancelOpeningRequests();
                ClearMapLabels();
                MapWarning(e);
            }
        }
    }
}
