// Offline substitutes for exercising ReplayController. Never included by build.ps1.
namespace UnityEngine {
    public struct Rect { public float width,height;public Rect(float x,float y,float w,float h){width=w;height=h;} }
    public struct Vector2 {
        public float x,y;
        public Vector2(float a,float b){x=a;y=b;}
    }
    public class TextEditor {
        public string text {get;set;}
        public bool multiline;
        public static string sample;
        public static int reads;
        public static bool blocked;
        public bool Paste(){
            ++reads;
            if(blocked)throw new System.Exception("unavailable");
            text=sample;
            return !string.IsNullOrEmpty(text);
        }
    }
    public static class GUIUtility {
        public static int writes;
        public static bool broken;
        public static string value;
        public static string systemCopyBuffer { set {
            if(broken)throw new System.Exception();
            writes++; GUIUtility.value=value;
        }}
    }
    public struct Color {
        public float r,g,b,a;
        public Color(float r,float g,float b,float a){this.r=r;this.g=g;this.b=b;this.a=a;}
    }
    public enum KeyCode { None, F6, Escape, R, LeftShift, RightShift, LeftControl, RightControl, LeftAlt, RightAlt }
    public static class PlayerPrefs {
        public static string legacy;
        public static string GetString(string key,string fallback){
            if(key!="ReplayByCodeMod.Bookmarks.v1") throw new System.Exception("unexpected preference");
            return legacy??fallback;
        }
    }
    public static class Application {
        public static bool isFocused = true;
        public static bool isMobilePlatform;
        public static string persistentDataPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ReplayByCodeTest-"+System.Guid.NewGuid().ToString("N"));
    }
}
namespace CesiumLoader.SDK.IO {
    public static class Path {
        public static string Combine(params string[] p)=>System.IO.Path.Combine(p);
        public static string GetFileName(string p)=>System.IO.Path.GetFileName(p);
        public static string GetFileNameWithoutExtension(string p)=>System.IO.Path.GetFileNameWithoutExtension(p);
        public static string GetModDataDirectory(string id){
            if(id!="ReplayByCodeMod")throw new System.Exception("invalid mod path");
            return Combine(UnityEngine.Application.persistentDataPath,"mods",id,"data");
        }
        public static string GetModDataPath(string id,string file)=>Combine(GetModDataDirectory(id),file);
        public static string EnsureDirectoryExists(string path){
            if(TestFiles.Fail)throw new System.IO.IOException("simulated read-only disk");
            return System.IO.Directory.CreateDirectory(path).FullName;
        }
    }
}
public static class TestFiles {
    public static bool Fail;
    public static string Path=>CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","bookmarks.txt");
    public static string Contents {
        get=>System.IO.File.Exists(Path)?System.IO.File.ReadAllText(Path):null;
        set{
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            System.IO.File.Delete(Path+".previous");
            if(value==null)System.IO.File.Delete(Path);
            else System.IO.File.WriteAllText(Path,value);
        }
    }
}
namespace UnityEngine.SceneManagement {
    public struct Scene {}
    public enum LoadSceneMode {Single,Additive}
}
namespace CesiumLoader.SDK.Configuration {
    public class ModConfigDefaultsAttribute:System.Attribute {}
    public class ConfigDoc { public static ConfigDoc Of(string text)=>new ConfigDoc(); }
    public class ModConfig {
        public bool enabled=true,showHands=true,showUid=true,showMap=true,onlineMap=false,saveOk=true;
        public int writes;
        public string key="R";
        public int size=4,handRows=2;
        public bool SetDefault<T>(string key,T value,ConfigDoc doc)=>true;
        public bool GetBool(string name,bool fallback)=>name=="ShowReplayHands" ? showHands : name=="ShowRecordUid" ? showUid : name=="ShowRecordMap" ? showMap : name=="OnlineRecordMap" ? onlineMap : enabled;
        public void Set<T>(string name,T value){
            if(name!="ShowReplayHands")throw new System.Exception("Unexpected config write");
            showHands=(bool)(object)value;
        }
        public int GetInt(string name,int fallback)=>name=="ReplayHandRows" ? handRows : size;
        public T GetEnum<T>(string name,T fallback) where T:struct=>System.Enum.TryParse<T>(key,true,out var k)?k:fallback;
        public bool SaveIfDirty(){++writes;return saveOk;}
    }
}
namespace CesiumLoader.SDK.UserInterface {
    public static class FairyGuiHelper {
        public static bool IsAnyTextInputFocused()=>FairyGUI.Stage.inst?.focus is FairyGUI.InputTextField ||
            FairyGUI.GRoot.inst?.focus is FairyGUI.GTextInput;
    }
}
namespace CesiumLoader.SDK.Inputs {
    public static class InputService {
        public static bool pressed,broken,ctrl;
        public static bool IsKeyHeld(UnityEngine.KeyCode k) { if (broken) throw new System.NotSupportedException(); return k==UnityEngine.KeyCode.R ? pressed : k==UnityEngine.KeyCode.LeftControl && ctrl; }
    }
}
namespace CesiumLoader.SDK.Manifests {
    public static class SdkManifest { public static void ExportSidecar(){} }
    public class ModManifestAttribute:System.Attribute {
        public ModPermission Permissions; public ModPlatform Platforms; public string SdkVersion;
        public ModManifestAttribute(string a,string b,string c,string d){}
    }
    public enum ModPermission { ReadGameState=1, GameActions=2, Input=64, UI=128, FileSystem=256, Network=512 }
    public enum ModPlatform { Windows=1,Android=2 }
}
namespace CesiumLoader.SDK.Mods {
    public class ModBase {
        public CesiumLoader.SDK.Configuration.ModConfig Config = new CesiumLoader.SDK.Configuration.ModConfig();
        public virtual void OnConfigChanged(){}
        public virtual void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode){}
        public virtual void OnSceneUnloaded(UnityEngine.SceneManagement.Scene scene){}
        public static void Run(ModBase c){}
        public virtual void OnInitialize(){} public virtual void OnUpdate(){} public virtual void OnUnload(){}
        public virtual string Name=>""; public virtual string Version=>""; public virtual string Author=>""; public virtual string Description=>"";
        public class Logger { public void Info(string a){} public void Warn(string a){} }
        public Logger Log = new Logger();
    }
}
namespace Cysharp.Threading.Tasks {
    public class UniTask : UniTask<bool> { }
    public class UniTask<T> {
        public class Awaiter {
            public T value;
            public bool fault, consumed;
            private bool completed;
            private System.Action completion;
            public bool IsCompleted {get=>completed; set{completed=value;if(value)completion?.Invoke();}}
            public void OnCompleted(System.Action callback){completion=callback;}
            public T GetResult() {
                if(consumed || !IsCompleted) throw new System.InvalidOperationException();
                consumed = true;
                if (fault) throw new System.Exception();
                return value;
            }
        }
        public Awaiter status = new Awaiter();
        public Awaiter GetAwaiter()=>status;
    }
}
namespace FairyGUI {
    public enum AlignType { Center,Left,Right }
    public enum VertAlignType { Middle }
    public enum AutoSizeType { None,Shrink }
    public enum FillType { ScaleNoBorder }
    public delegate void EventCallback0();
    public class Events {
        public EventCallback0 action;
        public EventCallback1 listener,capture;
        public void AddCapture(EventCallback1 cb) { capture+=cb; }
        public void RemoveCapture(EventCallback1 cb) { capture-=cb; }
        public void Set(EventCallback0 cb) { listener=capture=null;action=cb; }
        public void Add(EventCallback0 cb) { action+=cb; }
        public void Add(EventCallback1 cb) { listener+=cb; }
        public void Remove(EventCallback1 cb) { listener-=cb; }
    }
    public delegate void EventCallback1(EventContext ctx);
    public class InputEvent { public int button; public bool ctrlOrCmd,alt,shift; public UnityEngine.KeyCode keyCode; }
    public class EventContext {
        public object sender,initiator;
        public InputEvent inputEvent=new InputEvent();
        public bool stopped,captured;
        public void CaptureTouch(){captured=true;}
        public void StopPropagation(){stopped=true;}
    }
    public class KeyEvents {
        public EventCallback1 handler;
        public void AddCapture(EventCallback1 cb){handler+=cb;}
        public void RemoveCapture(EventCallback1 cb){handler-=cb;}
        public bool Fire(UnityEngine.KeyCode key=UnityEngine.KeyCode.R,bool ctrl=false){
            var evt=new EventContext{inputEvent = new InputEvent{keyCode=key,ctrlOrCmd=ctrl}};
            handler?.Invoke(evt);
            return evt.stopped;
        }
    }
    public class TextField { public string text; }
    public class InputTextField { public TextField textField=new TextField(); }
    public class Stage {
        public static bool touchScreen;
        public int touchCount;
        public UnityEngine.Vector2 touchPosition;
        public object focus;
        public static Stage inst=new Stage();
        public event System.Action beforeUpdate;
        public int DrawListeners=>beforeUpdate?.GetInvocationList().Length??0;
        public void Draw()=>beforeUpdate?.Invoke();
        public KeyEvents onKeyDown=new KeyEvents();
        public bool isDisposed;
    }
    public class Controller {
        public int selectedIndex;
        public string selectedPage;
        public bool HasPage(string name)=>name=="disabled" || name=="up" || name=="down";
    }
    public class ColorFilter {
        public DisplayObject target;
        public UnityEngine.Color tint;
        public float strength;
        public void Tint(UnityEngine.Color c,float amount){tint=c;strength=amount;}
    }
    public class DisplayObject {
        public GObject gOwner;
        public void Dispose(){isDisposed=true;gOwner=null;}
        public Events onClick=new Events();
        public bool grayed,isDisposed,touchable=true;
        ColorFilter colorFilter;
        public ColorFilter filter {
            get=>colorFilter;
            set {
                if(colorFilter!=null)colorFilter.target=null;
                colorFilter=value;
                if(value!=null)value.target=this;
            }
        }
    }
    public class Container:DisplayObject { public UnityEngine.Rect? clipRect; }
    public static class GTween { public static void Kill(object target,bool complete){} }
    public class GObject {
        public object data;
        public string tooltips;
        public DisplayObject displayObject=new DisplayObject();
        public float width=1920,height=1080,x,y;
        public bool visible=true,isDisposed,pivotAsAnchor;
        public float alpha=1f,pivotX,pivotY,scaleX=1f,scaleY=1f;
        public GComponent parent;
        public virtual bool onStage => parent!=null && parent.onStage;
        public UnityEngine.Vector2 GlobalToLocal(UnityEngine.Vector2 p){
            if(parent!=null)p=parent.GlobalToLocal(p);
            p.x=(p.x-x)/scaleX;p.y=(p.y-y)/scaleY;
            return p;
        }
        public UnityEngine.Vector2 TransformPoint(UnityEngine.Vector2 p, GObject dest){
            for (var cur=this;cur!=null;cur=cur.parent){
                p.x=cur.x+cur.scaleX*p.x;p.y=cur.y+cur.scaleY*p.y;
            }
            return dest.GlobalToLocal(p);
        }
    }
    public class GComponent : GObject {
        public bool IsChildInView(GObject child)=>child.y+child.height>0 && child.y<height;
        public bool opaque;
        bool canTouch=true,oldVersion;
        public bool touchable {get=>canTouch;set{canTouch=value;displayObject.touchable=value;}}
        public bool grayed {
            get=>oldVersion;
            set {
                if(oldVersion==value)return;
                oldVersion=value;
                displayObject.grayed=value;
            }
        }
        // The game toggles direct child input while fading the content pane.
        bool childInput=true;
        public bool touchableChildes {
            get=>childInput;
            set {
                if(value==childInput)return;
                childInput=value;
                foreach(var child in children)child.touchable=value;
            }
        }
        public float displayedAlpha=>visible && onStage ? alpha*(parent?.displayedAlpha??1f) : 0f;
        public string name;
        public int sortingOrder;
        public Events onClick=new Events();
        public Events onRollOver=new Events(),onRollOut=new Events(),onTouchBegin=new Events(),onTouchEnd=new Events();
        public System.Collections.Generic.List<GComponent> children = new System.Collections.Generic.List<GComponent>();
        public void RemoveEventListeners(){onClick=new Events();}
        public int numChildren=>children.Count;
        public GObject GetChildAt(int index)=>children[index];
        public void AddChild(GComponent c){
            c.RemoveFromParent();
            int i=children.FindIndex(other=>other.sortingOrder>c.sortingOrder);
            children.Insert(i<0?children.Count:i,c);
            c.parent=this;
        }
        public void RemoveFromParent(){parent?.children.Remove(this);parent=null;}
        public void Dispose(){isDisposed=displayObject.isDisposed=true;foreach(var c in children)c.Dispose();}
        public void SetScale(float x,float y){scaleX=x;scaleY=y;}
        public virtual void SetSize(float w,float h){width=w;height=h;} public void SetXY(float a,float b){x=a;y=b;}
    }
    public class Window : GComponent {
        public bool modal,isShowing;
        public override bool onStage => isShowing;
        GComponent content;
        public GComponent contentPane {
            get=>content;
            set {
                content?.RemoveFromParent();
                content=value;
                if(value!=null){ AddChild(value);value.SetSize(width,height); }
            }
        }
        public override void SetSize(float w,float h){
            base.SetSize(w,h);contentPane?.SetSize(w,h);
        }
        public void Center(bool b) {}
        public void Show(){
            isShowing=true;
            var stack=GRoot.inst.stack;
            int i=stack.FindIndex(w=>w.sortingOrder>sortingOrder);
            stack.Insert(i<0?stack.Count:i,this);
        }
        public virtual void HideImmediately(){isShowing=false;GRoot.inst.stack.Remove(this);}
    }
    public class GRoot : GComponent {
        public static GRoot inst=new GRoot();
        public GObject focus;
        public System.Collections.Generic.List<Window> stack=new System.Collections.Generic.List<Window>();
        public new int numChildren=>stack.Count;
        public new Window GetChildAt(int i)=>stack[i];
        public Window GetTopWindow()=>stack.Count==0 ? null : stack[stack.Count-1];
    }
    public class GImage:GComponent {}
    public class GMovieClip:GComponent {}
    public class GLoader:GComponent {
        public DisplayObject image=new DisplayObject();
        public bool showErrorSign,autoSize;
        public AlignType align;public VertAlignType verticalAlign;public FillType fill;
        public string url;
    }
    public class GGraph:GComponent {
        public bool DisposeCirMovie;
        public int polygonDraws;
        public System.Collections.Generic.IList<UnityEngine.Vector2> polygon;
        public UnityEngine.Color color;
        public void DrawPolygon(float w,float h,System.Collections.Generic.IList<UnityEngine.Vector2> points,UnityEngine.Color fill){
            if(points.Count<3)throw new System.Exception("missing icon");
            SetSize(w,h);color=fill;polygon=points;polygonDraws++;
        }
        public void DrawRect(float w,float h,int border,UnityEngine.Color c,UnityEngine.Color bg){SetSize(w,h);}
        public void DrawRoundRect(float w,float h,UnityEngine.Color c,float[] r){SetSize(w,h);color=c;}
    }
    public class TextFormat { public int size,letterSpacing;public string font;public bool bold;public UnityEngine.Color color; }
    public class GTextField:GComponent {
        public TextFormat textFormat=new TextFormat();
        public UnityEngine.Color color; public string text;
        public float textWidth=>(text?.Length??0)*textFormat.size;
        public float stroke; public UnityEngine.Color strokeColor;
        public AlignType align; public VertAlignType verticalAlign; public AutoSizeType autoSize; public bool singleLine;
    }
    public class GTextInput:GTextField {
        public static GTextInput last;
        public GTextInput(){last=this;}
        public bool editable=true,SubmitOnEnter;
        public InputTextField inputTextField=new InputTextField();
        public string promptText;public int maxLength;public Events onSubmit=new Events(),onChanged=new Events();
        public bool focused;
        public void RequestFocus(){focused=onStage;}
    }
}
public enum UIWindowType { AccountInfo=300 }
public enum UIType { Window=2 }
namespace UI {
    public class UICom_Loader_PlayerLabel:FairyGUI.GComponent {
        public FairyGUI.GGraph loader_Video=new FairyGUI.GGraph();
        public UICom_Loader_PlayerLabel(){
            loader_Video.touchable=false;loader_Video.SetSize(480,96);AddChild(loader_Video);
        }
    }
    public class UICom_PlayerLabel_Loader:FairyGUI.GComponent {
        public UICom_Loader_PlayerLabel com_Loader=new UICom_Loader_PlayerLabel();
        public UICom_PlayerLabel_Loader(){AddChild(com_Loader);}
    }
    public class UICom_PlayerLabel:FairyGUI.GComponent {
        public UICom_PlayerLabel_Loader loader_Label=new UICom_PlayerLabel_Loader();
        public UICom_PlayerLabel(){AddChild(loader_Label);}
        public string background;
        public int renders;
    }
    public static class CriMovieManager { public static bool hasInstance=true; }
    public static class CommonUIManager {
        // Native video lifetime is scoped to the window type, not its instance.
        static System.Collections.Generic.HashSet<UICom_PlayerLabel> videos=new System.Collections.Generic.HashSet<UICom_PlayerLabel>();
        public static void RendererLabel(UIType type,int key,UICom_PlayerLabel label,string url,bool video){
            if(type!=UIType.Window || key!=(int)UIWindowType.AccountInfo)throw new System.Exception("wrong label owner");
            label.renders++;label.background=url;
            label.loader_Label.com_Loader.loader_Video.DisposeCirMovie=!video;
            if(video)videos.Add(label);else videos.Remove(label);
        }
        public static void StopAccountVideos(){
            foreach(var label in videos){
                label.background=null;
                label.loader_Label.com_Loader.loader_Video.DisposeCirMovie=true;
            }
            videos.Clear();
        }
    }
    public class UIAccountInfoWindow:FairyGUI.GComponent {
        public UIAccountInfo_Com_Main com_Main=new UIAccountInfo_Com_Main();
        public UIAccountInfoWindow(){AddChild(com_Main);}
    }
    public class UIAccountInfo_Com_Main:FairyGUI.GComponent {
        public FairyGUI.Controller showFight=new FairyGUI.Controller();
        public FairyGUI.Controller dataType=new FairyGUI.Controller();
        public FairyGUI.GComponent list_FightData=new FairyGUI.GComponent();
        public UIAccountInfo_Com_FightInfo com_Fight=new UIAccountInfo_Com_FightInfo();
        public FairyGUI.GComponent com_Label=new UICom_PlayerLabel();
        public UIAccountInfo_Com_Main(){ AddChild(com_Fight);AddChild(list_FightData);AddChild(com_Label); }
    }
    public class UIAccountInfo_Button_Replay:FairyGUI.GComponent {
        public FairyGUI.Controller type=new FairyGUI.Controller();
        public FairyGUI.GTextField txt_Play=new FairyGUI.GTextField{touchable=false,text="播放"};
        public FairyGUI.GImage background=new FairyGUI.GImage{touchable=false};
        public FairyGUI.Controller states;
        public FairyGUI.Controller GetController(string name)=>name=="button" ? states : null;
        public UIAccountInfo_Button_Replay(){AddChild(background);AddChild(txt_Play);}
    }
    public class UIAccountInfo_Button_RankInfo:FairyGUI.GComponent {
        public FairyGUI.Controller GameMode=new FairyGUI.Controller(),PVEResult=new FairyGUI.Controller();
        public FairyGUI.GTextField txt_PlayerNick=new FairyGUI.GTextField{autoSize=FairyGUI.AutoSizeType.Shrink,touchable=false};
        public FairyGUI.GTextField txt_HeroNick=new FairyGUI.GTextField{autoSize=FairyGUI.AutoSizeType.Shrink,touchable=false};
        public UIAccountInfo_Button_RankInfo(){
            opaque=true;SetSize(368,116);
            txt_PlayerNick.SetXY(204,57);txt_PlayerNick.SetSize(147,37);txt_PlayerNick.textFormat.size=26;
            txt_HeroNick.SetXY(217,21);txt_HeroNick.SetSize(126,35);txt_HeroNick.textFormat.size=20;
            AddChild(txt_PlayerNick);AddChild(txt_HeroNick);
        }
    }
    public class UIAccountInfo_Com_FightInfo:FairyGUI.GComponent {
        public FairyGUI.GComponent btn_Accuse=new FairyGUI.GComponent{visible=false};
        public FairyGUI.GComponent btn_Block=new FairyGUI.GComponent{visible=false};
        public UIAccountInfo_Button_RankInfo com_FirstLabel,com_SecondLabel,com_ThirdLabel,com_ForthLabel;
        public FairyGUI.GTextField txt_Time=new FairyGUI.GTextField();
        public FairyGUI.GTextField txt_ReplayId=new FairyGUI.GTextField();
        public UIAccountInfo_Button_Replay btn_ReplayPlay=new UIAccountInfo_Button_Replay{visible=false};
        public UIAccountInfo_Button_Replay btn_ReplaySave=new UIAccountInfo_Button_Replay{visible=false,opaque=true};
        public FairyGUI.GComponent btn_ReplaySaving=new FairyGUI.GComponent{visible=false};
        public FairyGUI.GComponent btn_CopyReplayId=new FairyGUI.GComponent{visible=false};
        public UIAccountInfo_Com_FightInfo(){
            AddChild(txt_Time); AddChild(txt_ReplayId);AddChild(btn_ReplayPlay);AddChild(btn_CopyReplayId);
            AddChild(btn_ReplaySave);AddChild(btn_ReplaySaving);
            btn_ReplaySave.SetXY(8,595);btn_ReplaySave.SetSize(174,62);
            btn_ReplayPlay.opaque=true;btn_ReplayPlay.type.selectedIndex=1;
            SetXY(80,142);SetSize(384,586);
            btn_ReplayPlay.SetXY(200,595);btn_ReplayPlay.SetSize(174,62);
            txt_Time.SetXY(4,540);txt_Time.SetSize(376,39);
            txt_ReplayId.SetXY(0,0);txt_ReplayId.SetSize(312,66);
            btn_CopyReplayId.SetXY(320,5);btn_CopyReplayId.SetSize(56,56);btn_CopyReplayId.opaque=true;
        }
    }
    public class BaseWindow:FairyGUI.Window {}
    // ShowTips clears the message controller after its delay, but keeps
    // the cached BaseWindow in GRoot with visible and touchable still set.
    public class SystemTipsWindow:BaseWindow {
        public bool messageVisible;
        public string lastTip;
        public float secondsShown;
        public void ShowTips(string message,float seconds){lastTip=message;secondsShown=seconds;ShowNotice();}
        public void ShowNotice(){if(!isShowing) Show();messageVisible=true;}
        public void ExpireNotice(){messageVisible=false;}
    }
    public interface IBasePanel {bool IsOpen();void LoseFocus();}
    public class UIHomePanel:FairyGUI.GComponent {public override bool onStage=>true;}
    public class HomePanel:IBasePanel {public bool opened=true;public bool IsOpen()=>opened;public void LoseFocus(){}public UIHomePanel UIObject=new UIHomePanel();}
    public class UIManager {
        public static bool hasInstance=true;
        private static UIManager singleton=new UIManager();
        public static int premature;
        public static UIManager inst {get { if(!hasInstance)premature++;return singleton; }}
        public SystemTipsWindow systemTips;
        public IBasePanel currentPanel;
    }
    public class AccountInfoWindow:BaseWindow {
        public bool initialized=true;
        public static bool failNext,delayNext;
        public static AccountInfoWindow delayed;
        public Cysharp.Threading.Tasks.UniTask waiting;
        private GameLogic.PlayerCareer playerCareer=new GameLogic.PlayerCareer();
        public GameLogic.PlayerCareer Career=>playerCareer;
        public GameLogic.BattleShortRecord saving;
        public int downloads;
        private void SaveReplayFile(GameLogic.BattleShortRecord record){
            var main=((UIAccountInfoWindow)contentPane).com_Main;
            saving=record;++downloads;
            main.list_FightData.touchable=false;
            main.com_Fight.btn_ReplaySaving.visible=true;
        }
        public void CompleteSave(bool success){
            var main=((UIAccountInfoWindow)contentPane).com_Main;
            var view=main.com_Fight;
            main.list_FightData.touchable=true;
            view.btn_ReplaySaving.visible=false;
            if(success){
                GameLogic.GameLogicManager.inst.replay.cached=true;
                view.btn_ReplaySave.visible=view.btn_ReplayPlay.visible=view.btn_CopyReplayId.visible=false;
            }
            saving=null;
        }
        private System.Collections.Generic.List<GameLogic.RecordRank> rankData;
        public System.Collections.Generic.List<GameLogic.RecordRank> Ranks {get=>rankData;set=>rankData=value;}
        public AccountInfoWindow(){ sortingOrder=300;contentPane=new UIAccountInfoWindow(); }
        public AccountInfoWindow(UIWindowType type):this(){}
        public Cysharp.Threading.Tasks.UniTask TryShowAsync(GameLogic.PlayerCareer career){
            playerCareer=career;
            var task=new Cysharp.Threading.Tasks.UniTask();
            if(!isShowing){
                if(delayNext){delayNext=false;delayed=this;waiting=task;return task;}
                if(failNext){failNext=false;task.status.fault=true;}
                else {
                    Show();
                    var label=(UICom_PlayerLabel)((UIAccountInfoWindow)contentPane).com_Main.com_Label;
                    CommonUIManager.RendererLabel(UIType.Window,(int)UIWindowType.AccountInfo,label,career._LabelData.Item1,career._LabelData.Item2);
                }
            }
            task.status.IsCompleted=true;
            return task;
        }
        public override void HideImmediately(){
            if(isShowing)CommonUIManager.StopAccountVideos();
            base.HideImmediately();
        }
        public void QuitInfoWindow(){HideImmediately();}
    }
}
namespace Core {
    public class GameSettings { public static string APP_VERSION="3.3.0",RES_VERSION="2.0.0"; public static bool IncoverMode; }
}
namespace Core.Net {
    public class RPCAsyncResult { public int errId; }
    public class NetManager {
        public static bool hasInstance=true;
        public static NetManager inst=new NetManager();
        public bool IsConnected=true;
    }
}
namespace party.model {
    public class MatchTeamInfo {
        public static class Types { public enum State { None, Waiting, Matching, Playing } }
    }
    public class Room {
        public static class Types { public enum State { Waiting,Running } }
        public Types.State State;
        public long Id; public int MapId,MapType,Difficulty;
        public System.Collections.Generic.List<Player> Players=new System.Collections.Generic.List<Player>();
    }
    public class Player { public long Id; }
    public class PlayerFightData { public string Name;public long PlayerId; }
}
public enum MapModeType { Standard=1, Pve=4, CampaignPve=6, PracticePve=9, Pvenovice=10, MutatorPve=12 }
namespace UnityEngine.Networking {
    public class DownloadHandler { public byte[] data; }
    public class UnityWebRequest {
        public static readonly System.Collections.Generic.List<UnityWebRequest> sent=new System.Collections.Generic.List<UnityWebRequest>();
        public int redirectLimit=-1,timeout;
        public string url,range;
        public long responseCode;
        public bool isDone,aborted,disposed;
        public DownloadHandler downloadHandler=new DownloadHandler();
        public ulong downloadedBytes=>(ulong)(downloadHandler.data?.Length??0);
        public static UnityWebRequest Get(string url)=>new UnityWebRequest {url=url};
        public void SetRequestHeader(string name,string value) { if(name=="Range")range=value; }
        public object SendWebRequest(){sent.Add(this);return this;}
        public void Finish(byte[] bytes,int status=206){downloadHandler.data=bytes;responseCode=status;isDone=true;}
        public void Abort(){aborted=true;}
        public void Dispose(){disposed=true;}
    }
}
namespace Core.Net {
    public static class ByteBuf {
        public static T ReadObject<T>(byte[] bytes) where T:class {
            if(bytes.Length!=4)throw new System.FormatException();
            return new party.protocol.RunningGameS2C {Room=new party.model.Room {
                State=bytes[2]==0x40?party.model.Room.Types.State.Running:party.model.Room.Types.State.Waiting,
                MapType=bytes[0], Difficulty=bytes[1], MapId=82016+bytes[3]
            }} as T;
        }
    }
}
namespace party.protocol {
    public class RunningGameS2C { public party.model.Room Room; }
    public class ReplaySnapshotS2C { public party.model.Room Room; }
    public class GameFinishS2C {
        public string ReplayId; public long RoomId; public int MapType;
        public System.Collections.Generic.Dictionary<long,int> Rank=new System.Collections.Generic.Dictionary<long,int>();
    }
}
namespace GameLogic {
    public enum BattleShortRecordType { Battle, Replay }
    public class BattleShortRecord {
        public BattleShortRecordType Type;
        public string Version="3.3.0-2.0.0";
        public bool IsValidVersion()=>Version==Core.GameSettings.APP_VERSION+"-"+Core.GameSettings.RES_VERSION;
        public int Rank,HeroId;
        private party.protocol.GameFinishS2C _gf;
        public void Settlement(long first,int rank){
            _gf=new party.protocol.GameFinishS2C{ReplayId=ReplayId,MapType=MapType};
            for(int i=0;i<4;i++){
                _lastSnapshot.Room.Players.Add(new party.model.Player{Id=first+i});
                if(rank!=0)_gf.Rank[first+i]=MapType==1 ? i+1 : rank;
            }
        }
        public string ReplayId;
        public int MapType;
        private party.protocol.ReplaySnapshotS2C _lastSnapshot;
        public BattleShortRecord(string id,int mode,int map=0,int difficulty=0) {
            ReplayId=id; MapType=mode; Type=map>0 ? BattleShortRecordType.Replay : BattleShortRecordType.Battle;
            if(map>0)_lastSnapshot=new party.protocol.ReplaySnapshotS2C {
                Room=new party.model.Room {MapId=map, MapType=mode, Difficulty=difficulty}
            };
        }
    }
    public class RecordRank { public party.model.PlayerFightData data; }
    public class PlayerCareer {
        public long playerId;
        public int _LV,StandingPainting,praiseNum;
        public string _HeadIcon;
        public (string,bool) _LabelData;
        public bool isShowData,isShowFight;
        public object acheveIds,statistics,recordDetail;
        public System.Collections.Generic.List<BattleShortRecord> Records;
        private string nick;
        public string GetNick(bool showRemark)=>nick;
        public void UpdateBaseInfo(string name,int level,string icon,(string,bool) label){
            nick=name;_LV=level;_HeadIcon=icon;_LabelData=label;
        }
    }
    public class FriendData {
        public long playerId;
        public string Nick="当前昵称",HeadURL="avatar";
        public int LV=46;
        public (string,bool) Label=("label",true);
    }
    public class FriendLogic {
        public int searches;
        public long last;
        public FriendData known;
        public System.Action<Core.Net.RPCAsyncResult> complete;
        public bool TryGetFriendData(long id,out FriendData value){
            value=known?.playerId==id ? known : null;
            return value!=null;
        }
        public void RequestSearchPlayerC2S(long id,System.Action<Core.Net.RPCAsyncResult> done){
            searches++;last=id;complete=done;
        }
    }
    public class AccountLogic {
        public long selfId;
        public long GetPlayerID()=>selfId;
        public bool IsSelf(long id)=>id>0 && id==selfId;
        public int visits;
        public long last;
        public string title;
        public System.Action complete;
        public void RequestGetShowPlayerC2S(long id,string nick,int lv,string head,(string,bool) label,System.Action done){
            visits++;last=id;title=nick;complete=done;
        }
    }
}
namespace GameLogic.Replay {
    public enum ReplayState { None, Loading, PreparingScene, Playing, Paused, Finished, Error }
    public class ReplaySession {
        public ReplayState State;
        public object CurrentPlayer;
        public bool IsReplay,IsPlaying,IsPaused;
    }
    public class Finish { public string ReplayId="123", Version="3.3.0-2.0.0"; public int MapType; public long RoomId; }
    public static class ReplayLoader {
        public static Finish finish=new Finish();
        public static bool broken,missing;
        public static byte[] original;
        public static byte[] LoadFromLocalFile(string path)=>original=System.IO.File.ReadAllBytes(path);
        public static System.ValueTuple<Finish,party.protocol.ReplaySnapshotS2C> TryParseReplaySettlementOnly(byte[] data){
            if(data[0]==51)throw new System.FormatException();
            if(data[0]==77)return (new Finish { ReplayId="66005",MapType=4 },
                new party.protocol.ReplaySnapshotS2C { Room=new party.model.Room{MapType=4,MapId=82016,Difficulty=0} });
            if(data[0]==78)return (new Finish { ReplayId="99110",MapType=1 },
                new party.protocol.ReplaySnapshotS2C { Room=new party.model.Room{MapType=1,MapId=81003,Difficulty=0} });
            return (data[0]==52 ? new Finish {ReplayId="999999"} : finish,missing || data[0]==53 ? null : new party.protocol.ReplaySnapshotS2C());
        }
        public class PackageData {
            public long RoomId=19;
            public System.Collections.Generic.List<int> Frames=new System.Collections.Generic.List<int>{1};
            public System.Collections.Generic.List<int> TurnNodes=new System.Collections.Generic.List<int>{1};
        }
        public class Decoded {
            public bool Success;
            public Finish GameFinish;
            public PackageData Package=new PackageData();
        }
        public static Decoded LoadServerPackStream(byte[] bytes)=>new Decoded { Success=!broken && bytes[0]!=54,GameFinish=finish };
    }
}
namespace GameLogic {
    using Cysharp.Threading.Tasks;
    public class Room { public bool IsInRoom; public RoomInfo curRoomInfo; }
    public class SessionData : GameLogic.Replay.ReplaySession {
        public GameLogic.Replay.ReplayLoader.PackageData CurrentPackage;
        public RoomInfo CurrentRoom;
    }
    public class MatchData {
        public long TeamId;
        public readonly System.Collections.Generic.List<RoomPlayer> TeamPlayers=new System.Collections.Generic.List<RoomPlayer>();
        public bool InTeam=>TeamId!=0 && TeamPlayers.Count>0;
        public party.model.MatchTeamInfo.Types.State MatchStatus;
        // The game's Dispose removes team context, but retains MatchStatus.
        public void Dispose(){TeamId=0;TeamPlayers.Clear();}
    }
    public class Match {
        public MatchData matchData=new MatchData();
        public bool allowed=true;
        public bool CheckOperateForMatch()=>allowed && !matchData.InTeam;
    }
    public class GameLogicManager {
        public FriendLogic friend=new FriendLogic();
        public AccountLogic account=new AccountLogic();
        public static bool hasInstance=true;
        private static GameLogicManager singleton=new GameLogicManager();
        public static int premature;
        public static GameLogicManager inst {get { if(!hasInstance)premature++;return singleton; }}
        public Match match=new Match(); public Room room=new Room(); public ReplayLogic replay=new ReplayLogic();
        public BattleLogic battle;
    }
    public class ReplayLogic {
        public string _cdnBaseUrl="https://sereplaycn.feimogames.com/prod/";
        public enum ReplayLoadStatus { Success,DownloadFailed,ReadFailed,SaveLimitReached }
        public bool cached,save;
        public int requests,shows;
        public string last;
        public SessionData Session=new SessionData();
        public int exits;
        public void ExitReplay(){exits++; Session.CurrentPackage=null;}
        public UniTask<(byte[],ReplayLoadStatus)> fetch;
        public UniTask<bool> opening;
        public int cacheChecks;
        public bool IsReplayCached(string id){cacheChecks++;return cached;}
        public UniTask<(byte[],ReplayLoadStatus)> TryLoadReplayFile(string code,bool needSave) {
            last=code; save=needSave; requests++;
            fetch=new UniTask<(byte[],ReplayLoadStatus)>();
            fetch.status.value=(new byte[]{1},ReplayLoadStatus.Success);
            return fetch;
        }
        public byte[] lastShown;
        public UniTask<bool> ShowReplayResultAsync(byte[] bytes) {
            lastShown=bytes;
            shows++; Session.CurrentPackage=new GameLogic.Replay.ReplayLoader.PackageData();return opening=new UniTask<bool>();
        }
    }
}

