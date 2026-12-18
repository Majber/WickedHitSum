using Il2CppInterop.Runtime;
using UnityEngine.UI;
using System;
using System.Diagnostics;
using System.IO;
using MelonLoader.Utils;
using System.Runtime.InteropServices;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using Il2CppMoon.Forsaken;
using Il2CppQuantum;
using Il2CppQuantum.EventsSync;
using QEvent = Il2CppQuantum.EventDamageResolved;

[assembly: MelonInfo(typeof(HitSum), "Wicked Hit Sum", "1.1.5", "Wicked Hit Sum")]
[assembly: MelonGame("Moon Studios", "NoRestForTheWicked")]

public sealed partial class HitSum : MelonMod {
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static double Now => clock.Elapsed.TotalSeconds;
    static readonly Counter count = new();
    static bool installed, failed;
    static int diagnostics;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public override void OnInitializeMelon() {
        var target = AccessTools.Method(typeof(PlayerControllerView),"OnDamageResolved",new[]{typeof(QEvent)});
        if (target == null) throw new MissingMethodException("PlayerControllerView.OnDamageResolved");
        HarmonyInstance.Patch(target,
#if SMOKE
            prefix: new HarmonyMethod(typeof(HitSum), nameof(SkipFixture)),
#endif
            postfix: new HarmonyMethod(typeof(HitSum), nameof(After)));
        LoadOptions();
        AttachFocus(typeof(UIFocusBar),"SetCurrentFocus",new[]{typeof(float),typeof(float)},nameof(ReadBar));
        AttachFocus(typeof(HeroView),"OnFocusSpent",new[]{typeof(EventFocusSpent)},nameof(ReadSpent));
        AttachFocus(typeof(PlayerEquipmentHUD),"OnFocusRestoredWrapper",
            new[]{typeof(PlayerEquipmentHUD),typeof(EventFocusRestored),typeof(EventStage)},nameof(ReadGain));
        installed = true;
        LoggerInstance.Msg("WHS READY: Scroll Lock: compact > details > hidden; "+count.ModeName);
    }
    void AttachFocus(Type owner,string name,Type[] args,string callback) {
        try {
            var method=AccessTools.Method(owner,name,args) ?? throw new MissingMethodException(name);
            HarmonyInstance.Patch(method,postfix:new HarmonyMethod(typeof(HitSum),callback));
            LoggerInstance.Msg("WHS Focus: "+owner.Name+"."+name);
        } catch(Exception e) {
            if(callback==nameof(ReadGain)) count.GainUnavailable();
            LoggerInstance.Warning("WHS Focus unavailable: "+name+" ("+e.GetType().Name+")");
        }
    }
    static bool barError, eventError, barSeen;
    static int spendLogs;
    static void ReadBar(UIFocusBar __instance, float __0, float __1) {
        if (!installed || failed || count.Paused || !count.TrackFocus || barError) return;
        try {
            if (__instance == null || !__instance.isActiveAndEnabled) return;
            count.Sample(Now,__0,__1,__instance.Pointer.ToInt64());
            if (!barSeen && __1>0) { barSeen=true; MelonLogger.Msg("WHS Focus HUD active"); }
        } catch (Exception e) {
            barError=true; count.Advance(Now); count.LostFocusSource();
            MelonLogger.Warning("WHS Focus HUD disabled: "+e.GetType().Name);
        }
    }
    static void ReadSpent(HeroView __instance, EventFocusSpent __0) {
        if (!installed || failed || count.Paused || !count.TrackFocus || eventError || barError) return;
        try {
            if (__instance==null || __0==null || !__instance.IsLocalPlayer) return;
            if (__instance.EntityRef.Raw!=__0.Entity.Raw) return;
            double cost=Math.Abs(__0.delta.AsDouble);
            count.SpendEvent(Now,cost);
            if (spendLogs++<3) MelonLogger.Msg($"WHS Focus debit: {cost:0.##}");
        } catch (Exception e) {
            eventError=true; MelonLogger.Warning("WHS using Focus HUD only: "+e.GetType().Name);
        }
    }
    static bool gainError;
    static int gainLogs;
    static void ReadGain(PlayerEquipmentHUD __0,EventFocusRestored __1,EventStage __2) {
        if (!installed || failed || count.Paused || !count.TrackFocus || gainError || __1==null) return;
        try {
            var proxy=__1.proxy;
            const AnonymousProxyTypeFlags excluded=AnonymousProxyTypeFlags.NonAttackAction |
                AnonymousProxyTypeFlags.Environment | AnonymousProxyTypeFlags.Roll | AnonymousProxyTypeFlags.Tool;
            if ((proxy.m_anonymousProxies & excluded)!=0 || (proxy.m_typeFlags & ProxyTypeFlags.ConsumableItem)!=0) return;
            // HUD increases can include Innate. Only match positive credits to local damage.
            double change=__1.delta.AsDouble;
            if (change<=0) return;
            count.Returned(Now,__1.Tick,__1.Entity.Raw,change,__1.amount.AsDouble,__2==EventStage.Cancelled);
            if (gainLogs++<4) MelonLogger.Msg($"WHS Focus credit: delta={change:0.##}, stage={__2}, tick={__1.Tick}, type={proxy.m_typeFlags}");
        } catch(Exception e) {
            gainError=true; count.GainUnavailable();
            MelonLogger.Warning("WHS hit credit and net unavailable: "+e.GetType().Name);
        }
    }
    static string Config => Path.Combine(MelonEnvironment.UserDataDirectory,"WickedHitSum.cfg");
    const string Defaults="History=true\nFocus=true\nBreakdown=true\nExpanded=false\nRunesOnly=false\nPaused=false\n";
    void LoadOptions() {
        count.Configure(Defaults.Split('\n'));
        try {
            if(!File.Exists(Config)) File.WriteAllText(Config,Defaults);
            else {
                var prefs=File.ReadAllLines(Config);
                if (prefs.Length==2 && int.TryParse(prefs[0],out int mode) && bool.TryParse(prefs[1],out bool expanded))
                    count.Restore(mode,expanded);
                else count.Configure(prefs);
            }
        } catch (Exception) { LoggerInstance.Warning("WHS: using default display"); }
    }
    static void After(PlayerControllerView __instance, QEvent __0) {
        if (!installed || failed || count.Paused || __0 == null) return;
        try {
            EntityRef who;
#if SMOKE
            if(dummy!=null && __instance.Pointer==dummy.Pointer) who=testHero;
            else
#endif
            {
                var hero=__instance.HeroView;
                if (hero == null || !hero.IsLocalPlayer) return;
                who = hero.EntityRef;
            }
            if (!who.IsValid) return;
            var proxy = __0.Damage.Proxy;
            bool owned=proxy.HasProxy(who);
            if (!owned) {
                var controller = __instance.EntityRef;
                owned=controller.IsValid && proxy.HasProxy(controller);
            }
            Accumulate(__0, owned, __0.HitEntity.Raw==who.Raw, who.Raw);
        } catch (Exception ex) { Fail(ex); }
    }
    static void Accumulate(QEvent e, bool owned, bool self, ulong hero) {
        var response = e.Response;
        var id = e.DamageId;
        var amount=response.AmountTaken.AsDouble;
        var flags=e.Damage.Flags;
        bool critical=(response.EventFlags & DamageEventTypeFlags.OnCritical)!=0 || (flags & DamageFlags.Critical)!=0;
        bool useTags=count.Breakdown || count.Single || count.TrackFocus;
        bool rune=useTags && ((response.EventFlags & DamageEventTypeFlags.OnRune)!=0 || (flags & DamageFlags.RuneAction)!=0);
        bool dot=useTags && (flags & DamageFlags.Continuous)!=0;
        bool basic=count.Single && ((response.EventFlags & DamageEventTypeFlags.OnBasicAttack)!=0 || (flags & DamageFlags.BasicAttack)!=0);
        count.Resolved(Now, amount, e.Tick, id.MainId, e.HitEntity.Raw,
                       (int)response.School, id.SubId, owned, response.Type == DamagePayloadResponseType.Taken, self,critical,
                       count.Breakdown ? response.PoiseDamageTaken.AsDouble : 0,
                       count.Breakdown ? response.StaggerTaken.AsDouble : 0, rune,dot,basic,hero);
        if (diagnostics < 6 && !self && owned) {
            diagnostics++;
            MelonLogger.Msg($"WHS sample: local={owned} type={response.Type} amount={amount:0.##} hits={count.Hits} rune={rune} tick={e.Tick}");
        }
    }
    static void Fail(Exception ex) {
        if (failed) return;
        failed = true;
        MelonLogger.Error("WHS disabled for this session: " + ex);
    }
    // Sacrament streams additive scenes during combat. Keep the previous result until the next window.
    GameObject root;
    Text caption, value, note;
    const int Columns=3;
    readonly Text[] details = new Text[Counter.MaxRows*Columns];
    readonly RectTransform[] rules=new RectTransform[3];
    string[] lastText=Array.Empty<string>();
    RectTransform panel, edge, bar;
    float scale;
    int lastRows=-1;
    bool lastDetail;
    double nextDraw, nextDetail;
    const int VisibilityKey=0x91; // Scroll Lock
    void Input() {
        if (!Application.isFocused) return;
        bool old=count.Visible, expanded=count.Expanded;
        count.ToggleVisibility(GetAsyncKeyState(VisibilityKey)<0);
        if (old!=count.Visible || expanded!=count.Expanded) nextDraw=nextDetail=0;
    }
#if SMOKE
    static int step;
#endif
    public override void OnUpdate() {
        if (!installed || failed) return;
        try {
            double now=Now;
            count.Advance(now);
            Input();
            if (now < nextDraw || now < 2) return;
            nextDraw = now + .06;
#if SMOKE
            if (now > 12 && step==0) { step++; Probe(); }
#endif
            bool visible = count.Visible;
            if (!visible && root==null) return;
            if (root == null) InitHud();
            if (root.activeSelf != visible) root.SetActive(visible);
            if (!visible) return;
            float k=Math.Clamp(Screen.height/1080f,.84f,2.4f);
            if (scale!=k) {
                panel.localScale = new Vector3(k,k,1);
                scale=k;
            }
            double left=count.Left(now);
            string timer=count.Paused ? "PAUSED" : left>0 ? $"{left:0.0}s" : count.Hits==0 ? "READY" : "LAST";
            string label=$"{(count.Single?"RUNE":"DMG")} / 5s   {count.Hits} {(count.Hits==1?"hit":"hits")}";
            if (caption.text!=label) caption.text=label;
            string status=timer;
            if (note.text!=status) note.text=status;
            var amount=count.Paused && count.Hits==0 ? "--" : count.Total.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
            if (value.text!=amount) value.text=amount;
            if(now>=nextDetail) {
                nextDetail=now+.16;
                UpdateRows(count.Lines(now),count.Expanded);
            }
            bar.sizeDelta=new Vector2(Width*(float)(left/Counter.Seconds),2);
#if SMOKE
            if (now>step+13) { step+=3; LoggerInstance.Msg($"WHS sample screen={Screen.height} visible={root.activeInHierarchy} {label} value={value.text}"); }
#endif
        } catch(Exception ex) { Fail(ex); }
    }
    static T Add<T>(GameObject go) where T:Component => go.AddComponent(Il2CppType.Of<T>()).Cast<T>();
    static RectTransform Panel(string name,Transform parent,float x,float y,float width,float height,float anchor=1) {
        var go = new GameObject(name,Il2CppType.Of<RectTransform>());
        var tr=go.transform.Cast<RectTransform>();
        tr.SetParent(parent,false);
        tr.anchorMin=tr.anchorMax=new Vector2(0,anchor);
        tr.pivot=new Vector2(0,1);
        tr.anchoredPosition=new Vector2(x,-y);
        tr.sizeDelta=new Vector2(width,height);
        return tr;
    }
    static Text Label(RectTransform tr,Font font,int size,Color color) {
        var text=Add<Text>(tr.gameObject); text.raycastTarget=false;
        text.font=font; text.fontSize=size;
        text.horizontalOverflow=HorizontalWrapMode.Overflow;
        text.verticalOverflow=VerticalWrapMode.Overflow;
        text.color=color; text.alignment=TextAnchor.MiddleLeft;
        return text;
    }
    static void Fill(RectTransform tr,Color c) {
        var image=Add<Image>(tr.gameObject);image.raycastTarget=false;image.color=c;
    }
    static Color Mint => new Color(.43f,.94f,.84f,1f);
    static Color Gold => new Color(1f,.77f,.35f,1f);
    static Color Light => new Color(.93f,.96f,.99f,1f);
    static Color Muted => new Color(.68f,.75f,.8f,1f);
    static Color Blue => new Color(.49f,.81f,1f,1f);
    const int Compact=190, Full=252, RowHeight=17;
    int Width => lastDetail && lastRows>0 ? Full : Compact;
    void UpdateRows(string[] rows,bool detail) {
        if (lastDetail==detail && lastRows==rows.Length) {
            bool changed=false;
            for(int i=0;i<rows.Length;i++) if(rows[i]!=lastText[i]) { changed=true;break; }
            if(!changed)return;
        }
        lastText=rows; lastRows=rows.Length;lastDetail=detail;
        float width=Width, y=50;
        note.rectTransform.anchoredPosition=new Vector2(width-81,-4);
        int div=0;
        for (int i=0;i<rows.Length;i++) {
            var cells=rows[i].Split('|'); string name=cells[0];
            bool matrix=cells.Length==3;
            bool criticalPair=name.StartsWith("Non-crit ") || name.StartsWith("Avg: No crit");
            bool focus=count.TrackFocus && i>=rows.Length-(detail ? 2 : 1) &&
                (name.Contains("Focus") || name.StartsWith("Rune hit"));
            bool group=detail && i!=0 && (name=="Last 5" || name.StartsWith("Focus  ") || name=="Focus" || name=="incl. Rune" ||
                        (name=="incl. DoT" && !rows[i-1].StartsWith("incl. Rune")));
            if (group && div<rules.Length) {
                var rule=rules[div++];rule.gameObject.SetActive(true);
                rule.anchoredPosition=new Vector2(10,-y-3);y+=7;
            }
            bool header=matrix && name=="Damage";
            float right=name=="Last 5" ? 176 : name.StartsWith("Focus") ? 86 : width*.49f-10;
            for (int col=0;col<Columns;col++) {
                var text=details[i*Columns+col];
                text.gameObject.SetActive(col<cells.Length);
                if(col>=cells.Length)continue;
                string val=cells[col];
                float x=10,w=width-20;
                if (matrix) { x=col==0?10:col==1?98:174; w=col==0?86:col==1?72:68; }
                else if (cells.Length==2) {
                    if(col==0)w=width-24-right;
                    else {x=width-10-right;w=right;}
                }
                text.rectTransform.anchoredPosition=new Vector2(x,-y);
                text.rectTransform.sizeDelta=new Vector2(w,RowHeight);
                Color ink=Light;
                if(matrix) {
                    if(col==0)ink=header?Mint:name=="DMG"?Light:Muted;
                    else if(val=="0")ink=Muted;
                    else if(col==2)ink=Gold;
                } else if (focus) ink=Blue;
                else if (criticalPair) ink=col==1?Gold:Light;
                else if (name=="Last 5" || name=="Avg / test") ink=col==0?Mint:Light;
                else ink=Muted;
                text.color=ink;
                if(text.text!=val)text.text=val;
            }
            y+=RowHeight;
        }
        for(int i=div;i<rules.Length;i++)rules[i].gameObject.SetActive(false);
        for(int i=rows.Length*Columns;i<details.Length;i++)if(details[i].gameObject.activeSelf)details[i].gameObject.SetActive(false);
        float height=y+(rows.Length==0?4:8);
        panel.sizeDelta=new Vector2(width,height);edge.sizeDelta=new Vector2(2,height);
        bar.anchoredPosition=new Vector2(0,2-height);
    }
    void InitHud() {
        root=new GameObject("WickedHitSum",Il2CppType.Of<RectTransform>());
        UnityEngine.Object.DontDestroyOnLoad(root);
        var surface=Add<Canvas>(root);
        surface.renderMode=RenderMode.ScreenSpaceOverlay;
        surface.sortingOrder=32000;
        panel=Panel("Panel",root.transform,16,0,Compact,54,.64f);
        Fill(panel,new Color(.025f,.045f,.055f,.94f));
        var mint=Mint;
        edge=Panel("Edge",panel,0,0,2,54);Fill(edge,mint);
        bar=Panel("Progress",panel,0,52,0,2);Fill(bar,mint);
        var font=Resources.GetBuiltinResource(Il2CppType.Of<Font>(),"LegacyRuntime.ttf").Cast<Font>();
        caption=Label(Panel("Header",panel,10,4,116,17),font,12,mint);
        note=Label(Panel("State",panel,103,4,71,17),font,12,mint);
        note.alignment=TextAnchor.MiddleRight;
        value=Label(Panel("Total",panel,10,18,171,31),font,24,Color.white);
        for(int i=0;i<rules.Length;i++) {
            rules[i]=Panel("Divider"+i,panel,10,0,Full-20,1);
            Fill(rules[i],new Color(.5f,.69f,.7f,.32f));
        }
        for(int i=0;i<details.Length;i++) {
            var line=Label(Panel("Cell"+i,panel,10,50,80,RowHeight),font,13,Color.white);
            if(i%Columns!=0) line.alignment=TextAnchor.MiddleRight;
            line.resizeTextMinSize=9;line.resizeTextMaxSize=13;line.resizeTextForBestFit=true;
            line.horizontalOverflow=HorizontalWrapMode.Wrap; line.verticalOverflow=VerticalWrapMode.Truncate;
            details[i]=line;
        }
        scale=0;lastRows=-1;nextDetail=0;
        LoggerInstance.Msg("WHS HUD initialized");
    }
}