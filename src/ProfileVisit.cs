using System;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;
using FairyGUI;
using GameLogic;
using Account = UI.AccountInfoWindow;

namespace ReplayByCodeMod
{
    public sealed partial class ReplayController
    {
        private ProfileVisit profileVisit;

        // AccountLogic reuses one PlayerCareer for both profile and record
        // replies. The list, scroll position and selected row belong to the
        // window, so leave that window mounted and save only its player data.
        private sealed class ProfileVisit
        {
            internal readonly ProfileVisit Previous;
            internal readonly Account Parent;
            internal readonly GComponent Pane;
            internal readonly PlayerCareer Shared, Saved = new PlayerCareer();
            private readonly string nick;
            internal Account Child;
            internal long Target, LoadDeadline;
            internal UniTask.Awaiter Show;
            internal bool Loading;

            internal ProfileVisit(Account parent, PlayerCareer career, ProfileVisit previous)
            {
                Previous = previous;
                Parent = parent;
                Pane = parent.contentPane;
                Shared = career;
                nick = career.GetNick(false);
                Copy(career, Saved);
            }

            // UpdateData replaces these lists, it doesn't edit their elements.
            // Keep the original references used by the existing row callbacks.
            private void Copy(PlayerCareer source, PlayerCareer target)
            {
                target.playerId = source.playerId;
                target.UpdateBaseInfo(nick, source._LV, source._HeadIcon, source._LabelData);
                target.StandingPainting = source.StandingPainting;
                target.acheveIds = source.acheveIds;
                target.isShowData = source.isShowData;
                target.isShowFight = source.isShowFight;
                target.Records = source.Records;
                target.statistics = source.statistics;
                target.recordDetail = source.recordDetail;
                target.praiseNum = source.praiseNum;
            }

            // On a visible, initialized window TryShowAsync only rebinds the
            // model. It neither runs OnShown nor resets the selected tab.
            private static void Bind(Account window, PlayerCareer career)
            {
                if (Visible(window) && window.initialized)
                    window.TryShowAsync(career).GetAwaiter().GetResult();
            }

            internal void Open(long id)
            {
                Target = id;
                // The game's completion always targets the cached root, even
                // when this visit started from another player's details.
                var root = this;
                while (root.Previous != null) root = root.Previous;
                if (root != this) Bind(root.Parent, root.Saved);
                Bind(Parent, Saved);
                Pane.touchable = false;
                Child = new Account(UIWindowType.AccountInfo);
                LoadDeadline = DateTime.UtcNow.AddSeconds(12).Ticks;
                Show = Child.TryShowAsync(Shared).GetAwaiter();
                Loading = true;
            }

            internal bool CanOpen()
            {
                bool busy;
                return Parent.contentPane == Pane && ProfileInteractive(Pane) &&
                       VisibleFight(Pane, out busy) != null && !busy;
            }

            internal void Restore(long id)
            {
                if (Target != 0 && !Pane.isDisposed && Parent.contentPane == Pane) Pane.touchable = true;
                if (Shared.playerId != id) return;
                Copy(Saved, Shared);
                if (Parent.contentPane == Pane) Bind(Parent, Shared);
            }

            // BaseWindow.OnHide stops videos for the entire AccountInfo type,
            // including the card behind the closing window. Rebinding an open
            // profile skips OnShown, so restart just its stopped background.
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal void ResumeCard()
            {
                var background = Saved._LabelData;
                if (!background.Item2 || string.IsNullOrEmpty(background.Item1) ||
                    Shared.playerId != Saved.playerId || !Visible(Parent) ||
                    Parent.contentPane != Pane || Pane.isDisposed || !UI.CriMovieManager.hasInstance) return;
                var label = (Pane as UI.UIAccountInfoWindow)?.com_Main?.com_Label as UI.UICom_PlayerLabel;
                var video = label?.loader_Label?.com_Loader?.loader_Video;
                if (label == null || label.isDisposed || video == null || video.isDisposed || !video.DisposeCirMovie)
                    return;
                UI.CommonUIManager.RendererLabel(UIType.Window, (int)UIWindowType.AccountInfo,
                                                 label, background.Item1, true);
            }

