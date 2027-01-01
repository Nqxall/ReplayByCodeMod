using System;
using System.Runtime.CompilerServices;
using FairyGUI;

namespace ReplayByCodeMod
{
    using System.Collections.Generic;

    public sealed partial class ReplayController
    {
        private int PageSize = 4;
        private EventCallback0 refreshList;
        private Bookmarks saved;
        private int pageIndex;
        private GComponent menu;
        private EventCallback0 menuAction;
        private GTextField entryPrompt;
        private string previewCode;
        private long previewAfter;
        private readonly List<SavedMapRow> savedMaps = new List<SavedMapRow>();
        private bool savedMapsPending;
        private string EntryHelp { get { return saved == null || saved.Count == 0 ? "输入或粘贴对局码，再点「打开回放」。" : Help; } }

        // Event handlers only queue work. Swap forms after the current input
        // event has finished propagating and the host is still in front.
        private void QueueMenu(EventCallback0 action)
        {
            if (phase == Phase.Idle && !disposed && !dismiss && !submit && panel != null &&
                menuAction == null) menuAction = action;
        }

        private void Form(string title, int height)
        {
            ClearPanelPreviews();
            if (pane != null && !pane.isDisposed)
            {
                pane.RemoveFromParent();
                pane.Dispose();
            }
            lastWidth = lastHeight = -1f;
            play = menu = null;
            playText = hint = entryPrompt = null;
            input = null;
            menuAction = null;
            refreshList = null;
            submit = false;
            pane = new GComponent();
            pane.name = "ReplayByCodeForm";
            pane.SetSize(652, height);
            pane.opaque = true;
            panel.AddChild(pane);
            Shape(pane, 0, 0, 652, height, 24, 0x526793);
            Shape(pane, 2, 2, 648, height - 4, 22, 0x182540);
            Shape(pane, 32, 30, 7, 27, 3, 0x66E0C3);
            Label(pane, 53, 17, 440, 53, title, 30, 0xFFFFFF, false, true);
            // Keep Close outside the menu so it stays available during a download.
            GTextField closeText;
            Button(pane, 496, 17, 124, TouchMode ? "关闭" : "Esc  关闭", 0x334766, 0xEDF4FF,
                   QueueClose, out closeText, 50, 20).name = "Close";
            LayoutEditor();
        }

        // FairyGUI's native prompt disappears as soon as the field receives
        // focus. Keep a separate, non-interactive label behind the caret.
        private void RefreshEntryPrompt()
        {
            if (input == null || input.isDisposed || entryPrompt == null || entryPrompt.isDisposed) return;
            bool empty = String.IsNullOrWhiteSpace(input.text);
            if (empty)
            {
                // The IME may be rendering a composition before input.text changes.
                var editing = input.inputTextField;
                if (editing != null && editing.textField != null)
                    empty = String.IsNullOrWhiteSpace(editing.textField.text);
            }
            if (entryPrompt.visible != empty) entryPrompt.visible = empty;
        }

        private void EntryBox(int y, string prompt, string value, int max, int size, EventCallback0 enter,
                              int width = 588)
        {
            Shape(pane, 32, y, width, 60, 11, 0xF1F6FF);
            entryPrompt = Label(pane, 51, y + 3, width - 34, 54, prompt, 21, 0x5B708C, false, false);
            entryPrompt.name = "EntryPrompt";
            input = new GTextInput();
            input.autoSize = AutoSizeType.None;
            input.singleLine = true;
            input.SubmitOnEnter = true;
            input.SetSize(width - 31, 54);
            input.SetXY(47, y + 3);
            input.verticalAlign = VertAlignType.Middle;
            Style(input, size, 0x152D50, false);
            input.name = "EntryInput";
            input.maxLength = max;
            if (!string.IsNullOrEmpty(value)) input.text = value;
            input.onSubmit.Add(enter);
            input.onChanged.Add(RefreshEntryPrompt);
            pane.AddChild(input);
            RefreshEntryPrompt();
        }

