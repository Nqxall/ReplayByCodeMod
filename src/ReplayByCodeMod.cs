using System;
using System.Runtime.CompilerServices;
using CesiumLoader.SDK.Configuration;
using CesiumLoader.SDK.Inputs;
using CesiumLoader.SDK.Manifests;
using CesiumLoader.SDK.Mods;
using CesiumLoader.SDK.UserInterface;
using Cysharp.Threading.Tasks;
using FairyGUI;
using GameLogic;
using GameLogic.Replay;
using UnityEngine;
using UnityEngine.SceneManagement;
using Account = UI.AccountInfoWindow;
using LoadResult = System.ValueTuple<byte[], GameLogic.ReplayLogic.ReplayLoadStatus>;

[assembly: ModManifest("回放功能增强", "0.3.0", "Nyxal",
    "用对局码或战绩打开回放，查看手牌和合作挑战的地图与难度。支持复制 UID、查看玩家资料、备注收藏、独立备份和跨版本试播。",
    Permissions = ModPermission.ReadGameState |
                  ModPermission.Input | ModPermission.UI | ModPermission.FileSystem | ModPermission.Network,
    Platforms = ModPlatform.Windows | ModPlatform.Android, SdkVersion = "4.6.1")]

namespace ReplayByCodeMod
{
    public static class ModEntry
    {
        public static void Main()
        {
            SdkManifest.ExportSidecar();
            ModBase.Run(new ReplayController());
        }

        [ModConfigDefaults]
        public static void Populate(ModConfig cfg)
        {
            cfg.SetDefault("Enabled", true, ConfigDoc.Of("启用回放功能增强。关闭后立即移除模组界面并停用快捷键。"));
            cfg.SetDefault("OpenPanelKey", "R", ConfigDoc.Of("大厅或个人信息页打开面板的单键，默认 R。设为 None 可只用按钮。"));
            cfg.SetDefault("PageSize", 4, ConfigDoc.Of("收藏和本地回放每页显示的条数，可设为 1 到 4。"));
            cfg.SetDefault("ShowReplayHands", true, ConfigDoc.Of("在回放中显示所有角色的手牌。点击角色列表下方的手牌开关会记住选择。"));
            cfg.SetDefault("ReplayHandRows", 2, ConfigDoc.Of("回放手牌排布。2 为双排，1 为单排，0 为停用手牌和开关。"));
            cfg.SetDefault("ShowRecordUid", true, ConfigDoc.Of("点战绩中的 UID 复制数字。举报和拉黑出现后，再点同一行的其他位置查看资料。匿名模式下停用。"));
            cfg.SetDefault("ShowRecordMap", true, ConfigDoc.Of("在输入框下方和已保存列表显示地图，合作挑战同时显示难度。战绩列表和详情只补充合作挑战。本地保存最近 512 场 PVE 的对局码与地图信息。"));
            cfg.SetDefault("OnlineRecordMap", true, ConfigDoc.Of("输入对局码、查看当前页收藏或浏览个人战绩时，本地缺少地图信息就向游戏官方回放服请求开局片段。关闭后只读本地。"));
        }
    }

    public sealed partial class ReplayController : ModBase
    {
        public override string Name { get { return "回放功能增强"; } }
        public override string Version { get { return "0.3.0"; } }
        public override string Author { get { return "Nyxal"; } }
        public override string Description { get { return "用对局码或战绩打开回放，查看各角色的手牌。在战绩中复制 UID、查看玩家资料。支持备注收藏、独立备份和跨版本试播。"; } }

        private enum Phase { Idle, Loading, Opening }
        private Phase phase;
        private UniTask<LoadResult>.Awaiter load;
        private UniTask<bool>.Awaiter show;
        private Account origin;
        private ReplayLogic owner;
        private string requested;
        private object openingPackage;
        private GComponent host, panel, pane;
        private GGraph backdrop;
        private float lastWidth, lastHeight;
        private UI.HomePanel home;
        private GComponent launcher;
        private GTextField launcherTitle;
        private Stage stage;
        private bool enabled = true;
        private KeyCode openKey = KeyCode.R;
        private DateTime nextKeyPoll;
        private int scanDelay, listenerDelay, lastRootChildren;
        private bool clicked, guiRequested, wasHeld, warnedInput, warnedStage, warnedButton;
        private GTextInput input;
        private GTextField hint, playText;
        private GComponent play;
        private bool submit, dismiss, disposed, warned;
        private const string Help = "可粘贴对局码，或点击下方的记录查看回放。";
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Mobile() { return Application.isMobilePlatform; }
        private static bool TouchMode
        {
            get
            {
                if (Stage.touchScreen) return true;
                try { return Mobile(); }
                catch (Exception) { return false; }
            }
        }
        private string LauncherText(bool touch)
        {
            return touch || openKey == KeyCode.None ? Name : Name + "  " + openKey;
        }

        public override void OnInitialize()
        {
            disposed = false;
            OnConfigChanged();
            Log.Info(Version + (enabled ? " 已就绪，快捷键 " + openKey : " 已关闭。"));
        }

