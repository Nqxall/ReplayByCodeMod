using System;
using System.Runtime.CompilerServices;
using FairyGUI;
using GameLogic;
using UnityEngine;

namespace ReplayByCodeMod
{
    using System.Collections.Generic;

    public sealed partial class ReplayController
    {
        private int handRows = 2;
        private bool showReplayHands = true;
        private GComponent handLayer, handTip;
        private GComponent handToggle;
        private GTextField handToggleCaption;
        private readonly HandLane[] handLanes = new HandLane[4];
        private object handPackage;
        private RoomInfo handRoom;
        private HandCell tipCard;
        private int tipCount;
        private bool warnedHands;
        private DateTime retryHands;

        // No input surface: the strip and preview never own a tap, scroll or drag.
        private static GComponent HandPart(GComponent parent, string name, float w, float h)
        {
            var part = new GComponent { name = name, touchable = false, opaque = false };
            part.SetSize(w, h);
            parent.AddChild(part);
            return part;
        }

        private static void ReleaseHandPart(GComponent part)
        {
            if (part == null || part.isDisposed) return;
            part.RemoveFromParent();
            part.Dispose();
        }

        private static GTextField HandText(GComponent parent, float x, float y, float w, float h,
                                           string text, int size, int color)
        {
            var label = Label(parent, x, y, w, h, text, size, color, true, true);
            label.autoSize = AutoSizeType.Shrink;
            return label;
        }

        private static UI.TextureLoader CardArt(GComponent parent, string key, float x, float y, float w, float h)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var art = new UI.TextureLoader { touchable = false, showErrorSign = false, autoSize = false,
                align = AlignType.Center, verticalAlign = VertAlignType.Middle, fill = FillType.ScaleNoBorder };
            art.SetSize(w, h);
            art.SetXY(x, y);
            var crop = art.displayObject as Container;
            if (crop != null) crop.clipRect = new Rect(0, 0, w, h);
            parent.AddChild(art);
            // One native loader per image. Late completions cannot replace a newer card.
            art.url = key;
            return art;
        }

        // Snapshot the values, not the mutable HandCardData object. Some effects
        // convert a card in place, or give copies different costs and lifetimes.
        private sealed class HandCell
        {
            internal readonly int Id, Cost, Purify;
            internal readonly bool Temp;
            internal readonly string Title, Key;
            internal readonly GComponent Node;
            private readonly GComponent badge;
            private readonly GTextField countLabel;
            internal int Count, NextCount;

            internal bool Matches(HandCardData card)
            {
                return card.CardId == Id && card.BattleCost == Cost &&
                       card.PurifyNum == Purify && card.IsTemp == Temp;
            }

            internal HandCell(GComponent lane, long playerId, HandCardData card, float width)
            {
                Id = card.CardId;
                Cost = card.BattleCost;
                Purify = card.PurifyNum;
                Temp = card.IsTemp;
                var info = Id > 0 ? UI.UIHelper.GetCardConfigure(Id) : null;
                Title = info == null ? (Id > 0 ? "卡牌 " + Id : "未知手牌") :
                        CesiumLoader.SDK.Gameplay.Names.Card(Id, false);
                if (info != null)
                {
                    Key = info.GetImage();
                    try
                    {
                        var art = info.GetBattlePlayerCardView(playerId);
                        if (!art.IsVideo && !string.IsNullOrEmpty(art.Key)) Key = art.Key;
                    }
                    catch (Exception) { /* Some older replays have no alternate art. */ }
                }
                Node = HandPart(lane, "ReplayHandCard", width, 60);
                Shape(Node, 0, 0, width, 60, 6, Temp ? 0x5BDDC7 : 0x162234);
                HandText(Node, 2, 14, width - 4, 32, Id > 0 ? Title : "?", 17, 0xFFFFFF);
                CardArt(Node, Key, 2, 2, width - 4, 56);
                if (info != null && (info.CardType == CardType.Attack || info.CardType == CardType.Defend))
                {
                    var cost = HandPart(Node, "ReplayHandCost", 23, 23);
                    Shape(cost, 0, 0, 23, 23, 7, info.CardType == CardType.Attack ? 0xD33641 : 0x2377DC);
                    HandText(cost, 1, 0, 21, 23, (Cost >= 0 ? Cost : info.Cost).ToString(), 18, 0xFFFFFF);
                }
                badge = HandPart(Node, "ReplayHandCopies", 29, 22);
                badge.SetXY(width - 29, 38);
                Shape(badge, 0, 0, 29, 22, 6, 0xFFB13E);
                countLabel = HandText(badge, 1, 0, 27, 22, "", 17, 0x311D08);
            }