        private void ShowMain(string code, bool focus)
        {
            int count = saved == null ? 0 : saved.Count;
            int pages = Math.Max(1, (count + PageSize - 1) / PageSize);
            pageIndex = Math.Max(0, Math.Min(pageIndex, pages - 1));
            Form("回放功能增强", count == 0 ? 382 : 346 + 76 * Math.Min(count, PageSize));
            refreshList = delegate { ShowMain(input.text, false); };
            EntryBox(78, "输入对局码", code, 128, 27, QueuePlay, 456);
            hint = Label(pane, 32, 139, 588, 48, EntryHelp, 18, 0xCFDAEE, false, false);
            hint.name = "CodeHint";
            hint.singleLine = false;
            menu = new GComponent();
            menu.name = "SavedReplays";
            menu.SetSize(652, pane.height);
            menu.opaque = false;
            pane.AddChild(menu);
            GTextField label;
            Button(menu, 500, 78, 120, "粘贴", 0x345579, 0xEDF4FF,
                   delegate { QueueMenu(PasteCode); }, out label, 60, 22).name = "PasteCode";
            Button(menu, 316, 20, 146, "本地回放", 0x314E70, 0xAAFFEC,
                   delegate { QueueMenu(BrowseLocal); }, out label, 44, 19).name = "BrowseLocal";
            const int actionWidth = (588 - 12) / 2;
            var save = Button(menu, 32, 190, actionWidth, "保存对局码", 0xFFCA56, 0x312407,
                              delegate { QueueMenu(SaveInput); }, out label, 52, 21);
            save.name = "SaveInput";
            if (saved == null) { save.touchable = false; save.alpha = 0.5f; }
            Shape(menu, 32, 264, 588, 2, 1, 0x354A70);
            Label(menu, 32, 274, 260, 44, saved == null ? "已保存列表不可用" : "已保存  " + count, 23, 0xFFFFFF, false, true);
            if (count == 0)
            {
                string empty = saved == null ? "读取失败，原有记录未改动。仍可手动查看回放。" :
                                             "在战绩或回放详情里点对局码左侧的书签，就能收藏这局。";
                Label(menu, 32, 315, 588, 41, empty, 19, saved == null ? 0xFFB59C : 0xAEC1E0, false, false);
            }
            else
            {
                if (pages > 1)
                {
                    Label(menu, 398, 275, 116, 42, (pageIndex + 1) + " / " + pages, 19, 0xCFDAEE, true, false);
                    if (pageIndex > 0)
                        Button(menu, 300, 276, 96, "上一页", 0x334766, 0xEDF4FF,
                            delegate { QueueMenu(delegate { pageIndex--; ShowMain(input.text, false); }); },
                            out label, 40, 18).name = "PrevPage";
                    if (pageIndex + 1 < pages)
                        Button(menu, 516, 276, 104, "下一页", 0x334766, 0xEDF4FF,
                            delegate { QueueMenu(delegate { pageIndex++; ShowMain(input.text, false); }); },
                            out label, 40, 18).name = "NextPage";
                }
                int first = pageIndex * PageSize;
                for (int i = first; i < Math.Min(count, first + PageSize); i++)
                    SavedRow(i - first, saved.Code(i), saved.Note(i));
            }
            play = Button(pane, 32 + actionWidth + 12, 190, actionWidth, "打开回放", 0x66E0C3, 0x102E34,
                          QueuePlay, out playText, 52, 22);
            play.name = "OpenReplay";
            input.onChanged.Add(EntryCodeChanged);
            if (!String.IsNullOrEmpty(code)) EntryCodeChanged();
            RefreshSavedMaps();
            if (focus) FocusInput();
        }

        // Only the main form subscribes. Keyboard / IME edits can arrive one
        // digit at a time, whereas the Paste button already has a whole code.
        private void EntryCodeChanged()
        {
            if (play == null || input == null || input.isDisposed || !input.editable) return;
            QueueEntryPreview(false);
        }

        private void QueueEntryPreview(bool pasted)
        {
            string code = showRecordMap ? Rules.Parse(input.text) : null;
            if (code != null && previewCode == code)
            {
                // FairyGUI can also report the programmatic paste as an edit.
                if (pasted) previewAfter = 0;
                return;
            }
            CancelEntryPreview();
            hint.color = Ink(0xCFDAEE);
            hint.text = pasted ? "已粘贴对局码，可打开回放或保存。" : EntryHelp;
            previewCode = code;
            if (previewCode == null) return;
            previewAfter = pasted ? 0 : DateTime.UtcNow.AddMilliseconds(400).Ticks;
            if (pasted) UpdateEntryPreview();
        }

        private void ClearPanelPreviews()
        {
            CancelEntryPreview(true);
            savedMaps.Clear();
            savedMapsPending = false;
        }