            internal void Close()
            {
                try
                {
                    if (Child == null) return;
                    if (!Loading) Release(Child);
                    else
                    {
                        // A native blur capture may still be waiting for the
                        // next frame during a scene change or mod unload.
                        var wait = Show;
                        var window = Child;
                        Action discard = delegate {
                            try { wait.GetResult(); } catch (Exception) { }
                            try { Release(window); } catch (Exception) { }
                        };
                        if (wait.IsCompleted) discard();
                        else wait.OnCompleted(discard);
                    }
                }
                finally { Restore(Target); }
                // AccountInfoWindow.OnHide restores the lobby's keyboard
                // focus even when the previous account window is still open.
                if (Visible(Parent) && UI.UIManager.hasInstance)
                    UI.UIManager.inst.currentPanel?.LoseFocus();
            }

            private static void Release(Account window)
            {
                if (window.isDisposed) return;
                var pane = window.contentPane;
                if (pane != null && !pane.isDisposed) GTween.Kill(pane, false);
                if (window.isShowing) window.HideImmediately();
                // BaseWindow.Dispose unloads the shared AccountInfo package
                // used by the original window. Release just this instance.
                window.contentPane = null;
                if (pane != null && !pane.isDisposed) pane.Dispose();
                window.RemoveEventListeners();
                window.displayObject?.Dispose();
            }
        }

        private void UpdateProfileVisits()
        {
            if (openingPlayer == null && profileVisit == null) return;
            try { TickProfileVisits(); }
            catch (Exception e)
            {
                Log.Warn("切换资料页失败 " + e.GetType().Name);
                openingPlayer = null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void TickProfileVisits()
        {
            var action = openingPlayer;
            if (action != null && (action.Received || DateTime.UtcNow.Ticks >= action.Deadline))
            {
                openingPlayer = null;
                var visit = action.Visit;
                var line = action.Line;
                if (!action.Received || visit.Shared.playerId != action.Id)
                {
                    line.Notice(action.Received ? "资料加载失败" : "资料加载超时");
                }
                else if (visit.Previous != profileVisit || !line.Active || !line.Selected() ||
                         action.Id != line.Id || action.Record != line.Record || Core.GameSettings.IncoverMode ||
                         !visit.CanOpen() || Front() != visit.Parent)
                {
                    visit.Restore(action.Id);
                }
                else
                {
                    line.Restore();
                    profileVisit = visit;
                    try { visit.Open(action.Id); }
                    catch { PopProfile(); throw; }
                    scanDelay = 0;
                }
            }
            while (profileVisit != null)
            {
                var visit = profileVisit;
                if (visit.Loading)
                {
                    try
                    {
                        if (!visit.Show.IsCompleted)
                        {
                            if (DateTime.UtcNow.Ticks < visit.LoadDeadline && Visible(visit.Parent)) return;
                            PopProfile();
                            continue;
                        }
                        visit.Loading = false;
                        visit.Show.GetResult();
                    }
                    catch { PopProfile(); throw; }
                }
                if (visit.Child.isShowing && !visit.Child.isDisposed &&
                    visit.Parent.isShowing && !visit.Parent.isDisposed) break;
                PopProfile();
            }
        }

        private void PopProfile(bool resumeCard = true)
        {
            var visit = profileVisit;
            profileVisit = visit.Previous;
            scanDelay = 0;
            try { visit.Close(); }
            catch (Exception e) { Log.Warn("返回战绩详情失败 " + e.GetType().Name); }
            if (!resumeCard) return;
            try { visit.ResumeCard(); }
            catch (Exception e) { Log.Warn("恢复动态名片失败 " + e.GetType().Name); }
        }

        private Account CloseProfileVisits(bool resumeOriginal = false)
        {
            var action = openingPlayer;
            openingPlayer = null;
            if (action != null && action.Received)
            {
                try { action.Visit.Restore(action.Id); }
                catch (Exception e) { Log.Warn("恢复玩家资料失败 " + e.GetType().Name); }
            }
            Account original = null;
            while (profileVisit != null)
            {
                original = profileVisit.Parent;
                PopProfile(resumeOriginal && profileVisit.Previous == null);
            }
            return original;
        }
    }
}