            internal void UpdateCount()
            {
                if (Count == NextCount) return;
                Count = NextCount;
                badge.visible = Count > 1;
                if (badge.visible) countLabel.text = "×" + Count;
            }
        }

        private sealed class HandLane
        {
            internal readonly GComponent Strip;
            private readonly List<HandCell> cells = new List<HandCell>();
            private readonly List<HandCell> previous = new List<HandCell>();
            internal readonly long PlayerId;
            private readonly float width;
            private readonly int rows;

            internal HandLane(GComponent layer, long playerId, int rowCount, int seat)
            {
                PlayerId = playerId;
                rows = rowCount;
                width = rows == 2 ? 60 : 41;
                Strip = HandPart(layer, "ReplayHandRow" + seat, 1, 1);
            }

            private bool Unchanged(List<HandCardData> cards)
            {
                if (cards.Count != previous.Count) return false;
                for (int i = 0; i < cards.Count; ++i)
                    if (cards[i] == null || !previous[i].Matches(cards[i])) return false;
                return true;
            }

            internal void Refresh(List<HandCardData> cards)
            {
                if (Unchanged(cards)) return;
                previous.Clear();
                for (int i = 0; i < cells.Count; ++i) cells[i].NextCount = 0;
                int active = 0;
                for (int i = 0; i < cards.Count; ++i)
                {
                    var card = cards[i];
                    if (card == null) continue;
                    int j = 0;
                    while (j < cells.Count && !cells[j].Matches(card)) ++j;
                    if (j == cells.Count) cells.Add(new HandCell(Strip, PlayerId, card, width));
                    var cell = cells[j];
                    previous.Add(cell);
                    if (cell.NextCount++ != 0) continue;
                    // Reorder existing cells without reloading textures on every draw.
                    cells[j] = cells[active];
                    cells[active++] = cell;
                }
                for (int i = cells.Count - 1; i >= active; --i)
                {
                    ReleaseHandPart(cells[i].Node);
                    cells.RemoveAt(i);
                }
                if (active == 0) { Strip.visible = false; return; }
                int columns = (active + rows - 1) / rows;
                Strip.SetSize(columns * (width + 4) - 4, rows * 64 - 4);
                for (int i = 0; i < active; ++i)
                {
                    var cell = cells[i];
                    cell.UpdateCount();
                    cell.Node.SetXY((i % columns) * (width + 4), (i / columns) * 64);
                }
            }

            internal HandCell At(Vector2 pos)
            {
                if (!Strip.visible || Strip.scaleX <= 0) return null;
                float x = (pos.x - Strip.x) / Strip.scaleX, y = (pos.y - Strip.y) / Strip.scaleY;
                if (x < 0 || y < 0 || x >= Strip.width || y >= Strip.height) return null;
                for (int i = 0; i < cells.Count; ++i)
                {
                    var cell = cells[i].Node;
                    if (x >= cell.x && y >= cell.y && x < cell.x + cell.width && y < cell.y + cell.height)
                        return cells[i];
                }
                return null;
            }
        }

        private static bool Drawn(GObject node)
        {
            return node != null && !node.isDisposed && node.visible && node.onStage && node.alpha > 0.001f;
        }

        // The native click areas are siblings of the animated player artwork.
        // They follow HUD layout changes without inheriting the active portrait's bounce.
        private static GObject SeatBounds(GObject area, GObject slot)
        {
            return area != null && !area.isDisposed && area.onStage && area.width > 0 && area.height > 0
                ? area : slot;
        }

        private static Vector2 RightEdge(GObject item, float bottom, GComponent parent)
        {
            float px = item.pivotAsAnchor ? item.pivotX : 0f;
            float py = item.pivotAsAnchor ? item.pivotY : 0f;
            return item.TransformPoint(new Vector2(item.width * (1f - px), item.height * (bottom - py)), parent);
        }

