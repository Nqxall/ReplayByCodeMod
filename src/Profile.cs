using System;
using System.Runtime.CompilerServices;
using FairyGUI;
using GameLogic;
using UnityEngine;
using Account = UI.AccountInfoWindow;

namespace ReplayByCodeMod
{
    using System.Reflection;

    public sealed partial class ReplayController
    {
        // The displayed number belongs to the detail card, not the list index.
        // Never resolve it from a player ID or an extra history request.
        private enum DetailAction { None, Copy, Bookmark, Unbookmark, Download, Watch, Legacy }
        private GComponent actions;
        private BookmarkButton bookmarkButton;
        private Bookmarks cardBookmarks;
        private UI.UIAccountInfo_Button_Replay legacyPlay;
        private readonly System.Collections.Generic.List<ColorFilter> legacyTints =
            new System.Collections.Generic.List<ColorFilter>();
        private Controller legacyState;
        private bool legacyWasGray, legacyWasTouchable, warnedTint;
        private GuestControls guest;
        private Stage profileStage;
        private Account cardOwner;
        private UI.UIAccountInfo_Com_FightInfo card;
        private string displayedCode, pendingCode;
        private DetailAction pendingAction;
        private bool warnedCard;

        private static bool NativeActions(UI.UIAccountInfo_Com_FightInfo view)
        {
            return view.btn_ReplayPlay != null && !view.btn_ReplayPlay.isDisposed && view.btn_ReplayPlay.visible;
        }

        private void WatchProfileStage(Stage next)
        {
            if (profileStage == next) return;
            if (profileStage != null) profileStage.beforeUpdate -= BeforeProfileDraw;
            profileStage = null;
            if (next == null || next.isDisposed) return;
            next.beforeUpdate += BeforeProfileDraw;
            profileStage = next;
        }

        // ShowFightRank can finish after the mod's Update. Its callback opens
        // the card BEFORE writing the ID and hiding all three native controls.
        // FairyGUI calls beforeUpdate after input and before drawing that frame.
        private void BeforeProfileDraw()
        {
            if (disposed || !enabled || !CanOpen || launcher == null || launcher.isDisposed) return;
            try
            {
                var window = launcher.parent as UI.UIAccountInfoWindow;
                var main = window?.com_Main;
                if (main == null || main.isDisposed || main.list_FightData == null || main.list_FightData.isDisposed) return;
                var view = main.com_Fight;
                bool history = main.dataType?.selectedIndex == 1 && main.showFight?.selectedIndex == 1 &&
                               view != null && !view.isDisposed && view.visible;
                if (guest == null)
                {
                    if (!history || NativeActions(view) || !main.list_FightData.touchable) return;
                }
                else if (history && view == card && guest.Visible && !guest.Reused && !guest.Dirty &&
                         actions != null && !actions.isDisposed && view.txt_ReplayId != null &&
                         actions.alpha == view.alpha * view.txt_ReplayId.alpha)
                {
                    if (!main.list_FightData.touchable && displayedCode == null) return;
                    if (main.list_FightData.touchable && displayedCode != null && displayedCode == view.txt_ReplayId.text)
                        return;
                }

                var account = window.parent as Account;
                if (ProfileContent(account) != window || Front() != account) return;
                // Only reconcile UI state here. Clicks still go through the
                // normal owner, selection and readiness checks in CheckEntry.
                SyncActions(account, window);
            }
            catch (Exception e)
            {
                if (!warnedCard) Log.Warn("绘制前同步战绩按钮失败：" + e.GetType().Name);
                warnedCard = true;
            }
        }

        private static UI.UIAccountInfo_Com_FightInfo VisibleFight(GComponent content, out bool listBusy,
                                                                   bool includeFade = false)
        {
            listBusy = false;
            var win = content as UI.UIAccountInfoWindow;
            if (win == null) return null;
            var main = win.com_Main;
            if (main == null || main.isDisposed || !main.visible || !main.onStage ||
                main.showFight == null || main.showFight.selectedIndex != 1 ||
                main.list_FightData == null || main.list_FightData.isDisposed) return null;
            var view = main.com_Fight;
            if (view == null || view.isDisposed || !view.visible || !view.onStage || (!includeFade && view.alpha <= 0.001f))
                return null;
            // History locks the list while the previous card remains visible.
            // Local replays finish the same operation within one game update.
            listBusy = !main.list_FightData.touchable;
            return view;
        }