        public override void OnConfigChanged()
        {
            if (disposed) return;
            try
            {
                var cfg = Config;
                if (cfg == null) return;
                ModEntry.Populate(cfg);
                enabled = cfg.GetBool("Enabled", true);
                if (!enabled) ClearScene(keepProfile: true);
                showRecordUid = cfg.GetBool("ShowRecordUid", true);
                if (!showRecordUid) ClearRecordUids();
                ConfigureRecordMaps(enabled && cfg.GetBool("ShowRecordMap", true), cfg.GetBool("OnlineRecordMap", true));
                bool show = cfg.GetBool("ShowReplayHands", true);
                int rows = Math.Max(0, Math.Min(2, cfg.GetInt("ReplayHandRows", 2)));
                if (rows != handRows || show != showReplayHands)
                {
                    handRows = rows;
                    showReplayHands = show;
                    ClearReplayHands();
                }
                var key = cfg.GetEnum("OpenPanelKey", KeyCode.R);
                if (!Enum.IsDefined(typeof(KeyCode), key) || key == KeyCode.Escape ||
                    key == KeyCode.LeftControl || key == KeyCode.RightControl || key == KeyCode.LeftAlt ||
                    key == KeyCode.RightAlt || key == KeyCode.LeftShift || key == KeyCode.RightShift)
                    key = KeyCode.R;
                if (openKey != key)
                {
                    openKey = key;
                    guiRequested = wasHeld = false;
                    if (launcherTitle != null && !launcherTitle.isDisposed) launcherTitle.text = LauncherText(TouchMode);
                }
                int size = Math.Max(1, Math.Min(4, cfg.GetInt("PageSize", 4)));
                if (PageSize != size)
                {
                    PageSize = size;
                    if (phase == Phase.Idle && refreshList != null && StillHere()) refreshList();
                }
                cfg.SaveIfDirty();
            }
            catch (Exception e) { Log.Warn("应用回放配置失败，保留可用设置。" + e.GetType().Name); }
        }

        public override void OnUpdate()
        {
            if (disposed || !enabled) return;
            if (showRecordMap) UpdateMapSummary();
            if (handRows > 0) UpdateReplayHands();
            try
            {
                if (--listenerDelay <= 0)
                {
                    Listen();
                    listenerDelay = stage == null ? 30 : 120;
                }
                bool key = PollKey();
                UpdateProfileVisits();
                if (!CanOpen) clicked = guiRequested = false;
                Tick(key);
            }
            catch (Exception e)
            {
                if (!warned) Log.Warn("回放入口异常：" + e.GetType().Name + " / " + phase);
                warned = true;
                ResetRequest();
                Close();
            }
        }

        private void Tick(bool key)
        {
            if (phase == Phase.Opening)
            {
                if (!show.IsCompleted) return;
                bool ok = false;
                try { ok = show.GetResult(); }
                catch (Exception e)
                {
                    Log.Warn("原生回放界面打开异常：" + e.GetType().Name);
                    // An exception can leave the native session in its loading state.
                    // Only release the exact, newly loaded package from this attempt.
                    var session = owner.Session;
                    if (session != null && openingPackage != null &&
                        ReferenceEquals(session.CurrentPackage, openingPackage) &&
                        !session.IsPlaying && !session.IsPaused)
                    {
                        try { owner.ExitReplay(); }
                        catch (Exception cleanup) { Log.Warn("回放状态清理失败：" + cleanup.GetType().Name); }
                    }
                }
                string previousCode = requested;
                Account previous = origin;
                UI.HomePanel previousHome = home;
                ResetRequest();
                origin = null;
                home = null;
                if (ok)
                {
                    if (profileVisit != null && previous == profileVisit.Child)
                        previous = CloseProfileVisits();
                    if (Visible(previous)) previous.QuitInfoWindow();
                    Log.Info("已打开游戏原生回放界面。");
                }
                else if ((Visible(previous) && Front() == previous) ||
                         (previousHome != null && Home() == previousHome && Front() == null))
                {
                    Open(previous, previousHome, previousCode);
                    if (panel != null) Feedback("游戏无法打开这份回放。", true);
                }
                return;
            }
            if (phase == Phase.Loading)
            {
                WatchEditor();
                if (!load.IsCompleted)
                {
                    if (CanOpen) CheckEntry(key);
                    return;
                }
                LoadResult data;
                try { data = load.GetResult(); }
                catch (Exception e)
                {
                    Log.Warn("读取回放失败：" + e.GetType().Name);
                    if (savingFile) FinishSave(default(LoadResult));
                    else if (StillHere()) Fail("回放读取中断，请检查网络并重试。");
                    else { ResetRequest(); Close(); }
                    return;
                }
                load = default(UniTask<LoadResult>.Awaiter);
                if (savingFile) { FinishSave(data); return; }
                if (!StillHere()) { ResetRequest(); Close(); return; }
                if (!CanInteract())
                {
                    Fail("回放已读完，但有其他窗口在前面。请关闭后再试。");
                    return;
                }
                ValidateAndOpen(data);
                return;
            }

            if (panel == null)
            {
                CheckEntry(key);
                return;
            }

            WatchEditor();
            if (panel == null) return;
            if (menuAction != null)
            {
                EventCallback0 action = menuAction;
                menuAction = null;
                submit = false;
                if (CanInteract()) action();
                return;
            }
            if (!submit)
            {
                UpdateEntryPreview();
                UpdateSavedMaps();
                return;
            }
            submit = false;
            if (!CanInteract())
            {
                Feedback("请先关闭遮挡输入框的窗口。", true);
                Log.Info("其他界面位于前台，已暂缓提交。");
                return;
            }
            BeginLoad(Rules.Parse(input.text));
        }