        private void CancelEntryPreview(bool includeSaved = false)
        {
            string code = previewCode;
            previewCode = null;
            if (!includeSaved)
            {
                if (code == null) return;
                foreach (var row in savedMaps)
                    if (row.Pending && row.Code == code) return;
            }
            // Profile requests have a known mode and belong to the underlying list.
            for (int i = openings.Count - 1; i >= 0; --i)
            {
                var item = openings[i];
                if (item.Mode != MapSummary.UnknownMode || (!includeSaved && item.Code != code)) continue;
                openings.RemoveAt(i);
                item.Close();
            }
        }

        // The input and visible bookmarks share one file reader, cache and
        // request per code. A completed lookup may have no usable caption.
        private bool FinishMapPreview(string code, bool savedRow, out string caption)
        {
            caption = null;
            if (probe != null && probe.Code == code) return false;
            foreach (var work in openings) if (work.Code == code) return false;
            try
            {
                var info = LookupMap(code, null, true);
                if (info != null)
                {
                    caption = MapCaption(info);
                    return true;
                }
                if (!mapMisses.ContainsKey(code) || (probe != null && probe.Code == code)) return false;
                if (!onlineRecordMap) return true;
                // Leave one of the two slots free for the user's next paste.
                if ((savedRow && openings.Count != 0) || !CanInteract()) return false;
                return !RequestOpening(code, MapSummary.UnknownMode);
            }
            catch (Exception e) { MapWarning(e); return true; }
        }

        private void UpdateEntryPreview()
        {
            string code = previewCode;
            if (code == null || DateTime.UtcNow.Ticks < previewAfter) return;
            if (!FinishMapPreview(code, false, out var title))
            {
                const string pending = "正在查询地图…";
                if (hint.text != pending) hint.text = pending;
                return;
            }
            if (Rules.Parse(input.text) != code) { EntryCodeChanged(); return; }
            if (String.IsNullOrWhiteSpace(title))
                Feedback(onlineRecordMap ? "暂未查到地图信息，仍可尝试打开回放。" : "本地没有地图信息，仍可尝试打开回放。", false);
            else
            {
                Feedback(title, false);
                hint.color = Ink(0x77E5CF);
            }
        }

        // Use the same Unity IMGUI paste path that FairyGUI uses for Ctrl+V.
        // Inspect the clipboard only on an explicit click and never log its contents.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ReadClipboardCode()
        {
            var editor = new UnityEngine.TextEditor { text = String.Empty, multiline = true };
            editor.Paste();
            return Rules.Parse(editor.text);
        }

        private void PasteCode()
        {
            if (input == null || input.isDisposed || !input.editable || play == null) return;
            string code;
            try { code = ReadClipboardCode(); }
            catch (Exception)
            {
                Feedback("无法读取剪贴板，请在输入框中手动粘贴。", true);
                return;
            }
            if (code == null)
            {
                Feedback("剪贴板里没有有效的纯数字对局码，已保留原输入。", true);
                return;
            }
            input.text = code;
            RefreshEntryPrompt();
            QueueEntryPreview(true);
        }

        private void SaveInput()
        {
            string code = Rules.Parse(input.text);
            if (code == null) { Feedback("请先输入纯数字对局码。", true); return; }
            if (saved != null) ShowNote(code);
        }

        private static string ShortNote(string note, int limit = 16)
        {
            if (string.IsNullOrEmpty(note)) return "无备注";
            if (note.Length <= limit) return note;
            int take = char.IsHighSurrogate(note[limit - 1]) ? limit - 1 : limit;
            return note.Substring(0, take) + "…";
        }

        private void BrowseLocal()
        {
            try
            {
                var codes = LocalReplays.ListCodes();
                ShowLocal(codes, 0, input.text);
            }
            catch (Exception e)
            {
                Log.Warn("读取本地回放目录失败：" + e.GetType().Name);
                ShowMain("", false);
                Feedback("无法读取本地回放目录，请检查文件访问权限。", true);
            }
        }