        private void RemoveActions()
        {
            RemoveLegacyPlay();
            if (guest != null) guest.Detach(true);
            guest = null;
            GComponent old = actions;
            actions = null;
            bookmarkButton = null;
            cardBookmarks = null;
            cardOwner = null;
            card = null;
            displayedCode = pendingCode = null;
            pendingAction = DetailAction.None;
            if (old != null && !old.isDisposed)
            {
                old.RemoveFromParent();
                old.Dispose();
            }
        }

        private void RemoveLegacyPlay()
        {
            if (pendingAction == DetailAction.Legacy)
            {
                pendingAction = DetailAction.None;
                pendingCode = null;
            }
            var button = legacyPlay;
            legacyPlay = null;
            if (button != null && !button.isDisposed)
            {
                var display = button.displayObject;
                display.onClick.RemoveCapture(OnLegacyPlay);
                if (!legacyWasTouchable) display.touchable = !button.grayed && button.touchable;
                // The game may already have reused this button for a current replay.
                if (button.grayed)
                {
                    if (legacyWasGray) display.grayed = true;
                    if (legacyState != null) legacyState.selectedPage = "disabled";
                }
            }
            legacyState = null;
            foreach (var tint in legacyTints)
            {
                var target = tint.target;
                if (target != null && !target.isDisposed && target.filter == tint)
                    target.filter = null;
            }
            legacyTints.Clear();
        }

        // Only tint the native background artwork. Text, strokes and layout
        // stay under the game's control, including while the button is pressed.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void TintLegacyPlay(GComponent group)
        {
            for (int i = 0; i < group.numChildren; ++i)
            {
                var child = group.GetChildAt(i);
                if (child is GTextField) continue;
                if (!(child is GImage || child is GMovieClip || child is GLoader || child is GGraph))
                {
                    if (child is GComponent nested) TintLegacyPlay(nested);
                    continue;
                }
                var loader = child as GLoader;
                var target = loader == null ? child.displayObject : loader.image;
                if (target == null || target.isDisposed || target.filter != null) continue;
                var tint = new ColorFilter();
                tint.Tint(Ink(0xB073FF), 1f);
                legacyTints.Add(tint);
                target.filter = tint;
            }
        }

        private void SyncLegacyPlay(bool listBusy)
        {
            var button = card.btn_ReplayPlay;
            bool legacy = NativeActions(card) && button.grayed && button.onStage &&
                          button.parent != null && button.alpha > 0.001f;
            if (legacyPlay != null && (!legacy || legacyPlay != button)) RemoveLegacyPlay();
            if (!legacy || (listBusy && legacyPlay == null)) return;

            var display = button.displayObject;
            if (legacyPlay == null)
            {
                legacyPlay = button;
                legacyWasGray = display.grayed;
                legacyWasTouchable = display.touchable;
                // RefreshRecordOperation replaces button.onClick on each selection.
                // Capture the native display's click without replacing that handler.
                if (guest == null) display.onClick.AddCapture(OnLegacyPlay);
                var states = button.GetController("button");
                if (states != null && states.HasPage("disabled") && states.HasPage("up"))
                    legacyState = states;
                try { TintLegacyPlay(button); }
                catch (Exception e)
                {
                    if (!warnedTint) Log.Warn("旧版播放按钮调色失败，保留原生样式和试播入口。" + e.GetType().Name);
                    warnedTint = true;
                }
            }
            // Preserve the game's version flag so a reused button can be
            // recognized immediately. Only remove the visual gray effect.
            if (display.grayed) display.grayed = false;
            if (!legacyWasTouchable) display.touchable = !listBusy && actions.touchable;
            if (legacyState != null)
            {
                if (legacyState.selectedPage == "disabled") legacyState.selectedPage = "up";
                else if (legacyState.selectedPage == "selectedDisabled" && legacyState.HasPage("down"))
                    legacyState.selectedPage = "down";
            }
        }

        private void OnLegacyPlay(EventContext context)
        {
            var button = legacyPlay;
            if (button == null || button.isDisposed || !button.grayed || context.sender != button.displayObject)
                return;
            context.StopPropagation();
            if (button == card.btn_ReplayPlay && button.visible && button.onStage)
                QueueDetail(DetailAction.Legacy);
        }