        private struct HandNeighbor
        {
            internal float X, CenterY, Size, End;
        }
        private readonly HandNeighbor[] neighbors = new HandNeighbor[4];
        private int neighborCount;

        // HandViewerMod can keep its arrow in the replay HUD. Both of its controls
        // are siblings of our unscaled layer. Read their bounds once for all seats.
        private void MeasureHandNeighbors(GComponent hud)
        {
            neighborCount = 0;
            int n = hud.numChildren;
            for (int i = n - 1; i >= 0 && neighborCount < neighbors.Length; --i)
            {
                var button = hud.GetChildAt(i) as GComponent;
                if (button == null || button == handLayer || button.isDisposed || button.numChildren != 1) continue;
                var arrow = button.GetChildAt(0) as GTextField;
                if (arrow == null || arrow.text != ">" || !Drawn(button) ||
                    Math.Abs(button.width - button.height) > 2f) continue;

                float end = button.x + button.width;
                // The adjacent strip changes width throughout the open/close animation.
                for (int j = n - 1; j >= 0; --j)
                {
                    var bar = hud.GetChildAt(j) as GComponent;
                    if (bar == null || bar == handLayer || bar == button || bar.isDisposed ||
                        Math.Abs(bar.x - end - 4f) > 3f ||
                        Math.Abs(bar.y - button.y + button.height * 0.5f) > 3f) continue;
                    if (Drawn(bar)) end = Math.Max(end, bar.x + bar.width * bar.scaleX);
                    break;
                }
                neighbors[neighborCount++] = new HandNeighbor {
                    X = button.x, CenterY = button.y + button.height * 0.5f, Size = button.width, End = end
                };
            }
        }

        private float HandStartX(float edge, float centerY, float height)
        {
            for (int i = 0; i < neighborCount; ++i)
            {
                var row = neighbors[i];
                if (Math.Abs(row.X - edge - 4f) <= height * 0.6f &&
                    Math.Abs(row.CenterY - centerY) <= height * 0.35f &&
                    Math.Abs(row.Size - height * 0.5f) <= height * 0.2f)
                    return Math.Max(edge, row.End) + 8f;
            }
            return edge + 8f;
        }

        private struct HandAnchor
        {
            internal float Edge, Bottom, Height;
        }

        private HandAnchor SeatAnchor(UI.UIBattleInfo_Button_PlayerInfo slot)
        {
            var hud = handLayer.parent;
            var bounds = SeatBounds(slot.btn_Head, slot);
            Vector2 top = RightEdge(bounds, 0, hud), bottom = RightEdge(bounds, 1, hud);
            var edge = RightEdge(SeatBounds(slot.btn_Label, slot), 0.5f, hud);
            return new HandAnchor {
                Edge = Math.Max(edge.x, bottom.x), Bottom = Math.Max(top.y, bottom.y),
                Height = Math.Abs(bottom.y - top.y)
            };
        }

        private void SyncLane(int seat, UI.UIBattleInfo_Button_PlayerInfo slot, ref HandAnchor last)
        {
            var lane = handLanes[seat];
            var info = Drawn(slot) ? slot.com_player as UI.UICom_PlayerInfo : null;
            bool visible = Drawn(info);
            var anchor = visible ? SeatAnchor(slot) : default(HandAnchor);
            // Keep the switch in place even with all four hands empty or hidden.
            if (anchor.Height > 0 && anchor.Bottom > last.Bottom) last = anchor;
            var player = showReplayHands && visible && slot.PlayerData != null ? slot.PlayerData.player : null;
            // Resolve against the current replay room after a seek. The HUD
            // reuses its four visual slots when spectators change viewpoint.
            var current = player == null ? null : handRoom.GetPlayerById(player.Id);
            var container = current == null ? null : current.cardContainer;
            var cards = container == null ? null : container._HandCards;
            // A count-only update can leave the previous list in the game container.
            if (cards != null && cards.Count != container.CardCount) cards = null;
            if (lane != null && (cards == null || lane.PlayerId != current.Id || lane.Strip.isDisposed))
            {
                ReleaseHandPart(lane.Strip);
                handLanes[seat] = lane = null;
            }
            if (cards == null || cards.Count == 0)
            {
                if (lane != null) lane.Refresh(cards);
                return;
            }
            if (lane == null) handLanes[seat] = lane = new HandLane(handLayer, current.Id, handRows, seat);
            lane.Refresh(cards);
            var strip = lane.Strip;
            float height = anchor.Height, centerY = anchor.Bottom - height * 0.5f;
            float x = HandStartX(anchor.Edge, centerY, height);
            float room = handLayer.width - x - 10f;
            float scale = Math.Min((height - 2f) / strip.height, room / strip.width);
            strip.visible = scale > 0 && strip.numChildren > 0;
            if (!strip.visible) return;
            strip.SetScale(scale, scale);
            strip.SetXY(x, centerY - strip.height * scale * 0.5f);
            strip.alpha = slot.alpha;
        }

