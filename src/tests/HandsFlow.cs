namespace ReplayByCodeMod.Tests {
    using FairyGUI;
    using GameLogic;
    using GameLogic.Replay;
    public static partial class Flow {
        static HandCardData Deal(int id,int cost=1,bool temp=false,int purify=0){
            return new HandCardData{CardId=id,BattleCost=cost,IsTemp=temp,PurifyNum=purify};
        }

        static RoomInfo DealRoom(UI.PlayerSlots slots){
            var room=new RoomInfo();
            for(int i=0;i<4;++i){
                var p=room.players[i]=new RoomPlayer{Id=33-i*4};
                p.cardContainer._HandCards.Add(Deal(i+1));
                var slot=(UI.UIBattleInfo_Button_PlayerInfo)slots.children[i];
                slot.PlayerData=new BattlePlayerData{player=p};
            }
            return room;
        }

        static string Thumbnail(GComponent cell){
            return ((UI.TextureLoader)cell.children.Find(k=>k is UI.TextureLoader))?.url;
        }

        static void CheckFixedHand(UI.UIBattleInfo_Button_PlayerInfo slot,GComponent strip){
            var info=(UI.UICom_PlayerInfo)slot.com_player;
            var head=info.com_Head;
            var x=strip.x;var y=strip.y;var scale=strip.scaleY;
            var first=strip.children[0];
            bool stable=true;
            for(int frame=0;frame<126;++frame){
                float shift=(float)System.Math.Sin(frame*0.37);
                head.SetXY(4*shift,12*shift);
                head.SetScale(1+0.08f*shift,1-0.08f*shift);
                c.OnUpdate();
                stable &= strip.visible && strip.x==x && strip.y==y && strip.scaleX==scale && strip.scaleY==scale;
            }
            Verify(stable && strip.children[0]==first,"turn animation cannot move or resize the replay hand");
            head.SetXY(0,0);head.SetScale(1,1);c.OnUpdate();
        }

        static void ToggleHands(GComponent hud,GComponent toggle){
            var hit=Hit(hud,toggle.x+toggle.width*toggle.scaleX/2,toggle.y+toggle.height*toggle.scaleY/2);
            Verify(hit==toggle && DispatchClick(hit).stopped,"hand toggle receives the click without passing it to the game");
        }

        static void HandToggleCases(GComponent hud,GComponent layer,RoomInfo room){
            var toggle=Find(hud,"ReplayByCodeHandToggle");
            var label=(GTextField)toggle.children.Find(v=>v is GTextField);
            var last=Find(layer,"ReplayHandRow3");
            Verify(toggle.parent==hud && toggle.visible && label.text=="隐藏手牌" &&
                   toggle.y>last.y+last.height*last.scaleY,"separate hand switch below the last seat");
            var x=toggle.x;var y=toggle.y;var scale=toggle.scaleX;
            var top=Find(layer,"ReplayHandRow0");
            Stage.inst.touchPosition=new Vector2(top.x+4,top.y+4);c.OnUpdate();
            var preview=Find(layer,"ReplayHandPreview");
            int reads=room.lookups,saves=c.Config.writes;
            ToggleHands(hud,toggle);
            Verify(!layer.visible && layer.numChildren==0 && preview.isDisposed && top.isDisposed &&
                   label.text=="显示手牌" && toggle.x==x && toggle.y==y,"one click clears all cards and preview but leaves the switch");
            Verify(!c.Config.showHands && c.Config.writes==saves+1 && c.Config.handRows==2,"remember choice separately from layout");
            Stage.inst.touchPosition=new Vector2(0,0);
            room.players[3].cardContainer._HandCards.Add(Deal(21));
            c.OnConfigChanged();Frames(20);
            Verify(room.lookups==reads && Find(hud,"ReplayByCodeHandToggle")==toggle && !layer.visible,
                   "config reload keeps hands hidden without querying current cards");
            Stage.touchScreen=true;c.OnUpdate();
            Verify(toggle.scaleX>scale,"larger touch target");
            ToggleHands(hud,toggle);
            Verify(layer.visible && layer.numChildren==4 && label.text=="隐藏手牌" && c.Config.showHands &&
                   Thumbnail(Find(layer,"ReplayHandRow3").children[1])=="card21","show current hands after hidden turn updates");
            room.players[3].cardContainer._HandCards.RemoveAt(1);
            Stage.touchScreen=false;c.OnUpdate();
        }

        static void ReplayHandsCases(){
            var game=GameLogicManager.inst;
            var prev=game.replay.Session;
            var session=game.replay.Session=new SessionData{CurrentPackage=new ReplayLoader.PackageData()};
            var battle=game.battle=new BattleLogic();
            var hud=battle.battleInfo.UIObject;var slots=hud.com_BattlePlayer.com_Container;
            var room=session.CurrentRoom=DealRoom(slots);
            var cards=room.players[0].cardContainer._HandCards;
            cards.Add(Deal(1));cards.Add(Deal(2));cards.Add(Deal(3));cards.Add(Deal(4));cards.Add(Deal(7));
            var requests=game.replay.requests;
            Frames();
            Verify(room.lookups==0 && Find(hud,"ReplayByCodeHands")==null && Find(hud,"ReplayByCodeHandToggle")==null,
                "no hand switch or hand lookup in live battles and spectating");
            session.IsReplay=true;Frames();
            Verify(room.lookups==0,"settlement alone never opens hands");
            session.IsPlaying=true;session.CurrentPackage.RoomId=73;c.OnUpdate();
            Verify(room.lookups==0,"reject stale room");
            var activeHead=((UI.UICom_PlayerInfo)slots.com_Player_4.com_player).com_Head;
            activeHead.SetXY(3,12);activeHead.SetScale(1.08f,0.92f);
            session.CurrentPackage.RoomId=19;c.OnUpdate();
            var layer=Find(hud,"ReplayByCodeHands");
            Verify(layer!=null && !layer.touchable && !layer.opaque && layer.children.Count==4,"four automatic strips without opener");
            for(int i=0;i<4;++i){
                var row=Find(layer,"ReplayHandRow"+i);
                Verify(row.visible && row.x==289 && row.y>=20+i*102 && row.y+row.height*row.scaleY<=112.01+i*102,
                    "align to the right of level stars inside portrait height");
                Verify(Thumbnail(row.children[0])=="card"+(i+1),"each portrait shows its own hand");
            }
            HandToggleCases(hud,layer,room);
            var strip=Find(layer,"ReplayHandRow0");
            var first=strip.children[0];
            var fourth=Find(layer,"ReplayHandRow3");
            Verify(fourth.scaleY==strip.scaleY && fourth.y==strip.y+306,"opening mid-animation uses the normal seat bounds");
            CheckFixedHand(slots.com_Player_4,fourth);
            var hitArea=slots.com_Player_4.btn_Head;
            slots.com_Player_4.btn_Head=null;c.OnUpdate();
            CheckFixedHand(slots.com_Player_4,fourth);
            slots.com_Player_4.btn_Head=hitArea;c.OnUpdate();
            var arrow=new GComponent{opaque=true};arrow.SetSize(46,46);arrow.SetXY(285,43);
            arrow.AddChild(new GTextField{text=">",touchable=false});hud.AddChild(arrow);
            var bar=new GComponent{opaque=true,visible=false};bar.SetXY(335,20);bar.SetSize(160,92);hud.AddChild(bar);
            int clicks=0;arrow.onClick.Add(()=>{clicks++;bar.visible=!bar.visible;});
            c.OnUpdate();
            Verify(strip.x==339 && Find(layer,"ReplayHandRow1").x==289 && Hit(hud,301,60)==arrow,
                "leave space for HandViewer's arrow on its own row");
            CheckFixedHand(slots.com_Player_1,strip);
            DispatchClick(Hit(hud,301,60));c.OnUpdate();
            Verify(clicks==1 && strip.x==503 && Hit(hud,400,60)==bar && strip.children[0]==first,
                "arrow still opens HandViewer without reloading cards");
            CheckFixedHand(slots.com_Player_1,strip);
            bar.SetSize(235,92);c.OnUpdate();
            Verify(strip.x==578,"follow the visible width of the other strip");
            DispatchClick(Hit(hud,301,60));c.OnUpdate();
            Verify(clicks==2 && strip.x==339 && !bar.visible,"return beside collapsed arrow");
            arrow.visible=false;c.OnUpdate();
            Verify(strip.x==289,"no dead space without an arrow");
            slots.SetScale(0.75f,0.75f);
            var arrows=new GComponent[4];var bars=new GComponent[4];
            for(int i=0;i<4;++i){
                var a=arrows[i]=new GComponent{opaque=true};
                a.SetSize(34.5f,34.5f);a.SetXY(214.75f,32.25f+76.5f*i);
                a.AddChild(new GTextField{text=">",touchable=false});hud.AddChild(a);
                var b=bars[i]=new GComponent{opaque=true,visible=i%2==0};
                b.SetSize(150+i*20,69);b.SetXY(253.25f,15+76.5f*i);hud.AddChild(b);
            }
            c.OnUpdate();
            for(int i=0;i<4;++i){
                var row=Find(layer,"ReplayHandRow"+i);
                Verify(row.x==(bars[i].visible?411.25f+i*20:257.25f) && Hit(hud,220,45+76.5f*i)==arrows[i],
                    "four independent HandViewer controls at reduced HUD scale");
                arrows[i].RemoveFromParent();bars[i].RemoveFromParent();
            }
            slots.SetScale(1,1);c.OnUpdate();
            Verify(strip.x==289 && strip.children[0]==first,"other mod unloaded without changing hand images");
            var count=Find(first,"ReplayHandCopies");var cost=Find(first,"ReplayHandCost");
            Verify(strip.children.Count==5 && strip.children[3].y>0 && strip.children[2].y==0,"balanced two-row layout");
            Verify(count.visible && ((GTextField)count.children[1]).text=="×2" && ((GTextField)cost.children[1]).text=="1",
                "duplicates share one tile with separate cost and copies");
            int loads=UI.TextureLoader.loads;
            session.IsPlaying=false;session.IsPaused=true;Frames(42);
            Verify(UI.TextureLoader.loads==loads && Find(layer,"ReplayHandRow0")==strip,"pause keeps stable images");
            Stage.inst.touchPosition=new Vector2(strip.x+10,strip.y+10);c.OnUpdate();
            var tip=Find(layer,"ReplayHandPreview");
            Verify(tip!=null && !tip.touchable && Thumbnail(tip)=="card1" && Hit(hud,strip.x+10,strip.y+10)==null,
                "nonblocking hover preview");
            Stage.touchScreen=true;Stage.inst.touchCount=0;c.OnUpdate();
            Verify(tip.isDisposed,"release on touch clears preview");
            Stage.inst.touchCount=1;c.OnUpdate();Verify(Find(layer,"ReplayHandPreview")!=null,"finger hold previews card");
            Stage.touchScreen=false;Stage.inst.touchCount=0;Stage.inst.touchPosition=new Vector2(0,0);c.OnUpdate();
            cards[1].BattleCost=3;cards.Add(Deal(1,1,true));cards.Add(Deal(1,1,false,2));c.OnUpdate();
            Verify(strip.children.Count==8 && !count.visible && !first.isDisposed,"differing cost, temporary and purify status are preserved");
            cards[0].CardId=88;c.OnUpdate();Verify(first.isDisposed && strip.children.Exists(k=>Thumbnail(k)=="card88"),"card conversion in place");
            cards.Clear();c.OnUpdate();Verify(!strip.visible && strip.children.Count==0,"empty hand hides stale cards");
            cards.Add(Deal(-1));cards.Add(Deal(999999));c.OnUpdate();
            Verify(strip.visible && strip.children.Count==2 && Thumbnail(strip.children[0])==null,"unknowns are never guessed");
            cards.Clear();for(int i=1;i<=13;i++)cards.Add(Deal(i));
            hud.SetSize(492,460);c.OnUpdate();
            Verify(strip.children.Count==13 && strip.x+strip.width*strip.scaleX<=hud.width && strip.height*strip.scaleY<=92,
                "narrow window with thirteen different cards fits");
            var toggle=Find(hud,"ReplayByCodeHandToggle");
            Verify(toggle.visible && toggle.x+toggle.width*toggle.scaleX<=hud.width &&
                   toggle.y+toggle.height*toggle.scaleY<=hud.height,"hand toggle stays inside a narrow HUD");
            hud.SetSize(1920,1080);var tmp=slots.com_Player_1.PlayerData;
            slots.com_Player_1.PlayerData=slots.com_Player_2.PlayerData;slots.com_Player_2.PlayerData=tmp;c.OnUpdate();
            Verify(strip.isDisposed && Thumbnail(Find(layer,"ReplayHandRow0").children[0])=="card2" &&
                Find(layer,"ReplayHandRow1").children.Count==13,"perspective swaps never mix owners");
            session.CurrentRoom=DealRoom(slots);session.CurrentRoom.players[0].cardContainer._HandCards[0].CardId=42;
            c.OnUpdate();
            Verify(layer.isDisposed && Thumbnail(Find(hud,"ReplayHandRow0").children[0])=="card42","seek while paused immediately reads rebuilt room");
            session.CurrentRoom.players[0].cardContainer.reported=0;c.OnUpdate();
            Verify(Find(hud,"ReplayHandRow0")==null,"count-only updates never display stale cards");
            session.CurrentRoom.players[0].cardContainer.reported=null;c.OnUpdate();
            slots.com_Player_4.visible=false;c.OnUpdate();
            Verify(Find(hud,"ReplayHandRow3")==null,"hidden seat cleans up");
            c.Config.handRows=1;c.OnConfigChanged();c.OnUpdate();
            Verify(Find(hud,"ReplayHandRow0").height==60,"hot switch to one row");
            toggle=Find(hud,"ReplayByCodeHandToggle");
            arrow.visible=true;
            ToggleHands(hud,toggle);
            DispatchClick(Hit(hud,301,60));c.OnUpdate();
            Verify(bar.visible && clicks==3 && Find(hud,"ReplayHandRow0")==null,"other hand mod remains usable while hidden");
            session.CurrentRoom=DealRoom(slots);session.CurrentRoom.players[0].cardContainer._HandCards[0].CardId=43;
            c.OnUpdate();
            Verify(toggle.isDisposed && toggle.onClick.listener==null && session.CurrentRoom.lookups==0 &&
                   Find(hud,"ReplayHandRow0")==null,"paused seek preserves hidden state and disconnects old button");
            toggle=Find(hud,"ReplayByCodeHandToggle");
            ToggleHands(hud,toggle);
            var restored=Find(hud,"ReplayHandRow0");
            Verify(restored.height==60 && restored.x==578 && Thumbnail(restored.children[0])=="card43",
                   "restore single row after seek without covering expanded HandViewer");
            c.Config.saveOk=false;ToggleHands(hud,toggle);
            Verify(!Find(hud,"ReplayByCodeHands").visible && toggle.visible,"save failure does not break the local switch");
            c.Config.saveOk=true;c.Config.showHands=true;c.OnConfigChanged();c.OnUpdate();
            Verify(Find(hud,"ReplayHandRow0")!=null,"external change restores hands");
            c.Config.handRows=0;c.OnConfigChanged();
            Verify(Find(hud,"ReplayByCodeHands")==null && Find(hud,"ReplayByCodeHandToggle")==null,
                "fully disable the feature without closing replay");
            c.Config.handRows=2;c.OnConfigChanged();c.OnUpdate();
            hud.visible=false;c.OnUpdate();Verify(Find(hud,"ReplayByCodeHands")==null,"hidden HUD releases hand graphics");
            hud.visible=true;c.OnUpdate();layer=Find(hud,"ReplayByCodeHands");
            session.IsPaused=false;session.IsReplay=false;c.OnUpdate();
            Verify(layer.isDisposed && Find(hud,"ReplayByCodeHands")==null && Find(hud,"ReplayByCodeHandToggle")==null &&
                game.replay.requests==requests,
                "exit cleans all rows, no replay fetches");
            Verify(!arrow.isDisposed && arrow.parent==hud && !bar.isDisposed && bar.parent==hud,
                "exit preserves HandViewer controls");
            game.battle=null;game.replay.Session=prev;
        }
    }
}