        // RefreshRecordOperation hides these controls on other profiles and
        // skips installing handlers. A previous profile's handlers can remain
        // on the same objects, so capture clicks without replacing onClick.
        private sealed class GuestControls
        {
            private readonly ReplayController owner;
            private readonly UI.UIAccountInfo_Button_Replay play, save;
            private readonly GComponent copy;
            private readonly bool playGray, saveGray, saveVisible, copyVisible;
            private readonly int saveType;
            private readonly PlayerCareer career;
            private readonly long playerId;
            internal bool Dirty;
            internal bool Reused { get { return career.playerId != playerId || !career.isShowFight; } }
            internal bool Visible { get { return play.visible && save.visible && copy.visible; } }
            internal bool BoundTo(PlayerCareer profile) { return profile == career && !Reused; }

            internal void Reveal()
            {
                play.visible = save.visible = copy.visible = true;
            }

            internal GuestControls(ReplayController owner, PlayerCareer profile)
            {
                this.owner = owner;
                career = profile;
                playerId = profile.playerId;
                play = owner.card.btn_ReplayPlay;
                save = owner.card.btn_ReplaySave;
                copy = owner.card.btn_CopyReplayId;
                playGray = play.grayed;
                saveGray = save.grayed;
                saveVisible = save.visible;
                copyVisible = copy.visible;
                saveType = save.type.selectedIndex;
            }

            internal void Attach()
            {
                play.displayObject.onClick.AddCapture(OnClick);
                save.displayObject.onClick.AddCapture(OnClick);
                copy.displayObject.onClick.AddCapture(OnClick);
            }

            internal void Detach(bool restore)
            {
                if (!play.isDisposed) play.displayObject.onClick.RemoveCapture(OnClick);
                if (!save.isDisposed) save.displayObject.onClick.RemoveCapture(OnClick);
                if (!copy.isDisposed) copy.displayObject.onClick.RemoveCapture(OnClick);
                if (!restore) return;
                if (!play.isDisposed) { play.visible = false; play.grayed = playGray; }
                if (!save.isDisposed)
                {
                    save.visible = saveVisible;
                    save.grayed = saveGray;
                    save.type.selectedIndex = saveType;
                }
                if (!copy.isDisposed) copy.visible = copyVisible;
            }

            internal void Show(BattleShortRecord record, string code)
            {
                // The native save controller uses 0 for Save and 3 for Saved.
                // Page 2 (Delete) belongs exclusively to the local replay tab.
                bool cached = CurrentGame()?.replay?.IsReplayCached(code) == true;
                bool legacy = record != null && !record.IsValidVersion();
                save.type.selectedIndex = cached ? 3 : 0;
                save.grayed = !cached && (record == null || legacy);
                play.grayed = legacy;
                Reveal();
                Dirty = false;
            }

            private void OnClick(EventContext context)
            {
                context.StopPropagation();
                if (owner.guest != this || Reused) return;
                if (context.sender == copy.displayObject && Drawn(copy)) owner.QueueDetail(DetailAction.Copy);
                else if (context.sender == save.displayObject && Drawn(save) && save.type.selectedIndex == 0)
                    owner.QueueDetail(DetailAction.Download);
                else if (context.sender == play.displayObject && Drawn(play))
                    owner.QueueDetail(play.grayed ? DetailAction.Legacy : DetailAction.Watch);
            }
        }

        private static BattleShortRecord FindRecord(PlayerCareer career, string code)
        {
            var records = career?.Records;
            if (records == null) return null;
            foreach (var record in records)
                if (record != null && record.Type == BattleShortRecordType.Battle && record.ReplayId == code)
                    return record;
            return null;
        }

        private void SyncGuestControls(UI.UIAccountInfoWindow window, string code)
        {
            bool visible = NativeActions(card);
            bool local = window.com_Main.dataType?.selectedIndex == 2;
            if (guest == null && (visible || local)) return;
            bool unchanged = guest != null && guest.Visible && !guest.Reused && !local && !guest.Dirty && displayedCode == code;
            if (unchanged && pendingAction == DetailAction.None) return;
            var career = RankSource.Career?.GetValue(cardOwner) as PlayerCareer;
            bool? self = career != null && career.playerId > 0 ? CurrentGame()?.account?.IsSelf(career.playerId) : null;
            bool other = !local && self == false && career.isShowFight;
            if (guest != null && (!other || !guest.BoundTo(career)))
            {
                RemoveLegacyPlay();
                // The game may already have rebound the same objects to the
                // viewer's own record, including the local Delete state.
                guest.Detach(!visible || (!local && self != true));
                guest = null;
                pendingAction = DetailAction.None;
                pendingCode = null;
            }
            if (!other) return;
            if (unchanged && guest != null) return;
            if (guest == null)
            {
                if (card.btn_ReplayPlay == null || card.btn_ReplayPlay.isDisposed ||
                    card.btn_ReplaySave == null || card.btn_ReplaySave.isDisposed || card.btn_ReplaySave.type == null ||
                    card.btn_CopyReplayId == null || card.btn_CopyReplayId.isDisposed) return;
                RemoveLegacyPlay();
                guest = new GuestControls(this, career);
                guest.Attach();
            }
            guest.Show(FindRecord(career, code), code);
        }

