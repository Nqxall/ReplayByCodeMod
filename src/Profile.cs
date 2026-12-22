using System;
using System.Runtime.CompilerServices;
using FairyGUI;
using UnityEngine;
using Account = UI.AccountInfoWindow;

namespace ReplayByCodeMod
{
    public sealed partial class ReplayController
    {
        // The displayed number belongs to the detail card, not the list index.
        // Never resolve it from a player ID or an extra history request.
        private enum DetailAction { None, Copy, Save, Watch }
        private GComponent actions;
        private GTextField copyText;
        private Account cardOwner;
        private UI.UIAccountInfo_Com_FightInfo card;
        private string displayedCode, pendingCode;
        private DetailAction pendingAction;
        private bool warnedCard, nativeActions, legacyActions, compactActions;

        private static bool NativeActions(UI.UIAccountInfo_Com_FightInfo view)
        {
            return view.btn_ReplayPlay != null && !view.btn_ReplayPlay.isDisposed && view.btn_ReplayPlay.visible;
        }
        // RefreshRecordOperation sets the visible play button's grayed flag
        // from !shortRecord.IsValidVersion(). Do not change the game's button.
        private static bool LegacyActions(UI.UIAccountInfo_Com_FightInfo view)
        {
            return NativeActions(view) && view.btn_ReplayPlay.onStage && view.btn_ReplayPlay.grayed;
        }

        private long restoreCopy;
        private const string CopyLabel = "复制对局码";

        private static string ReadVisibleCode(GComponent content, out UI.UIAccountInfo_Com_FightInfo detail,
                                              out bool listBusy)
        {
            detail = null;
            listBusy = false;
            var win = content as UI.UIAccountInfoWindow;
            if (win == null) return null;
            var main = win.com_Main;
            if (main == null || main.isDisposed || !main.visible || !main.onStage ||
                main.showFight == null || main.showFight.selectedIndex != 1 ||
                main.list_FightData == null || main.list_FightData.isDisposed) return null;
            var view = main.com_Fight;
            if (view == null || view.isDisposed || !view.visible || !view.onStage || view.alpha <= 0.001f)
                return null;
            var id = view.txt_ReplayId;
            if (id == null || id.isDisposed || !id.visible || !id.onStage || id.alpha <= 0.001f)
                return null;
            detail = view;
            // History locks the list while the previous card remains visible.
            // Local replays finish the same operation within one game update.
            listBusy = !main.list_FightData.touchable;
            return listBusy ? null : Rules.Parse(id.text);
        }

        private void RemoveActions()
        {
            GComponent old = actions;
            actions = null;
            cardOwner = null;
            card = null;
            displayedCode = pendingCode = null;
            pendingAction = DetailAction.None;
            copyText = null;
            restoreCopy = 0;
            if (old != null && !old.isDisposed)
            {
                old.RemoveFromParent();
                old.Dispose();
            }
        }

        private static Vector2 ActionsAnchor(GComponent content, UI.UIAccountInfo_Com_FightInfo detail, bool native)
        {
            var date = detail.txt_Time;
            bool hasDate = date != null && !date.isDisposed && date.visible && date.onStage && date.width > 0f;
            GObject anchor = hasDate ? (GObject)date : detail;
            var pos = anchor.TransformPoint(new Vector2(anchor.width * 0.5f, anchor.height), content);
            pos.y += 18f;
            if (native)
            {
                var button = detail.btn_ReplayPlay;
                var bottom = button.TransformPoint(new Vector2(0f, button.height), content);
                pos.y = Math.Max(pos.y, bottom.y + 10f);
            }
            return pos;
        }

        private void PlaceActions(GComponent content, Vector2 anchor)
        {
            float width = content.width, height = content.height;
            float x = anchor.x - actions.width * 0.5f;
            float y = anchor.y;
            if (y + actions.height > height - 8f)
            {
                var id = card.txt_ReplayId;
                var above = id.TransformPoint(new Vector2(0, 0), content);
                y = above.y - actions.height - 20f;
            }
            x = Math.Max(8f, Math.Min(x, width - actions.width - 8f));
            y = Math.Max(8f, Math.Min(y, height - actions.height - 8f));
            if (actions.x != x || actions.y != y) actions.SetXY(x, y);
        }