        private void BeginLoad(string code, bool saveFile = false, bool localOnly = false, EventCallback0 back = null)
        {
            CancelEntryPreview(true);
            if (code == null) { Feedback("请输入完整的纯数字对局码。", true); return; }
            var replay = ReadyReplay(out var blocked);
            if (replay == null)
            {
                Feedback((saveFile ? "号码和备注已保存。" : "") + blocked, true);
                return;
            }
            requested = code;
            savingFile = saveFile;
            if (saveFile) lastSaveNotice = null;
            owner = replay;
            Busy(true);
            try
            {
                // Resolve local saves before asking the game to fetch anything.
                if (TryLocal(code, saveFile, back)) return;
                if (localOnly || owner.IsReplayCached(code))
                {
                    Fail("本地文件已移动或不可读，未发起下载。");
                    return;
                }
                Log.Info(saveFile ? "正在请求游戏保存回放。" : "开始临时加载回放。");
                if (saveFile) playText.text = "保存中…";
                Feedback(saveFile ? "正在下载并备份，关闭面板后仍会继续。" : "正在向游戏请求回放…", false);
                load = owner.TryLoadReplayFile(code, saveFile).GetAwaiter();
                phase = Phase.Loading;
            }
            catch (Exception e)
            {
                Log.Warn("读取或请求回放失败：" + e.GetType().Name);
                if (panel != null && input != null) Fail("读取失败，请检查本地文件或网络连接。");
                else { ResetRequest(); Close(); }
            }
        }

        // A broken backup must not hide the native file, and a bad local
        // source should never trigger an unexpected download or deletion.
        private bool TryLocal(string code, bool saveFile, EventCallback0 back)
        {
            string failure = null;
            for (int i = 0; i < 2; ++i)
            {
                bool backup = i == 0;
                byte[] bytes;
                bool legacyBackup;
                try { bytes = LocalReplays.Read(code, backup, out legacyBackup); }
                catch (Exception e)
                {
                    Log.Warn((backup ? "独立备份" : "原生文件") + "读取失败：" + e.GetType().Name);
                    failure = "本地文件无法读取，请检查文件及权限。";
                    continue;
                }
                if (bytes == null) continue;
                if (saveFile)
                {
                    FinishSave(new LoadResult(bytes, ReplayLogic.ReplayLoadStatus.Success));
                    return true;
                }
                string recorded, current, summary;
                string error = Inspect(bytes, backup, out recorded, out current, out summary);
                if (error != null)
                {
                    failure = error;
                    Log.Warn(backup ? "独立备份未通过检查，尝试同号原生文件。" : "原生文件未通过检查。");
                    continue;
                }
                if (legacyBackup)
                {
                    // Migrate only a selected, validated backup. A full or read-only
                    // mod directory must not block playback of the original.
                    try { LocalReplays.WriteNew(code, bytes); }
                    catch (Exception e) { Log.Warn("旧备份迁移失败，继续使用原件。" + e.GetType().Name); }
                }
                if (failure != null) Log.Info("已改用同号原生回放，保留原备份。");
                else Log.Info(backup ? "正在只读打开独立备份。" : "正在只读打开原生回放。");
                if (recorded == current) OpenNative(bytes);
                else ConfirmLegacy(bytes, recorded, current, summary, back, failure != null);
                return true;
            }
            if (failure == null) return false;
            Fail(failure);
            return true;
        }

        private string Inspect(byte[] bytes, bool backup, out string recorded, out string current, out string summary)
        {
            recorded = current = summary = null;
            if (bytes == null || bytes.Length == 0) return "本地回放文件为空。";
            try
            {
                var settlement = ReplayLoader.TryParseReplaySettlementOnly(bytes);
                var finish = settlement.Item1;
                if (finish == null) return "这份回放缺少可用的结算信息。";
                string app = Core.GameSettings.APP_VERSION, res = Core.GameSettings.RES_VERSION;
                recorded = finish.Version;
                string error = Rules.CheckHeader(requested, finish.ReplayId, recorded, app, res);
                if (error != null) return error;
                RememberSnapshot(requested, settlement.Item2);
                current = app + "-" + res;
                // If another copy is available, catch truncated archives before
                // handing off to the native session, even on the same version.
                bool legacy = !Rules.SameVersion(recorded, app, res);
                if (!legacy && !(backup && owner.IsReplayCached(requested))) return null;
                if (settlement.Item2 == null) return "回放缺少结算快照，已停止。";
                return CheckLegacy(bytes, requested, recorded, out summary);
            }
            catch (Exception e)
            {
                Log.Warn("读取回放结算信息失败：" + e.GetType().Name);
                return "无法解析这份回放的结算信息。";
            }
        }

        private void ValidateAndOpen(LoadResult result)
        {
            if (result.Item2 != ReplayLogic.ReplayLoadStatus.Success ||
                result.Item1 == null || result.Item1.Length == 0)
            {
                Fail(result.Item2 == ReplayLogic.ReplayLoadStatus.DownloadFailed
                    ? "下载失败，请检查对局码、区服和网络。"
                    : "游戏未能读取这份回放。");
                return;
            }
            var ready = ReadyReplay(out var blocked);
            if (owner == null || owner != ready)
            {
                Fail(blocked ?? "当前游戏状态已改变，请回到大厅后重试。");
                return;
            }
            string recorded, current, summary;
            string error = Inspect(result.Item1, false, out recorded, out current, out summary);
            if (error != null) { Fail(error); return; }
            if (recorded != current) ConfirmLegacy(result.Item1, recorded, current, summary);
            else OpenNative(result.Item1);
        }