        // Keep the full 44 x 52 target. The artwork ends 32 units from the
        // card's left edge, leaving the native number and copy icon alone.
        private sealed class BookmarkButton
        {
            private const int RibbonX = 6, RibbonY = 6, Fold = 5;
            private static readonly Vector2[] Ribbon = {
                new Vector2(0, 5), new Vector2(1, 2), new Vector2(4, 1),
                new Vector2(12, 0), new Vector2(20, 1), new Vector2(23, 2), new Vector2(24, 5),
                new Vector2(24, 34), new Vector2(23, 35), new Vector2(12, 23),
                new Vector2(1, 35), new Vector2(0, 34)
            };
            private static readonly Vector2[] Plus = {
                new Vector2(10, 6), new Vector2(14, 6), new Vector2(14, 10), new Vector2(18, 10),
                new Vector2(18, 14), new Vector2(14, 14), new Vector2(14, 18), new Vector2(10, 18),
                new Vector2(10, 14), new Vector2(6, 14), new Vector2(6, 10), new Vector2(10, 10)
            };
            private static readonly Vector2[] Check = {
                new Vector2(4, 12), new Vector2(7, 9), new Vector2(10, 12),
                new Vector2(17, 5), new Vector2(20, 8), new Vector2(10, 18)
            };

            private readonly GComponent button = new GComponent { name = "SaveReplayCode", opaque = true };
            private readonly GComponent face = new GComponent { name = "BookmarkFace", touchable = false };
            private readonly GGraph edge = new GGraph { touchable = false };
            private readonly GGraph ribbon = new GGraph { touchable = false };
            private readonly GGraph symbol = new GGraph { name = "BookmarkSymbol", touchable = false };
            private bool marked, hover;
            private string pressedCode;

            internal BookmarkButton(ReplayController owner, GComponent parent)
            {
                button.SetSize(parent.width, parent.height);
                parent.AddChild(button);
                // Offset the same silhouette to expose a darker V at the bottom.
                edge.SetXY(RibbonX, RibbonY + Fold);
                edge.DrawPolygon(24, 35, Ribbon, Ink(0x27947E));
                button.AddChild(edge);
                face.SetSize(24, 35);
                face.SetXY(RibbonX, RibbonY);
                button.AddChild(face);
                ribbon.DrawPolygon(24, 35, Ribbon, Ink(0x66E0C3));
                face.AddChild(ribbon);
                face.AddChild(symbol);

                button.onRollOver.Add(delegate() { hover = true; Tint(); });
                button.onRollOut.Add(Reset);
                button.onTouchBegin.Add(delegate(EventContext e) {
                    if (e.inputEvent.button != 0 || !parent.touchable) return;
                    pressedCode = owner.displayedCode;
                    e.CaptureTouch();
                    face.SetXY(RibbonX, RibbonY + Fold);
                });
                button.onTouchEnd.Add(delegate() { if (!face.isDisposed) face.SetXY(RibbonX, RibbonY); });
                button.onClick.Add(delegate() {
                    if (owner.bookmarkButton == this && (pressedCode == null || pressedCode == owner.displayedCode))
                        owner.QueueDetail(marked ? DetailAction.Unbookmark : DetailAction.Bookmark);
                    pressedCode = null;
                });
            }

            private void Tint()
            {
                ribbon.color = Ink(marked
                    ? (hover ? 0xFFDF88 : 0xFFCA56)
                    : (hover ? 0x98F7DF : 0x66E0C3));
            }

            internal void Reset()
            {
                if (face.isDisposed) return;
                hover = false;
                face.SetXY(RibbonX, RibbonY);
                Tint();
            }

            internal void Show(bool saved)
            {
                if (button.isDisposed) return;
                marked = saved;
                button.tooltips = saved ? "取消收藏" : "收藏对局码";
                edge.color = Ink(saved ? 0xC58224 : 0x27947E);
                Reset();
                symbol.DrawPolygon(24, 35, saved ? Check : Plus, Ink(0x15283A));
            }
        }