// Offline stand-ins for the battle HUD, playback room and card art.
public enum CardType { None,Attack,Defend,Effect }
public class CardView { public string Key;public bool IsVideo; }
public class CardInfoConfigure {
    public int Id,Cost=3;public CardType CardType;
    public string GetImage()=>"card"+Id;
    public CardView GetBattlePlayerCardView(long id)=>new CardView{Key=GetImage(),IsVideo=Id==7};
}
namespace CesiumLoader.SDK.Gameplay {
    public static class GameEvents {
        public static void StartAutoHook(){}
        public static event System.Action<party.protocol.GameFinishS2C,int> GameFinishReceived;
        public static void Finish(party.protocol.GameFinishS2C packet,int error=0)=>GameFinishReceived?.Invoke(packet,error);
        public static int Subscribers=>GameFinishReceived?.GetInvocationList().Length??0;
    }
    public static class Names { public static string Card(int id,bool withId)=>"牌"+id; }
}
namespace UI {
    public class UIAccount_Button_FightData:FairyGUI.GComponent {
        public GameLogic.BattleShortRecord Record;
        public FairyGUI.Controller status=new FairyGUI.Controller();
        public FairyGUI.GTextField txt_Rank=new FairyGUI.GTextField(),txt_HeroName=new FairyGUI.GTextField();
        public FairyGUI.GTextField txt_MapMode=new FairyGUI.GTextField();
        public UIAccount_Button_FightData(){AddChild(txt_MapMode);AddChild(txt_Rank);AddChild(txt_HeroName);}
    }
    public enum UIStringType { Map,GameMode,ChoosingTimeLimit,Spectate }
    public class TestMapConfig { public int MapName,MapModeGroup,NameID,DescriptionID; }
    public class TextureLoader:FairyGUI.GLoader {
        public static int loads;
        public TextureLoader(){displayObject=new FairyGUI.Container();++loads;}
    }
    public static class UIHelper {
        public static TestMapConfig GetMapDataConfigure(int map)=>map==99999 ? null : new TestMapConfig { MapName=map };
        public static TestMapConfig GetGameModeInfoConfigure(int mode)=>new TestMapConfig{MapModeGroup=mode==4 ? 1 : 0,NameID=mode};
        public static TestMapConfig GetChoosingTimeLimitDifficultyConfigure(int diff)=>diff>4 ? null : new TestMapConfig{DescriptionID=diff+100};
        public static string GetLocal(int id,UIStringType category){
            if(id==1009 && category==UIStringType.Spectate)return "对局码已复制";
            if(category==UIStringType.GameMode)return id==1?"标准模式":"其他模式";
            if(category==UIStringType.ChoosingTimeLimit)return id==100?"普通":id==104?"极限":"疯狂";
            return id==82016?"异变图书馆":id==82017?"森秋幻境":"对战地图";
        }
        public static CardInfoConfigure GetCardConfigure(int id)=>id==999999 ? null :
            new CardInfoConfigure {Id=id,CardType=id==1 ? CardType.Attack : id==2 ? CardType.Defend : CardType.Effect};
    }
    public class UICom_PlayerInfo:FairyGUI.GComponent {
        public FairyGUI.GComponent com_Head=new FairyGUI.GComponent(),list_Level=new FairyGUI.GComponent();
        public UICom_PlayerInfo(){
            AddChild(com_Head);com_Head.SetSize(92,92);
            AddChild(list_Level);list_Level.SetXY(105,61);list_Level.SetSize(164,26);
            SetSize(272,94);
        }
    }
    public class UIBattleInfo_Button_PlayerInfo:FairyGUI.GComponent {
        public GameLogic.BattlePlayerData PlayerData;
        public FairyGUI.GComponent com_player=new UICom_PlayerInfo();
        public FairyGUI.GGraph btn_Head=new FairyGUI.GGraph(),btn_Label=new FairyGUI.GGraph();
        public UIBattleInfo_Button_PlayerInfo(){
            AddChild(com_player);SetSize(272,94);
            AddChild(btn_Head);btn_Head.SetSize(92,92);
            AddChild(btn_Label);btn_Label.SetXY(92,0);btn_Label.SetSize(177,92);
        }
    }
    public class PlayerSlots:FairyGUI.GComponent {
        public UIBattleInfo_Button_PlayerInfo com_Player_1,com_Player_2,com_Player_3,com_Player_4;
        public PlayerSlots(){
            com_Player_1=Create(0);com_Player_2=Create(1);com_Player_3=Create(2);com_Player_4=Create(3);
        }
        UIBattleInfo_Button_PlayerInfo Create(int i){
            var item=new UIBattleInfo_Button_PlayerInfo();
            AddChild(item);item.SetXY(12,20+102*i);
            return item;
        }
    }
    public class BattlePlayers:FairyGUI.GComponent {
        public PlayerSlots com_Container=new PlayerSlots();
        public BattlePlayers(){AddChild(com_Container);}
    }
    public class UIBattleInfoPanel:FairyGUI.GComponent {
        public override bool onStage=>true;
        public BattlePlayers com_BattlePlayer=new BattlePlayers();
        public UIBattleInfoPanel(){AddChild(com_BattlePlayer);}
    }
    public class BattleInfoPanel { public UIBattleInfoPanel UIObject=new UIBattleInfoPanel(); }
}
namespace GameLogic {
    public class BattleLogic { public UI.BattleInfoPanel battleInfo=new UI.BattleInfoPanel(); }
    public class BattlePlayerData { public RoomPlayer player; }
    public class RoomPlayer { public long Id;public CardContainer cardContainer=new CardContainer(); }
    public class CardContainer {
        public System.Collections.Generic.List<HandCardData> _HandCards=new System.Collections.Generic.List<HandCardData>();
        public int? reported;
        public int CardCount=>reported??_HandCards.Count;
    }
    public class HandCardData { public int CardId,BattleCost,PurifyNum;public bool IsTemp; }
    public class RoomInfo {
        public long Id=19;
        public int MapId,MapType,Difficulty;
        public int lookups;
        public RoomPlayer[] players=new RoomPlayer[4];
        public RoomPlayer GetPlayerById(long id){
            ++lookups;
            return System.Array.Find(players,p=>p!=null && p.Id==id);
        }
    }
}
namespace ReplayByCodeMod.Tests {
    using FairyGUI;
    using GameLogic;
    using GameLogic.Replay;
    using CesiumLoader.SDK.Inputs;
    public static partial class Flow {
        static int checks;
        static ReplayController c;
        static void Verify(bool x, string step){if(!x) throw new System.Exception(step);checks++;}
        static void Press(){ InputService.pressed=true; c.OnUpdate(); InputService.pressed=false; c.OnUpdate(); }
        static UI.AccountInfoWindow profile;
        static GComponent Editor(){
            GComponent host=profile.isShowing ? profile.contentPane : (UI.UIManager.inst.currentPanel as UI.HomePanel)?.UIObject;
            return host?.children.Find(child=>child.name=="ReplayByCodeEditor");
        }
        static GComponent Form()=>Editor().children.Find(child=>child.name=="ReplayByCodeForm");
        static void ClickCancel(){ Click(Named("CancelNote")!=null ? "CancelNote" : Named("CancelLegacy")!=null ? "CancelLegacy" : "Close"); }
        static void GuiR(){Stage.inst.onKeyDown.Fire();c.OnUpdate();}
        static void Frames(int count=8){for(int i=0;i<count;i++)c.OnUpdate();}
        static void Enter(string text="123"){GTextInput.last.text=text;GTextInput.last.onSubmit.action();c.OnUpdate();}
        static Window Top()=>GRoot.inst.GetTopWindow();
        static GComponent Actions()=>profile.contentPane.children.Find(k=>k.name=="ReplayByCodeActions");
        static GComponent Find(GComponent p,string name){
            if(p.name==name)return p;
            foreach(var child in p.children){var match=Find(child,name);if(match!=null)return match;}
            return null;
        }
        static GComponent Named(string name)=>Find(Form(),name);
        static void Click(string name){var button=Named(name);if(button==null)throw new System.Exception("missing "+name);button.onClick.action();c.OnUpdate();}
        static GComponent Launcher()=>profile.contentPane.children.Find(k=>k.name=="ReplayByCodeLauncher");
        // Exercise actual overlay order and transforms. Only the top hit and
        // its ancestors receive the click, until a handler stops propagation.
        static GComponent Hit(GComponent node,float x,float y){
            if(node.isDisposed || !node.visible || !node.displayObject.touchable)return null;
            for(int i=node.children.Count-1;i>=0;--i){
                var child=node.children[i];
                var found=Hit(child,(x-child.x)/child.scaleX,(y-child.y)/child.scaleY);
                if(found!=null)return found;
            }
            return (node.opaque || node is GGraph || node is GTextInput) &&
                x>=0 && y>=0 && x<node.width && y<node.height ? node : null;
        }
        static void CaptureClick(GComponent node,EventContext evt){
            if(node.parent!=null)CaptureClick(node.parent,evt);
            evt.sender=node;
            node.onClick.capture?.Invoke(evt);
            evt.sender=node.displayObject;
            node.displayObject.onClick.capture?.Invoke(evt);
        }
        static EventContext DispatchClick(GComponent hit){
            hit.displayObject.gOwner=hit;
            var evt=new EventContext{initiator=hit.displayObject};
            CaptureClick(hit,evt);
            for(var node=hit;node!=null && !evt.stopped;node=node.parent){
                evt.sender=node;
                node.onClick.listener?.Invoke(evt);
                node.onClick.action?.Invoke();
            }
            return evt;
        }
        static void ClickOutside(float x=5,float y=5){
            var overlay=Editor();
            var shade=Hit(overlay.parent,x,y);
            Verify(shade!=null && shade.name=="ReplayByCodeBackdrop" && shade.parent==overlay,"only the overlay intercepts the outside tap");
            var evt=DispatchClick(shade);
            Verify(evt.stopped && Editor()==overlay && !overlay.isDisposed,"stop bubbling before deferred close");
            c.OnUpdate();
            Verify(Editor()==null && overlay.isDisposed && shade.onClick.listener==null,"outside click closes and detaches listener");
        }
        static int ModChildren()=>profile.contentPane.children.FindAll(k=>k.name!=null && k.name.StartsWith("ReplayByCode")).Count;
        static UI.SystemTipsWindow NativeCopyCases(UI.UIAccountInfo_Com_FightInfo detail) {
            var tips=new UI.SystemTipsWindow{sortingOrder=12000};
            var native=detail.btn_CopyReplayId;
            native.visible=true;
            native.onClick.Add(tips.ShowNotice);
            var initial=Launcher();
            var actions=Actions();
            var copy=Hit(profile.contentPane,detail.x+348,detail.y+33);
            Verify(copy==native,"native copy still receives taps");
            DispatchClick(copy);Frames();
            Verify(Top()==tips && tips.messageVisible && tips.touchable,"native copy displays a notification above the profile");
            tips.ExpireNotice();Frames(3600);
            Verify(Top()==tips && !tips.messageVisible && tips.isShowing && tips.onStage && tips.visible && tips.touchable,"persistent notification layer is untouched");
            Verify(initial!=null && initial==Launcher() && actions!=null && actions==Actions(),"native copy must not remove profile launcher or detail actions");
            GuiR();Verify(Editor()!=null && Editor().parent==profile.contentPane,"R after notification expires");
            native.onClick.action();Frames();
            Verify(Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.Escape),"editor accepts Escape during a second notification");
            c.OnUpdate();Verify(Editor()==null,"closed only editor");
            tips.ExpireNotice();
            profile.HideImmediately();Frames();
            UI.UIManager.inst.currentPanel=new UI.HomePanel();
            GuiR();Verify(Editor()!=null && Editor().onStage,"lobby R under persistent notification");
            ClickCancel();UI.UIManager.inst.currentPanel=null;
            profile.Show();Frames();
            Verify(Top()==tips && Launcher()!=null && Actions()!=null,"reopening profile with cached notification layer");
            Launcher().onClick.action();Frames();
            Verify(Editor()!=null && Editor().parent==profile.contentPane,"launcher works after reopening profile");
            ClickCancel();
            var real=new UI.BaseWindow{sortingOrder=9000,modal=true};
            real.Show();Frames();GuiR();
            Verify(Top()==tips && Editor()==null,"real modal below notification still blocks");
            real.modal=false;Frames();GuiR();
            Verify(Editor()==null,"interactive game window below notification still blocks");
            real.HideImmediately();Frames();
            tips.modal=true;GuiR();Verify(Editor()==null,"never skip a modal window");
            tips.modal=false;Frames();
            Verify(Launcher()!=null && Actions()!=null,"restore entry when true blockers leave");
            native.visible=false;
            return tips;
        }
        static void PlayerClickCases(UI.UIAccountInfo_Com_Main main,UI.UIAccountInfo_Button_RankInfo[] slots,long[] ids){
            var d=main.com_Fight;
            var game=GameLogicManager.inst;
            var friends=game.friend;
            var account=game.account;
            var shared=profile.Career;
            var records=shared.Records=new System.Collections.Generic.List<GameLogic.BattleShortRecord>();
            var original=shared.recordDetail=new object();
            shared.playerId=ids[0];shared.isShowFight=true;
            shared.UpdateBaseInfo("原来的玩家",32,"原头像",("原名片",true));
            var originalLabel=(UI.UICom_PlayerLabel)main.com_Label;
            UI.CommonUIManager.RendererLabel(UIType.Window,(int)UIWindowType.AccountInfo,originalLabel,"原名片",true);
            main.dataType.selectedIndex=1;
            main.list_FightData.SetXY(10,-170);
            void Receive(long id,bool animated=true){
                // The server fills the reused player object, then the game
                // supplies the base info and rebinds its cached root window.
                shared.playerId=id;shared.Records=new System.Collections.Generic.List<GameLogic.BattleShortRecord>();shared.isShowFight=false;
                account.complete();
                shared.UpdateBaseInfo("目标"+id,45,"新头像",("新名片",animated));
                profile.TryShowAsync(shared).GetAwaiter().GetResult();
                c.OnUpdate();
            }
            int before=UnityEngine.GUIUtility.writes, native=0;
            string old=UnityEngine.GUIUtility.value;
            d.AddChild(d.btn_Accuse);d.AddChild(d.btn_Block);
            for(int i=0;i<slots.Length;i++){
                int index=i;
                // The game reassigns onClick, then fills both native buttons on the first click.
                slots[i].onClick.Set(()=>{
                    native++;
                    var data=profile.Ranks[index].data;
                    d.btn_Accuse.data=data.PlayerId;
                    d.btn_Block.data=data;
                    d.btn_Accuse.visible=d.btn_Block.visible=true;
                });
            }
            bool Tap(int i,float x,float y)=>DispatchClick(Hit(slots[i],x,y)).stopped;
            string Caption(int i)=>((GTextField)Find(slots[i],"ReplayByCodeUid")).text;
            Verify(Tap(3,239,82),"copy before selecting a player");
            c.OnUpdate();
            Verify(UnityEngine.GUIUtility.value==ids[3].ToString() && Caption(3)=="已复制 UID" && native==0 &&
                   friends.searches==0 && account.visits==0,"long decimal UID only, no network or menu");
            Verify(!Tap(0,225,54) && native==1 && (long)d.btn_Accuse.data==ids[0],"name first selects native target");
            c.OnUpdate();
            Verify(Tap(0,344,84),"copy icon when menu already open");
            c.OnUpdate();
            Verify(UnityEngine.GUIUtility.value==ids[0].ToString() && native==1 && friends.searches==0,"copy cannot open profile");
            int reports=0,blocks=0;
            d.btn_Accuse.onClick.action=()=>reports++;d.btn_Block.onClick.action=()=>blocks++;
            DispatchClick(d.btn_Accuse);DispatchClick(d.btn_Block);c.OnUpdate();
            Verify(reports==1 && blocks==1 && friends.searches==0,"report and block still go directly to native buttons");
            Verify(!Tap(1,84,42) && native==2 && (long)d.btn_Accuse.data==ids[1],"other row only changes menu target");
            Frames(180);
            Verify(Tap(1,75,56),"second click on rank, no double-click timer");
            c.OnUpdate();
            Verify(friends.searches==1 && friends.last==ids[1] && account.visits==0 && native==2,"lookup exact selected UID");
            Tap(1,225,26);Frames();
            Verify(friends.searches==1,"ignore repeat while waiting");
            Verify(!Tap(2,233,26) && native==3,"another row can still be selected");
            friends.known=new FriendData{playerId=ids[1]};
            friends.complete(new Core.Net.RPCAsyncResult());c.OnUpdate();
            Verify(account.visits==0 && profile.isShowing,"late lookup does not open another player");
            d.btn_Block.visible=false;
            Verify(!Tap(2,267,56) && native==4,"both native buttons must be visible");
            d.btn_Block.data=profile.Ranks[1].data;
            Verify(!Tap(2,235,55) && native==5,"ignore stale menu data");
            Verify(Tap(2,245,31),"second click on hero");
            c.OnUpdate();friends.complete(new Core.Net.RPCAsyncResult{errId=1});c.OnUpdate();
            Verify(profile.isShowing && Caption(2)=="资料加载失败" && account.visits==0,"failed lookup leaves the card open");
            Tap(2,250,53);c.OnUpdate();
            friends.known=new FriendData{playerId=ids[2]};
            friends.complete(new Core.Net.RPCAsyncResult());c.OnUpdate();
            Verify(account.visits==1 && account.last==ids[2] && account.title==friends.known.Nick,"use native current profile");
            Tap(2,20,54);c.OnUpdate();
            Verify(account.visits==1,"no reentry while fetching profile");
            Tap(2,257,85);c.OnUpdate();
            Verify(UnityEngine.GUIUtility.value==ids[2].ToString() && account.visits==1,"UID remains copyable during native request");
            account.complete();c.OnUpdate();
            Verify(profile.isShowing && Caption(2)=="资料加载失败","failure keeps original window");
            Tap(2,10,45);c.OnUpdate();
            Verify(account.visits==2 && friends.searches==3,"cached player skips search");
            Receive(ids[2]);
            var child=Top() as UI.AccountInfoWindow;
            Verify(child!=null && child!=profile && child.Career==shared && child.Career.playerId==ids[2] &&
                profile.isShowing && !profile.contentPane.touchable && profile.Career.playerId==ids[0],
                "native profile overlays the original player's history");
            Verify(main.showFight.selectedIndex==1 && main.dataType.selectedIndex==1 &&
                profile.Career.Records==records && profile.Career.recordDetail==original,"keep original pane and its model");
            var childPane=child.contentPane;
            var childRecord=shared.recordDetail=new object();
            var childMain=((UI.UIAccountInfoWindow)childPane).com_Main;
            var card=childMain.com_Fight;
            childMain.dataType.selectedIndex=childMain.showFight.selectedIndex=1;
            card.txt_ReplayId.text="7744123";
            var target=card.com_FirstLabel=new UI.UIAccountInfo_Button_RankInfo();
            card.AddChild(target);card.AddChild(card.btn_Accuse);card.AddChild(card.btn_Block);
            target.txt_PlayerNick.text="第三位";
            var player=new party.model.PlayerFightData{PlayerId=ids[3],Name="第三位"};
            child.Ranks=new System.Collections.Generic.List<RecordRank>{new RecordRank{data=player}};
            target.onClick.Set(()=>{
                card.btn_Accuse.data=player.PlayerId;card.btn_Block.data=player;
                card.btn_Accuse.visible=card.btn_Block.visible=true;
            });
            friends.known=new FriendData{playerId=ids[3]};c.OnUpdate();
            DispatchClick(target);DispatchClick(target);c.OnUpdate();
            Verify(account.visits==3 && account.last==ids[3],"visit another player from the child window");
            Receive(ids[3]);
            var grandchild=Top() as UI.AccountInfoWindow;
            Verify(grandchild!=child && grandchild.Career.playerId==ids[3] && child.Career.playerId==ids[2] &&
                profile.Career.playerId==ids[0],"three profiles keep distinct identities");
            var childLabel=(UI.UICom_PlayerLabel)childMain.com_Label;
            grandchild.QuitInfoWindow();
            Verify(childLabel.background==null && originalLabel.background==null,"native close stops all account card videos");
            c.OnUpdate();
            Verify(childLabel.background=="新名片" && childLabel.renders==2 && originalLabel.background==null,
                "resume only the newly exposed player's animated card");
            Verify(Top()==child && child.Career==shared && shared.recordDetail==childRecord &&
                shared.playerId==ids[2] && childPane.touchable && card.txt_ReplayId.text=="7744123",
                "first back returns to the intermediate match");
            child.QuitInfoWindow();c.OnUpdate();
            Verify(originalLabel.background=="原名片" && originalLabel.renders==2,"restore original animated card on return");
            Frames();
            Verify(originalLabel.renders==2,"no repeated background restarts on idle frames");
            Verify(Top()==profile && profile.Career==shared && shared.playerId==ids[0] &&
                shared.GetNick(false)=="原来的玩家" && shared._LV==32 && shared._HeadIcon=="原头像" &&
                shared._LabelData.Item1=="原名片" && shared.isShowFight && shared.Records==records &&
                shared.recordDetail==original,"second back restores the original account and record data");
            Verify(profile.isShowing && profile.contentPane.touchable && main.showFight.selectedIndex==1 &&
                main.dataType.selectedIndex==1 && main.list_FightData.y==-170 && d.txt_ReplayId.text=="88220" &&
                Actions()!=null && Caption(1)=="UID "+ids[1],"immediate return to original match at original scroll position");
            Verify(childPane.isDisposed && child.displayObject.isDisposed && !profile.contentPane.isDisposed,
                "release only the secondary pane");
            Tap(0,55,48);Tap(0,240,41);c.OnUpdate();c.OnUpdate();
            Verify(Top()!=profile && main.showFight.selectedIndex==1 && account.visits==3,
                "view history owner's data above same card without another request");
            Top().HideImmediately();c.OnUpdate();
            Verify(Top()==profile && profile.contentPane.touchable && Caption(0)=="UID "+ids[0],"keep looking at other players");
            UI.AccountInfoWindow.failNext=true;
            Tap(0,55,42);Frames(3);
            Verify(Top()==profile && profile.contentPane.touchable && profile.Career==shared,
                "failed native window creation does not lock original history");
            Tap(1,50,46);Tap(1,52,35);
            main.list_FightData.touchable=false;c.OnUpdate();main.list_FightData.touchable=true;c.OnUpdate();
            Verify(friends.searches==3 && account.visits==3,"history switch cancels pending navigation");
            Tap(1,233,83);profile.Ranks[1].data.PlayerId++;c.OnUpdate();profile.Ranks[1].data.PlayerId--;c.OnUpdate();
            Verify(UnityEngine.GUIUtility.writes==before+3,"ignore a stale UID tap");
            UnityEngine.GUIUtility.broken=true;Tap(1,211,87);c.OnUpdate();UnityEngine.GUIUtility.broken=false;
            Verify(Caption(1)=="复制失败" && profile.isShowing && Editor()==null,"clipboard failure stays on card");
            int depth=GRoot.inst.stack.Count;
            for(int i=0;i<12;++i){
                int j=1+(i%3);
                bool video=(i%2)==0;
                string name=video?"原名片":"静态图";
                shared._LabelData=(name,video);
                UI.CommonUIManager.RendererLabel(UIType.Window,(int)UIWindowType.AccountInfo,originalLabel,name,video);
                int priorRenders=originalLabel.renders;
                d.btn_Accuse.visible=d.btn_Block.visible=false;
                friends.known=new FriendData{playerId=ids[j]};
                Tap(j,43,55);Tap(j,280,54);c.OnUpdate();
                Receive(ids[j],i%3!=0);
                var shown=Top() as UI.AccountInfoWindow;
                Verify(shown!=profile && shown.Career.playerId==ids[j] && GRoot.inst.stack.Count==depth+1,
                    "one player above the same record "+i);
                shown.QuitInfoWindow();c.OnUpdate();
                Verify(originalLabel.background==name && originalLabel.renders==priorRenders+(video?1:0),
                    "restore animated backgrounds once, leave static ones intact "+i);
                Verify(Top()==profile && GRoot.inst.stack.Count==depth && shared.recordDetail==original &&
                    shared.playerId==ids[0] && main.list_FightData.y==-170 && Caption(j)=="UID "+ids[j] &&
                    slots[j].numChildren==3,"close and immediately visit next player "+i);
            }
            shared._LabelData=("原名片",true);
            UI.CommonUIManager.RendererLabel(UIType.Window,(int)UIWindowType.AccountInfo,originalLabel,"原名片",true);
            Tap(3,30,28);c.OnUpdate();Receive(ids[3],false);
            Verify(Top()!=profile,"view static player card over animated original");
            c.Config.enabled=false;c.OnConfigChanged();
            Verify(Top()==profile && originalLabel.background=="原名片" && profile.contentPane.touchable,
                "disabling with a profile open leaves the original animated card visible");
            c.Config.enabled=true;c.OnConfigChanged();Frames();
            // Move away from the selected record during the final native fetch.
            Tap(3,30,28);c.OnUpdate();main.list_FightData.touchable=false;
            Receive(ids[3]);main.list_FightData.touchable=true;c.OnUpdate();
            Verify(Top()==profile && shared.playerId==ids[0] && shared.recordDetail==original,
                "late profile response cannot replace another selection");
            UI.AccountInfoWindow.delayNext=true;
            Tap(3,85,29);c.OnUpdate();Receive(ids[3]);Frames();
            var delayed=UI.AccountInfoWindow.delayed;
            Verify(delayed!=null && !delayed.isShowing && profile.isShowing && !profile.contentPane.touchable,
                "original remains underneath throughout native blur capture");
            c.OnSceneUnloaded(default);
            Verify(profile.contentPane.touchable && shared.playerId==ids[0] && profile.Career==shared,
                "unloading restores input and the original account");
            delayed.Show();delayed.waiting.status.IsCompleted=true;
            Verify(Top()==profile && delayed.displayObject.isDisposed && delayed.waiting.status.consumed,
                "late native blur completion leaves no extra profile after unload");
            c.OnSceneLoaded(default,default);Frames();
            d.btn_Accuse.visible=d.btn_Block.visible=false;
            UnityEngine.GUIUtility.writes=before;UnityEngine.GUIUtility.value=old;
        }
        static void RecordUidCases() {
            var prior=profile.contentPane;
            var ui=new UI.UIAccountInfoWindow();
            profile.contentPane=ui;
            var main=ui.com_Main;
            var detail=main.com_Fight;
            var replay=GameLogicManager.inst.replay;
            int requests=replay.requests,clicks=0;
            main.showFight.selectedIndex=1;
            detail.txt_ReplayId.text="88220";
            profile.Ranks=new System.Collections.Generic.List<RecordRank>();
            var names=new[]{"同名","同名","玩家","一位取了特别长的昵称来测试缩放的玩家"};
            var ids=new long[]{100001,3999999,8888888,12345678901234};
            var slots=new UI.UIAccountInfo_Button_RankInfo[4];
            for(int i=0;i<slots.Length;i++){
                var slot=slots[i]=new UI.UIAccountInfo_Button_RankInfo();
                slot.SetXY(16,90+111*i);detail.AddChild(slot);
                slot.txt_PlayerNick.text=names[i];
                slot.onClick.action=()=>clicks++;
                profile.Ranks.Add(new RecordRank{data=new party.model.PlayerFightData{Name=names[i],PlayerId=ids[i]}});
            }
            detail.com_FirstLabel=slots[0];detail.com_SecondLabel=slots[1];
            detail.com_ThirdLabel=slots[2];detail.com_ForthLabel=slots[3];
            GTextField Uid(int i)=>Find(slots[i],"ReplayByCodeUid") as GTextField;
            bool Restored(int i)=>Uid(i)==null && slots[i].txt_PlayerNick.y==57 && slots[i].txt_HeroNick.y==21;
            c.OnUpdate();
            for(int i=0;i<slots.Length;i++){
                var slot=slots[i];var uid=Uid(i);
                Verify(uid!=null && uid.visible && uid.text=="UID "+ids[i],"rank UID by slot "+i);
                Verify(uid.parent.x+uid.x==204 && uid.width==130 && uid.parent.y+uid.y==73 && uid.parent.y+uid.y+uid.height<=101 &&
                    uid.autoSize==AutoSizeType.Shrink && uid.singleLine,"fit even a long UID "+i);
                Verify(slot.txt_HeroNick.y==13 && slot.txt_PlayerNick.y==40 && slot.txt_PlayerNick.text==names[i] &&
                    slot.txt_PlayerNick.textFormat.size==26 && slot.txt_PlayerNick.autoSize==AutoSizeType.Shrink,"preserve nickname "+i);
                var hit=Hit(slot,240,55);
                Verify(!uid.touchable && hit==slot,"nickname retains native row click "+i);
                DispatchClick(hit);
            }
            var first=Uid(0);
            Frames();
            Verify(clicks==4 && Uid(0)==first && slots[0].numChildren==3,"native click, no duplicate UID");
            // A late nickname refresh can change the label or the model independently.
            profile.Ranks[0].data.Name="改名后的玩家";
            Frames(30);
            Verify(Uid(0)==first && first.parent.visible && first.text=="UID "+ids[0] &&
                slots[0].txt_PlayerNick.y==40,"first UID survives a player rename after the card opens");
            slots[0].txt_PlayerNick.text="[color=#ff7799]新昵称[/color]";
            slots[1].txt_PlayerNick.text="更新后的显示名";
            Frames(30);
            Verify(Uid(0)==first && Uid(1)?.text=="UID "+ids[1] && slots[0].numChildren==3 &&
                slots[0].txt_PlayerNick.text=="[color=#ff7799]新昵称[/color]",
                "late styling or an alias does not replace or hide the bound UID");
            PlayerClickCases(main,slots,ids);
            profile.Ranks[0].data.Name=slots[0].txt_PlayerNick.text=names[0];
            slots[1].txt_PlayerNick.text=names[1];
            first=Uid(0);
            main.list_FightData.touchable=false;c.OnUpdate();
            Verify(!first.parent.visible && !Uid(3).parent.visible,"hold old IDs back during a switch");
            detail.txt_ReplayId.text="88221";
            profile.Ranks[0].data.PlayerId=1234567;
            main.list_FightData.touchable=true;c.OnUpdate();
            Verify(Uid(0)==first && first.visible && first.text=="UID 1234567","refresh even on identical names");
            detail.txt_ReplayId.text="";
            profile.Ranks[1].data.PlayerId=100000;
            slots[2].txt_PlayerNick.text="匿名";
            profile.Ranks.RemoveAt(3);c.OnUpdate();
            Verify(Actions()==null && Uid(0)==first && first.visible,"UID independent of replay code");
            Verify(Restored(1) && Restored(2) && Restored(3),"skip robot, masked name and missing row");
            Core.GameSettings.IncoverMode=true;c.OnUpdate();
            Verify(Restored(0) && first.isDisposed,"anonymous mode clears even a matching name");
            Core.GameSettings.IncoverMode=false;c.OnUpdate();
            Verify(Uid(0)!=null,"restore visible player UID");
            c.Config.showUid=false;c.OnConfigChanged();
            Verify(Restored(0) && slots[0].displayObject.onClick.capture==null,"UID setting restores labels and native events immediately");
            c.Config.showUid=true;c.OnConfigChanged();Frames();
            Verify(Uid(0)!=null && Uid(1)==null,"UID hot reload");
            main.showFight.selectedIndex=0;c.OnUpdate();
            Verify(Restored(0) && replay.requests==requests,"close restores rows without replay requests");
            profile.Ranks=null;profile.contentPane=prior;Frames();
        }
        static void PublicHistory(params string[] codes) {
            var main=((UI.UIAccountInfoWindow)profile.contentPane).com_Main;
            main.dataType.selectedIndex=1;
            profile.Career.playerId=GameLogicManager.inst.account.selfId+12345;
            profile.Career.isShowFight=true;
            var records=profile.Career.Records=new System.Collections.Generic.List<GameLogic.BattleShortRecord>();
            foreach(string code in codes)records.Add(new GameLogic.BattleShortRecord(code,1));
            var card=main.com_Fight;
            card.btn_ReplayPlay.visible=card.btn_ReplaySave.visible=card.btn_CopyReplayId.visible=false;
        }
        static void ProfileTimingCases() {
            var ui=(UI.UIAccountInfoWindow)profile.contentPane;
            var main=ui.com_Main;
            var detail=main.com_Fight;
            var entry=Launcher();
            detail.btn_ReplayPlay.visible=true;
            detail.txt_ReplayId.text="100";
            // Cover all offsets of the old six-update idle scan. No grace frames.
            for(int offset=0;offset<6;offset++){
                Frames(offset+1);
                main.showFight.selectedIndex=1;
                c.OnUpdate();
                var bar=Actions();
                Verify(bar!=null && Find(bar,"SaveReplayCode")!=null && bar.children.Count==1,
                    "own save on first eligible update "+offset);
                main.showFight.selectedIndex=0;
                c.OnUpdate();
                Verify(bar.isDisposed && Actions()==null && Launcher()==entry,"card close keeps launcher "+offset);
            }
            main.showFight.selectedIndex=1;
            main.list_FightData.touchable=false;
            c.OnUpdate();Verify(Actions()==null,"no earlier ID while selection is loading");
            main.list_FightData.touchable=true;detail.txt_ReplayId.text="";
            c.OnUpdate();Verify(Actions()==null,"wait for native replay ID");
            detail.txt_ReplayId.text="101";c.OnUpdate();
            var buttons=Actions();
            Verify(buttons!=null && buttons.parent==ui,"attach immediately when valid");
            c.OnUpdate();Verify(Actions()==buttons,"reuse unchanged controls");

            // During the game's fade, isShowing and the Window alpha stay true/1.
            Find(buttons,"SaveReplayCode").onClick.action();
            ui.touchableChildes=false;
            c.OnUpdate();Verify(Editor()==null,"ignore queued save when profile starts closing");
            entry.onClick.action();c.OnUpdate();GuiR();
            Verify(Editor()==null && !buttons.touchable && !entry.touchable,"no input during fade");
            for(int i=1;i<=18;i++){
                ui.alpha=1f-i/18f;
                // Inherited opacity must be correct even before another mod tick.
                Verify(entry.displayedAlpha==ui.alpha && buttons.displayedAlpha==ui.alpha &&
                       profile.alpha==1f && profile.isShowing,"native fade step "+i);
                c.OnUpdate();
            }
            ui.touchableChildes=true;ui.alpha=1;profile.HideImmediately();
            c.OnUpdate();
            Verify(entry.isDisposed && buttons.isDisposed && ModChildren()==0,"hidden profile releases controls");
            profile.Show();ui.touchableChildes=false;ui.alpha=0.4f;c.OnUpdate();
            Verify(Launcher().displayedAlpha==ui.alpha && Actions().displayedAlpha==ui.alpha &&
                   !Launcher().touchable && !Actions().touchable,"controls added during fade-in");
            ui.alpha=1;ui.touchableChildes=true;c.OnUpdate();
            Verify(Launcher().touchable && Actions().touchable && ModChildren()==2,"reopen once with input");
            var cover=new UI.BaseWindow{modal=true, sortingOrder=9000};
            cover.Show();c.OnUpdate();
            Verify(ModChildren()==0,"no actions behind a real modal");
            cover.HideImmediately();c.OnUpdate();
            Verify(Launcher()!=null && Actions()!=null && ModChildren()==2,"immediate return from modal");
            detail.btn_ReplayPlay.grayed=true;c.OnUpdate();
            var oldPlay=detail.btn_ReplayPlay;
            Verify(oldPlay.displayObject.onClick.capture!=null && !oldPlay.displayObject.grayed &&
                Actions().children.Count==1,"native legacy play on first update");
            PublicHistory(detail.txt_ReplayId.text);c.OnUpdate();
            Verify(Find(Actions(),"WatchReplayCode")==null && !oldPlay.isDisposed &&
                   oldPlay.visible && oldPlay.displayObject.onClick.capture!=null && !oldPlay.displayObject.grayed,
                   "switch from native legacy to public history without a second play button");
            Launcher().onClick.action();c.OnUpdate();
            var editor=Editor();
            ui.touchableChildes=false;ui.alpha=0.2f;
            Verify(editor!=null && editor.displayedAlpha==ui.alpha && !editor.touchable,"editor inherits fade");
            var outgoing=Launcher();var oldBar=Actions();
            profile.contentPane=new UI.UIAccountInfoWindow();
            c.OnUpdate();c.OnUpdate();
            Verify(editor.isDisposed && outgoing.isDisposed && oldBar.isDisposed &&
                   Launcher()!=null && ModChildren()==1,"no stale UI after native pane replacement");
        }
        static void GuestDrawCases() {
            var stage=Stage.inst;
            var ui=(UI.UIAccountInfoWindow)profile.contentPane;
            var main=ui.com_Main;
            var view=main.com_Fight;
            var list=main.list_FightData;
            var copy=view.btn_CopyReplayId;
            var play=view.btn_ReplayPlay;
            var save=view.btn_ReplaySave;
            bool Visible()=>copy.visible && save.visible && play.visible;
            void HideButtons(){copy.visible=save.visible=play.visible=false;}
            var r=GameLogicManager.inst.replay;
            int requests=r.requests,writes=UnityEngine.GUIUtility.writes,downloads=profile.downloads;
            bool cached=r.cached;
            r.cached=false;
            PublicHistory("451","452","453");
            profile.Career.Records[1].Version="3.3.0-1.0.0";
            main.showFight.selectedIndex=0;
            list.touchable=false;
            Frames();
            Verify(stage.DrawListeners==1,"one pre-draw hook while viewing a profile");
            stage.Draw();
            Verify(!Visible() && Actions()==null,"no stale controls before the first history result");
            // The network callback finishes after OnUpdate. The game changes
            // the controller first, then renders the number and hides buttons.
            main.showFight.selectedIndex=1;
            list.touchable=true;
            view.txt_ReplayId.text="451";view.alpha=0;view.txt_ReplayId.alpha=0;HideButtons();
            stage.Draw();
            var bookmark=Actions();
            Verify(Visible() && bookmark!=null && !bookmark.touchable && bookmark.displayedAlpha==0,
                   "bind controls while the card is still transparent");
            DispatchClick(save);view.alpha=.5f;stage.Draw();
            Verify(Visible() && save.displayedAlpha==.5f && !bookmark.touchable && profile.downloads==downloads,
                   "native controls fade with the card before its title");
            view.alpha=view.txt_ReplayId.alpha=1;stage.Draw();
            Verify(Visible() && bookmark!=null && bookmark.touchable && !play.grayed &&
                   play.displayObject.onClick.capture!=null && save.displayObject.onClick.capture!=null &&
                   copy.displayObject.onClick.capture!=null,"all three native actions in the first rendered frame");
            int reads=r.cacheChecks;
            for(int n=0;n<90;n++){c.OnUpdate();stage.Draw();}
            Verify(r.cacheChecks==reads && Actions()==bookmark && stage.DrawListeners==1,
                   "stable frames do not re-read files or duplicate controls");
            foreach(int delay in new[]{0,1,3,18}){
                DispatchClick(save);list.touchable=false;HideButtons();stage.Draw();
                Verify(Visible() && !bookmark.touchable && Editor()==null,"visible but blocked on selection");
                for(int n=0;n<delay;n++){
                    DispatchClick(play);DispatchClick(copy);DispatchClick(save);c.OnUpdate();stage.Draw();
                    Verify(Visible() && !bookmark.touchable && Actions()==bookmark,"no gap during pending response");
                }
                bool legacy=delay==0 || delay==3;
                view.txt_ReplayId.text=legacy?"452":"453";
                list.touchable=true;HideButtons();stage.Draw();
                Verify(Visible() && bookmark.touchable && Actions()==bookmark && play.grayed==legacy &&
                       (play.background.displayObject.filter!=null)==legacy && !play.displayObject.grayed,
                       "new selection has correct native controls before the next mod update");
                c.OnUpdate();
                Verify(profile.downloads==downloads && r.requests==requests && UnityEngine.GUIUtility.writes==writes &&
                       Editor()==null,"late refresh never executes stale actions");
            }
            copy.visible=false;stage.Draw();
            Verify(Visible(),"recover a separately hidden native copy icon");
            DispatchClick(copy);stage.Draw();
            Verify(UnityEngine.GUIUtility.writes==writes,"rendering cannot dispatch a click");
            main.showFight.selectedIndex=0;stage.Draw();c.OnUpdate();
            Verify(!Visible() && bookmark.isDisposed && Actions()==null && UnityEngine.GUIUtility.writes==writes,
                   "close before drawing clears a queued click");
            profile.HideImmediately();Frames();
            Verify(stage.DrawListeners==0,"pre-draw listener removed in lobby");
            profile.Show();Frames();
            Verify(stage.DrawListeners==1,"pre-draw listener restored once");
            profile.Career.isShowFight=false;
            main.showFight.selectedIndex=1;HideButtons();stage.Draw();
            Verify(!Visible() && play.displayObject.onClick.capture==null,"do not reveal controls for private history");
            main.showFight.selectedIndex=0;profile.Career.isShowFight=true;Frames();
            r.cached=cached;
        }
        static void HistorySwitchCases() {
            var ui=(UI.UIAccountInfoWindow)profile.contentPane;
            var main=ui.com_Main;
            var detail=main.com_Fight;
            var id=detail.txt_ReplayId;
            var r=GameLogicManager.inst.replay;
            int before=r.requests, writes=UnityEngine.GUIUtility.writes;
            var previous=TestFiles.Contents;
            main.showFight.selectedIndex=1;detail.btn_ReplayPlay.visible=true;
            id.text="431";c.OnUpdate();
            var row=Actions();var save=Find(row,"SaveReplayCode");
            var face=Find(save,"BookmarkFace");
            var icon=(GGraph)Find(save,"BookmarkSymbol");
            var bg=(GGraph)face.children[0];
            var edge=(GGraph)save.children[0];
            bool AddMark()=>icon.polygon.Count==12 && bg.color.g>bg.color.b && bg.color.b>bg.color.r;
            bool CheckMark()=>icon.polygon.Count==6 && bg.color.r>bg.color.g && bg.color.g>bg.color.b;
            Verify(save.tooltips=="收藏对局码" && AddMark() && bg.color.a==1 && icon.color.g<bg.color.g &&
                   edge.color.g<bg.color.g && bg.width==24 && edge.y+edge.height-face.y==40,
                   "narrow mint ribbon with contrasting plus and folded lower edge");
            Verify(save.width==44 && save.height==52 && face.numChildren==2 && bg.polygon!=null &&
                   edge.polygon==bg.polygon && edge.x==face.x && edge.y-face.y==5 &&
                   bg.polygon[9].y<bg.polygon[8].y && bg.polygon[9].y<bg.polygon[10].y,
                   "two V-shaped layers without a square backplate, original tap area");
            float right=row.x-detail.x+face.x+face.width;
            Verify(right<=32 && edge.x+edge.width==face.x+face.width && icon.x+icon.width<=face.width &&
                   Hit(row,43,26)==save,"leave space before the first digit, keep the outer margin tappable");
            Frames(60);
            Verify(icon.polygonDraws==1 && bg.polygonDraws==1 && edge.polygonDraws==1,"no per-frame redraw of the bookmark");
            float up=face.y,mint=bg.color.r;
            save.onRollOver.action();Verify(bg.color.r>mint,"hover highlight");
            var press=new EventContext();
            save.onTouchBegin.listener(press);
            Verify(press.captured && face.y==edge.y && Hit(row,4,4)==save,"press moves artwork but not touch target");
            save.onRollOut.action();save.onTouchEnd.action();c.OnUpdate();
            Verify(face.y==up && bg.color.r==mint && Editor()==null,"dragging off releases without saving");
            save.onTouchBegin.listener(press);id.text="432";c.OnUpdate();
            save.onTouchEnd.action();DispatchClick(save);c.OnUpdate();
            Verify(Editor()==null && face.y==up,"press and release on different records cannot edit");
            id.text="431";c.OnUpdate();
            float x=row.x,y=row.y;
            // Local replay switches are synchronous. Online history leaves
            // the previous card on screen until its request completes.
            foreach(int wait in new[]{0,1,2,6,48}){
                save.onClick.action();
                main.list_FightData.touchable=false;
                for(int i=0;i<wait;i++){
                    if(i==1)id.text="";
                    c.OnUpdate();
                    Verify(Actions()==row && !row.isDisposed && Find(row,"SaveReplayCode")==save &&
                           row.displayedAlpha==1f && row.x==x && row.y==y && !row.touchable,
                           "pending record keeps the original button without input");
                    save.onClick.action();
                }
                id.text="00"+(wait+500);main.list_FightData.touchable=true;c.OnUpdate();
                Verify(Editor()==null && Actions()==row && row.touchable && Find(row,"SaveReplayCode")==save,
                       "restore input immediately and discard stale save "+wait);
            }
            Verify(TestFiles.Contents==previous,"queued clicks never save a stale selection");
            var tips=UI.UIManager.inst.systemTips=new UI.SystemTipsWindow{sortingOrder=12000};
            var priorInput=GTextInput.last;
            int nativeDownloads=profile.downloads,web=UnityEngine.Networking.UnityWebRequest.sent.Count;
            TestFiles.Contents="v1\ntruncated";
            DispatchClick(save);c.OnUpdate();
            Verify(TestFiles.Contents=="v1\ntruncated" && Editor()==null && AddMark() &&
                   tips.lastTip.Contains("读取失败"),"no overwrite or false success with a damaged list");
            TestFiles.Contents=previous;
            TestFiles.Fail=true;DispatchClick(save);c.OnUpdate();TestFiles.Fail=false;
            Verify(TestFiles.Contents==previous && Editor()==null && AddMark() && tips.lastTip.Contains("收藏失败"),
                   "write failure leaves green bookmark and shows a brief warning");
            DispatchClick(save);c.OnUpdate();
            var added=Bookmarks.Open();
            Verify(added.Count==1 && added.Code(0)=="00548" && added.Note(0)=="回放1" &&
                   Editor()==null && GTextInput.last==priorInput && !LocalReplays.Archived("00548"),
                   "one tap adds the exact current code with an automatic name, no input or file");
            Verify(tips.lastTip=="对局码已收藏到回放面板的列表中" && tips.secondsShown==1.5f &&
                   tips.messageVisible && !tips.modal,"localized native bookmark success notice");
            Verify(save.tooltips=="取消收藏" && CheckMark() && edge.color.g<bg.color.g && icon.color.g<bg.color.g &&
                   row.x-detail.x+face.x+face.width==right,"gold ribbon keeps the same narrow footprint");
            id.text="548";c.OnUpdate();
            Verify(Actions()==row && AddMark(),"bookmark status respects leading zeroes");
            id.text="00548";c.OnUpdate();
            Verify(CheckMark() && save.tooltips=="取消收藏","status follows selection in both directions");
            TestFiles.Fail=true;DispatchClick(save);c.OnUpdate();TestFiles.Fail=false;
            Verify(Bookmarks.Open().Find("00548")==0 && CheckMark() && tips.lastTip.Contains("取消收藏失败"),
                   "failed removal keeps the original bookmark");
            var paths=LocalReplays.SummaryPaths("00548");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(paths[0]));
            System.IO.File.WriteAllBytes(paths[0],new byte[]{7});
            LocalReplays.WriteNew("00548",new byte[]{6});
            DispatchClick(save);c.OnUpdate();
            Verify(AddMark() && save.tooltips=="收藏对局码" && Bookmarks.Open().Count==0 &&
                   tips.lastTip=="已取消收藏" && tips.secondsShown==1.5f && Editor()==null &&
                   GTextInput.last==priorInput && r.requests==before && profile.downloads==nativeDownloads &&
                   UnityEngine.Networking.UnityWebRequest.sent.Count==web,"one more tap removes just the entry with a brief notice");
            Verify(System.IO.File.ReadAllBytes(paths[0])[0]==7 && System.IO.File.ReadAllBytes(paths[1])[0]==6,
                   "unbookmark keeps both native replay and backup");
            System.IO.File.Delete(paths[0]);System.IO.File.Delete(paths[1]);
            System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(paths[0]));
            tips.HideImmediately();UI.UIManager.inst.systemTips=null;
            TestFiles.Contents=previous;

            main.list_FightData.touchable=false;c.OnUpdate();
            main.list_FightData.touchable=true;c.OnUpdate();
            Verify(Actions()==row && row.touchable,"unchanged visible record recovers after failed request");
            main.list_FightData.touchable=false;c.OnUpdate();
            main.showFight.selectedIndex=0;c.OnUpdate();
            Verify(Actions()==null && row.isDisposed,"closing a busy card immediately removes the row");
            main.showFight.selectedIndex=1;c.OnUpdate();
            Verify(Actions()==null,"never construct a row from a locked list");
            main.list_FightData.touchable=true;PublicHistory(id.text);c.OnUpdate();
            var friend=Actions();
            int downloads=profile.downloads;
            foreach(var action in new[]{detail.btn_CopyReplayId,friend.children[0],detail.btn_ReplayPlay,detail.btn_ReplaySave}){
                DispatchClick(action);main.list_FightData.touchable=false;c.OnUpdate();
                Verify(Actions()==friend && !friend.touchable && Editor()==null &&
                       UnityEngine.GUIUtility.writes==writes && r.requests==before && profile.downloads==downloads,"cancel pending "+action);
                main.list_FightData.touchable=true;c.OnUpdate();
                Verify(Actions()==friend && friend.touchable && Editor()==null,"resume without stale "+action);
            }
            main.list_FightData.touchable=false;c.OnUpdate();
            profile.contentPane=new UI.UIAccountInfoWindow();c.OnUpdate();
            Verify(Actions()==null && friend.isDisposed && Launcher()!=null,"never keep the row across profiles");
            Verify(!detail.btn_ReplayPlay.visible && !detail.btn_ReplaySave.visible && !detail.btn_CopyReplayId.visible &&
                   detail.btn_ReplayPlay.displayObject.onClick.capture==null &&
                   detail.btn_CopyReplayId.displayObject.onClick.capture==null &&
                   detail.btn_ReplaySave.displayObject.onClick.capture==null,"detach guest controls on content replacement");
        }
        static void RecordCases() {
            var g=GameLogicManager.inst;
            var r=g.replay;
            var ui=(UI.UIAccountInfoWindow)profile.contentPane;
            var main=ui.com_Main;
            var detail=main.com_Fight;
            var id=detail.txt_ReplayId;
            string idA="9007199254740993",idB="0012345678901234";
            id.text=idA;
            Frames(); Verify(Actions()==null,"closed fight card hides actions");
            main.showFight.selectedIndex=1;
            detail.visible=false;Frames();Verify(Actions()==null,"no hidden card");
            detail.visible=true;id.visible=false;Frames();Verify(Actions()==null,"no hidden code");
            id.visible=true;id.text="";Frames();Verify(Actions()==null,"no empty code");
            id.text="1#2";Frames();Verify(Actions()==null,"no malformed code");
            id.text=idA;detail.btn_ReplayPlay.visible=true;Frames();
            Verify(Actions()!=null && Actions().children.Count==1 && Actions().children[0].name=="SaveReplayCode","only local save on native panel");
            var ribbon=Actions();var target=ribbon.children[0];
            Verify(ribbon.y>=detail.y && ribbon.y+ribbon.height<=detail.y+id.height &&
                   ribbon.x>=detail.x && ribbon.x+ribbon.width<=detail.x+53 &&
                   ribbon.width>=44 && ribbon.height>=44 && target.children.Count==2 &&
                   !target.children[0].touchable && !Find(target,"BookmarkFace").touchable &&
                   id.text==idA && id.x==0 && id.width==312 && detail.btn_ReplayPlay.visible,
                   "compact tappable ribbon in the header keeps the original number and play button");
            detail.SetScale(.75f,.75f);c.OnUpdate();
            Verify(ribbon.scaleX==.75f && ribbon.scaleY==.75f &&
                   Hit(ui,detail.x+5*.75f,detail.y+10*.75f)==target &&
                   Hit(ui,detail.x+45*.75f,detail.y+54*.75f)==target &&
                   Hit(ui,detail.x+47*.75f,detail.y+33*.75f)!=target,"scaled header, left and right tap margins");
            detail.SetScale(1,1);c.OnUpdate();
            var tips=NativeCopyCases(detail);
            main.dataType.selectedIndex=2;c.OnUpdate();
            int bookmarkRequests=r.requests, priorDownloads=profile.downloads;
            DispatchClick(Hit(ui,detail.x+28,detail.y+33));Frames();
            Verify(Editor()==null && Bookmarks.Open().Code(0)==idA && r.requests==bookmarkRequests,
                   "one tap in the native replay tab adds the code without a panel");
            DispatchClick(Hit(ui,detail.x+28,detail.y+33));Frames();
            Verify(Editor()==null && Bookmarks.Open().Count==0 && r.requests==bookmarkRequests &&
                   profile.downloads==priorDownloads,"one tap in the native replay tab removes without downloading");
            string emptyList=TestFiles.Contents;
            var copy=detail.btn_CopyReplayId;var watch=detail.btn_ReplayPlay;var download=detail.btn_ReplaySave;
            UI.UIManager.inst.systemTips=tips;
            int stale=0;
            copy.onClick.Set(()=>stale++);watch.onClick.Set(()=>stale++);download.onClick.Set(()=>stale++);
            PublicHistory(idB,idA);r.cached=false;Frames();
            var bar=Actions();
            Verify(bar!=null && bar.children.Count==1 && bar.parent==profile.contentPane &&
                   Find(bar,"BookmarkFace")!=null && Find(ui,"CopyReplayCode")==null && Find(ui,"WatchReplayCode")==null,
                   "same bookmark on public history with no custom action row");
            Verify(copy.visible && watch.visible && download.visible && download.type.selectedIndex==0 &&
                   Hit(ui,detail.x+348,detail.y+33)==copy &&
                   Hit(ui,detail.x+80,detail.y+608)==download && Hit(ui,detail.x+260,detail.y+608)==watch,
                   "native copy, save and play receive taps at their original positions");
            int baseline=r.requests;
            int saves=profile.downloads;
            DispatchClick(download);id.text=idB;Frames();
            Verify(profile.downloads==saves,"no stale native download after switching records");
            id.text=idA;Frames();
            DispatchClick(download);DispatchClick(download);c.OnUpdate();
            Verify(profile.saving==profile.Career.Records[1] && profile.downloads==saves+1 &&
                   !main.list_FightData.touchable && detail.btn_ReplaySaving.visible &&
                   TestFiles.Contents==emptyList && Editor()==null,"one native save by exact ID, without a bookmark");
            DispatchClick(watch);c.OnUpdate();DispatchClick(download);c.OnUpdate();
            Verify(profile.downloads==saves+1 && r.requests==baseline && Editor()==null,"native save locks actions");
            profile.CompleteSave(false);c.OnUpdate();
            Verify(download.type.selectedIndex==0 && bar.touchable,"failed save can retry");
            DispatchClick(download);c.OnUpdate();profile.CompleteSave(true);Stage.inst.Draw();
            Verify(download.visible && download.type.selectedIndex==3 && watch.visible && copy.visible,
                   "native save completion refreshes all three controls in the same draw");
            c.OnUpdate();
            Verify(download.visible && download.type.selectedIndex==3 && watch.visible && copy.visible &&
                   profile.downloads==saves+2 && TestFiles.Contents==emptyList,"native refresh restores controls as saved");
            DispatchClick(download);c.OnUpdate();Verify(profile.downloads==saves+2 && stale==0,"never delete or re-download");
            r.cached=false;
            var oldRecord=profile.Career.Records[0];oldRecord.Version="3.3.0-1.0.0";
            id.text=idB;Frames();
            Verify(watch.grayed && !watch.displayObject.grayed && download.grayed && watch.background.displayObject.filter!=null,
                   "legacy friend uses purple native play and original save restriction");
            DispatchClick(download);c.OnUpdate();
            Verify(profile.downloads==saves+2 && stale==0,"native save skips old versions");
            oldRecord.Version="3.3.0-2.0.0";id.text=idA;Frames();
            Verify(!watch.grayed && !download.grayed && watch.background.displayObject.filter==null,
                   "current record restores native colors");
            Verify(bar.children[0].name=="SaveReplayCode","profile bookmark");
            bar.children[0].onClick.action();id.text=idB;Frames();
            Verify(Editor()==null && TestFiles.Contents==emptyList,"never save stale card");
            id.text=idA;Frames();bar=Actions();
            bar.children[0].onClick.action();Frames();
            Verify(Editor()==null && Bookmarks.Open().Code(0)==idA && tips.lastTip=="对局码已收藏到回放面板的列表中" &&
                   profile.downloads==saves+2 && r.requests==baseline,"public history uses one-tap local bookmark");
            GuiR();Click("SavedEdit0");
            Verify(GTextInput.last.focused && GTextInput.last.maxLength==40 && GTextInput.last.text=="回放1",
                   "edit the automatic name from the list only");
            GTextInput.last.text="  侦探翻盘  ";Click("CodeOnly");Frames();
            Verify(Named("SavedWatch0")!=null && Named("SavedWatch1")==null && r.requests==baseline,"save sends no replay request");
            Verify(((GTextField)Named("SavedWatch0").children[1]).text=="侦探翻盘" && ((GTextField)Named("SavedWatch0").children[2]).text==idA,"note and exact id in list");
            ClickCancel();Frames();
            DispatchClick(copy);Frames();
            Verify(UnityEngine.GUIUtility.writes==1 && UnityEngine.GUIUtility.value==idA && r.requests==baseline && Editor()==null,"copy exact; no load");
            Verify(tips.lastTip=="对局码已复制" && stale==0,"game's localized copy tip");
            DispatchClick(copy);id.text=idB;Frames();Verify(UnityEngine.GUIUtility.writes==1,"cancel stale copy");
            DispatchClick(copy);Frames();
            Verify(UnityEngine.GUIUtility.value==idB && UnityEngine.GUIUtility.writes==2,"new visible code including leading zeros");
            var waiting=Actions();
            DispatchClick(watch);main.list_FightData.touchable=false;Frames();
            Verify(Actions()==waiting && !waiting.touchable && r.requests==baseline,"no stale watch during selection");
            main.list_FightData.touchable=true;Frames();
            Verify(Actions()==waiting && waiting.touchable && r.requests==baseline,"no delayed watch after selection");
            DispatchClick(watch);id.text=idA;Frames();Verify(r.requests==baseline,"no stale watch after ID switch");
            var overlay=new UI.BaseWindow{modal=true,sortingOrder=8000};
            DispatchClick(copy);overlay.Show();Frames();Verify(UnityEngine.GUIUtility.writes==2,"ignore a covered click");
            overlay.HideImmediately();Frames();
            UnityEngine.GUIUtility.broken=true;DispatchClick(copy);Frames();
            Verify(Editor()!=null && GTextInput.last.text==idA && r.requests==baseline,"manual fallback when clipboard fails");
            UnityEngine.GUIUtility.broken=false;ClickCancel();Frames();
            g.room.IsInRoom=true;DispatchClick(watch);Frames();
            Verify(r.requests==baseline && Editor()!=null,"watch retains room guard");g.room.IsInRoom=false;ClickCancel();Frames();
            var match=g.match.matchData;
            match.TeamId=17;match.TeamPlayers.Add(new GameLogic.RoomPlayer());
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.Waiting;
            match.Dispose();
            int before=r.shows;
            r.cached=false;
            DispatchClick(watch);DispatchClick(watch);c.OnUpdate();
            Verify(r.requests==baseline+1 && r.last==idA && !r.save && !GTextInput.last.editable && UnityEngine.GUIUtility.writes==2,"direct watch once, no copy or second confirmation");
            Verify(Form().children.Exists(item=>item is GTextField label && label.text=="正在向游戏请求回放…"),
                "direct watch shows request status after leaving a team");
            r.fetch.status.IsCompleted=true;c.OnUpdate();Verify(r.shows==before && GTextInput.last.editable,"reject mismatch on direct path");
            ClickCancel();Frames();
            ReplayLoader.finish.ReplayId=idA;
            ReplayLoader.finish.Version="3.3.0-1.0.0";
            DispatchClick(watch);Frames();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==before && Named("TryLegacy")!=null,"old direct path asks");Click("CancelLegacy");ClickCancel();Frames();
            ReplayLoader.finish.Version="3.3.0-2.0.0";
            r.cached=false;DispatchClick(watch);Frames();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==before+1 && !r.save && r.last==idA,"native direct handoff for selected code");
            Verify(match.MatchStatus==party.model.MatchTeamInfo.Types.State.Waiting,
                "replay entry leaves native status untouched");
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.None;
            r.opening.status.value=r.opening.status.IsCompleted=true;c.OnUpdate();Frames();
            Verify(!profile.isShowing && Actions()==null,"actions removed with profile");
            profile.Show();Frames();Verify(Actions()!=null,"reopen profile");
            // Keep using the same controller and account. A replay can leave
            // a terminal state behind without the user ever entering a queue.
            var session=r.Session;
            int exitCount=r.exits;
            foreach(var state in new[]{ReplayState.None,ReplayState.Finished,ReplayState.Error,ReplayState.None}){
                session.CurrentPackage=null;session.CurrentPlayer=null;
                session.State=state;session.IsReplay=state!=ReplayState.None;
                int priorRequests=r.requests,priorShows=r.shows;
                DispatchClick(watch);c.OnUpdate();
                Verify(r.requests==priorRequests+1 && !GTextInput.last.editable && r.last==idA &&
                    Form().children.Exists(item=>item is GTextField label && label.text=="正在向游戏请求回放…"),
                    "one click after replay-only return "+state);
                r.fetch.status.IsCompleted=true;c.OnUpdate();
                Verify(r.shows==priorShows+1 && r.exits==exitCount,"no extra confirmation or forced exit "+state);
                r.opening.status.value=r.opening.status.IsCompleted=true;c.OnUpdate();Frames();
                Verify(!profile.isShowing && Editor()==null,"successful handoff from profile "+state);
                profile.Show();Frames();
            }
            session.State=ReplayState.None;session.IsReplay=false;session.CurrentPackage=null;
            int own=0;
            DispatchClick(copy);
            main.dataType.selectedIndex=2;
            download.type.selectedIndex=2;
            download.onClick.Set(()=>own++);
            c.OnUpdate();
            Verify(copy.visible && watch.visible && download.visible && download.type.selectedIndex==2 &&
                   copy.displayObject.onClick.capture==null && watch.displayObject.onClick.capture==null &&
                   download.displayObject.onClick.capture==null && UnityEngine.GUIUtility.writes==2,
                   "a switch to the local replay tab keeps native Delete and cancels the previous click");
            DispatchClick(download);Verify(own==1,"only the game's local handler runs after rebinding");
            download.onClick.Set(()=>stale++);
            PublicHistory(idA);c.OnUpdate();
            Verify(watch.visible && download.visible && download.type.selectedIndex!=2,"reopening public history cannot expose Delete");
            main.showFight.selectedIndex=0;Frames();Verify(Actions()==null,"hide on card close");
            Verify(Top()==tips && tips.touchable && tips.isShowing,"watch and save leave native notifications intact");
            Verify(stale==0 && !copy.visible && !watch.visible && !download.visible,"no inherited action on a guest profile");
            DispatchClick(copy);DispatchClick(watch);DispatchClick(download);
            Verify(stale==3,"restore inherited native handlers on close");
            UI.UIManager.inst.systemTips=null;
            tips.HideImmediately();
            ReplayLoader.finish=new Finish();
        }
        static void ArchiveAndLegacyCases() {
            var game=GameLogicManager.inst;
            var r=game.replay;
            string previous=TestFiles.Contents;
            TestFiles.Contents=null;
            int before=r.requests, shown=r.shows;
            r.cached=false;
            ReplayLoader.finish=new Finish {ReplayId="123",Version="3.3.0-1.0.0"};
            GuiR();Click("BrowseLocal");
            Verify(Named("BackLocal")!=null && Named("SavedWatch0")==null,"empty local list");
            Click("BackLocal");
            GTextInput.last.text="123";Click("SaveInput");
            GTextInput.last.text="旧资源";Click("CodeOnly");
            Verify(r.requests==before && Bookmarks.Open().Find("123")==0,"code only does not download");
            Click("SavedEdit0");Click("CommitNote");
            Verify(r.requests==before+1 && r.save && r.last=="123","explicit native save flag");
            r.fetch.status.value=(null,ReplayLogic.ReplayLoadStatus.DownloadFailed);
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(Bookmarks.Open().Note(0)=="旧资源" && r.shows==shown && Named("SavedEdit0")!=null,"keep note on download failure");
            Click("SavedEdit0");Click("CommitNote");
            r.fetch.status.value=(null,ReplayLogic.ReplayLoadStatus.SaveLimitReached);
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(!LocalReplays.Archived("123"),"honor native save limit");
            Click("SavedEdit0");Click("CommitNote");
            ReplayLoader.finish.ReplayId="124";r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(!LocalReplays.Archived("123"),"wrong ID never archived");
            ReplayLoader.finish.ReplayId="123";
            Click("SavedEdit0");Click("CommitNote");
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.requests==before+4 && r.shows==shown && LocalReplays.Archived("123"),"save independent backup without entering playback");
            Click("SavedEdit0");Click("CommitNote");
            Verify(r.requests==before+4,"no duplicate local download");
            Verify(!LocalReplays.WriteNew("123",new byte[]{2}) && LocalReplays.Read("123")[0]==1,"no overwrite");
            bool bad=false;
            try{LocalReplays.Read("../1");}catch(ArgumentException){bad=true;}
            Verify(bad,"archive validates code");
            ReplayLoader.broken=true;
            Click("SavedWatch0");
            Verify(Named("TryLegacy")==null && r.shows==shown && GTextInput.last.editable,"incompatible stream blocked before trial");
            ReplayLoader.broken=false;
            ReplayLoader.missing=true;
            Click("SavedWatch0");
            Verify(Named("TryLegacy")==null && r.shows==shown,"old replay requires snapshot");
            ReplayLoader.missing=false;
            Click("SavedWatch0");
            Verify(Named("TryLegacy")!=null && r.shows==shown,"cross version always asks before playback");
            Click("CancelLegacy");
            Verify(GTextInput.last.text=="123" && r.shows==shown,"back from confirmation, no trial");
            ReplayLoader.finish.Version="3.2.1-1.0.0";
            Enter();game.room.IsInRoom=true;Click("TryLegacy");game.room.IsInRoom=false;
            Verify(r.shows==shown && GTextInput.last.editable,"room guard checked again");
            Click("BrowseLocal");Click("SavedWatch0");
            var overlay=new UI.BaseWindow{modal=true,sortingOrder=17000};overlay.Show();Click("TryLegacy");
            Verify(r.shows==shown,"modal covers confirmation");overlay.HideImmediately();
            Click("TryLegacy");Frames();
            Verify(r.shows==shown+1 && ReferenceEquals(ReplayLoader.original,r.lastShown) && r.lastShown[0]==1 && r.requests==before+4,"original bytes passed once without redownload");
            r.opening.status.value=r.opening.status.IsCompleted=true;c.OnUpdate();Frames();
            profile.Show();Frames();GuiR();
            string root=System.IO.Path.Combine(UnityEngine.Application.persistentDataPath,"Temp","Replay");
            foreach(string name in new[]{"128","127","126","125","123","invalid"}){
                var dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(root,name)).FullName;
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir,name),new byte[]{8,9});
            }
            Verify(LocalReplays.ListCodes().Count==5,"deduplicate native and archived ID and ignore nonnumeric");
            Click("BrowseLocal");Click("NextLocal");Verify(Named("SavedWatch1")==null,"local paging");
            Click("PrevLocal");ReplayLoader.finish.ReplayId="128";
            Click("SavedWatch0");Verify(Named("TryLegacy")!=null && ReplayLoader.original[0]==8,"read native cache directly");
            Click("CancelLegacy");Verify(Named("BackLocal")!=null,"return to local originals");
            Click("SavedEdit0");Click("CommitNote");
            Verify(LocalReplays.Archived("128") && LocalReplays.Read("128")[1]==9 && r.requests==before+4,"back up original native file offline");
            Verify(System.IO.File.ReadAllBytes(System.IO.Path.Combine(root,"128","128"))[0]==8,"native source untouched");
            Click("SavedEdit0");Click("DeleteNote");Click("DeleteNote");
            Verify(LocalReplays.Archived("128") && Bookmarks.Open().Find("128")==-1,"removing note preserves file");
            int exits=r.exits;
            Enter("128");Click("TryLegacy");r.opening.status.fault=r.opening.status.IsCompleted=true;c.OnUpdate();
            Verify(r.exits==exits+1 && Editor()!=null,"restore panel on native opening exception");
            Enter("128");Click("TryLegacy");r.Session.CurrentPackage=new ReplayLoader.PackageData();
            r.opening.status.fault=r.opening.status.IsCompleted=true;c.OnUpdate();
            Verify(r.exits==exits+1 && Editor()!=null,"do not clear another session");
            ClickCancel();Frames();
            ReplayLoader.finish=new Finish();TestFiles.Contents=previous;
        }
        static void VerifyHeaderClose(bool touch) {
            var form=Form();
            var close=Named("Close");
            Verify(close!=null && close.parent==form && close.x+close.width==form.width-32 &&
                close.y>=0 && close.y+close.height<=78 && close.onClick.action!=null &&
                close.touchable && close.displayedAlpha>0,"active close button in top right");
            Verify(close.children.Exists(o=>o is GTextField caption && caption.text==(touch ? "关闭" : "Esc  关闭")),
                "desktop shows the Escape hint, touch has a plain caption");
            Verify(form.children.FindAll(o=>o.children.Exists(k=>k is GTextField t &&
                (t.text=="关闭" || t.text=="Esc  关闭"))).Count==1 && Named("TouchClose")==null,
                "one close button per form");
        }
        static void VerifyMainButtons(bool touch) {
            VerifyHeaderClose(touch);
            var save=Named("SaveInput");
            var open=Named("OpenReplay");
            var browse=Named("BrowseLocal");
            Verify(browse.x+browse.width<Named("Close").x,"local browser and close do not overlap");
            Verify(save.x==32 && save.width==open.width && save.y==open.y && save.height==open.height &&
                open.x==save.x+save.width+12 && open.x+open.width==Form().width-32,
                "save and open are the two equal-width actions across the entire row");
        }
        static void EntryCases() {
            var r=GameLogicManager.inst.replay;
            int before=r.requests, shows=r.shows;
            string prior=TestFiles.Contents;
            TestFiles.Contents=null;
            GuiR();
            VerifyMainButtons(false);
            Verify(GTextInput.last.focused && Named("EntryPrompt").visible && !Named("EntryPrompt").touchable,
                "empty field keeps prompt on desktop focus");
            Verify(UnityEngine.TextEditor.reads==0,"opening forms never reads clipboard");
            var block=new UI.BaseWindow{modal=true,sortingOrder=19000};
            block.Show();Click("PasteCode");block.HideImmediately();Frames();
            Verify(UnityEngine.TextEditor.reads==0,"no clipboard access under modal");
            const string number="0012345678901234";
            UnityEngine.TextEditor.sample=" \t"+number+"\n";
            Click("PasteCode");
            Verify(GTextInput.last.text==number && !Named("EntryPrompt").visible && UnityEngine.TextEditor.reads==1,
                "paste exactly once and preserve leading zeros");
            foreach(string sample in new[]{"","abc","45\n67","1.2e3",new string('9',33)}) {
                UnityEngine.TextEditor.sample=sample;Click("PasteCode");
                Verify(GTextInput.last.text==number,"invalid paste does not replace input");
            }
            UnityEngine.TextEditor.blocked=true;Click("PasteCode");UnityEngine.TextEditor.blocked=false;
            Verify(GTextInput.last.text==number && r.requests==before && r.shows==shows,"paste failure and no auto-play");
            Click("SaveInput");
            VerifyHeaderClose(false);
            var box=GTextInput.last;
            var tip=(GTextField)Named("EntryPrompt");
            Verify(box.focused && tip.visible && tip.text.Contains("输入备注") && tip.text.Contains("回放1") && !tip.touchable,
                "note remains empty with preview on focus");
            box.text="测试";box.onChanged.action();Verify(!tip.visible,"note hides placeholder on edit");
            box.text="";box.onChanged.action();Verify(tip.visible,"clearing restores prompt");
            box.inputTextField.textField.text="bei";Frames();
            Verify(!tip.visible,"no overlapping IME composition");
            box.inputTextField.textField.text="";Frames();Verify(tip.visible,"prompt after IME cancel");
            Click("CodeOnly");
            Verify(Bookmarks.Open().Note(0)=="回放1","first empty note saved");
            GTextInput.last.text="786511";Click("SaveInput");
            Verify(((GTextField)Named("EntryPrompt")).text.Contains("回放2"),"preview next available name");
            GTextInput.last.text="   ";Click("CodeOnly");
            Verify(Bookmarks.Open().Note(0)=="回放2","second blank note saved");
            VerifyMainButtons(false);
            Click("BrowseLocal");VerifyHeaderClose(false);
            Click("Close");Frames();Verify(Editor()==null && profile.isShowing,"desktop click closes local browser and keeps profile");
            GuiR();VerifyMainButtons(false);
            Verify(Stage.inst.onKeyDown.Fire(KeyCode.Escape),"Escape still works with clickable header");
            c.OnUpdate();Verify(Editor()==null && profile.isShowing,"Escape only closes the editor");
            TestFiles.Contents=null;
            UnityEngine.Application.isMobilePlatform=true;
            Launcher().onClick.action();c.OnUpdate();
            VerifyMainButtons(true);
            Verify(!GTextInput.last.focused && Named("EntryPrompt").visible,
                "touch launcher opens without requesting keyboard");
            Click("BrowseLocal");VerifyHeaderClose(true);
            Click("BackLocal");VerifyMainButtons(true);
            UnityEngine.TextEditor.sample="786512";Click("PasteCode");
            Verify(!GTextInput.last.focused && GTextInput.last.text=="786512","touch paste without keyboard");
            Click("SaveInput");
            VerifyHeaderClose(true);
            Verify(!GTextInput.last.focused && Named("EntryPrompt").visible,"touch note prompt");
            GTextInput.last.text="终局逆转";Click("CodeOnly");
            VerifyMainButtons(true);
            Verify(Bookmarks.Open().Note(0)=="终局逆转" && r.requests==before && r.shows==shows,"touch custom note and no auto-load");
            Click("Close");Frames();Verify(Editor()==null && profile.isShowing,"touch close leaves profile open");
            UnityEngine.Application.isMobilePlatform=false;
            Stage.touchScreen=true;
            Launcher().onClick.action();c.OnUpdate();VerifyMainButtons(true);
            Click("Close");Stage.touchScreen=false;Frames();
            Launcher().onClick.action();c.OnUpdate();VerifyMainButtons(false);
            Click("Close");Frames();Verify(Editor()==null && profile.isShowing,"desktop close leaves profile open");
            TestFiles.Contents=prior;
        }
        static void BackdropCases() {
            var r=GameLogicManager.inst.replay;
            int requests=r.requests, shows=r.shows;
            string prior=TestFiles.Contents;
            foreach(bool mobile in new[]{false,true}){
                profile.HideImmediately();Frames();
                Application.isMobilePlatform=mobile;
                profile.Show();Frames();
                var entry=Launcher();
                var title=(GTextField)entry.children[1];
                Verify(entry.width==(mobile?244:218) && entry.height==(mobile?60:48) &&
                    entry.y==(mobile?26:14) && title.textFormat.size==(mobile?22:20),"launcher geometry and type size");
                Verify(entry.x+entry.width/2==profile.width/2 && entry.opaque && entry.touchable,"centered hit area");
                float x=entry.x+entry.width-4, y=entry.y+entry.height-4;
                var hit=Hit(profile.contentPane,x,y);
                Verify(hit==entry,"right bottom of the launcher responds");
                DispatchClick(hit);c.OnUpdate();
                var editor=Editor();
                Verify(editor!=null,"clicking entry opens and keeps editor");
                var form=Form();
                var blank=Hit(editor,form.x+20,form.y+20);
                Verify(blank==form,"inner margin is protected by the form");
                DispatchClick(blank);Frames();Verify(Editor()==editor,"inside blank click does not dismiss");
                var field=Hit(editor,form.x+80,form.y+105);
                Verify(field==GTextInput.last,"input above backdrop");
                DispatchClick(field);Frames();Verify(Editor()==editor,"input does not dismiss");
                var cover=new UI.BaseWindow{modal=true,sortingOrder=10000};
                cover.Show();DispatchClick(Hit(editor,5,5));Frames();
                Verify(Editor()==editor && Top()==cover,"a covering modal owns input");
                cover.HideImmediately();
                ClickOutside(x,y);Frames();
                Verify(profile.isShowing && Editor()==null && Launcher()==entry,"tap over launcher never reopens or closes profile");
                profile.SetSize(502,410);Frames();
                Verify(Launcher()==entry && entry.x+entry.width/2==251 && entry.y==(mobile?26:14),"launcher survives resize");
                entry.onClick.action();c.OnUpdate();Click("BrowseLocal");
                form=Form();
                Verify(form.scaleX<1 && Hit(Editor(),form.x+4,form.y+4)==form,"scaled local form protects inside margin");
                ClickOutside(497,405);
                profile.SetSize(1920,1080);Frames();
                entry.onClick.action();c.OnUpdate();
                GTextInput.last.text="88776655";Click("SaveInput");GTextInput.last.text="未保存";
                ClickOutside();
                Verify(TestFiles.Contents==prior && r.requests==requests && r.shows==shows,"dismiss never saves or starts playback");
            }
            Application.isMobilePlatform=false;
            profile.HideImmediately();Frames();
            var home=new UI.HomePanel();UI.UIManager.inst.currentPanel=home;GuiR();
            ClickOutside();Verify(home.opened && Top()==null,"outside close from lobby");
            UI.UIManager.inst.currentPanel=null;profile.Show();Frames();
        }
        static void LegacyPlayCases() {
            var r=GameLogicManager.inst.replay;int before=r.requests,shows=r.shows;
            r.cached=false;
            var ui=new UI.UIAccountInfoWindow();profile.contentPane=ui;
            var main=ui.com_Main;var detail=main.com_Fight;var native=detail.btn_ReplayPlay;
            main.showFight.selectedIndex=1;native.visible=true;native.touchable=false;native.opaque=true;
            var display=native.displayObject;var face=native.background.displayObject;
            var title=native.txt_Play;
            var style=title.textFormat=new TextFormat{size=32,font="profile",bold=true};
            title.stroke=0.12f;
            var pressed=new GLoader{touchable=false};
            var skins=new GComponent{touchable=false};skins.AddChild(pressed);native.AddChild(skins);
            var other=new GImage{touchable=false};native.AddChild(other);
            var priorFilter=other.displayObject.filter=new ColorFilter();
            int nativeClicks=0,versionTips=0,deletes=0;
            EventCallback0 original=()=>{if(native.grayed)versionTips++;else nativeClicks++;};
            native.onClick.Set(original);
            var delete=new GComponent{opaque=true};delete.onClick.Add(()=>deletes++);
            delete.SetXY(8,native.y);delete.SetSize(174,native.height);detail.AddChild(delete);
            int cardChildren=detail.children.Count,buttonChildren=native.children.Count;
            detail.txt_ReplayId.text="877661";Frames();
            var bar=Actions();var save=Find(bar,"SaveReplayCode");
            Verify(!display.touchable && face.filter==null && display.onClick.capture==null,
                "touch lock alone does not qualify as legacy");
            native.grayed=true;c.OnUpdate();
            var tint=face.filter;
            Verify(detail.btn_ReplayPlay==native && detail.children.Count==cardChildren &&
                native.children.Count==buttonChildren && Find(ui,"LegacyReplayPlay")==null &&
                Find(ui,"LegacyReplayHint")==null,"no replacement, overlay, label or hint");
            Verify(display.touchable && !display.grayed && native.grayed && native.onClick.action==original &&
                display.onClick.capture!=null,"enable the existing button and retain the game version flag");
            Verify(tint!=null && tint.tint.b>tint.tint.r && tint.tint.r>tint.tint.g && tint.strength==1 &&
                pressed.image.filter!=null && other.displayObject.filter==priorFilter,"purple only on native background art");
            Verify(native.txt_Play==title && title.textFormat==style && title.text=="播放" && title.stroke==0.12f &&
                title.displayObject.filter==null && display.filter==null,"original text, stroke and renderer untouched");
            Verify(Actions()==bar && bar.children.Count==1 && bar.children[0]==save &&
                Find(save,"BookmarkFace")!=null && bar.y+bar.height<detail.y+native.y,
                "legacy replay keeps the same bookmark without another row");
            DispatchClick(Hit(detail,100,native.y+30));
            Verify(deletes==1 && Hit(detail,native.x+2,native.y+30)==native &&
                Hit(detail,native.x+native.width-2,native.y+30)==native,"clicks hit native buttons even at edges");
            profile.SetSize(1920,888);c.OnUpdate();
            Verify(Actions()==bar && bar.y>=detail.y && bar.y+bar.height<=detail.y+detail.txt_ReplayId.height,
                "short screens keep the bookmark in the header");
            profile.SetSize(1920,1080);
            DispatchClick(native);native.grayed=false;c.OnUpdate();
            Verify(Editor()==null && r.requests==before && !native.isDisposed && !display.touchable &&
                display.onClick.capture==null && face.filter==null && pressed.image.filter==null &&
                other.displayObject.filter==priorFilter && Actions()==bar,"cancel pending old play and restore on version change");
            native.touchable=true;DispatchClick(Hit(detail,260,607));c.OnUpdate();
            Verify(nativeClicks==1 && r.requests==before,"yellow play retains original click");
            native.grayed=true;c.OnUpdate();
            DispatchClick(native);detail.txt_ReplayId.text="877662";native.onClick.Set(original);c.OnUpdate();
            Verify(Editor()==null && r.requests==before,"switching records cancels the old click");
            DispatchClick(native);main.list_FightData.touchable=false;Frames();
            Verify(DispatchClick(native).stopped && face.filter!=null && Actions()==bar &&
                !bar.touchable && r.requests==before && versionTips==0,"locked list cannot play or show the old warning");
            main.list_FightData.touchable=true;c.OnUpdate();
            Verify(Actions()==bar && bar.touchable && r.requests==before,"resume without stale click");
            DispatchClick(native);ui.touchableChildes=false;c.OnUpdate();
            Verify(Editor()==null && r.requests==before,"profile fade cancels queued play");
            ui.touchableChildes=true;c.OnUpdate();
            DispatchClick(native);native.RemoveFromParent();c.OnUpdate();
            Verify(display.onClick.capture==null && display.grayed && face.filter==null && !native.isDisposed &&
                Editor()==null && r.requests==before,"detach removes only mod changes");
            detail.AddChild(native);c.OnUpdate();
            native.grayed=false;
            Verify(!DispatchClick(native).stopped && nativeClicks==2,"yellow play works even before next update");
            c.OnUpdate();
            native.grayed=true;Frames();
            ReplayLoader.finish=new Finish {ReplayId="877662",Version="3.3.0-1.0.0"};
            native.onClick.Set(original); // game refreshes this handler even on the same ID
            var hit=Hit(ui,detail.x+native.x+80,detail.y+native.y+30);
            Verify(hit==native && DispatchClick(hit).stopped,"native display capture survives callback refresh");
            DispatchClick(hit);c.OnUpdate();
            Verify(r.last=="877662" && r.requests==before+1 && nativeClicks==2 && versionTips==0,
                "double tap loads once and suppresses only the incompatible-version warning");
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(Named("TryLegacy")!=null && r.shows==shows,"old play still requires confirmation");
            Click("CancelLegacy");ClickCancel();Frames();
            Verify(r.shows==shows && Editor()==null && face.filter!=null && detail.btn_ReplayPlay==native,
                "cancel keeps the native button on the old card");
            var replacement=face.filter=new ColorFilter();
            main.showFight.selectedIndex=0;ReplayLoader.finish=new Finish();c.OnUpdate();
            Verify(Actions()==null && face.filter==replacement && display.grayed && display.onClick.capture==null &&
                native.onClick.action==original && !native.isDisposed,"closing preserves later changes by the game");
            face.filter=null;main.showFight.selectedIndex=1;
            native.states=new Controller{selectedPage="disabled"};display.grayed=false;c.OnUpdate();
            Verify(native.states.selectedPage=="up","native disabled-controller skin returns to up");
            native.states.selectedPage="selectedDisabled";c.OnUpdate();
            Verify(native.states.selectedPage=="down","native disabled-controller skin keeps down effect");
            c.Config.enabled=false;c.OnConfigChanged();
            Verify(native.states.selectedPage=="disabled" && face.filter==null && display.onClick.capture==null &&
                !native.isDisposed && native.onClick.action==original,"turning off restores original state and listener");
            DispatchClick(native);
            Verify(versionTips==1 && r.requests==before+1,"original warning works when disabled");
            main.showFight.selectedIndex=0;c.Config.enabled=true;c.OnConfigChanged();Frames();
        }
        static void ReleaseCases() {
            var r=GameLogicManager.inst.replay;
            string prior=TestFiles.Contents;
            TestFiles.Contents=null;
            int before=r.requests, shown=r.shows;
            string root=UnityEngine.Application.persistentDataPath;
            string archive=CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","Replays");
            string native=System.IO.Path.Combine(root,"Temp","Replay");
            GuiR();
            foreach(string code in new[]{"209","208","207","206","205"}) {
                string dir=System.IO.Directory.CreateDirectory(System.IO.Path.Combine(native,code)).FullName;
                string original=System.IO.Path.Combine(dir,code);
                string copy=System.IO.Path.Combine(archive,code+".replay");
                System.IO.File.WriteAllBytes(original,new byte[]{8,9});
                var broken=code=="209"?new byte[0]:new byte[]{(byte)(code=="208"?51:code=="207"?52:code=="206"?53:54)};
                System.IO.File.WriteAllBytes(copy,broken);
                ReplayLoader.finish=new Finish {ReplayId=code,Version="3.3.0-1.0.0"};
                GTextInput.last.text=code;Click("OpenReplay");
                Verify(Named("TryLegacy")!=null && ReplayLoader.original[0]==8,"fall back to native replay "+code);
                Verify(r.requests==before && r.shows==shown,"no network or auto-start during fallback");
                Click("CancelLegacy");
                Verify(System.IO.File.ReadAllBytes(original)[0]==8 && System.IO.File.ReadAllBytes(copy).Length==broken.Length,"both files untouched");
            }
            GTextInput.last.text="999";Click("BrowseLocal");Click("NextLocal");
            Click("SavedEdit0");Click("CancelNote");
            Verify(Named("PrevLocal")!=null,"cancel note returns to local page 2");
            Click("SavedWatch0");Click("CancelLegacy");
            Verify(Named("PrevLocal")!=null,"cancel trial returns to local page 2");
            Click("BackLocal");Verify(GTextInput.last.text=="999","local browsing preserves manual input");
            LocalReplays.WriteNew("887",new byte[]{51});
            Enter("887");Verify(GTextInput.last.editable && r.requests==before && r.shows==shown,"no download after bad backup alone");
            foreach(string code in new[]{"301","302","303","304","305"}) {
                ReplayLoader.finish=new Finish{ReplayId=code};
                GTextInput.last.text=code;Click("SaveInput");Click("CommitNote");
                var block=new UI.BaseWindow{modal=true,sortingOrder=19000};
                if(code=="301")ClickOutside();
                if(code=="302" || code=="304")ClickCancel();
                if(code=="302"){GuiR();Verify(Editor()!=null && !GTextInput.last.editable,"reopen backup progress");}
                if(code=="303")block.Show();
                if(code=="304")r.fetch.status.fault=true;
                if(code=="305")profile.HideImmediately();
                r.fetch.status.IsCompleted=true;c.OnUpdate();Frames();
                Verify(LocalReplays.Archived(code)==(code!="304") && r.shows==shown,"save despite close or cover, never play "+code);
                if(code=="303")block.HideImmediately();
                if(code=="305"){profile.Show();Frames();}
                if(Editor()==null)GuiR();
                Verify(Editor()!=null && GTextInput.last.editable,"save completion restores entry");
            }
            Enter("301");r.opening.status.value=false;r.opening.status.IsCompleted=true;c.OnUpdate();
            Verify(GTextInput.last.text=="301","keep selected ID on native rejection");
            ClickCancel();Frames();TestFiles.Contents=prior;ReplayLoader.finish=new Finish();
        }
        static void SavedCases() {
            var r=GameLogicManager.inst.replay;
            const string id="9007199254740993";
            int before=r.requests, shows=r.shows;
            c.OnUnload();
            c=new ReplayController();c.OnInitialize();Frames();
            GuiR();
            Verify(Named("SavedWatch0")!=null && ((GTextField)Named("SavedWatch0").children[2]).text==id,"list restored on restart");
            GTextInput.last.text="007";
            Click("SavedEdit0");
            Verify(GTextInput.last.text=="侦探翻盘","read back original remark");
            GuiR();Verify(GTextInput.last.text=="侦探翻盘","R while editing remark");
            GTextInput.last.text="changed";Click("CancelNote");
            Verify(GTextInput.last.text=="007","cancel restores manual input");
            Click("SavedEdit0");
            Verify(GTextInput.last.text=="侦探翻盘","cancel does not modify");
            GTextInput.last.text="第二局 R键";Click("CodeOnly");
            Verify(Named("SavedWatch1")==null && ((GTextField)Named("SavedWatch0").children[1]).text=="第二局 R键","edit without duplicate");
            GTextInput.last.text="nonsense";Click("SaveInput");
            Verify(Named("CommitNote")==null,"do not save invalid codes");
            GTextInput.last.text="007";Click("SaveInput");
            TestFiles.Fail=true;Enter("temp");TestFiles.Fail=false;
            Verify(Named("CommitNote")!=null && GTextInput.last.text=="temp","write error retains input");
            GTextInput.last.text="";Click("CodeOnly");
            Verify(((GTextField)Named("SavedWatch0").children[2]).text=="007" && Named("SavedWatch1")!=null,"save manual, no note, preserve zeros");
            for(int i=1;i<=3;i++){GTextInput.last.text=i.ToString();Click("SaveInput");GTextInput.last.text="测试"+i;Click("CodeOnly");}
            Verify(Named("SavedWatch3")!=null && Named("NextPage")!=null && Named("PrevPage")==null,"four rows per page");
            profile.SetSize(502,410);Frames();
            Verify(Form().scaleX<1f && Form().x>=0 && Form().y>=0 && Form().height*Form().scaleY<=410,"fits smaller window");
            profile.SetSize(1920,1080);Frames();
            Click("NextPage");Verify(((GTextField)Named("SavedWatch0").children[2]).text==id && Named("SavedWatch1")==null,"page 2 lookup");
            Click("PrevPage");
            Click("SavedEdit0");Click("DeleteNote");
            Verify(Named("DeleteNote")!=null && Bookmarks.Open().Count==5,"delete needs confirmation");
            Click("DeleteNote");Verify(Named("NextPage")==null && Bookmarks.Open().Count==4,"delete removes entry");
            Verify(r.requests==before,"no request when managing records");
            var blocked=new UI.BaseWindow{modal=true,sortingOrder=6000};
            Named("SavedWatch3").onClick.action();blocked.Show();Frames();
            Verify(r.requests==before,"ignore covered saved action");blocked.HideImmediately();Frames();
            var open=Named("SavedWatch3");open.onClick.action();open.onClick.action();Frames();
            Verify(r.last==id && r.requests==before+1 && !GTextInput.last.editable,"saved click goes straight to load once");
            Named("SavedWatch1").onClick.action();Frames();
            Verify(r.last==id && r.requests==before+1,"block other list action during load");
            ReplayLoader.finish.ReplayId=id;r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==shows+1 && Editor()==null,"saved replay enters native screen");
            r.opening.status.IsCompleted=r.opening.status.value=true;c.OnUpdate();Frames();
            Verify(!profile.isShowing,"saved handoff closes profile");
            profile.Show();Frames();
            string backup=TestFiles.Contents;
            TestFiles.Contents="v1\ntruncated";GuiR();
            Verify(!Named("SaveInput").touchable && Named("OpenReplay").touchable,"manual watch stays available on damaged bookmark file");
            ClickCancel();Verify(TestFiles.Contents=="v1\ntruncated","no silent overwrite");
            TestFiles.Contents=backup;
            ReplayLoader.finish=new Finish();
        }
        static void LifecycleAndMigrationCases() {
            var g=GameLogicManager.inst;
            var r=g.replay;
            r.cached=false;
            var keys=Stage.inst.onKeyDown;
            InputService.broken=false;
            c.OnSceneUnloaded(default);
            Verify(ModChildren()==0 && keys.handler==null,"scene unload removes profile nodes and input");
            c.OnSceneLoaded(default,default);Frames();
            Verify(Launcher()!=null && keys.handler!=null,"new scene binds exactly one launcher");
            InputService.broken=true;Frames();InputService.broken=false;
            Press();Verify(Editor()==null,"input failure backs off");
            System.Threading.Thread.Sleep(2050);
            Press();Verify(Editor()!=null,"SDK polling recovers after failure");ClickCancel();
            c.Config.key="F6";c.OnConfigChanged();GuiR();
            Verify(Editor()==null && ((GTextField)Launcher().children[1]).text.EndsWith("F6"),"key changes launcher and stops R");
            keys.Fire(KeyCode.F6);Frames();
            Verify(Editor()!=null,"changed key opens editor");
            GTextInput.last.text="891";
            c.Config.size=1;c.OnConfigChanged();
            Verify(Named("NextPage")!=null && Named("SavedWatch1")==null && GTextInput.last.text=="891","refresh page size, preserve input");
            Click("SavedEdit0");GTextInput.last.text="临时备注";
            c.Config.size=8;c.OnConfigChanged();
            Verify(GTextInput.last.text=="临时备注","hot reload preserves unfinished note");
            Click("CancelNote");Verify(Named("SavedWatch3")!=null && Named("SavedWatch4")==null,"clamp page size");
            c.Config.enabled=false;c.OnConfigChanged();Frames();
            Verify(ModChildren()==0 && keys.handler==null,"switch off immediately releases editor and keyboard");
            c.Config.key="None";c.Config.enabled=true;c.OnConfigChanged();Frames();
            Press();GuiR();Verify(Editor()==null && Launcher()!=null,"button-only mode");
            Launcher().onClick.action();Frames();Verify(Editor()!=null,"button-only mode opens editor");
            c.Config.key="R";c.OnConfigChanged();
            int before=r.requests,shown=r.shows;
            GameLogicManager.hasInstance=false;Enter("891");
            Verify(r.requests==before && GameLogicManager.premature==0,"do not construct a missing game manager");
            GameLogicManager.hasInstance=true;Enter("891");
            Verify(r.requests==before+1,"normal load restored");
            var pending=r.fetch.status;
            c.OnSceneUnloaded(default);
            Verify(ModChildren()==0 && keys.handler==null,"discard loading state on scene unload");
            pending.IsCompleted=true;c.OnSceneLoaded(default,default);Frames();
            Verify(pending.consumed && r.shows==shown && Editor()==null,"consume late response without replay or stale UI");
            profile.HideImmediately();Frames();UI.UIManager.hasInstance=false;GuiR();
            Verify(UI.UIManager.premature==0,"do not construct a missing UI manager");
            UI.UIManager.hasInstance=true;profile.Show();Frames();
            var main=((UI.UIAccountInfoWindow)profile.contentPane).com_Main;
            main.showFight.selectedIndex=1;main.com_Fight.txt_ReplayId.text="891";Frames();
            Find(Actions(),"SaveReplayCode").onClick.action();
            c.OnSceneUnloaded(default);Verify(Actions()==null && Launcher()==null && Stage.inst.DrawListeners==0,
                "clear pending action, launcher and pre-draw listener");
            c.OnSceneLoaded(default,default);Frames();
            Verify(Editor()==null && Actions()!=null,"old card click cannot cross scenes");
            main.showFight.selectedIndex=0;Frames();

            string old=System.IO.Path.Combine(Application.persistentDataPath,"ReplayByCodeMod","Replays");
            System.IO.Directory.CreateDirectory(old);
            string source=System.IO.Path.Combine(old,"891.replay");
            string copy=CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","Replays/891.replay");
            System.IO.File.WriteAllBytes(source,new byte[]{9,1});
            Verify(LocalReplays.ListCodes().Contains("891") && !System.IO.File.Exists(copy),"list legacy backups without copying");
            ReplayLoader.finish=new Finish{ReplayId="891",Version="3.2.1-1.0.0"};
            GuiR();Enter("891");
            Verify(Named("TryLegacy")!=null && System.IO.File.ReadAllBytes(copy)[0]==9 &&
                   System.IO.File.ReadAllBytes(source)[0]==9 && r.requests==before+1,"migrate selected backup without network or deleting original");
            Click("CancelLegacy");ClickCancel();
            System.IO.File.WriteAllBytes(source,new byte[]{7});
            Verify(LocalReplays.Read("891")[0]==9 && LocalReplays.ListCodes().FindAll(x=>x=="891").Count==1,
                   "prefer existing new backup and suppress duplicate");
            string dest=CesiumLoader.SDK.IO.Path.GetModDataPath("ReplayByCodeMod","Replays");
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(dest,"895.replay"));
            bool failed=false;
            try{LocalReplays.WriteNew("895",new byte[]{1});}catch(System.IO.IOException){failed=true;}
            Verify(failed && System.IO.Directory.GetFiles(dest,"*.part").Length==0,"clean temporary data on move failure");
            ReplayLoader.finish=new Finish();
        }
        public static int Run(){
            c=new ReplayController(); c.OnInitialize();
            profile=new UI.AccountInfoWindow();
            var g=GameLogicManager.inst;var r=g.replay;
            Press(); Verify(Top()==null,"ignore outside profile");
            profile.Show();
            Frames();
            Verify(ModChildren()==1 && Launcher()!=null,"profile entry");
            Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.F6);Frames();
            Verify(Editor()==null,"old F6 inactive");
            Stage.inst.focus=new InputTextField(); Press();GuiR();Verify(Editor()==null,"ignore keyboard while typing");Stage.inst.focus=null;
            GRoot.inst.focus=new GTextInput();Press();GuiR();Verify(Editor()==null,"respect chat focus");GRoot.inst.focus=null;
            UnityEngine.Application.isFocused=false;Press();GuiR();Verify(Editor()==null,"ignore in background");UnityEngine.Application.isFocused=true;
            InputService.ctrl=true;Press();InputService.ctrl=false;Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.R,true);Frames();
            Verify(Editor()==null,"modified R ignored");
            var button=Launcher();
            Verify(button.parent==profile.contentPane && button.x+button.width/2==profile.width/2,"entry centered");
            profile.SetSize(1200,700);Frames();
            Verify(button.x+button.width/2==600,"entry follows resize");
            var passive=new Window{sortingOrder=350};passive.Show();
            var invisible=new UI.BaseWindow{visible=false,sortingOrder=400};invisible.Show();
            var transparent=new UI.BaseWindow{alpha=0,sortingOrder=410};transparent.Show();
            Frames(); Verify(ModChildren()==1,"no duplicate launcher");
            button.onClick.action(); c.OnUpdate();
            Frames(20);
            Verify(Top()==transparent && Editor().parent==profile.contentPane && Editor().onStage,"click works behind decorations");
            Verify(Editor().opaque && Editor().sortingOrder>button.sortingOrder && profile.contentPane.children[profile.contentPane.children.Count-1]==Editor(),"above launcher and shielded");
            Verify(GTextInput.last.focused,"input focused after attaching");
            Verify(Form().x==274 && Form().y==159,"centered on owner");
            profile.SetSize(1920,1080);c.OnUpdate();
            Verify(Editor().width==1920 && Editor().height==1080 && Form().x==634 && Form().y==349,"editor follows resize");
            ClickCancel(); Verify(Top()==transparent,"cancel click");
            transparent.HideImmediately(); invisible.HideImmediately(); passive.HideImmediately();
            var other=new UI.BaseWindow{modal=true,sortingOrder=500};other.Show(); GuiR();
            Verify(Top()==other,"honor a real modal");
            other.HideImmediately();
            Press();GComponent panel=Editor();Verify(Top()==profile && panel.opaque,"open");
            GTextInput.last.text="123";
            other.Show();Frames(40);Enter();
            Verify(Editor()==panel && GTextInput.last.text=="123" && r.requests==0,"obscured editor retains input without submitting");
            Verify(!Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.Escape),"Escape belongs to covering window");
            other.HideImmediately();c.OnUpdate();
            Verify(Editor()==panel && GTextInput.last.text=="123","uncovered editor still present");
            Verify(Stage.inst.onKeyDown.Fire(UnityEngine.KeyCode.Escape),"consume Escape while editor owns focus");
            c.OnUpdate();Verify(Top()==profile && Editor()==null,"Escape dismisses only the editor");
            GuiR();panel=Editor();
            Press();GuiR();Verify(Editor()==panel,"R never closes");
            ClickCancel(); Verify(Top()==profile && Editor()==null,"cancel before entry");
            InputService.pressed=true; Stage.inst.onKeyDown.Fire();c.OnUpdate();
            panel=Editor();Frames(12);Verify(Editor()==panel && panel.opaque && GRoot.inst.stack.Count==1,"simultaneous and held inputs");
            InputService.pressed=false;c.OnUpdate();
            Enter("../");Verify(r.requests==0,"invalid");
            g.room.IsInRoom=true;Enter();Verify(r.requests==0,"room");g.room.IsInRoom=false;
            var match=g.match.matchData;
            match.TeamId=123;match.MatchStatus=party.model.MatchTeamInfo.Types.State.Matching;
            Enter();Verify(r.requests==0,"active match with team id before roster arrives");
            match.TeamPlayers.Add(new GameLogic.RoomPlayer());
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.None;
            Enter();Verify(r.requests==0,"active team before match status arrives");
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.Matching;
            match.TeamId=0;Enter();Verify(r.requests==0,"still has a roster during team transition");
            match.Dispose();g.match.allowed=false;Enter();Verify(r.requests==0,"respect native match veto");
            g.match.allowed=true;
            r.Session.IsReplay=true;
            foreach(var state in new[]{ReplayState.Loading,ReplayState.PreparingScene,ReplayState.Playing,ReplayState.Paused}){
                r.Session.State=state;Enter();Verify(r.requests==0,"protect active replay "+state);
            }
            r.Session.State=ReplayState.Finished;r.Session.CurrentPlayer=new object();
            Enter();Verify(r.requests==0,"finished replay still owns player");r.Session.CurrentPlayer=null;
            g.room.curRoomInfo=new RoomInfo();Enter();Verify(r.requests==0,"finished replay still owns room");
            g.room.curRoomInfo=null;r.Session.IsReplay=false;r.Session.State=ReplayState.None;
            Enter(" 123 ");Enter();Verify(r.requests==1 && !r.save && r.last=="123" && !GTextInput.last.editable,"no duplicate, temp");
            Verify(match.MatchStatus==party.model.MatchTeamInfo.Types.State.Matching && match.TeamId==0,
                "ignore stale matching status without changing it");
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.None;
            VerifyHeaderClose(false);
            ClickOutside();Verify(Top()==profile && Editor()==null,"outside close in progress");
            r.fetch.status.IsCompleted=true;c.OnUpdate();Verify(r.fetch.status.consumed && r.shows==0,"discard late result");
            Press();panel=Editor();r.cached=true;Enter();Verify(r.requests==1 && GTextInput.last.editable,"inconsistent cache does not fetch or delete");
            r.cached=false;
            Enter(); Verify(r.requests==2 && !r.save,"uncached retry");
            r.fetch.status.value=(null,ReplayLogic.ReplayLoadStatus.DownloadFailed);
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(Editor()==panel && GTextInput.last.editable && r.shows==0,"download error");
            Enter();r.fetch.status.fault=r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(Editor()==panel && GTextInput.last.editable && r.shows==0,"read exception");
            Enter("124");r.fetch.status.IsCompleted=true;c.OnUpdate();Verify(r.shows==0 && Editor()==panel,"wrong ID");
            ReplayLoader.finish.Version="3.3.0-1.0.0";Enter();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==0 && Editor()==panel && Named("TryLegacy")!=null,"version confirmation");Click("CancelLegacy");
            ReplayLoader.finish=new Finish();
            Enter();g.room.IsInRoom=true;r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==0 && Editor()==panel,"room changed");g.room.IsInRoom=false;
            Enter();match.TeamId=99;match.MatchStatus=party.model.MatchTeamInfo.Types.State.Matching;
            r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==0 && Editor()==panel && GTextInput.last.editable,"matching started during replay download");
            match.Dispose();match.MatchStatus=party.model.MatchTeamInfo.Types.State.Playing;
            Enter();r.fetch.status.IsCompleted=true;c.OnUpdate();Verify(r.shows==1 && Top()==profile,"request native");
            match.MatchStatus=party.model.MatchTeamInfo.Types.State.None;
            r.opening.status.value=false;r.opening.status.IsCompleted=true;c.OnUpdate();
            Verify(Top()==profile && Editor()!=null && GTextInput.last.editable,"native rejected, can retry");
            var children=Form().children;
            GTextInput.last.text="123";
            children[children.Count-1].onClick.action();
            children[children.Count-1].onClick.action();
            c.OnUpdate();r.fetch.status.IsCompleted=true;c.OnUpdate();c.OnUpdate();
            Verify(r.shows==2 && Top()==profile,"button double click");
            r.opening.status.value=r.opening.status.IsCompleted=true;c.OnUpdate();
            Verify(!profile.isShowing && Top()==null,"success");
            profile.Show();Press();Enter();profile.HideImmediately();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(Top()==null && r.shows==2,"profile closed");
            Frames(); Verify(ModChildren()==0,"entry removed with profile");
            UI.UIManager.inst.currentPanel=new UI.HomePanel(); GuiR();
            Verify(Top()==null && Editor()!=null && Editor().onStage,"R works in lobby");
            Enter();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==3 && Top()==null,"handoff from lobby");
            r.opening.status.value=r.opening.status.IsCompleted=true;c.OnUpdate();
            GuiR(); Verify(Top()==null && Editor()!=null && Editor().onStage,"lobby reopens");
            var oldEditor=Editor();UI.UIManager.inst.currentPanel=null; c.OnUpdate();Verify(Top()==null && oldEditor.isDisposed,"leave lobby");
            profile.Show();InputService.broken=true;Frames();
            Verify(ModChildren()==1,"button remains when keyboard fails");
            Launcher().onClick.action();c.OnUpdate();Verify(Editor()!=null && Editor().onStage,"button independent of hotkey"); ClickCancel();
            GuiR();Verify(Editor()!=null && Editor().onStage,"native key independent of SDK");
            ClickCancel();
            var old=Stage.inst;Stage.inst=new Stage(); Frames(121);
            Verify(old.onKeyDown.handler==null && Stage.inst.onKeyDown.handler!=null &&
                   old.DrawListeners==0 && Stage.inst.DrawListeners==1,"listener rebind");
            GuiR();Verify(Editor()!=null && Editor().onStage,"native key still works");
            var leaving=Editor();
            Enter();other.Show();r.fetch.status.IsCompleted=true;c.OnUpdate();
            Verify(r.shows==3 && Editor()==leaving && GTextInput.last.editable,"do not enter playback behind another window");
            other.HideImmediately();Frames();
            ClickCancel();Frames();
            RecordMapCases();
            RecordUidCases();
            ProfileTimingCases();
            GuestDrawCases();
            HistorySwitchCases();
            RecordCases();
            OtherReplayCases();
            SavedCases();
            ArchiveAndLegacyCases();
            ReleaseCases();
            EntryCases();
            EntryMapCases();
            SavedMapCases();
            BackdropCases();
            LegacyPlayCases();
            ReplayHandsCases();
            LifecycleAndMigrationCases();
            GuiR();
            c.OnUnload();Verify(leaving.isDisposed && Top()==profile && ModChildren()==0 && profile.children.Count==1 && Stage.inst.onKeyDown.handler==null,"cleanup");
            Verify(Stage.inst.DrawListeners==0,"detach pre-draw hook on unload");
            Verify(CesiumLoader.SDK.Gameplay.GameEvents.Subscribers==0,"remove map listener on unload");
            return checks;
        }
    }
}
