using System;
using System.Collections.Generic;

internal sealed class Counter {
    public const double Seconds = 5;
    public int Hits { get; private set; }
    public double Total { get; private set; }
    public int Crits { get; private set; }
    public double CritDamage { get; private set; }
    public bool Visible { get; private set; } = true;
    public bool Expanded { get; private set; }
    public bool Paused { get; private set; }
    public int Mode { get; private set; }
    public bool TrackHistory => Mode==0 || Mode==1;
    public bool TrackFocus => Mode==0 || Mode==2;
    public string ModeName => Mode switch { 1=>"HISTORY",2=>"FOCUS",3=>"BASIC",_=>"BOTH" };
    bool hasDetail, recordHistory;
    public bool Breakdown { get; private set; }
    public bool Single { get; private set; }
    public double Poise { get; private set; }
    public double Stagger { get; private set; }
    public double Rune { get; private set; }
    public double Dot { get; private set; }
    // DamageSchool numeric values in experimental 36823. Unrecognized types stay visible.
    readonly double[] byType=new double[10], byTypeCrit=new double[10];
    double runeCrit,dotCrit;
    static readonly (int id,string name)[] types={ (6,"Shock"),(9,"Physical"),(4,"Fire"),(5,"Cold"),(7,"Plague"),(1,"Bleed"),(0,"Other") };
    public double School(int id) => byType[id];
    public void ToggleVisibility(bool down) {
        if (down && !toggleHeld) {
            // Compact -> pinned details -> hidden -> compact. Never reset data.
            if (!Visible) { Visible=true; Expanded=false; }
            else if (!Expanded) Expanded=true;
            else { Visible=false; Expanded=false; }
        }
        toggleHeld=down;
    }
    public void Configure(string[] prefs) {
        bool hist=TrackHistory, focusEnabled=TrackFocus, breakdown=Breakdown, expanded=Expanded;
        foreach (var line in prefs) {
            int sep=line.IndexOf('=');
            if (sep<=0 || !bool.TryParse(line.Substring(sep+1).Trim(),out bool enabled)) continue;
            switch(line.Substring(0,sep).Trim().ToLowerInvariant()) {
                case "history": hist=enabled;break;
                case "focus": focusEnabled=enabled;break;
                case "breakdown": breakdown=enabled;break;
                case "expanded": expanded=enabled;break;
                case "runesonly": if(Single!=enabled){Single=enabled;ClearAll();}break;
                case "paused": if(Paused!=enabled){Paused=enabled;if(!finished)Clear();bar=0;pending.Clear();}break;
            }
        }
        Restore((hist?0:2)+(focusEnabled?0:1),expanded);
        Breakdown=breakdown;
    }
    public void Restore(int mode, bool expanded) {
        if (mode<0 || mode>3) return;
        bool hadFocus=TrackFocus;
        Mode=mode;
        Expanded=expanded; Breakdown=false;
        if (!finished) hasDetail=false;
        if (hadFocus!=TrackFocus) LostFocusSource();
        if (!TrackHistory) { history.Clear(); recordHistory=false; }
    }
    private double end;
    private bool finished, toggleHeld;
    readonly HashSet<(int, int, ulong, int, int, ulong)> seen = new();
    // Prediction and confirmation can straddle the five-second boundary.
    const double ReplayGrace=1.0;
    readonly Dictionary<(int, int, ulong, int, int, ulong),double> tail = new();
    readonly List<(double Damage,bool Critical)> history = new(6);
    public IReadOnlyList<(double Damage,bool Critical)> History => history;