        private void CreateBookmark()
        {
            actions.SetSize(44, 52);
            bookmarkButton = new BookmarkButton(this, actions);
            // One snapshot per open card. Browsing must not migrate old data or
            // perform disk reads on each frame or selection.
            try { cardBookmarks = Bookmarks.Open(readOnly: true); }
            catch (Exception e)
            {
                Log.Warn("读取对局收藏状态失败：" + e.GetType().Name);
            }
        }

        private void RefreshBookmark(Bookmarks bookmarks)
        {
            if (bookmarkButton == null) return;
            cardBookmarks = bookmarks;
            bookmarkButton.Show(bookmarks != null && bookmarks.Find(displayedCode) >= 0);
        }

        private void SetBookmarked(string code, bool add)
        {
            // Follow the state the user clicked. A stale green button must
            // never delete a note that was added since the card was opened.
            Bookmarks bookmarks;
            try
            {
                bookmarks = Bookmarks.Open();
                if (bookmarks == null)
                {
                    ProfileTip("收藏列表读取失败，未改动原有记录。");
                    return;
                }
                if (!add) bookmarks.Remove(code);
                else if (bookmarks.Find(code) < 0) bookmarks.Save(code, null);
            }
            catch (Exception e)
            {
                Log.Warn("收藏对局码失败：" + e.GetType().Name);
                ProfileTip(add ? "收藏失败，请稍后重试。" : "取消收藏失败，请稍后重试。");
                return;
            }
            RefreshBookmark(bookmarks);
            ProfileTip(add ? "对局码已收藏到回放面板的列表中" : "已取消收藏");
        }

        private void PlaceBookmark(GComponent content)
        {
            // The pointer on the right is outside the 384-wide card. Its date
            // is centered on the actual header, while the number is offset.
            var number = card.txt_ReplayId;
            // The native controls inherit the card's fade. The bookmark is a
            // sibling of the card, so mirror the header's opacity explicitly.
            float opacity = card.alpha * number.alpha;
            if (actions.alpha != opacity) actions.alpha = opacity;
            var mid = number.TransformPoint(new Vector2(0, number.height * .5f), card);
            var date = card.txt_Time;
            float left = Drawn(date) && date.width > 0
                ? date.TransformPoint(new Vector2(date.width * .5f, 0), card).x - 192f
                : mid.x;
            var pos = new Vector2(left + 2, mid.y - actions.height * .5f);
            var start = card.TransformPoint(pos, content);
            var end = card.TransformPoint(new Vector2(pos.x + actions.width, pos.y + actions.height), content);
            float sx = (end.x - start.x) / actions.width, sy = (end.y - start.y) / actions.height;
            if (actions.scaleX != sx || actions.scaleY != sy) actions.SetScale(sx, sy);
            if (actions.x != start.x || actions.y != start.y) actions.SetXY(start.x, start.y);
        }

        private void SyncActions(Account account, GComponent content)
        {
            bool listBusy;
            // Prepare native buttons as soon as the card is attached, even
            // if its entrance transition has not faded the number in yet.
            var detail = VisibleFight(content, out listBusy, includeFade: true);
            SyncRecordUids(account, detail, listBusy);
            var number = detail?.txt_ReplayId;
            if (number == null || number.isDisposed || !number.visible || !number.onStage)
            { detail = null; listBusy = false; }
            string code = detail == null || listBusy ? null : Rules.Parse(number.text);
            if (actions != null && (actions.isDisposed || actions.parent != content ||
                cardOwner != account || detail != card))
                RemoveActions();
            if (listBusy)
            {
                // Keep only the visual controls on this same, still-visible card.
                // An old ID or a queued click must never carry over to the next one.
                if (actions != null)
                {
                    if (actions.touchable && bookmarkButton != null) bookmarkButton.Reset();
                    actions.touchable = false;
                    displayedCode = pendingCode = null;
                    pendingAction = DetailAction.None;
                    if (guest != null && !guest.Reused && !guest.Visible &&
                        ((UI.UIAccountInfoWindow)content).com_Main.dataType?.selectedIndex == 1)
                        guest.Reveal();
                    PlaceBookmark(content);
                    SyncLegacyPlay(true);
                }
                return;
            }
            if (code == null)
            {
                if (actions != null) RemoveActions();
                return;
            }
            if (actions == null)
            {
                cardOwner = account;
                card = detail;
                actions = new GComponent();
                actions.name = "ReplayByCodeActions";
                actions.sortingOrder = 110;
                CreateBookmark();
                content.AddChild(actions);
            }
            SyncGuestControls((UI.UIAccountInfoWindow)content, code);
            if (displayedCode != code)
            {
                displayedCode = code;
                RefreshBookmark(cardBookmarks);
            }
            PlaceBookmark(content);
            actions.touchable = content.touchableChildes && actions.alpha > 0.001f;
            SyncLegacyPlay(false);
        }

