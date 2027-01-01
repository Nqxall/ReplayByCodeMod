namespace ReplayByCodeMod.Tests {
    using FairyGUI;
    using GameLogic;
    using System.IO;
    using UnityEngine.Networking;
    using CesiumLoader.SDK.Gameplay;

    public static partial class Flow {
        static void EntryMapCases(){
            var priorBookmarks=TestFiles.Contents;
            TestFiles.Contents=null;
            var replay=GameLogicManager.inst.replay;
            int requests=replay.requests, shows=replay.shows;
            var sent=UnityWebRequest.sent;
            int n=sent.Count;
            bool beforeOnline=c.Config.onlineMap, beforeMap=c.Config.showMap;
            string clipboard=UnityEngine.TextEditor.sample;
            var history=CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","record-maps.tsv");
            c.Config.showMap=true;c.Config.onlineMap=true;c.OnConfigChanged();
            var game=GameLogicManager.inst;
            var previousRoom=game.room.curRoomInfo;
            var oldReplay=replay.Session.IsReplay;
            game.room.curRoomInfo=new RoomInfo{Id=99100,MapType=4,MapId=82016,Difficulty=4};
            replay.Session.IsReplay=false;
            GameEvents.Finish(new party.protocol.GameFinishS2C {ReplayId="77001",RoomId=99100,MapType=4});
            c.OnUpdate();
            game.room.curRoomInfo=previousRoom;
            replay.Session.IsReplay=oldReplay;
            GuiR();
            string Hint()=>((GTextField)Named("CodeHint")).text;
            string help=Hint();
            void Paste(string id){
                UnityEngine.TextEditor.sample=id;
                Click("PasteCode");
            }
            void Type(string id){
                GTextInput.last.text=id;
                GTextInput.last.onChanged.action();
            }
            void Await(System.Func<bool> ready,string what){
                for(int i=0;i<1500 && !ready();i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
                Verify(ready(),what);
            }
            UnityWebRequest AwaitRequest(string id){
                int expected=++n;
                Await(()=>sent.Count>=expected,"preview request for "+id);
                var req=sent[expected-1];
                Verify(sent.Count==expected && req.url.EndsWith("/"+id) && req.range=="bytes=0-32767" &&
                    req.redirectLimit==0 && req.timeout==6,"preview only asks for a bounded opening");
                return req;
            }

            Paste("  77001\n");
            Verify(Hint()=="异变图书馆 · 极限" && sent.Count==n && GTextInput.last.text=="77001",
                "paste reuses cached settlement immediately");
            Type("123");Type("12345");Type("12x");Frames();
            Verify(Hint()==help && sent.Count==n,"edits clear old caption and debounce partial input");
            var dir=Path.Combine(UnityEngine.Application.persistentDataPath,"Temp","Replay","99110");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,"99110"),new byte[]{78});
            Paste("99110");
            Await(()=>Hint()=="对战地图","read the local PVP map without a PVE difficulty");
            Verify(sent.Count==n,"no web request for a local file");
            File.Delete(Path.Combine(dir,"99110"));Directory.Delete(dir);
            byte[] pve={3,235,0,0,0,4,4,0,0x40,1};
            byte[] pvp={3,235,0,0,0,4,1,4,0x40,2};
            Paste("99111");
            var old=AwaitRequest("99111");
            Paste("99111");Type("99111");Frames();
            Verify(sent.Count==n && !old.aborted,"repeated paste and native edit share the same in-flight read");
            Paste("00099112");
            Verify(old.aborted && old.disposed,"switching codes cancels the pending preview");
            old.Finish(pvp);
            var current=AwaitRequest("00099112");
            current.Finish(pve);Frames();
            Verify(Hint()=="森秋幻境 · 普通" && current.disposed && !current.aborted &&
                GTextInput.last.editable && Named("OpenReplay").touchable,"latest code wins, normal difficulty and buttons stay enabled");
            Type("");Verify(Hint()==help && Named("EntryPrompt").visible,"empty code restores help");
            UnityEngine.Application.isMobilePlatform=true;
            Type(" 99113 ");Frames();
            Verify(sent.Count==n,"native text input waits for editing to settle");
            var keyboard=AwaitRequest("99113");
            keyboard.Finish(pvp);Frames();
            Verify(Hint()=="对战地图","mobile keyboard paste uses the running room mode");
            UnityEngine.Application.isMobilePlatform=false;
            Paste("99114");
            var failed=AwaitRequest("99114");
            failed.Finish(pve,200);Frames();
            Verify(Hint().Contains("暂未查到") && Named("OpenReplay").touchable,"no full responses accepted and optional preview failure is nonblocking");
            Paste("99114");Frames();
            Verify(Hint().Contains("暂未查到") && sent.Count==n,"backoff on a failed lookup");
            Paste("99115");
            var disabled=AwaitRequest("99115");
            c.Config.onlineMap=false;c.OnConfigChanged();
            Verify(disabled.aborted && disabled.disposed,"online switch cancels outstanding preview");
            Await(()=>Hint().Contains("本地没有"),"offline fallback after settings change");
            Paste("00099112");
            Verify(sent.Count==n && Hint()=="森秋幻境 · 普通","online preview result reused offline");
            Verify(File.ReadAllText(history).Contains("00099112\t82017\t4\t0\n") && !File.ReadAllText(history).Contains("99113\t"),
                "persist PVE only with original decimal ID");
            c.Config.showMap=false;c.OnConfigChanged();Paste("77001");
            Verify(!Hint().Contains("异变") && sent.Count==n,"map toggle disables all previews");
            c.Config.showMap=true;c.Config.onlineMap=true;c.OnConfigChanged();
            Paste("99116");
            var note=AwaitRequest("99116");
            Click("SaveInput");Type("99117");Frames();
            Verify(note.aborted && note.disposed && Named("CodeHint")==null && sent.Count==n,
                "switching to note editor cancels lookup and does not preview numeric notes");
            Click("CancelNote");
            Paste("99118");
            var closed=AwaitRequest("99118");
            Click("Close");Frames();
            Verify(closed.aborted && closed.disposed && Editor()==null && replay.requests==requests &&
                replay.shows==shows,"closing cancels preview and no code ever starts playback");
            GuiR();Paste("99119");
            var playing=AwaitRequest("99119");
            Click("OpenReplay");
            Verify(playing.aborted && playing.disposed && replay.requests==requests+1 &&
                Hint().Contains("请求回放"),"explicit playback preempts preview immediately");
            playing.Finish(pve);Frames();
            Verify(Hint().Contains("请求回放"),"late preview must not overwrite playback feedback");
            Click("Close");replay.fetch.status.IsCompleted=true;Frames();
            c.Config.onlineMap=beforeOnline;c.Config.showMap=beforeMap;c.OnConfigChanged();
            UnityEngine.TextEditor.sample=clipboard;
            TestFiles.Contents=priorBookmarks;
        }

        static void SavedMapCases(){
            string prior=TestFiles.Contents, clipboard=UnityEngine.TextEditor.sample;
            const string longNote="一起打过的那一场特别精彩的决赛";
            string data="v1\n66005\t"+longNote+"\n0099302\t收藏二\n99303\t第三场\n99304\t第四场\n99305\t第五场\n.";
            TestFiles.Contents=data;
            var dir=Path.Combine(UnityEngine.Application.persistentDataPath,"Temp","Replay","66005");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,"66005"),new byte[]{77});
            var replay=GameLogicManager.inst.replay;
            int requests=replay.requests, shows=replay.shows;
            var sent=UnityWebRequest.sent;
            int n=sent.Count, oldSize=c.Config.size;
            bool oldMap=c.Config.showMap,oldOnline=c.Config.onlineMap;
            c.Config.showMap=true;c.Config.onlineMap=false;c.Config.size=4;c.OnConfigChanged();
            GTextField Map(int row)=>(GTextField)Named("SavedMap"+row);
            GTextField Part(int row,int i)=>(GTextField)Named("SavedWatch"+row).children[i];
            void WaitFor(System.Func<bool> ready,string name){
                for(int i=0;i<1500 && !ready();i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
                Verify(ready(),name);
            }
            UnityWebRequest Next(string id){
                int expected=++n;
                WaitFor(()=>sent.Count>=expected,"visible bookmark read "+id);
                var req=sent[expected-1];
                Verify(sent.Count==expected && req.url.EndsWith("/"+id) && req.range=="bytes=0-32767","range and visible ID");
                return req;
            }
            void Paste(string code){UnityEngine.TextEditor.sample=code;Click("PasteCode");}
            byte[] pve={3,235,0,0,0,4,4,4,0x40,1};
            byte[] pvp={3,235,0,0,0,4,1,4,0x40,2};
            GuiR();
            WaitFor(()=>Map(0).visible,"local PVE map on first page");
            Verify(Map(0).text=="异变图书馆 · 普通" && !Map(0).touchable && Map(0).autoSize==AutoSizeType.Shrink &&
                Part(0,1).text.EndsWith("…") && Part(0,1).x+Part(0,1).width<Map(0).x &&
                Map(0).x+Map(0).width<Part(0,3).x && Map(0).y==Part(0,1).y && Part(0,2).text=="66005" &&
                Part(1,2).text=="0099302" && Bookmarks.Open().Note(0)==longNote,
                "two-line layout keeps code and controls clear and never trims saved data");
            Frames();
            Verify(!Map(1).visible && Part(1,1).width==386 && sent.Count==n,"offline misses leave the full note width");
            c.Config.onlineMap=true;c.OnConfigChanged();
            var a=Next("0099302");
            Paste("0099302");Frames();
            Verify(sent.Count==n && !a.aborted,"same input and bookmark share a request");
            Paste("99309");
            var manual=Next("99309");
            Verify(!a.aborted && !a.disposed,"changing the input retains the visible row request");
            manual.Finish(pvp);a.Finish(pve);Frames();
            Verify(Map(1).text=="森秋幻境 · 极限" && ((GTextField)Named("CodeHint")).text=="对战地图",
                "parallel row and input results are routed by code");
            var b=Next("99303");b.Finish(pvp);Frames();
            Verify(Map(2).text=="对战地图" && !Map(3).visible,"no invented difficulty for PVP");
            var old=Next("99304");
            Click("NextPage");
            Verify(old.aborted && old.disposed && Named("SavedWatch1")==null && Part(0,2).text=="99305",
                "paging releases previous rows and cancels the only remaining request");
            old.Finish(pve);
            var last=Next("99305");last.Finish(pve,404);Frames();
            Verify(!Map(0).visible && Part(0,1).text=="第五场" && Part(0,1).width==386 &&
                TestFiles.Contents==data && replay.requests==requests && replay.shows==shows,
                "no stale caption, no autoplay or changes to a missing bookmark");
            Click("PrevPage");
            Verify(Map(0).visible && Map(1).visible && Map(2).visible,"restored rows use cache immediately");
            var toggle=Next("99304");
            c.Config.showMap=false;c.OnConfigChanged();
            Verify(toggle.aborted && !Map(0).visible && Part(0,1).text==longNote && Part(0,1).width==386,
                "hot disable cancels queries and restores notes");
            c.Config.showMap=true;c.OnConfigChanged();
            var edit=Next("99304");
            Click("SavedEdit0");
            Verify(edit.aborted && GTextInput.last.text==longNote,"edit keeps original note and stops reads");
            Click("CancelNote");
            var play=Next("99304");
            Click("SavedWatch3");
            Verify(play.aborted && play.disposed && replay.requests==requests+1 && replay.last=="99304",
                "click starts a single replay without waiting for its map");
            Click("Close");replay.fetch.status.IsCompleted=true;Frames();
            File.Delete(Path.Combine(dir,"66005"));Directory.Delete(dir);
            TestFiles.Contents=prior;UnityEngine.TextEditor.sample=clipboard;
            c.Config.showMap=oldMap;c.Config.onlineMap=oldOnline;c.Config.size=oldSize;c.OnConfigChanged();Frames();
        }

        static void OtherReplayCases(){
            var prior=profile.contentPane;
            var win=new UI.UIAccountInfoWindow();
            profile.contentPane=win;
            var game=GameLogicManager.inst;
            long oldSelf=game.account.selfId;
            int requests=game.replay.requests;
            int web=UnityWebRequest.sent.Count;
            bool map=c.Config.showMap;
            c.Config.showMap=false;c.OnConfigChanged();
            game.account.selfId=901000;
            var main=win.com_Main;
            var detail=main.com_Fight;
            var list=main.list_FightData;
            main.dataType.selectedIndex=2;
            main.showFight.selectedIndex=1;
            detail.btn_ReplayPlay.visible=true;
            var labels=new[]{detail.com_FirstLabel=new UI.UIAccountInfo_Button_RankInfo(),
                detail.com_SecondLabel=new UI.UIAccountInfo_Button_RankInfo(),
                detail.com_ThirdLabel=new UI.UIAccountInfo_Button_RankInfo(),
                detail.com_ForthLabel=new UI.UIAccountInfo_Button_RankInfo()};
            foreach(var label in labels){
                detail.AddChild(label);
                label.GameMode.selectedIndex=label.PVEResult.selectedIndex=1;
            }
            UI.UIAccount_Button_FightData Row(string code,long first,int rank,int mode=4){
                var row=new UI.UIAccount_Button_FightData();
                row.Record=new BattleShortRecord(code,mode,82016,3);
                row.Record.Settlement(first,rank);
                row.txt_HeroName.text="";
                row.txt_Rank.text=mode==4 ? "LOSE" : "0";
                row.status.selectedIndex=1;
                list.AddChild(row);
                return row;
            }
            var winRow=Row("77031",990000,1);
            var loss=Row("77032",990000,2);
            var own=Row("77033",901000,0);
            var pvp=Row("77034",990000,1,1);
            var missing=Row("77035",990000,0);
            var real=Row("77036",901000,1);
            real.Record.HeroId=7;real.Record.Rank=1;real.status.selectedIndex=0;
            real.txt_HeroName.text="艾玛";real.txt_Rank.text="WIN";
            detail.txt_ReplayId.text=winRow.Record.ReplayId;Frames();
            Verify(winRow.status.selectedIndex==0 && winRow.txt_Rank.text=="WIN" &&
                winRow.txt_HeroName.text=="他人对局","spectated victory replaces disconnect icon and empty hero");
            foreach(var label in labels)Verify(label.PVEResult.selectedIndex==0,"native WIN on each co-op player");
            Verify(winRow.Record.Rank==0 && winRow.Record.HeroId==0,"never change the cached summary");
            Verify(loss.status.selectedIndex==0 && loss.txt_Rank.text=="LOSE" &&
                loss.txt_HeroName.text=="他人对局","actual defeat remains a defeat");
            Verify(own.status.selectedIndex==1 && own.txt_HeroName.text=="" &&
                real.txt_HeroName.text=="艾玛" && real.txt_Rank.text=="WIN","own disconnect and victory left alone");
            Verify(pvp.txt_Rank.text=="—" && pvp.txt_HeroName.text=="他人对局" && missing.txt_Rank.text=="—",
                "no false victory for competitive or unranked replays");
            winRow.Record=real.Record;winRow.txt_Rank.text="WIN";winRow.txt_HeroName.text="艾玛";
            c.OnUpdate();
            Verify(winRow.txt_HeroName.text=="艾玛" && winRow.status.selectedIndex==0 &&
                labels[0].PVEResult.selectedIndex==0,"recycled row leaves the selected card intact");
            detail.txt_ReplayId.text=loss.Record.ReplayId;
            foreach(var label in labels)label.PVEResult.selectedIndex=1;
            c.OnUpdate();
            Verify(labels[0].PVEResult.selectedIndex==1,"no previous WIN after selection changes");
            var second=Row("77037",990000,1);
            detail.txt_ReplayId.text=second.Record.ReplayId;c.OnUpdate();
            Verify(labels[3].PVEResult.selectedIndex==0,"another win after a defeat");
            main.dataType.selectedIndex=1;c.OnUpdate();
            Verify(second.status.selectedIndex==1 && second.txt_HeroName.text=="" && second.txt_Rank.text=="LOSE" &&
                labels[3].PVEResult.selectedIndex==1,"restore original native display outside local replays");
            Verify(game.replay.requests==requests && UnityWebRequest.sent.Count==web,"result display needs no requests");
            game.account.selfId=oldSelf;profile.contentPane=prior;
            c.Config.showMap=map;c.OnConfigChanged();Frames();
        }
        static void RecordMapCases(){
            var prior=profile.contentPane;
            var win=new UI.UIAccountInfoWindow();
            profile.contentPane=win;
            var main=win.com_Main;
            var list=main.list_FightData;
            var card=main.com_Fight;
            card.SetSize(510,586); // includes arrow and controls to the right of the 384-wide card
            var game=GameLogicManager.inst;
            int requests=game.replay.requests;
            main.dataType.selectedIndex=2;
            main.showFight.selectedIndex=0;
            var first=card.com_FirstLabel=new UI.UIAccountInfo_Button_RankInfo();
            first.SetXY(16,90);
            card.AddChild(first);
            UI.UIAccount_Button_FightData Row(string code,int mode,int map,int diff,string original){
                var row=new UI.UIAccount_Button_FightData{Record=new BattleShortRecord(code,mode,map,diff)};
                row.txt_MapMode.text=original;
                row.txt_MapMode.SetSize(190,58);
                list.AddChild(row);
                return row;
            }
            GTextField Note()=>Find(card,"ReplayByCodeRecordMap") as GTextField;
            var pve=Row("66001",4,82017,3,"合作挑战");
            var pvp=Row("66002",1,81003,0,"礼物大作战");
            var easy=Row("66003",4,82016,0,"合作挑战");
            var old=Row("66004",4,99999,0,"合作挑战");
            Frames();
            Verify(pve.txt_MapMode.text=="森秋幻境 · 疯狂" && easy.txt_MapMode.text=="异变图书馆 · 普通","PVE localized difficulty including zero");
            Verify(pvp.txt_MapMode.text=="礼物大作战" && pvp.txt_MapMode.autoSize==AutoSizeType.None,"keep native PVP labels");
            Verify(old.txt_MapMode.text=="合作挑战" && Note()==null,"unknown map falls back, no selection");
            Verify(pve.numChildren==3 && pve.txt_MapMode.autoSize==AutoSizeType.Shrink &&
                pve.txt_MapMode.width==190 && pve.txt_MapMode.singleLine,"reuse native field without changing row dimensions");
            main.showFight.selectedIndex=1;
            card.txt_ReplayId.text="66001";
            c.OnUpdate();
            var note=Note();
            Verify(note!=null && note.text==pve.txt_MapMode.text && !note.touchable &&
                note.y>=card.txt_ReplayId.height && note.y+note.height<=first.y && note.x+note.width/2==192,
                "read-only label inside white gap");
            card.txt_Time.SetXY(16,540);c.OnUpdate();
            Verify(note.x+note.width/2==204 && note.y+note.height/2==(card.txt_ReplayId.height+first.y)/2,
                "track real card center, independent of outer width and pointer");
            card.txt_Time.SetXY(4,540);
            list.touchable=false;
            c.OnUpdate();
            Verify(!note.visible,"clear stale label while waiting on new record");
            card.txt_ReplayId.text="66002";list.touchable=true;c.OnUpdate();
            Verify(Note()==note && !note.visible && first.y==90,"hide extra detail for PVP without moving native rows");
            card.txt_ReplayId.text="66001";
            first.SetXY(16,70);c.OnUpdate();
            Verify(!note.visible,"hide instead of overlapping on compact layout");
            first.SetXY(16,90);c.OnUpdate();
            Verify(note.visible && note.text==pve.txt_MapMode.text,"restore when layout settles");
            var prev=pve.Record;
            pve.Record=new BattleShortRecord("66006",4);
            c.OnUpdate();
            Verify(pve.txt_MapMode.text=="合作挑战" && pve.txt_MapMode.autoSize==AutoSizeType.None &&
                !pve.txt_MapMode.singleLine,"restore row reused for missing record");
            pve.Record=prev;c.OnUpdate();
            pve.txt_MapMode.text="合作挑战";c.OnUpdate();
            Verify(pve.txt_MapMode.text=="森秋幻境 · 疯狂","refresh same record after native rerender");
            pve.Record=new BattleShortRecord("66007",1);pve.txt_MapMode.text="标准模式";c.OnUpdate();
            Verify(pve.txt_MapMode.text=="标准模式","do not overwrite pooled row with previous native title");
            main.dataType.selectedIndex=1;
            pvp.Record=new BattleShortRecord("66002",1);card.txt_ReplayId.text="66002";c.OnUpdate();
            Verify(!note.visible && pvp.txt_MapMode.text=="礼物大作战","PVP history also stays native");
            pve.Record=new BattleShortRecord("66001",4);pve.txt_MapMode.text="合作挑战";card.txt_ReplayId.text="66001";c.OnUpdate();
            Verify(note.visible && note.text==pve.txt_MapMode.text && note.text=="森秋幻境 · 疯狂","same replay ID shared across tabs");
            pve.RemoveFromParent();c.OnUpdate();
            Verify(note.visible && note.text=="森秋幻境 · 疯狂" && pve.txt_MapMode.text=="合作挑战","detail survives scrolling offscreen");
            card.txt_ReplayId.text="66008";c.OnUpdate();
            Verify(!note.visible,"no guessed map for uncached history");
            var dir=Path.Combine(UnityEngine.Application.persistentDataPath,"Temp","Replay","66005");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir,"66005"),new byte[]{77});
            var cached=Row("66005",4,0,0,"合作挑战");
            card.txt_ReplayId.text="66005";
            for(int i=0;i<300 && !note.visible;i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
            Verify(note.visible && note.text=="异变图书馆 · 普通" && cached.txt_MapMode.text==note.text,"load cached settlement by ID, without replay tab");
            Verify(MapSummary.FromFile("999",Path.Combine(dir,"66005"))==null,"ignore file with mismatched replay ID");
            File.Delete(Path.Combine(dir,"66005"));Directory.Delete(dir);
            var history=CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","record-maps.tsv");
            Verify(!File.Exists(history) && GameEvents.Subscribers==1,"no recording on view and only one listener");
            var room=game.room.curRoomInfo=new RoomInfo{Id=12345,MapType=1,MapId=81003};
            var packet=new party.protocol.GameFinishS2C { ReplayId="66010",RoomId=12344,MapType=1 };
            var replay=game.replay.Session;bool wasReplay=replay.IsReplay;replay.IsReplay=false;
            packet.RoomId=room.Id;GameEvents.Finish(packet);c.OnUpdate();
            Verify(!File.Exists(history),"do not record PVP");
            packet.RoomId=12344;packet.MapType=room.MapType=4;room.MapId=82016;room.Difficulty=4;
            GameEvents.Finish(packet);c.OnUpdate();
            Verify(!File.Exists(history),"reject stale room");
            packet.RoomId=room.Id;
            GameEvents.Finish(packet,23);c.OnUpdate();
            Verify(!File.Exists(history),"ignore failed settlement");
            GameEvents.Finish(packet);c.OnUpdate();
            var played=Row("66010",4,0,0,"合作挑战");
            card.txt_ReplayId.text="66010";c.OnUpdate();
            Verify(File.ReadAllText(history)=="66010\t82016\t4\t4\n" && note.visible &&
                note.text==played.txt_MapMode.text && note.text=="异变图书馆 · 极限","own finished match without a replay file");
            replay.IsReplay=wasReplay;game.room.curRoomInfo=null;
            Verify(game.replay.requests==requests,"no replay downloads on either tab");
            c.Config.showMap=false;c.OnConfigChanged();Frames();
            Verify(GameEvents.Subscribers==0 && Note()==null && cached.txt_MapMode.text=="合作挑战" &&
                easy.txt_MapMode.text=="合作挑战" && played.txt_MapMode.text=="合作挑战","hot disable restores all labels and unhooks");
            var restart=new ReplayController();
            restart.OnInitialize();
            for(int i=0;i<8;i++)restart.OnUpdate();
            Verify(Note()?.text=="异变图书馆 · 极限" && game.replay.requests==requests,
                "fresh instance resolves finished match from local metadata only");
            restart.OnUnload();
            c.Config.showMap=true;c.OnConfigChanged();c.OnConfigChanged();Frames();
            Verify(GameEvents.Subscribers==1 && Note()?.text=="异变图书馆 · 极限","re-enable once");
            main.showFight.selectedIndex=0;Frames();
            Verify(Note()==null && easy.txt_MapMode.text=="异变图书馆 · 普通","list only after card closes");
            profile.contentPane=prior;Frames();
            Verify(easy.txt_MapMode.text=="合作挑战","switch profile releases changed row");
            OnlineMapCases(history);
            ProfileMapCases(history);
            File.Delete(history);
        }

        static void OnlineMapCases(string history){
            var sent=UnityWebRequest.sent;
            var prior=profile.contentPane;
            var win=new UI.UIAccountInfoWindow();
            var main=win.com_Main;
            var card=main.com_Fight;
            var list=main.list_FightData;
            list.SetSize(400,240);
            var first=card.com_FirstLabel=new UI.UIAccountInfo_Button_RankInfo();
            first.SetXY(16,90);card.AddChild(first);
            main.dataType.selectedIndex=1;main.showFight.selectedIndex=1;
            card.txt_ReplayId.text="77001";
            var game=GameLogicManager.inst;
            profile.contentPane=win;
            UI.UIAccount_Button_FightData Row(string code,int mode,int y){
                var row=new UI.UIAccount_Button_FightData{Record=new BattleShortRecord(code,mode)};
                row.SetSize(400,58);row.SetXY(0,y);
                row.txt_MapMode.text=mode==4?"合作挑战":"礼物大作战";
                list.AddChild(row);
                return row;
            }
            GTextField Note()=>Find(card,"ReplayByCodeRecordMap") as GTextField;
            void AwaitSent(int n){
                for(int i=0;i<500 && sent.Count<n;i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
                Verify(sent.Count==n,"expected opening request count "+n);
            }
            var pvp=Row("77000",1,0);
            var a=Row("77001",4,60);
            var b=Row("77002",4,120);
            var d=Row("77003",4,180);
            var hidden=Row("77004",4,300);
            Row("not-numeric",4,180);
            for(int i=0;i<24;i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
            Verify(sent.Count==0 && Note()==null,"local only option issues no requests");
            main.dataType.selectedIndex=2;
            c.Config.onlineMap=true;c.OnConfigChanged();
            Frames();
            Verify(sent.Count==0,"never request stale history rows while on the replay tab");
            main.dataType.selectedIndex=1;
            AwaitSent(2);Frames();
            Verify(sent.Count==2 && sent[0].url=="https://sereplaycn.feimogames.com/prod/77001" &&
                sent[1].url.EndsWith("/77002") && sent[0].range=="bytes=0-32767" &&
                sent[0].redirectLimit==0 && sent[0].timeout==6,"two visible PVE openings, range only, no redirect");
            byte[] opening={3,250,0,0,0,1,26,4,16,0,0,0,0,3,235,0,0,0,4,4,0,0,1,3,235,0,0,0,4,4,4,0x40,0};
            Verify(MapSummary.ReadOpening(opening,4)?.Difficulty==4 && MapSummary.ReadOpening(opening,1)==null &&
                MapSummary.ReadOpening(opening,6)==null,"skip earlier frames, validate PVE and mode");
            Verify(MapSummary.ReadOpening(new byte[]{3,235,0,0,0,8,1},4)==null &&
                MapSummary.ReadOpening(new byte[]{3,235,255,255,255,255},4)==null &&
                MapSummary.ReadOpening(new byte[]{3,235,0,0,0,1,1},4)==null &&
                MapSummary.ReadOpening(new byte[32769],4)==null,"reject truncated, signed, broken or oversized input");
            sent[1].Finish(opening,200);c.OnUpdate();AwaitSent(3);
            Verify(sent[1].disposed && b.txt_MapMode.text=="合作挑战" && sent[2].url.EndsWith("/77003"),
                "never parse a full response, advance queue without retrying failure");
            sent[0].Finish(opening);c.OnUpdate();Frames();
            Verify(sent[0].disposed && !sent[0].aborted && Note()?.text=="异变图书馆 · 极限" &&
                a.txt_MapMode.text==Note().text && pvp.txt_MapMode.text=="礼物大作战",
                "opening populates both targets by ID, leaves native PVP alone");
            d.Record=new BattleShortRecord("77005",1);d.txt_MapMode.text="礼物大作战";Frames();
            Verify(sent.Count==3 && sent[2].aborted && sent[2].disposed && d.txt_MapMode.text=="礼物大作战",
                "cancel row recycled into PVP, skip hidden and malformed IDs, back off failed lookups");
            hidden.SetXY(0,180);AwaitSent(4);
            c.Config.onlineMap=false;c.OnConfigChanged();
            Verify(sent[3].aborted && sent[3].disposed && File.ReadAllText(history)=="66010\t82016\t4\t4\n77001\t82016\t4\t4\n",
                "disable cancels in-flight work and persists only successful results with no player data");
            b.RemoveFromParent();hidden.RemoveFromParent();
            profile.contentPane=prior;Frames();profile.contentPane=win;
            c.Config.onlineMap=true;c.OnConfigChanged();Frames();
            Verify(sent.Count==4 && Note()?.text=="异变图书馆 · 极限","reopen same profile without a new request");
            c.Config.showMap=false;c.OnConfigChanged();Frames();
            File.AppendAllText(history,"bad row\n77000\t81003\t1\t0\n");
            var fresh=new ReplayController();fresh.Config.onlineMap=true;fresh.OnInitialize();
            for(int i=0;i<24;i++){fresh.OnUpdate();System.Threading.Thread.Sleep(1);}
            Verify(sent.Count==4 && Note()?.text=="异变图书馆 · 极限" && a.txt_MapMode.text==Note().text,
                "cache across restart, tolerate damaged lines and old PVP entries, no network");
            fresh.OnUnload();
            c.Config.showMap=true;c.OnConfigChanged();
            game.replay._cdnBaseUrl="https://example.invalid/prod/";
            Row("77006",4,120);
            for(int i=0;i<24;i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
            Verify(sent.Count==4,"reject unknown endpoints");
            game.replay._cdnBaseUrl="https://sereplaycn.feimogames.com/prod/";
            Row("77007",4,180);AwaitSent(5);
            profile.contentPane=prior;Frames();
            Verify(sent[4].aborted && sent[4].disposed,"leaving profile cancels pending network reads");
            c.Config.onlineMap=false;c.OnConfigChanged();
        }

        static void ProfileMapCases(string history){
            var prior=profile.contentPane;
            var previous=profile.Career;
            var account=GameLogicManager.inst.account;
            var visits=account.visits;
            var self=account.selfId;
            var sent=UnityWebRequest.sent;
            int start=sent.Count;
            var info=new PlayerCareer{playerId=4001,isShowFight=false};
            var win=new UI.UIAccountInfoWindow();
            var main=win.com_Main;
            var list=main.list_FightData;
            main.dataType.selectedIndex=0;
            list.visible=false;
            profile.contentPane=win;
            profile.TryShowAsync(info);
            account.selfId=4002;
            c.Config.onlineMap=true;c.OnConfigChanged();
            void Updates(int n){
                for(int i=0;i<n;i++){c.OnUpdate();System.Threading.Thread.Sleep(1);}
            }
            void Await(int n){
                for(int i=0;i<500 && sent.Count<start+n;i++)Updates(1);
                Verify(sent.Count==start+n,"expected profile prefetch requests "+n);
            }
            Updates(3);
            info.Records=new System.Collections.Generic.List<BattleShortRecord>{
                new BattleShortRecord("88000",1), new BattleShortRecord("88001",4),
                new BattleShortRecord("77001",4), new BattleShortRecord("88002",4),
                new BattleShortRecord("88001",4), new BattleShortRecord("bad",4),
                null, new BattleShortRecord("88008",1), new BattleShortRecord("88009",4)
            };
            Updates(20);
            Verify(sent.Count==start,"no lookup until records arrive, skip private profiles");
            c.Config.onlineMap=false;c.OnConfigChanged();
            info.playerId=account.selfId;Updates(20);
            Verify(sent.Count==start,"prefetch respects local only setting");
            c.Config.onlineMap=true;c.OnConfigChanged();Await(2);Updates(4);
            var first=sent[start];var second=sent[start+1];
            Verify(first.url.EndsWith("/88001") && second.url.EndsWith("/88002") &&
                main.dataType.selectedIndex==0 && list.numChildren==0 && !list.visible && account.visits==visits,
                "own private history warms before list creation, skip PVP, cached, duplicate and invalid codes");
            byte[] opening={3,235,0,0,0,4,4,0,0x40,0};
            first.Finish(opening);Updates(10);
            Verify(first.disposed && sent.Count==start+2,"only prefetch the first eight history entries");
            main.dataType.selectedIndex=1;Updates(2);list.visible=true;Updates(2);
            Verify(!second.disposed && !second.aborted,"keep work during hidden and empty list transition");
            UI.UIAccount_Button_FightData Add(int i){
                var row=new UI.UIAccount_Button_FightData{Record=info.Records[i]};
                row.txt_MapMode.text="合作挑战";
                list.AddChild(row);
                return row;
            }
            var rowA=Add(1);var rowB=Add(3);c.OnUpdate();
            Verify(rowA.txt_MapMode.text=="异变图书馆 · 普通" && !second.aborted && sent.Count==start+2,
                "prefetched title on first history frame and no duplicate while second lookup runs");
            second.Finish(opening);Updates(3);
            Verify(rowB.txt_MapMode.text==rowA.txt_MapMode.text && sent.Count==start+2,"finish in-progress lookup after switching tabs");
            Add(8);Await(3);
            Verify(sent[start+2].url.EndsWith("/88009"),"fetch additional rows on demand");
            main.dataType.selectedIndex=0;list.visible=false;
            info.playerId=4003;info.isShowFight=true;
            info.Records=new System.Collections.Generic.List<BattleShortRecord>{new BattleShortRecord("88010",4)};
            Await(4);
            Verify(sent[start+2].aborted && sent[start+3].url.EndsWith("/88010"),"change directly to public profile, release old requests");
            info.isShowFight=false;c.OnUpdate();
            Verify(sent[start+3].aborted && sent[start+3].disposed,"stop if profile becomes private");
            info.isShowFight=true;
            info.Records[0]=new BattleShortRecord("88011",4);Await(5);
            sent[start+4].Finish(opening);c.OnUpdate();
            profile.TryShowAsync(previous);profile.contentPane=prior;account.selfId=self;
            c.Config.onlineMap=false;c.OnConfigChanged();Frames();
            Verify(File.ReadAllText(history).Contains("88011\t82016\t4\t0\n") && account.visits==visits,
                "save prefetch even if history never opened and never re-request profile");
        }
    }
}