        private void SyncActions(Account account, GComponent content)
        {
            UI.UIAccountInfo_Com_FightInfo detail;
            bool listBusy;
            string code = ReadVisibleCode(content, out detail, out listBusy);
            if (actions != null && (actions.isDisposed || actions.parent != content ||
                cardOwner != account || detail != card))
                RemoveActions();
            if (listBusy)
            {
                // Keep only the visual controls on this same, still-visible card.
                // An old ID or a queued click must never carry over to the next one.
                if (actions != null)
                {
                    actions.touchable = false;
                    displayedCode = pendingCode = null;
                    pendingAction = DetailAction.None;
                }
                return;
            }
            if (code == null)
            {
                if (actions != null) RemoveActions();
                return;
            }
            bool native = NativeActions(detail);
            bool legacy = LegacyActions(detail);
            Vector2 anchor = ActionsAnchor(content, detail, native);
            bool compact = legacy && anchor.y + 108f > content.height - 8f;
            if (actions != null && (native != nativeActions || legacy != legacyActions || compact != compactActions))
                RemoveActions();
            if (actions == null)
            {
                cardOwner = account;
                card = detail;
                actions = new GComponent();
                actions.name = "ReplayByCodeActions";
                nativeActions = native;
                legacyActions = legacy;
                compactActions = compact;
                actions.SetSize(native && !legacy ? 220 : 376, legacy && !compact ? 108 : 52);
                actions.sortingOrder = 110;
                GTextField label;
                if (!native)
                {
                    Button(actions, 0, 0, 132, CopyLabel, 0x233452, 0xFFFFFF,
                           QueueCopy, out copyText, 52, 20).name = "CopyReplayCode";
                }
                if (legacy)
                {
                    Button(actions, compact ? 104 : 0, 0, compact ? 272 : 376,
                           compact ? "回放功能增强 · 试播旧回放" : "回放功能增强 · 点此试播旧版回放",
                           0x233452, 0x83F4DA, QueueWatch, out label, compact ? 52 : 48, 20).name = "LegacyReplayHint";
                }
                int saveX = !native ? 140 : legacy && !compact ? 78 : 0;
                Button(actions, saveX, legacy && !compact ? 56 : 0, native && !compact ? 220 : 94,
                       native && !compact ? "保存对局码到列表" : "保存", 0xFFCA56, 0x312407,
                       QueueSave, out label, 52, 20).name = "SaveReplayCode";
                if (!native)
                {
                    Button(actions, 242, 0, 134, "查看回放", 0x66E0C3, 0x102E34,
                           QueueWatch, out label, 52, 20).name = "WatchReplayCode";
                }
                content.AddChild(actions);
            }
            if (displayedCode != code)
            {
                displayedCode = code;
                if (copyText != null) copyText.text = CopyLabel;
                restoreCopy = 0;
            }
            else if (restoreCopy != 0 && DateTime.UtcNow.Ticks >= restoreCopy)
            {
                if (copyText != null) copyText.text = CopyLabel;
                restoreCopy = 0;
            }
            PlaceActions(content, anchor);
            actions.touchable = content.touchableChildes;
        }

        private void QueueCopy() { QueueDetail(DetailAction.Copy); }
        private void QueueSave() { QueueDetail(DetailAction.Save); }
        private void QueueWatch() { QueueDetail(DetailAction.Watch); }

        private void QueueDetail(DetailAction action)
        {
            if (disposed || phase != Phase.Idle || panel != null || actions == null || !actions.touchable ||
                pendingAction != DetailAction.None || displayedCode == null) return;
            pendingAction = action;
            pendingCode = displayedCode;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CopyCode(string code) { GUIUtility.systemCopyBuffer = code; }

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
                try
                {
                    CopyCode(code);
                    copyText.text = "已复制";
                    restoreCopy = DateTime.UtcNow.AddMilliseconds(1600).Ticks;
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

            if (action == DetailAction.Save)
            {
                Open(cardOwner, null, code, true);
                return;
            }

            // Load the selected ID directly. Older versions still require confirmation.
            Open(cardOwner, null, code);
            if (input != null && CanInteract()) BeginLoad(code);
        }

    }
}