        private void ShowLocal(List<string> codes, int page, string original)
        {
            int pages = Math.Max(1, (codes.Count + PageSize - 1) / PageSize);
            page = Math.Max(0, Math.Min(page, pages - 1));
            Form("本地回放", codes.Count == 0 ? 300 : 222 + 76 * PageSize);
            refreshList = delegate { ShowLocal(codes, page, original); };
            Label(pane, 32, 72, 586, 38, "原生保存和独立备份  ·  共 " + codes.Count + " 局", 19, 0xBBCEE9, false, false);
            menu = new GComponent();
            menu.SetSize(652, pane.height);
            menu.opaque = false;
            pane.AddChild(menu);
            if (codes.Count == 0)
                Label(menu, 32, 123, 588, 52, "没有找到本地文件。可以先用对局码保存回放。", 20, 0xEDF4FF, false, false);
            for (int i = page * PageSize; i < Math.Min(codes.Count, (page + 1) * PageSize); i++)
            {
                string code = codes[i];
                int index = saved == null ? -1 : saved.Find(code);
                string note = index < 0 ? null : saved.Note(index);
                SavedRow(i % PageSize, code, note, delegate { ShowLocal(codes, page, original); });
            }
            GTextField label;
            int y = codes.Count == 0 ? 217 : 136 + 76 * PageSize;
            Button(pane, 32, y, 156, "返回", 0x334766, 0xEDF4FF,
                   delegate { QueueMenu(delegate { ShowMain(original, false); }); }, out label, 52, 20).name = "BackLocal";
            if (pages <= 1) return;
            Label(pane, 375, y, 131, 52, (page + 1) + " / " + pages, 19, 0xCFDAEE, true, false);
            if (page > 0)
                Button(pane, 260, y, 112, "上一页", 0x334766, 0xEDF4FF,
                       delegate { QueueMenu(delegate { ShowLocal(codes, page - 1, original); }); }, out label, 52, 19).name = "PrevLocal";
            if (page + 1 < pages)
                Button(pane, 508, y, 112, "下一页", 0x334766, 0xEDF4FF,
                       delegate { QueueMenu(delegate { ShowLocal(codes, page + 1, original); }); }, out label, 52, 19).name = "NextLocal";
        }

        private sealed class SavedMapRow
        {
            internal string Code, Title;
            internal GTextField Note, Map;
            internal bool Pending;

            internal void Display(string caption)
            {
                bool hasMap = !String.IsNullOrWhiteSpace(caption);
                Map.visible = hasMap;
                Map.text = hasMap ? caption : "";
                // Measure at full width before FairyGUI shrinks a long note.
                Note.SetSize(386, 32);
                Note.text = Title;
                if (!hasMap) return;
                if (Note.textWidth > 176) Note.text = ShortNote(Title, 8);
                Note.SetSize(176, 32);
            }
        }

        private void RefreshSavedMaps()
        {
            savedMapsPending = false;
            if (savedMaps.Count == 0) return;
            if (showRecordMap) LoadMapHistory();
            foreach (var row in savedMaps)
            {
                row.Pending = showRecordMap && !mapSummaries.ContainsKey(row.Code);
                savedMapsPending |= row.Pending;
                row.Display(showRecordMap && !row.Pending ? MapCaption(mapSummaries[row.Code]) : null);
            }
        }

        private void UpdateSavedMaps()
        {
            if (!savedMapsPending) return;
            savedMapsPending = false;
            foreach (var row in savedMaps)
            {
                if (!row.Pending || row.Map.isDisposed) continue;
                if (FinishMapPreview(row.Code, true, out var caption))
                {
                    row.Pending = false;
                    if (caption != null) row.Display(caption);
                }
                else savedMapsPending = true;
            }
        }

        private void SavedRow(int row, string code, string note, EventCallback0 back = null)
        {
            bool localRow = back != null;
            int y = (localRow ? 120 : 326) + row * 76;
            var watch = new GComponent();
            watch.name = "SavedWatch" + row;
            watch.SetXY(32, y);
            watch.SetSize(480, 66);
            watch.opaque = true;
            menu.AddChild(watch);
            Shape(watch, 0, 0, 480, 66, 10, 0x243758);
            string title = localRow && String.IsNullOrEmpty(note) ? LocalReplays.Description(code) : ShortNote(note);
            var heading = Label(watch, 15, 3, 386, 32, title, 20, 0xFFFFFF, false, true);
            Label(watch, 15, 33, 386, 28, code, code.Length > 25 ? 15 : 18, 0xBBCDE7, false, false);
            Label(watch, 405, 0, 70, 66, !localRow && IsLocal(code) ? "本地" : "查看", 19, 0x77E5CF, true, true);
            if (!localRow)
            {
                var map = Label(watch, 203, 3, 198, 32, "", 18, 0xAFD9FF, false, false);
                map.name = "SavedMap" + row;
                map.align = AlignType.Right;
                map.autoSize = heading.autoSize = AutoSizeType.Shrink;
                savedMaps.Add(new SavedMapRow { Code = code, Title = title, Note = heading, Map = map });
            }
            watch.onClick.Add(delegate() {
                QueueMenu(delegate {
                    if (localRow) ShowMain(code, false);
                    else input.text = code;
                    BeginLoad(code, false, localRow, back);
                });
            });
            GTextField label;
            if (saved == null) return;
            Button(menu, 522, y, 98, localRow && saved.Find(code) < 0 ? "保存" : "编辑", 0x334766, 0xEDF4FF,
                   delegate { QueueMenu(delegate { ShowNote(code, back); }); }, out label, 66, 19).name = "SavedEdit" + row;
        }

