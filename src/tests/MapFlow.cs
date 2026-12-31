namespace ReplayByCodeMod.Tests {
    using FairyGUI;
    using GameLogic;
    using System.IO;
    using UnityEngine.Networking;
    using CesiumLoader.SDK.Gameplay;

    public static partial class Flow {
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
            Verify(pve.numChildren==1 && pve.txt_MapMode.autoSize==AutoSizeType.Shrink &&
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