        private bool savingFile, lastSaveError;
        private string lastSaveNotice;
        private bool CanOpen
        {
            get
            {
                return panel == null && openingPlayer == null && (profileVisit == null || !profileVisit.Loading) &&
                       (phase == Phase.Idle || (phase == Phase.Loading && savingFile));
            }
        }

        private static bool IsLocal(string code)
        {
            if (LocalReplays.Archived(code)) return true;
            try
            {
                var game = CurrentGame();
                return game != null && game.replay != null && game.replay.IsReplayCached(code);
            }
            catch (Exception) { return false; }
        }

        private void SaveFile(string code)
        {
            if (LocalReplays.Archived(code))
            {
                Feedback("号码和备注已保存，保留已有备份。", false);
                return;
            }
            BeginLoad(code, true);
        }

        // A confirmed save remains a save even if its originating form has
        // closed. Playback, in contrast, always requires a live foreground UI.
        private void FinishSave(LoadResult result)
        {
            string code = requested;
            ResetRequest();
            bool error;
            string notice = StoreReplay(code, result, out error);
            if (StillHere())
            {
                Busy(false);
                if (!error && CanInteract()) ShowMain(input.text, false);
                Feedback(notice, error);
            }
            else
            {
                Close();
                lastSaveNotice = notice;
                lastSaveError = error;
                if (error) Log.Warn(notice); else Log.Info(notice);
            }
        }

        private string StoreReplay(string code, LoadResult result, out bool error)
        {
            error = true;
            if (result.Item2 == ReplayLogic.ReplayLoadStatus.SaveLimitReached)
                return "游戏原生保存已达上限。已保留号码和备注，未下载。";
            if (result.Item2 != ReplayLogic.ReplayLoadStatus.Success || result.Item1 == null || result.Item1.Length == 0)
                return "下载失败。已保留号码和备注，可在编辑中重试。";
            try
            {
                var settlement = ReplayLoader.TryParseReplaySettlementOnly(result.Item1);
                var finish = settlement.Item1;
                if (finish == null || finish.ReplayId != code)
                    return "无法核对回放 ID，未生成备份。号码和备注已保留。";
                RememberSnapshot(code, settlement.Item2);
                bool created = LocalReplays.WriteNew(code, result.Item1);
                error = false;
                return created ? "号码和备注已保存，回放文件已独立备份。" : "本地已存在备份，未覆盖。";
            }
            catch (Exception e)
            {
                Log.Warn("备份回放失败：" + e.GetType().Name);
                return "未完成独立备份。号码和备注已保留，请检查磁盘空间和权限。";
            }
        }

        // Parse the original payload with the client's own decoder before
        // offering cross-version playback. This does not create a replay session.
        private static string CheckLegacy(byte[] bytes, string code, string version, out string summary)
        {
            summary = null;
            try
            {
                var parsed = ReplayLoader.LoadServerPackStream(bytes);
                if (!parsed.Success || parsed.GameFinish == null || parsed.Package == null ||
                    parsed.GameFinish.ReplayId != code || parsed.GameFinish.Version != version)
                    return "当前客户端无法完整解析这份旧回放，已停止。";
                var package = parsed.Package;
                if (package.Frames == null || package.Frames.Count == 0 ||
                    package.TurnNodes == null || package.TurnNodes.Count == 0)
                    return "旧回放缺少有效帧或回合节点，已停止。";
                summary = package.Frames.Count + " 帧  ·  " + package.TurnNodes.Count + " 个回合节点";
                return null;
            }
            catch (Exception)
            {
                return "旧回放解码失败，可能与当前版本不兼容。";
            }
        }

        // Only hold the unmodified byte array in the confirmation callbacks.
        // Disposing the form releases it unless native playback has started.
        private void ConfirmLegacy(byte[] bytes, string recorded, string current, string summary,
                                   EventCallback0 back = null, bool fallback = false)
        {
            string code = requested;
            var source = owner;
            ResetRequest();
            Form(fallback ? "跨版本回放 · 已改用原生文件" : "跨版本回放", 428);
            Label(pane, 32, 74, 588, 38, "对局码   " + code, 21, 0xEDF4FF, false, true);
            Label(pane, 32, 119, 588, 38, "录制版本   " + Rules.ShortVersion(recorded), 21, 0xFFCA56, false, true);
            Label(pane, 32, 157, 588, 38, "当前版本   " + Rules.ShortVersion(current), 21, 0xCFDAEE, false, false);
            Label(pane, 32, 202, 588, 38, "已解析   " + summary, 20, 0x8CEBD0, false, true);
            Label(pane, 32, 250, 590, 36, "新旧机制或资源不同，画面和操作结果可能有偏差，", 19, 0xFFCFAB, false, false);
            Label(pane, 32, 285, 590, 36, "也可能中途停止。试播不会改写原文件。", 19, 0xFFCFAB, false, false);
            GTextField caption;
            Button(pane, 32, 345, 208, "返回", 0x334766, 0xEDF4FF, delegate {
                QueueMenu(delegate { if (back != null) back(); else ShowMain(code, false); });
            }, out caption, 54, 21).name = "CancelLegacy";
            Button(pane, 256, 345, 364, "尝试播放", 0xFFCA56, 0x312407, delegate {
                QueueMenu(delegate {
                    var ready = ReadyReplay(out var blocked);
                    if (source == null || ready != source)
                    {
                        ShowMain(code, false);
                        Feedback(blocked ?? "当前状态已改变，请返回大厅后重试。", true);
                        return;
                    }
                    owner = source;
                    requested = code;
                    OpenNative(bytes);
                });
            }, out caption, 54, 22).name = "TryLegacy";
        }