    static string Num(double? n) {
        if (!n.HasValue) return "-";
        double v=n.Value, abs=Math.Abs(v);
        var ci=System.Globalization.CultureInfo.InvariantCulture;
        if(abs>=999500000) return (v/1e9).ToString("0.#",ci)+"B";
        if(abs>=999500) return (v/1e6).ToString("0.#",ci)+"M";
        if(abs>=9999.5) return (v/1e3).ToString("0.#",ci)+"k";
        return v.ToString(abs>=100?"0":"0.#",ci);
    }
    bool gainAvailable=true;
    public void GainUnavailable() { gainAvailable=false; gains.Clear(); }
    string CostLine() {
        if (!FocusValid) return "Focus|--";
        string right=Expanded ? "Net cost " : "Net ";
        if (!gainAvailable) return $"Focus  -{Num(Spent)}  +--|{right}--";
        return $"Focus  -{Num(Spent)}  +{Num(Recovered)}|{right}{Num(Net)}";
    }
    string GainLine() {
        if (!gainAvailable) return "Focus on hit   --";
        string total=Recovered>0 ? "+"+Num(Recovered) : "--";
        string suffix=capped ? "   FULL" : "";
        if(runeTicks.Count==0) return "Focus on hit    "+total+suffix;
        double hit=RuneGain;
        if (hit==Recovered) return "Rune hit Focus   "+total+suffix;
        return "Rune hit "+(hit>0 ? "+"+Num(hit) : "--")+"   Hits "+total+suffix;
    }
    public const int MaxRows=18;
    static string Amount(double n) => n.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture);
    static string Average(double? n) => n?.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture) ?? "--";
    static string Split(string name,double total,double critical) =>
        $"{name}|{Amount(Math.Max(0,total-critical))}|{Amount(critical)}";
    public string[] Lines(double now) {
        if (Paused || Hits==0) return Array.Empty<string>();
        var lines=new List<string>(Expanded?MaxRows:2);
        if (TrackHistory || Breakdown) {
            if (Expanded) {
                lines.Add("Damage|Non-crit|Crit");
                lines.Add($"Hits|{Hits-Crits}|{Crits}");
                lines.Add(Split("DMG",Total,CritDamage));
            } else {
                lines.Add($"Non-crit {Num(Total-CritDamage)}|Crit {Num(CritDamage)}");
            }
        }
        if (Expanded && Breakdown) {
            if (!hasDetail) lines.Add("Details from next test");
            else {
                foreach (var (id,name) in types)
                    if (byType[id]>0) lines.Add(Split(name,byType[id],byTypeCrit[id]));
                if (Rune>0) lines.Add(Split("incl. Rune",Rune,runeCrit));
                if (Dot>0) lines.Add(Split("incl. DoT",Dot,dotCrit));
                if (Poise>0 || Stagger>0) lines.Add($"Poise {Num(Poise)}|Stagger {Num(Stagger)}");
            }
        }
        if (Expanded && TrackHistory) {
            var scores=history.ConvertAll(x=>Num(x.Damage));
            lines.Add(scores.Count==0 ? "Last 5|--" : "Last 5|"+string.Join("   ",scores));
            lines.Add($"Avg / test|{Average(Mean(null))}");
            lines.Add($"Avg: No crit {Average(Mean(false))}|Avg: With crit {Average(Mean(true))}");
        }
        if (TrackFocus) {
            if (Expanded) {
                lines.Add(CostLine());
                if (Spent==0 && (FocusValid || runeTicks.Count>0)) lines.Add(GainLine());
                else lines.Add("DMG / Focus|"+(Efficiency.HasValue ? Average(Efficiency) : "--"));
            } else if (Spent==0 && (runeTicks.Count>0 || (FocusValid && Recovered>0))) lines.Add(GainLine());
            else if (FocusValid && Spent>0) lines.Add(CostLine());
        }
        return lines.ToArray();
    }
    public double? Mean(bool? crit) {
        double sum=0; int n=0;
        foreach(var entry in history) {
            if (crit.HasValue && entry.Critical != crit.Value) continue;
            sum += entry.Damage; n++;
        }
        return n>0 ? sum/n : null;
    }
    public double Left(double now) => Math.Max(0, end - now);
    public void Advance(double now) {
        if (Hits==0 || finished || now<end) return;
        lastCredit=Match(hitTicks); lastRuneCredit=Match(runeTicks);
        finished=true;
        if (!TrackHistory || !recordHistory) return;
        history.Insert(0,(Total,Crits>0));
        if (history.Count>5) history.RemoveAt(5);
    }
    // The local HUD publishes the resource before interpolation. A simultaneous
    // refund can mask part of the debit, so use the larger of the event sum and
    // observed drops, not their sum. Never treat a rising HUD as a refund.
    struct Balance {
        public double Debits, Events;
        public void Add(double delta, double cost) {
            Debits+=Math.Max(0,-delta); Events+=cost;
        }
    }
    Balance focus;
    const double CastLead=2.5;
    readonly Queue<(double Time,double Delta,double Cost)> pending = new();
    double lastValue, lastMax;
    // Pair late HUD/spend echoes across the end of one window, not across unrelated casts.
    const double EchoGrace=.12;
    double echoCost, echoUntil;
    bool echoIsHud;
    long bar;
    public bool FocusValid { get; private set; }
    public double Spent => Math.Max(focus.Debits,focus.Events);
    public double Net => Spent-Recovered;
    public double Recovered => finished ? lastCredit : Match(hitTicks);
    double lastCredit, lastRuneCredit;
    public double? Efficiency => FocusValid && Spent>0 ? Total/Spent : null;
    bool capped;
    // Events can arrive in either order. Match on the local actor and simulation tick,
    // never on the 5 s window alone. Predicted/confirmed duplicates share a key.
    readonly HashSet<(int Tick,ulong Hero)> hitTicks=new(), runeTicks=new();
    readonly Dictionary<(int Tick,ulong Hero,double Delta,double Amount),double> gains=new();
    public double RuneGain => finished ? lastRuneCredit : Match(runeTicks);
    double Match(HashSet<(int Tick,ulong Hero)> ticks) {
        double sum=0;
        foreach(var k in gains.Keys) if (ticks.Contains((k.Tick,k.Hero))) sum+=k.Delta;
        return sum;
    }
    public void Returned(double now,int tick,ulong hero,double delta,double amount,bool cancelled) {
        if (!gainAvailable || Paused || !TrackFocus || hero==0 || !double.IsFinite(amount) || !double.IsFinite(delta) || delta<=0) return;
        var key=(tick,hero,delta,amount);
        // Freeze both totals first. The same buffer can already contain the next cast.
        Advance(now);
        if (cancelled) { gains.Remove(key); return; }
        if (gains.ContainsKey(key) || (finished && hitTicks.Contains((tick,hero)))) return;
        if (gains.Count>=512) {
            if (Hits==0 || now>=end) gains.Clear();
            else return;
        }
        gains.Add(key,now);
    }
    public void LostFocusSource() {
        bar=0; pending.Clear(); echoCost=0; gains.Clear();
        if (finished && TrackFocus) return;
        hitTicks.Clear(); runeTicks.Clear(); capped=false; lastCredit=lastRuneCredit=0;
        FocusValid=false;
    }
    public void Sample(double now, double current, double max, long source) {
        if (Paused || !TrackFocus || !double.IsFinite(current) || !double.IsFinite(max) || max<=0 || source==0 || current<0) return;
        bool rebound=source!=bar || Math.Abs(max-lastMax)>.01;
        if (rebound) {
            if (Hits>0 && now<end) FocusValid=false;
            bar=source; lastMax=max; pending.Clear();echoCost=0;
        } else if (current<lastValue) Change(now,current-lastValue,0);
        if (Hits>0 && now<end && current>=max-.01) capped=true;
        lastValue=current;
    }
    public void SpendEvent(double now,double cost) {
        if (!Paused && TrackFocus && bar!=0 && cost>0 && double.IsFinite(cost) && cost<=lastMax+.01) Change(now,0,cost);
    }
    void Change(double now,double delta,double cost) {
        bool hud=delta<0;
        double debit=hud ? -delta : cost;
        if (echoCost>0 && now<=echoUntil && hud==echoIsHud && Math.Abs(debit-echoCost)<.01) {
            echoCost=0;
            return;
        }
        echoCost=0;
        if (Hits>0 && now<end) {
            focus.Add(delta,cost);
            double unmatched=hud ? focus.Debits-focus.Events : focus.Events-focus.Debits;
            if (end-now<=EchoGrace && unmatched>=debit-.001) {
                echoCost=debit; echoIsHud=!hud; echoUntil=now+EchoGrace;
            }
            return;
        }
        // A later debit must not refresh the lifetime of an earlier missed cast.
        ExpirePending(now);
        pending.Enqueue((now,delta,cost));
    }
    void ExpirePending(double now) {
        while(pending.Count>0 && now-pending.Peek().Time>CastLead) pending.Dequeue();
    }
    public void ClearAll() { Clear(); history.Clear(); }
    public void Clear() { pending.Clear(); gains.Clear(); tail.Clear(); echoCost=0; ResetWindow(); }
    void ResetWindow() {
        focus=default; FocusValid=false; capped=false; hitTicks.Clear(); runeTicks.Clear();
        lastCredit=lastRuneCredit=0;
        Hits=Crits=0; Total=CritDamage=end=0; finished=false; seen.Clear();
        Array.Clear(byType,0,byType.Length); Array.Clear(byTypeCrit,0,byTypeCrit.Length);
        Poise=Stagger=Rune=Dot=runeCrit=dotCrit=0;
    }
    public void Resolved(double now, double amount, int tick, int main, ulong victim, int school,
                         int sub, bool owned, bool taken, bool self, bool critical=false,
                         double poise=0, double stagger=0, bool rune=false, bool dot=false, bool basic=false, ulong hero=0) {
        if (Paused || !owned || !taken || self || amount <= 0 || !double.IsFinite(amount)) return;
        Advance(now);
        if (Single && (((finished || Hits==0) && !rune) || (basic && !rune && !dot))) return;
        var key=(tick,main,victim,school,sub,hero);
        bool identified=main!=0 || sub!=0;
        if (identified && tail.TryGetValue(key,out double expires) && now<=expires) return;
        if (finished) ResetWindow();
        if (identified && !seen.Add(key)) return;
        Hit(now, amount);
        if (identified && end-now<=ReplayGrace) tail[key]=now+ReplayGrace;
        if (TrackFocus && hero!=0) {
            hitTicks.Add((tick,hero));
            if (rune) runeTicks.Add((tick,hero));
        }
        if (critical && (TrackHistory || Breakdown)) { Crits++; CritDamage+=amount; }
        if (!Breakdown || !hasDetail) return;
        int bucket=school is 1 or 4 or 5 or 6 or 7 or 9 ? school : 0;
        byType[bucket]+=amount;
        if(critical) {
            byTypeCrit[bucket]+=amount;
            if (rune) runeCrit+=amount;
            if (dot) dotCrit+=amount;
        }
        if (poise>0 && double.IsFinite(poise)) Poise+=poise;
        if (stagger>0 && double.IsFinite(stagger)) Stagger+=stagger;
        if (rune) Rune+=amount;
        if (dot) Dot+=amount;
    }
    public void Hit(double now, double amount) {
        if (Paused || amount <= 0 || !double.IsFinite(amount)) return;
        Advance(now);
        if (finished) ResetWindow();
        if (Hits == 0) {
            end = now + Seconds;
            foreach(var pair in tail) if(pair.Value<now) tail.Remove(pair.Key);
            hasDetail=Breakdown; recordHistory=TrackHistory;
            foreach(var pair in gains) if (now-pair.Value>.25) gains.Remove(pair.Key);
            FocusValid=TrackFocus && bar!=0;
            capped=FocusValid && lastValue>=lastMax-.01;
            ExpirePending(now);
            focus=default;
            if(FocusValid) foreach(var entry in pending) focus.Add(entry.Delta,entry.Cost);
            pending.Clear();
        }
        Total += amount;
        Hits++;
    }
}