        private void ShowNote(string code, EventCallback0 back = null)
        {
            int index = saved.Find(code);
            bool existing = index >= 0;
            string original = input == null ? null : input.text;
            Form(existing ? "编辑对局备注" : "保存对局码", 354);
            Label(pane, 32, 74, 588, 43, "对局码   " + code, code.Length > 25 ? 20 : 24, 0xA7F0E3, false, true);
            bool download = true;
            EventCallback0 commit = delegate {
                try { saved.Save(code, input.text); }
                catch (ArgumentException) { Feedback("请填写不超过 40 字的单行备注。", true); return; }
                catch (Exception e) { WriteFailure(e); return; }
                pageIndex = 0;
                ShowMain(original, false);
                if (download) SaveFile(code);
                else Feedback(existing ? "备注已更新，记录已置顶。" : "对局码和备注已保存。", false);
            };
            string prompt = "输入备注（留空默认「" + saved.DefaultNote(code) + "」，最多 40 字）";
            EntryBox(131, prompt, existing ? saved.Note(index) : "", 40, 23,
                     delegate { QueueMenu(commit); });
            bool local = LocalReplays.Archived(code);
            bool native = !local && IsLocal(code);
            hint = Label(pane, 32, 196, 588, 56, local ? "独立备份已存在，不会重复下载。" :
                native ? "将从游戏原生保存的文件创建一份独立备份。" :
                "可只存号码，也可下载回放。下载失败仍保留备注。", 19, 0xCFDAEE, false, false);
            hint.singleLine = false;
            GTextField label;
            if (existing)
            {
                bool confirm = false;
                GTextField removeText = null;
                EventCallback0 remove = delegate {
                    if (!confirm)
                    {
                        confirm = true;
                        removeText.text = "确认删除";
                        Feedback("再次点击确认删除。原生文件和备份都会保留。", true);
                        return;
                    }
                    try { saved.Remove(code); }
                    catch (Exception e) { WriteFailure(e); return; }
                    ShowMain(original, false);
                    Feedback("已从列表删除这条记录。", false);
                };
                Button(pane, 32, 268, 144, "删除", 0x693D53, 0xFFD5DB,
                       delegate { QueueMenu(remove); }, out removeText, 55, 20).name = "DeleteNote";
            }
            EventCallback0 cancel = delegate {
                if (back != null) back();
                else ShowMain(original, false);
            };
            int start = existing ? 186 : 32;
            Button(pane, start, 268, local ? 130 : 92, "取消", 0x334766, 0xEDF4FF,
                   delegate { QueueMenu(cancel); }, out label, 55, 20).name = "CancelNote";
            if (!local)
            {
                Button(pane, start + 102, 268, 136, "只存号码", 0x334766, 0xEDF4FF,
                    delegate { QueueMenu(delegate { download = false; commit(); download = true; }); },
                    out label, 55, 19).name = "CodeOnly";
            }
            int left = start + (local ? 140 : 248);
            Button(pane, left, 268, 620 - left, local ? "确认保存" : native ? "保存并备份" : "保存并下载",
                   0x66E0C3, 0x102E34, delegate { QueueMenu(commit); }, out label, 55, 21).name = "CommitNote";
            FocusInput();
        }

        private void WriteFailure(Exception e)
        {
            Log.Warn("无法写入对局码列表：" + e.GetType().Name);
            Feedback("写入失败，请保留备注并重新打开列表后再试。", true);
        }
    }
}