        private void OpenNative(byte[] bytes)
        {
            Log.Info("正在将原始回放交给游戏原生播放器。");
            HidePanel();
            object previous = owner.Session == null ? null : owner.Session.CurrentPackage;
            show = owner.ShowReplayResultAsync(bytes).GetAwaiter();
            var current = owner.Session == null ? null : owner.Session.CurrentPackage;
            openingPackage = ReferenceEquals(previous, current) ? null : current;
            phase = Phase.Opening;
        }

        private static GameLogicManager CurrentGame()
        {
            return GameLogicManager.hasInstance ? GameLogicManager.inst : null;
        }

        private static string MatchBlockReason(MatchData data)
        {
            if (data == null) return null;
            bool matching = data.MatchStatus == party.model.MatchTeamInfo.Types.State.Matching;
            if (!data.InTeam)
            {
                // Native playback checks InTeam. Waiting/Playing alone cannot
                // prove membership. Keep the extra queue guard during a sync,
                // but Dispose clears both team fields without clearing status.
                if (!matching) return null;
                if (data.TeamId == 0 && data.TeamPlayers?.Count == 0) return null;
            }
            return matching
                ? "正在匹配，请先取消匹配。"
                : "当前仍在队伍中，请先退出队伍。";
        }

        private static bool ReplayBusy(ReplaySession session, bool hasRoom)
        {
            if (session == null || !session.IsReplay) return false;
            // IsReplay is true even for a finished or failed session. A replay
            // with a room, player, or pending load must still be left alone.
            return hasRoom || session.CurrentPlayer != null ||
                   (session.State != ReplayState.Finished && session.State != ReplayState.Error);
        }

        private string lastReplayBlock;
        private ReplayLogic ReadyReplay(out string blocked)
        {
            var g = CurrentGame();
            if (g == null || g.match == null || g.room == null || g.replay == null)
                blocked = "游戏数据尚未就绪，请稍后重试。";
            else if (ReplayBusy(g.replay.Session, g.room.curRoomInfo != null))
                blocked = "请先退出当前回放。";
            else if (g.room.IsInRoom)
                blocked = "请先退出当前房间或对局。";
            else
            {
                blocked = MatchBlockReason(g.match.matchData);
                if (blocked == null && !g.match.CheckOperateForMatch())
                    blocked = "游戏暂不允许此操作，请检查匹配状态。";
            }
            if (blocked != null && blocked != lastReplayBlock)
            {
                var data = g?.match?.matchData;
                var session = g?.replay?.Session;
                // No replay code, team ID or player data in diagnostics.
                Log.Info("回放操作未执行：" + blocked +
                    " 匹配=" + (data == null ? "-" : data.MatchStatus.ToString()) +
                    " 组队=" + (data?.InTeam == true) +
                    " 回放=" + (session == null ? "-" : session.State.ToString()));
            }
            lastReplayBlock = blocked;
            return blocked == null ? g.replay : null;
        }

        // Queue actions for the next update. Only consume Escape when it is
        // directed at our editor so the underlying profile remains open.
        private void OnGuiKey(EventContext evt)
        {
            if (disposed || !enabled || evt == null || evt.inputEvent == null) return;
            if (evt.inputEvent.keyCode == KeyCode.Escape && panel != null && CanInteract())
            {
                dismiss = true;
                evt.StopPropagation();
                return;
            }
            if (openKey != KeyCode.None && evt.inputEvent.keyCode == openKey && CanOpen &&
                !evt.inputEvent.ctrlOrCmd && !evt.inputEvent.alt && !evt.inputEvent.shift && ShortcutAllowed())
                guiRequested = true;
        }

        private void OnLauncherClicked()
        {
            if (enabled && !disposed && CanOpen)
                clicked = true;
        }

        private void RemoveListener()
        {
            Stage old = stage;
            stage = null;
            if (old != null && !old.isDisposed) old.onKeyDown.RemoveCapture(OnGuiKey);
        }

        private void Listen()
        {
            try
            {
                Stage next = Stage.inst;
                if (stage == next && next != null && !next.isDisposed) return;
                RemoveListener();
                if (next == null || next.isDisposed) return;
                next.onKeyDown.AddCapture(OnGuiKey);
                stage = next;
            }
            catch (Exception e)
            {
                if (!warnedStage) Log.Warn("键盘事件绑定失败：" + e.GetType().Name);
                warnedStage = true;
            }
        }

        // A letter shortcut must never fire while typing in a game field or IME.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool Focused() { return Application.isFocused; }

        private static bool ShortcutAllowed()
        {
            try { return Focused() && !FairyGuiHelper.IsAnyTextInputFocused(); }
            catch (Exception) { return false; }
        }