        private string HandToggleText { get { return showReplayHands ? "隐藏手牌" : "显示手牌"; } }

        private void OnHandToggle(EventContext evt)
        {
            evt.StopPropagation();
            if (disposed || !enabled || handRows == 0 || !Drawn(handToggle) || evt.sender != handToggle) return;
            showReplayHands = !showReplayHands;
            handToggleCaption.text = HandToggleText;
            UpdateReplayHands();
            try
            {
                var cfg = Config;
                if (cfg == null) return;
                cfg.Set("ShowReplayHands", showReplayHands);
                if (!cfg.SaveIfDirty()) Log.Warn("回放手牌开关未保存，本次切换仍然生效。");
            }
            catch (Exception e) { Log.Warn("保存手牌开关失败 " + e.GetType().Name); }
        }

        private void SyncHandToggle(GComponent hud, HandAnchor last)
        {
            // A small, separate hit target keeps the entire card layer click-through.
            if (handToggle == null || handToggle.isDisposed)
            {
                handToggle = new GComponent { name = "ReplayByCodeHandToggle", opaque = true, sortingOrder = 51 };
                handToggle.SetSize(180, 56);
                Shape(handToggle, 0, 0, 180, 56, 16, 0x111A2B);
                Shape(handToggle, 14, 17, 22, 29, 4, 0x418982);
                Shape(handToggle, 20, 10, 26, 33, 5, 0x111A2B);
                Shape(handToggle, 22, 12, 22, 29, 4, 0x80E1C9);
                handToggleCaption = HandText(handToggle, 49, 0, 122, 56, HandToggleText, 27, 0xFFFFFF);
                handToggle.onClick.Add(OnHandToggle);
                hud.AddChild(handToggle);
            }
            float scale = Math.Min(1.12f, Math.Max(0.8f, last.Height / 112f));
            if (TouchMode) scale *= 1.16f;
            float y = last.Bottom + 8f;
            scale = Math.Min(scale, Math.Min((hud.width - 16f) / handToggle.width, (hud.height - y - 4f) / handToggle.height));
            handToggle.visible = last.Height > 0 && scale > 0;
            if (!handToggle.visible) return;
            handToggle.SetScale(scale, scale);
            handToggle.SetXY(Math.Min(last.Edge + 8f, hud.width - handToggle.width * scale - 8f), y);
        }

        private void ShowHandTip(HandCell cell)
        {
            if (cell == tipCard && (cell == null || tipCount == cell.Count)) return;
            ReleaseHandPart(handTip);
            handTip = null;
            tipCard = cell;
            if (cell == null) return;
            tipCount = cell.Count;
            handTip = HandPart(handLayer, "ReplayHandPreview", 286, 126);
            handTip.sortingOrder = 1;
            Shape(handTip, 0, 0, 286, 126, 12, 0x162238);
            CardArt(handTip, cell.Key, 8, 8, 76, 110);
            HandText(handTip, 90, 18, 188, 38, cell.Title, 24, 0xFFFFFF);
            string extra = cell.Count + " 张";
            if (cell.Temp) extra += "  临时";
            if (cell.Purify > 0) extra += "  净化 " + cell.Purify;
            HandText(handTip, 90, 61, 188, 38, extra, 20, 0x85F1D2);
        }