        private void QueueDetail(DetailAction action)
        {
            if (disposed || phase != Phase.Idle || panel != null || openingPlayer != null || actions == null || !actions.touchable ||
                pendingAction != DetailAction.None || displayedCode == null) return;
            pendingAction = action;
            pendingCode = displayedCode;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CopyCode(string code) { GUIUtility.systemCopyBuffer = code; }

        private void ProfileTip(string message = null)
        {
            try
            {
                if (!UI.UIManager.hasInstance) return;
                var tips = UI.UIManager.inst?.systemTips;
                if (tips != null) tips.ShowTips(message ?? UI.UIHelper.GetLocal(1009, UI.UIStringType.Spectate), 1.5f);
            }
            catch (Exception e) { Log.Warn("显示战绩操作提示失败：" + e.GetType().Name); }
        }

        // Use the same save operation as the game's own history. It owns the
        // saving spinner, capacity check, file write and error notifications.
        private static readonly MethodInfo SaveReplayFile = typeof(Account).GetMethod(
            "SaveReplayFile", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public,
            null, new[] { typeof(BattleShortRecord) }, null);

        private void DownloadGuestReplay(string code)
        {
            if (guest == null || guest.Reused || !Drawn(card.btn_ReplaySave) ||
                card.btn_ReplaySave.type.selectedIndex != 0 || Drawn(card.btn_ReplaySaving)) return;
            try
            {
                var career = RankSource.Career?.GetValue(cardOwner) as PlayerCareer;
                var record = FindRecord(career, code);
                if (record == null || !career.isShowFight || SaveReplayFile == null)
                {
                    ProfileTip("未找到当前对局，无法保存。");
                    return;
                }
                if (!record.IsValidVersion()) { ProfileTip("旧版回放无法原生保存，可点紫色播放按钮试播。"); return; }
                string blocked;
                var replay = ReadyReplay(out blocked);
                if (replay == null) { ProfileTip(blocked); return; }
                guest.Dirty = true;
                if (!replay.IsReplayCached(code)) SaveReplayFile.Invoke(cardOwner, new object[] { record });
            }
            catch (Exception e)
            {
                Log.Warn("原生保存回放失败：" + e.GetBaseException().GetType().Name);
                ProfileTip("保存未完成，请稍后重试。");
            }
        }

        // CheckEntry has already synchronized the visible owner, card and layout.
        private void HandleDetail(GComponent content)
        {
            var action = pendingAction;
            var code = pendingCode;
            pendingAction = DetailAction.None;
            pendingCode = null;
            if (phase != Phase.Idle || panel != null || code == null || code != displayedCode ||
                actions == null || actions.isDisposed || !actions.touchable || actions.parent != content ||
                !ProfileInteractive(content)) return;

            if (action == DetailAction.Copy)
            {
                if (guest == null || !Drawn(card.btn_CopyReplayId)) return;
                try
                {
                    CopyCode(code);
                    ProfileTip();
                }
                catch (Exception e)
                {
                    Log.Warn("系统剪贴板写入失败：" + e.GetType().Name);
                    Open(cardOwner, null);
                    if (input == null) return;
                    input.text = code;
                    Feedback(TouchMode ? "无法自动复制，请长按输入框手动复制。" : "无法自动复制。请在输入框内按 Ctrl+A、Ctrl+C。", true);
                }
                return;
            }

            if (action == DetailAction.Download)
            {
                DownloadGuestReplay(code);
                return;
            }
            if (action == DetailAction.Bookmark || action == DetailAction.Unbookmark)
            {
                SetBookmarked(code, action == DetailAction.Bookmark);
                return;
            }

            // Load the selected ID directly. Older versions still require confirmation.
            if (action == DetailAction.Watch && (guest == null || !Drawn(card.btn_ReplayPlay))) return;
            Open(cardOwner, null, code);
            if (input != null && CanInteract()) BeginLoad(code);
        }

    }
}