        private bool PollKey()
        {
            if (openKey == KeyCode.None || (warnedInput && DateTime.UtcNow < nextKeyPoll)) return false;
            try
            {
                bool held = InputService.IsKeyHeld(openKey);
                bool first = held && !wasHeld;
                wasHeld = held;
                bool trigger = first && ShortcutAllowed() &&
                       !InputService.IsKeyHeld(KeyCode.LeftControl) && !InputService.IsKeyHeld(KeyCode.RightControl) &&
                       !InputService.IsKeyHeld(KeyCode.LeftAlt) && !InputService.IsKeyHeld(KeyCode.RightAlt) &&
                       !InputService.IsKeyHeld(KeyCode.LeftShift) && !InputService.IsKeyHeld(KeyCode.RightShift);
                warnedInput = false;
                return trigger;
            }
            catch (Exception e)
            {
                if (!warnedInput) Log.Warn("SDK 快捷键 " + openKey + " 读取失败，稍后重试。仍可点击入口。" + e.GetType().Name);
                nextKeyPoll = DateTime.UtcNow.AddSeconds(2);
                warnedInput = true;
                return false;
            }
        }

        // The game's GetTopWindow counts hidden and decorative windows too.
        // Only game windows and modals can block actions on the host.
        private Window Front()
        {
            GRoot root = GRoot.inst;
            if (root == null || root.isDisposed) return null;
            for (int i = root.numChildren - 1; i >= 0; --i)
            {
                Window w = root.GetChildAt(i) as Window;
                if (!Visible(w) || w.alpha <= 0.001f) continue;
                if (w.modal) return w;
                // Native copy shows a temporary message in a persistent, touchable
                // overlay. Leave it intact and keep looking for the window below.
                if (w.GetType() == typeof(UI.SystemTipsWindow)) continue;
                if (w is UI.BaseWindow && w.touchable) return w;
            }
            return null;
        }

        private static UI.HomePanel Home()
        {
            if (!UI.UIManager.hasInstance) return null;
            var ui = UI.UIManager.inst;
            var current = ui == null ? null : ui.currentPanel;
            return current is UI.HomePanel && current.IsOpen() ? (UI.HomePanel)current : null;
        }

        private static bool Visible(Window w)
        {
            return w != null && !w.isDisposed && w.visible && w.isShowing && w.onStage;
        }

        // BaseWindow fades contentPane and disables its direct children before
        // the Window leaves the stage. Inherit that transition on all controls.
        private static GComponent ProfileContent(Account account)
        {
            if (!Visible(account)) return null;
            var content = account.contentPane;
            return content != null && !content.isDisposed && content.parent == account &&
                   content.visible && content.onStage ? content : null;
        }

        private static bool ProfileInteractive(GComponent content)
        {
            return content != null && content.touchable && content.touchableChildes && content.alpha > 0.001f;
        }

        // Being temporarily covered does not mean the user left the screen.
        private bool StillHere()
        {
            if (panel == null || panel.isDisposed || host == null || host.isDisposed ||
                panel.parent != host) return false;
            if (origin != null) return !origin.isDisposed && origin.isShowing &&
                                       host == origin.contentPane && host.parent == origin;
            return home != null && Home() == home && home.UIObject == host;
        }

        private bool CanInteract()
        {
            return StillHere() && host.visible && host.onStage &&
                   (origin == null || ProfileInteractive(host)) && Front() == origin;
        }

        private void LayoutEditor()
        {
            float w = host.width > 0f ? host.width : GRoot.inst.width;
            float h = host.height > 0f ? host.height : GRoot.inst.height;
            if (w == lastWidth && h == lastHeight) return;
            lastWidth = w;
            lastHeight = h;
            panel.SetSize(w, h);
            var shade = new Color(0.02f, 0.05f, 0.12f, 0.58f);
            backdrop.DrawRect(w, h, 0, shade, shade);
            float scale = Math.Max(0.1f, Math.Min(1f, Math.Min((w - 24f) / pane.width, (h - 24f) / pane.height)));
            pane.SetScale(scale, scale);
            pane.SetXY(Math.Max(0f, (w - pane.width * scale) * 0.5f),
                       Math.Max(0f, (h - pane.height * scale) * 0.5f));
        }

        private void WatchEditor()
        {
            if (panel == null) return;
            if (dismiss) { Close(); return; }
            if (!StillHere())
            {
                Log.Info("输入层已移除，原页面关闭或控件已脱离。");
                Close();
                return;
            }
            if (origin != null && showRecordUid)
            {
                bool busy;
                var detail = VisibleFight(host, out busy);
                SyncRecordUids(origin, detail, busy);
            }
            RefreshEntryPrompt();
            LayoutEditor();
        }

        private void FocusInput()
        {
            // A focus request opens the soft keyboard on touch devices.
            if (input == null || input.isDisposed || TouchMode) return;
            try { input.RequestFocus(); }
            catch (Exception e) { Log.Warn("请手动点击输入框：" + e.GetType().Name); }
        }

        private void RemoveLauncher()
        {
            WatchProfileStage(null);
            var old = launcher;
            launcher = null;
            launcherTitle = null;
            if (old == null || old.isDisposed) return;
            old.RemoveFromParent();
            old.Dispose();
        }