        private void PreviewHand()
        {
            var stageNow = Stage.inst;
            if (stageNow != null && !stageNow.isDisposed && (!Stage.touchScreen || stageNow.touchCount > 0))
            {
                Vector2 mouse = handLayer.GlobalToLocal(stageNow.touchPosition);
                for (int i = 0; i < handLanes.Length; ++i)
                {
                    var lane = handLanes[i];
                    if (lane == null) continue;
                    var cell = lane.At(mouse);
                    if (cell == null) continue;
                    ShowHandTip(cell);
                    var strip = lane.Strip;
                    float right = strip.x + strip.width * strip.scaleX + 10;
                    float y = strip.y + (strip.height * strip.scaleY - handTip.height) * 0.5f;
                    if (right + handTip.width > handLayer.width)
                    {
                        right = Math.Max(0, handLayer.width - handTip.width - 8);
                        y = strip.y + strip.height * strip.scaleY + 5;
                    }
                    handTip.SetXY(right, Math.Max(0, Math.Min(y, handLayer.height - handTip.height)));
                    return;
                }
            }
            ShowHandTip(null);
        }

        private void ClearReplayHands()
        {
            var old = handLayer;
            var toggle = handToggle;
            handLayer = handTip = handToggle = null;
            handToggleCaption = null;
            handPackage = null;
            handRoom = null;
            tipCard = null;
            for (int i = 0; i < handLanes.Length; ++i) handLanes[i] = null;
            if (toggle != null && !toggle.isDisposed)
            {
                try { toggle.onClick.Remove(OnHandToggle); ReleaseHandPart(toggle); }
                catch (Exception e) { Log.Warn("清理手牌开关失败 " + e.GetType().Name); }
            }
            try { ReleaseHandPart(old); }
            catch (Exception e) { Log.Warn("清理回放手牌失败 " + e.GetType().Name); }
        }

        private void UpdateReplayHands()
        {
            if (retryHands != default(DateTime) && DateTime.UtcNow < retryHands) return;
            try { SyncReplayHands(); }
            catch (Exception e)
            {
                ClearReplayHands();
                if (!warnedHands) Log.Warn("回放手牌暂不可用 " + e.GetType().Name + " / " + e.Message);
                warnedHands = true;
                retryHands = DateTime.UtcNow.AddSeconds(1);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void SyncReplayHands()
        {
            var game = CurrentGame();
            var session = game == null || game.replay == null ? null : game.replay.Session;
            // Settlement, live games and live spectating must never reach any hand data.
            if (session == null || !session.IsReplay || (!session.IsPlaying && !session.IsPaused) ||
                session.CurrentPackage == null)
            {
                if (handLayer != null) ClearReplayHands();
                return;
            }
            var package = session.CurrentPackage;
            var room = session.CurrentRoom;
            var panel = game.battle == null ? null : game.battle.battleInfo;
            var hud = panel == null ? null : panel.UIObject;
            var players = Drawn(hud) ? hud.com_BattlePlayer : null;
            var slots = Drawn(players) ? players.com_Container : null;
            if (room == null || package.RoomId == 0 || room.Id != package.RoomId || !Drawn(slots))
            {
                if (handLayer != null) ClearReplayHands();
                return;
            }
            if (handLayer != null && (handLayer.isDisposed || handLayer.parent != hud ||
                !ReferenceEquals(handPackage, package) || handRoom != room))
                ClearReplayHands();
            if (handLayer == null)
            {
                handRoom = room;
                handPackage = package;
                handLayer = HandPart(hud, "ReplayByCodeHands", hud.width, hud.height);
                handLayer.sortingOrder = 50;
            }
            handLayer.SetSize(hud.width, hud.height);
            handLayer.touchable = false;
            handLayer.visible = showReplayHands;
            if (showReplayHands) MeasureHandNeighbors(hud);
            var last = new HandAnchor();
            SyncLane(0, slots.com_Player_1, ref last);
            SyncLane(1, slots.com_Player_2, ref last);
            SyncLane(2, slots.com_Player_3, ref last);
            SyncLane(3, slots.com_Player_4, ref last);
            SyncHandToggle(hud, last);
            if (showReplayHands) PreviewHand();
            else ShowHandTip(null);
            retryHands = default(DateTime);
        }
    }
}