        private void SyncLauncher(GComponent content)
        {
            if (launcher != null && (launcher.isDisposed || content == null || launcher.parent != content))
                RemoveLauncher();
            if (content == null) return;
            if (launcher == null)
            {
                bool touch = TouchMode;
                launcher = Button(content, 0, touch ? 26 : 14, touch ? 244 : 218, LauncherText(touch),
                                  0x66E0C3, 0x102E34, OnLauncherClicked, out launcherTitle,
                                  touch ? 60 : 48, touch ? 22 : 20);
                launcher.name = "ReplayByCodeLauncher";
                launcher.sortingOrder = 100;
                launcher.touchable = content.touchableChildes;
            }
            float width = content.width > 0f ? content.width : GRoot.inst.width;
            float x = Math.Max(0f, (width - launcher.width) * 0.5f);
            if (launcher.x != x) launcher.SetXY(x, launcher.y);
            WatchProfileStage(stage);
        }

        private void CheckEntry(bool key)
        {
            bool click = clicked, gui = guiRequested;
            clicked = guiRequested = false;
            bool detailClick = pendingAction != DetailAction.None || pendingPlayer != null;
            bool openRequested = click || gui || key;
            // A reopened profile or a dismissed modal invalidates the idle delay.
            var root = GRoot.inst;
            int childCount = root == null || root.isDisposed ? 0 : root.numChildren;
            if (!openRequested && !detailClick && --scanDelay > 0 && childCount == lastRootChildren) return;
            lastRootChildren = childCount;
            Window front = Front();
            Account account = front as Account;
            // A new fight card can become valid on any frame, including when
            // no action bar exists yet. Only throttle outside the profile.
            scanDelay = account == null ? 6 : 1;
            GComponent content = ProfileContent(account);
            if (!openRequested || detailClick)
            {
                if (showRecordMap) SyncRecordMaps(account, content as UI.UIAccountInfoWindow);
                SyncReplayResults(content as UI.UIAccountInfoWindow);
                try { SyncActions(account, content); }
                catch (Exception e)
                {
                    if (!warnedCard) Log.Warn("对局详情按钮更新失败：" + e.GetType().Name);
                    warnedCard = true;
                    ClearRecordUids();
                    RemoveActions();
                }
                try { SyncLauncher(content); }
                catch (Exception e)
                {
                    if (!warnedButton) Log.Warn("创建回放按钮失败：" + e.GetType().Name);
                    warnedButton = true;
                }
                // A pending click may have lost its card or code during this update.
                if (pendingAction != DetailAction.None)
                {
                    CancelPlayer();
                    HandleDetail(content);
                }
                else if (pendingPlayer != null) HandlePlayer(account, content);
                return;
            }

            if (!click && !ShortcutAllowed()) return;
            if (click && (content == null || launcher == null || launcher.parent != content)) return;
            UI.HomePanel lobby = front == null && !click ? Home() : null;
            if (account == null && lobby == null)
            {
                Log.Info("仅在大厅或个人信息页响应，请关闭其他弹窗。");
                return;
            }
            Open(account, lobby);
        }

        private void ResetRequest()
        {
            phase = Phase.Idle;
            load = default(UniTask<LoadResult>.Awaiter);
            show = default(UniTask<bool>.Awaiter);
            owner = null;
            openingPackage = null;
            requested = null;
            savingFile = false;
            submit = dismiss = false;
        }

        private void Fail(string message)
        {
            if (savingFile) message = "号码和备注已保留。文件保存失败，可在编辑中重试。";
            ResetRequest();
            Busy(false);
            Feedback(message, true);
            if (CanInteract()) FocusInput();
        }

        private void Busy(bool value)
        {
            input.editable = !value;
            if (menu != null)
            {
                menu.touchable = !value;
                menu.alpha = value ? 0.6f : 1f;
            }
            play.touchable = !value;
            play.alpha = value ? 0.55f : 1f;
            playText.text = value ? "读取中…" : "打开回放";
        }

        private void Feedback(string message, bool error)
        {
            CancelEntryPreview();
            hint.color = error ? Ink(0xFFB59C) : Ink(0xCFDAEE);
            hint.text = message;
        }

        private void Open(Account account, UI.HomePanel lobby, string selectedCode = null)
        {
            var target = account != null ? ProfileContent(account) : lobby.UIObject;
            if (account != null && !ProfileInteractive(target)) return;
            origin = account;
            home = lobby;
            submit = dismiss = false;
            host = target;
            if (host == null || host.isDisposed)
            {
                Log.Warn("页面尚未就绪，无法挂载回放输入框。");
                Close();
                return;
            }
            lastWidth = lastHeight = -1f;
            panel = new GComponent();
            panel.name = "ReplayByCodeEditor";
            panel.opaque = true;
            panel.sortingOrder = 200;
            // The opaque form sits above this sibling. Its clicks cannot bubble
            // through the backdrop, even when the form is scaled or replaced.
            backdrop = new GGraph();
            backdrop.name = "ReplayByCodeBackdrop";
            backdrop.touchable = true;
            backdrop.onClick.Add(OnBackdropClick);
            panel.AddChild(backdrop);
            host.AddChild(panel);
            pageIndex = 0;
            try
            {
                saved = Bookmarks.Open();
                if (saved == null) Log.Warn("收藏数据格式有误，已停用本次编辑。请检查 data/bookmarks.txt，原件未改动。");
            }
            catch (Exception e)
            {
                saved = null;
                Log.Warn("无法读取本机对局码列表：" + e.GetType().Name);
            }
            ShowMain(selectedCode, selectedCode == null && !savingFile);
            if (savingFile)
            {
                Busy(true);
                playText.text = "保存中…";
                Feedback("正在下载并备份，关闭面板后仍会继续。", false);
            }
            else if (lastSaveNotice != null && selectedCode == null)
            {
                Feedback(lastSaveNotice, lastSaveError);
                lastSaveNotice = null;
            }
            warned = false;
        }

        private void QueuePlay()
        {
            if (phase == Phase.Idle && !dismiss && menuAction == null && play != null) submit = true;
        }

        private void OnBackdropClick(EventContext evt)
        {
            // Consume the click before the profile sees it. The update loop
            // releases the overlay only after the click has finished dispatching.
            evt.StopPropagation();
            if (enabled && !disposed && CanInteract()) QueueClose();
        }

        private void QueueClose() { dismiss = true; }

        private static Color Ink(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f,
                             (rgb & 255) / 255f, 1f);
        }

        private static void Shape(GComponent parent, float x, float y, float w, float h,
                                  float r, int rgb)
        {
            var shape = new GGraph();
            shape.SetXY(x, y);
            shape.DrawRoundRect(w, h, Ink(rgb), new float[] { r, r, r, r });
            shape.touchable = false;
            parent.AddChild(shape);
        }

        private static void Style(GTextField text, int size, int rgb, bool bold)
        {
            var fmt = text.textFormat;
            fmt.size = size;
            fmt.color = Ink(rgb);
            fmt.bold = bold;
            text.textFormat = fmt;
        }

        private static GTextField Label(GComponent parent, float x, float y, float w, float h,
                                        string title, int size, int rgb, bool center, bool bold)
        {
            var label = new GTextField();
            label.autoSize = AutoSizeType.None;
            label.singleLine = true;
            label.touchable = false;
            label.SetSize(w, h);
            label.SetXY(x, y);
            label.align = center ? AlignType.Center : AlignType.Left;
            label.verticalAlign = VertAlignType.Middle;
            Style(label, size, rgb, bold);
            label.text = title;
            parent.AddChild(label);
            return label;
        }

        private static GComponent Button(GComponent parent, int x, int y, int width, string title,
                                         int bg, int fg, EventCallback0 click, out GTextField caption,
                                         int height = 60, int size = 23)
        {
            var target = new GComponent();
            target.SetXY(x, y);
            target.SetSize(width, height);
            target.opaque = true;
            Shape(target, 0, 0, width, height, 12, bg);
            caption = Label(target, 0, 0, width, height, title, size, fg, true, true);
            target.onClick.Add(click);
            parent.AddChild(target);
            return target;
        }

        private void HidePanel()
        {
            ClearPanelPreviews();
            GComponent old = panel;
            panel = pane = host = menu = null;
            menuAction = null;
            refreshList = null;
            if (old != null) RefreshBookmark(saved);
            if (old != null && guest != null) guest.Dirty = true;
            saved = null;
            if (backdrop != null && !backdrop.isDisposed) backdrop.onClick.Remove(OnBackdropClick);
            backdrop = null;
            hint = playText = entryPrompt = null;
            play = null;
            input = null;
            submit = dismiss = false;
            if (old == null || old.isDisposed) return;
            old.RemoveFromParent();
            old.Dispose();
        }

        private void Close()
        {
            origin = null;
            home = null;
            HidePanel();
        }

        public override void OnSceneLoaded(Scene scene, LoadSceneMode mode) { ClearScene(); }
        public override void OnSceneUnloaded(Scene scene) { ClearScene(); }

        // Native operations cannot be cancelled here. Observe their result once,
        // without retaining scene objects or entering playback in another scene.
        private static void Discard<T>(UniTask<T>.Awaiter task)
        {
            Action consume = delegate
            {
                try { task.GetResult(); }
                catch (Exception) { /* A discarded operation has no remaining UI. */ }
            };
            if (task.IsCompleted) consume();
            else task.OnCompleted(consume);
        }

        private void ClearScene(bool keepProfile = false)
        {
            CancelOpeningRequests();
            CloseProfileVisits(keepProfile);
            ClearReplayHands();
            ClearRecordUids();
            ClearMapLabels();
            ReleaseReplayResults(true);
            try
            {
                if (phase == Phase.Loading) Discard<LoadResult>(load);
                if (phase == Phase.Opening) Discard<bool>(show);
            }
            catch (Exception e) { Log.Warn("切场时释放回放请求失败，阶段 " + phase + " / " + e.GetType().Name); }
            ResetRequest();
            lastSaveNotice = null;
            lastSaveError = false;
            clicked = guiRequested = wasHeld = warnedInput = false;
            listenerDelay = scanDelay = lastRootChildren = 0;
            try { RemoveListener(); } catch (Exception e) { Log.Warn("解绑键盘事件失败 " + e.GetType().Name); }
            try { RemoveActions(); } catch (Exception e) { Log.Warn("移除战绩按钮失败 " + e.GetType().Name); }
            try { RemoveLauncher(); } catch (Exception e) { Log.Warn("移除回放入口失败 " + e.GetType().Name); }
            try { Close(); } catch (Exception e) { Log.Warn("关闭回放面板失败 " + e.GetType().Name); }
        }

        public override void OnUnload()
        {
            disposed = true;
            ConfigureRecordMaps(false);
            ClearScene(keepProfile: true);
        }
    }
}
