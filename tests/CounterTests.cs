using System;
class CounterTests {
 static void Check(bool ok,string test){if(!ok)throw new Exception(test);Console.WriteLine("OK: "+test);}
 static void HistoryTests(){
 var c=new Counter();
 c.Resolved(1,42,1,1,1,2,1,true,true,false,false);
 c.Resolved(1.1,22,2,1,1,1,2,true,true,false,true);
 c.Resolved(1.1,22,2,1,1,1,2,true,true,false,true);
 c.Resolved(1.2,400,3,1,1,1,3,false,true,false,true);
 c.Advance(5.9);Check(c.History.Count==0,"ignore unfinished window");
 c.Advance(6);c.Advance(6.1);
 Check(c.History.Count==1 && c.Total==64 && c.Crits==1 && c.CritDamage==22,"commit only once; filter crit duplicates");
 c.Clear();c.Hit(10,232);c.Hit(15,279);c.Advance(20);
 Check(c.History.Count==3 && c.History[0].Damage==279 && c.Mean(null)==(64+232+279)/3.0 && c.Mean(false)==255.5 && c.Mean(true)==64,"three averages, split entire attempts not individual crits");
 c.Hit(25,1);c.Clear();c.Advance(31);Check(c.History.Count==3,"discard incomplete attempts on manual reset");
 for(int i=1;i<=5;i++)c.Hit(32+6*i,i*10);
 c.Advance(70);Check(c.History.Count==5 && c.Mean(null)==30 && c.Mean(true)==null && c.History[4].Damage==10,"last five, empty group is not zero");
 c.ClearAll();Check(c.History.Count==0 && c.Total==0,"reset whole comparison");
 }
 static void FocusTests(){
 var c=new Counter();
 c.Sample(0,100,150,1);c.Sample(.2,110,150,1);
 c.Sample(5,60,150,1);c.Sample(5.2,62,150,1);c.Hit(6,250);
 c.Sample(6.6,70,150,1);c.Sample(6.8,70,150,1);
 Check(c.Spent==50 && c.Recovered==0 && c.Net==50 && c.Efficiency==5,"pre-hit spend without passive regen credit; gross efficiency");
 c.Sample(11,99,150,1); c.Sample(12,45,150,1);
 Check(c.Spent==50 && c.Net==50 && c.Total==250,"LAST is immutable after window ends");
 c.Hit(13,54); Check(c.Spent==54 && c.Recovered==0 && c.Efficiency==1,"next cast keeps cost after previous LAST");
 c.Sample(14,32,150,1);c.Sample(15,120,150,1);
 Check(c.Spent==67 && c.Recovered==0 && c.Net==67,"multiple costs: ignore unrelated HUD increase");
 c.Clear();c.Sample(20,30,150,1);c.Hit(25,4);
 Check(c.Spent==0 && c.Efficiency==null,"stale pre-hit cost and divide by zero");
 c.Clear();c.Sample(30,40,150,1);c.Clear();c.Hit(30.01,50);
 Check(c.Recovered==0 && c.Spent==0,"reset forgets pending events");
 c.Sample(30.2,77,190,1);c.Sample(30.3,22,190,2);
 Check(!c.FocusValid,"ignore cap change or UI rebind during measurement");
 c.Clear();c.Sample(35,25,190,2);c.Hit(35.02,4);
 Check(c.FocusValid && c.Recovered==0,"HUD-only gain before hit ignored");
 c.Sample(36,24,190,2); c.SpendEvent(36.01,4); c.Advance(41);
 Check(c.Spent==4 && c.Recovered==0 && c.Net==4,"spend signal accounts for simultaneous regen, not counted twice");
 var missing=new Counter();missing.Hit(12,45);Check(!missing.FocusValid && missing.Efficiency==null,"no value without Focus data");
 var regen=new Counter();regen.Sample(0,20,150,1);
 for(int i=1;i<=100;i++)regen.Sample(i*.02,20+i,150,1);
 regen.Sample(2.05,70,150,1);regen.Hit(2.5,50);
 Check(regen.Spent==50 && regen.Recovered==0,"pre-cast idle regen cannot leak into a later debit");
 }
 static void Modes(){
 var c=new Counter();
 c.Hit(10,110); c.Advance(16); c.Configure(new[]{"History=true","Focus=false","Breakdown=false","Expanded=true"});
 Check(c.TrackHistory && !c.TrackFocus && c.Expanded && c.Total==110,"history only; keep LAST");
 c.Sample(17,100,150,1);c.Hit(18,30);c.Advance(23);Check(!c.FocusValid && c.History.Count==2,"disabled focus skips data");
 c.Configure(new[]{"History=false","Focus=true","Breakdown=false"});
 Check(!c.TrackHistory && c.TrackFocus && c.History.Count==0,"focus only and forget previous series");
 c.Sample(30,75,150,1);c.Sample(31,35,150,1);c.Resolved(32,200,1,1,1,1,1,true,true,false,true);c.Advance(38);
 Check(c.Spent==40 && c.History.Count==0 && c.Crits==0,"disabled history and crit");
 c.Configure(new[]{"History=false","Focus=false","Breakdown=false"});Check(!c.TrackFocus && !c.TrackHistory,"basic only");
 c.Configure(new[]{"History=true","Focus=true"});Check(c.TrackFocus && c.TrackHistory,"back to both");
 c.Hit(45,200);c.Advance(51);c.Configure(new[]{"Paused=true"});c.Hit(53,50);c.Sample(53,1,150,1);
 Check(c.Paused && c.Hits==1 && c.Total==200 && c.History.Count==1 && c.Visible,"pause keeps finished result and stops recording");
 c.Configure(new[]{"Paused=false"});c.Hit(54,50);c.Advance(60);Check(!c.Paused && c.History.Count==2,"resume without stale focus");
 c.ClearAll();Check(c.History.Count==0,"clear history");
 var restore=new Counter();restore.Restore(2,true);Check(restore.Expanded && !restore.TrackHistory && restore.TrackFocus,"restore settings");
 }
 static void PanelTests(){
 var c=new Counter();
 Check(c.Lines(0).Length==0,"default compact panel");
 c.Restore(0,true);c.Sample(.2,120,160,1);c.Sample(.8,80,160,1);
 c.Resolved(1,100,1,1,1,2,1,true,true,false,true);c.Sample(2,90,160,1);c.Advance(6);
 string report=string.Join("|",c.Lines(6));Console.WriteLine(report);
 Check(report.Contains("Hits|0|1") && report.Contains("DMG|0|100") && report.Contains("Focus  -40  +0|Net cost 40") && report.Contains("2.5"),"averages and focus in correct order");
 c.Restore(1,true);Check(!string.Join(" ",c.Lines(6)).Contains("Focus") && c.History.Count==1,"history only");
 c.Restore(2,true);Check(c.Lines(6).Length==2 && string.Join(" ",c.Lines(6)).Contains("--"),"focus only, no stale data");
 c.Restore(3,true);Check(c.Lines(6).Length==0,"basic mode keeps no detail rows");
 c.Restore(0,true);for (int i=1;i<=5;i++)c.Hit(i*6,999999999+i);
 c.Advance(37);Check(c.Lines(37).Length<=8 && c.Lines(37)[3].Length<=37,"limit row width");
 }
 static void BreakdownTests(){
 var c=new Counter();
 c.Resolved(1,20,1,1,1,6,0,true,true,false,false,8,2,true,false);
 Check(!c.Breakdown && c.Poise==0 && c.Stagger==0 && c.Rune==0,"optional breakdown really disabled");
 c.Configure(new[]{"Breakdown=true","Expanded=true"});
 Check(c.Breakdown && c.Hits==1 && c.Total==20 && string.Join(" ",c.Lines(1)).Contains("next"),"Breakdown preserves existing result until next window");
 c.Clear();
 c.Resolved(2,42,1,1,1,6,0,true,true,false,false,8,2,true,false);
 c.Resolved(2,42,1,1,1,6,0,true,true,false,false,8,2,true,false);
 c.Resolved(2.4,22,2,1,1,9,1,true,true,false,true,1,2,true,false);
 c.Resolved(3,10,3,3,1,6,0,true,true,false,false,0,0,false,true);
 Check(c.School(6)==52 && c.School(9)==22 && c.Rune==64 && c.Dot==10 && c.Poise==9 && c.Stagger==4 && c.Total==74,"source subtotals do not double count");
 c.Advance(10);Check(c.Lines(10).Length<=Counter.MaxRows && string.Join(" ",c.Lines(10)).Contains("Shock"),"bounded detail panel");
 c.Configure(new[]{"Breakdown=false"});Check(!c.Breakdown && c.Total==74,"turning off details preserves last total");
 c.Configure(new[]{"RunesOnly=true"});Check(c.Single && c.Hits==0,"arm one cast");
 c.Resolved(12,1,20,2,1,9,0,true,true,false,false,0,0,false,false,true);
 Check(c.Hits==0,"skip basic while armed");
 c.Resolved(12,42,21,3,1,6,0,true,true,false,false,0,0,true,false);
 c.Resolved(12.1,23,22,4,1,6,0,true,true,false,false,0,0,false,true);
 c.Resolved(13,1,23,5,1,9,0,true,true,false,false,0,0,false,false,true);
 c.Resolved(18,999,24,6,1,9,0,true,true,false,false,0,0,true,false);
 Check(c.Hits==1 && c.Total==999 && c.History.Count==1 && c.History[0].Damage==65,"rune-only starts automatically after LAST");
 c.Clear();Check(c.Single && c.Hits==0 && c.History.Count==1,"re-arm and retain single cast history");
 }
 static void HideKeyTest(){
 var c=new Counter();c.Configure(new[]{"Breakdown=true"});c.Hit(10,72);
 Check(c.Visible && !c.Expanded,"starts compact");
 c.ToggleVisibility(true);c.ToggleVisibility(true);c.ToggleVisibility(false);
 Check(c.Visible && c.Expanded && c.Lines(10).Length>=8 && c.Lines(10).Length<=Counter.MaxRows,"first press pins all details, no repeat while held");
 c.Advance(10.8);Check(c.Expanded,"details stay after release");
 c.ToggleVisibility(true);c.ToggleVisibility(false);
 Check(!c.Visible && !c.Paused,"second press hides the whole HUD without pausing");
 c.Hit(11,28);c.Advance(16);c.ToggleVisibility(true);c.ToggleVisibility(false);
 Check(c.Visible && !c.Expanded && c.History.Count==1 && c.Total==100,"third press restores basic and keeps data collected while hidden");
 c.Clear();c.Sample(20,40,120,4);c.Resolved(21,80,72,1,2,6,0,true,true,false,rune:true,hero:12);
 c.Sample(21.1,54,120,4);c.Returned(21.1,72,12,12,52,false);c.Advance(27);
 Check(c.Lines(27).Length==2 && c.Lines(27)[1].Contains("+12") && !c.Lines(27)[1].Contains("+14"),"compact gain without any extra key");
 c.ToggleVisibility(true);var all=string.Join(" ",c.Lines(27));Check(all.Contains("Avg") && all.Contains("Shock") && all.Contains("Focus"),"details after next press");
 }
 static void FreeTests(){
 var c=new Counter(); c.Restore(0,true);
 c.Sample(0,40,120,4);
 c.Returned(.96,70,12,10,50,false);
 c.Returned(.96,70,13,48,90,false);
 c.Sample(.96,50,120,4);
 c.Resolved(1,63,70,1,1,6,0,true,true,false,rune:true,hero:12);
 c.Resolved(1,23,70,1,1,1,1,true,true,false,rune:true,hero:12);
 c.Returned(1.02,70,12,10,50,false);
 c.Returned(1.03,71,12,9,59,false);
 c.Sample(1.1,59,120,4);c.Sample(2,61,120,4);
 c.Advance(6);var line=c.Lines(6)[^1];Console.WriteLine(line);
 Check(c.Spent==0 && c.Efficiency==null && c.RuneGain==10 && c.Recovered==10,"same-tick gain excludes unrelated regen, other heroes and duplicates");
 Check(line.Contains("Rune hit Focus") && line.Contains("+10") && !line.Contains("+21") && c.Lines(6).Length==8,"zero-cost rune replaces empty ratio, same height");
 c.Returned(7,70,12,15,76,false);Check(c.RuneGain==10,"late gains do not change LAST");
 c.Clear();c.Resolved(8,63,88,2,1,6,1,true,true,false,rune:true,hero:12);
 c.Returned(8.02,88,12,5,66,false);c.Returned(8.05,88,12,4,70,false);
 Check(c.RuneGain==9,"two distinct gains in one tick");
 c.Returned(8.06,88,12,4,70,true);Check(c.RuneGain==5,"discard cancelled gains");
 c.Clear();c.Resolved(12,80,90,8,2,6,0,true,true,false,rune:true,hero:12);c.Sample(12.1,65,120,4);
 Check(!c.Lines(13)[^1].Contains("+4") && c.Lines(13)[^1].Contains("--"),"do not label passive regen as a rune award");
 c.Clear();c.Sample(18,120,120,4);c.Clear();c.Resolved(20,25,101,9,4,6,2,true,true,false,rune:true,hero:12);
 Check(c.Lines(21)[^1].Contains("FULL"),"at cap, warn about lost gains");
 c.Restore(1,true);c.Returned(21,101,12,20,99,false);Check(c.RuneGain==0 && c.Lines(21).Length==6,"no rune gain tracking in history-only mode");
 }
 static void CritReadability(){
 var c=new Counter();c.Configure(new[]{"Breakdown=true","Expanded=true"});
 int start=1; foreach(int d in new[]{134,92,235,103}) { c.Hit(start,d); start+=6; }
 c.Advance(24);c.Sample(24,125,170,7);c.Sample(24.1,25,170,7);
 c.Resolved(25,379,11,101,2,6,0,true,true,false,true,2.4,35,true,false);
 c.Resolved(25,379,11,101,2,6,0,true,true,false,true,2.4,35,true,false);
 c.Resolved(25.1,24,12,101,2,6,1,true,true,false,false,0,0,true,true);
 c.Sample(26,30,170,7);c.Advance(31);
 string result=string.Join(";",c.Lines(31)); Console.WriteLine("SCREEN "+result);
 Check(result.Contains("Damage|Non-crit|Crit") && result.Contains("Hits|1|1") && result.Contains("DMG|24|379"),"403: clear normal and critical totals and counts");
 Check(result.Contains("Shock|24|379") && result.Contains("Rune|24|379") && result.Contains("DoT|24|0"),"element and source split, overlapping tags do not inflate total");
 Check(!result.Contains("Fire") && !result.Contains("Bleed") && !result.Contains("*"),"no irrelevant zero rows or ambiguous stars");
 Check(result.Contains("Avg / test") && result.Contains("With crit") && result.Contains("No crit") && result.Contains("193.4") && result.Contains("141"),"separate average tests from critical damage");
 Check(c.Total==403 && c.History.Count==5,"combined total is independent of typed rows");
 c.ToggleVisibility(true); c.ToggleVisibility(false);c.ToggleVisibility(true);c.ToggleVisibility(false);
 Check(!c.Expanded && c.Lines(31)[0].Contains("Non-crit 24") && c.Lines(31)[0].Contains("Crit 379"),"compact split visible");
 c.ToggleVisibility(true);c.Clear();c.Resolved(40,57,15,2,1,9,0,true,true,false);
 string noCrit=string.Join(";",c.Lines(40));
 Check(noCrit.Contains("Hits|1|0") && noCrit.Contains("DMG|57|0") && noCrit.Contains("Physical|57|0"),"normal-only window resets the crit column");
 c.Clear();c.Resolved(48,22,16,3,1,6,0,true,true,false,true);
 Check(string.Join(";",c.Lines(48)).Contains("DMG|0|22"),"crit-only window resets normal column");
 }
 static void InnateRegression(){
 var c=new Counter();c.Restore(0,true);
 c.Sample(0,125,170,7); c.SpendEvent(.1,50); c.Sample(.11,75,170,7);
 c.Resolved(.4,403,71,8,2,6,0,true,true,false,rune:true,hero:12);
 for(int i=1;i<=5;i++)c.Sample(.41+i*.9,75+i,170,7);
 c.Advance(6);Console.WriteLine("INNATE: "+string.Join(";",c.Lines(6)));
 Check(c.Spent==50 && c.Recovered==0 && c.Net==50,"50 spent plus passive 5 must stay 50, not 45");
 Check(!string.Join(" ",c.Lines(6)).Contains("+5") && c.Lines(6)[^2].Contains("Net cost 50"),"passive credit never displayed as a refund");
 c.ToggleVisibility(true);c.ToggleVisibility(false);c.ToggleVisibility(true);c.ToggleVisibility(false);
 Check(c.Lines(6)[^1].Contains("Net 50") && !c.Lines(6)[^1].Contains("+5"),"compact net excludes innate");
 c.Clear();c.Sample(7,150,170,7);c.Clear();c.SpendEvent(8,100);c.Sample(8.1,50,170,7);
 c.Returned(8.21,100,12,12,62,false);c.Returned(8.22,100,12,12,62,false);
 c.Resolved(8.23,100,100,7,9,6,0,true,true,false,rune:true,hero:12);
 c.Resolved(8.24,100,100,7,9,1,1,true,true,false,rune:true,hero:12);
 c.Sample(8.25,62,170,7);c.Sample(9,67,170,7);
 c.Returned(9,101,12,5,67,false);c.Returned(9,100,14,5,67,false);
 Check(c.Spent==100 && c.Recovered==12 && c.Net==88 && c.Efficiency==2,"100 spend, +12 hit, +5 regen => net 88; dedup and reject other hero");
 c.Returned(9.1,100,12,12,62,true);Check(c.Recovered==0 && c.Net==100,"cancelled credit no longer reduces cost");
 c.Clear();c.Sample(10,73,170,7);c.Clear();c.Resolved(11,42,110,1,1,6,0,true,true,false,hero:12);
 c.Returned(11,110,12,12,85,false);c.Sample(11.1,85,170,7);c.Sample(12,90,170,7);
 Check(c.Recovered==12 && c.Net== -12 && c.RuneGain==0,"ordinary attack still restores 12, not 17");
 c.Clear();c.SpendEvent(21,50);c.Sample(21.1,40,170,7);c.Resolved(21.3,25,200,9,1,6,0,true,true,false,rune:true,hero:12);
 c.Returned(21.4,200,12,5,45,false);c.Sample(21.4,45,170,7);c.Advance(27);
 Check(c.Recovered==5 && c.Net==45,"keep a real 5-point refund");
 c.Returned(28,200,12,5,45,true);Check(c.Net==45,"late cancellation cannot change LAST");
 c.Clear();c.Sample(30,75,170,7);c.SpendEvent(31,50);c.Sample(31.1,25,170,7);
 c.Resolved(31.2,100,300,9,1,6,2,true,true,false,rune:true,hero:12);
 c.Sample(31.4,28,170,7);c.Returned(31.4,300,12,0,28,false);c.Returned(31.4,300,12,-50,28,false);
 Check(c.Net==50 && c.Recovered==0,"ignore zero and debit notifications even on matching tick");
 c.Returned(31.5,300,12,12,40,false);c.Returned(31.6,300,12,12,40,false);
 c.Advance(37);Check(c.Recovered==12 && c.Net==38,"real returns below threshold survive capped regen");
 c.GainUnavailable(); Check(!c.Lines(37)[^1].Contains("Net 38") && c.Lines(37)[^1].Contains("--"),"no invented net when credit hook fails");
 }
 static void BoundaryTests(){
 var c=new Counter();
 c.Sample(0,150,170,1);c.SpendEvent(.1,50);c.Sample(.13,100,170,1);
 c.SpendEvent(2.2,25);c.Sample(2.21,75,170,1);c.Hit(3.2,90);
 Check(c.Spent==25,"a later cast cannot extend an expired pre-hit cost");
 c.Clear();c.SpendEvent(4,20);c.Sample(4.01,55,170,1);c.SpendEvent(4.6,15);c.Sample(4.61,40,170,1);c.Hit(5,90);
 Check(c.Spent==35,"two valid pre-hit installments must both count");
 }
 static void CreditBoundaryTests(){
 var c=new Counter();c.Sample(0,20,150,1);
 c.Resolved(1,42,100,10,2,6,0,true,true,false,rune:true,hero:12);
 c.Returned(1.02,100,12,10,30,false);c.Advance(6);
 c.Returned(6.1,110,12,12,42,false);c.Returned(6.12,110,12,12,42,true);
 Check(c.Recovered==10 && c.RuneGain==10,"pending cancellation leaves previous LAST untouched");
 c.Resolved(6.15,63,110,11,2,6,0,true,true,false,rune:true,hero:12);
 Check(c.Recovered==0 && c.RuneGain==0,"cancel a predicted credit between windows before the new hit");
 c.Returned(6.17,110,12,5,35,false);c.Advance(11.15);
 Check(c.Recovered==5,"new valid credit after cancellation");
 c.Returned(11.2,110,12,5,35,true);Check(c.Recovered==5,"closed credit stays immutable");
 c.Returned(11.23,120,12,4,39,false);c.Resolved(11.24,15,120,12,3,6,0,true,true,false,rune:true,hero:12);
 Check(c.Recovered==4,"legitimate return can precede next hit");
 }
 static void DeliveryTests(){
 var c=new Counter();
 c.Resolved(0,30,1,1,1,6,0,true,true,false,hero:7);
 c.Resolved(4.99,90,25,20,1,6,4,true,true,false,true,hero:7);
 c.Resolved(5.01,90,25,20,1,6,4,true,true,false,true,hero:7);
 Check(c.Total==120 && c.Hits==2 && c.Left(5.1)==0 && c.History.Count==1,"delayed duplicate must not open next window");
 c.Resolved(5.03,20,26,21,1,6,0,true,true,false,hero:7);
 c.Resolved(5.04,90,25,20,1,6,4,true,true,false,true,hero:7);
 Check(c.Total==20 && c.Hits==1,"late replay cannot pollute the next cast");
 c.Resolved(5.05,90,25,20,2,6,4,true,true,false,true,hero:7);
 c.Resolved(5.06,90,25,20,1,5,4,true,true,false,true,hero:7);
 Check(c.Total==200 && c.Hits==3,"distinct victims and elements survive replay guard");
 c.Clear();c.Resolved(5.08,90,25,20,1,6,4,true,true,false,true,hero:7);
 Check(c.Hits==1 && c.Total==90,"explicit reset clears recent deliveries");
 }
 static void DoubleCharge(){
 foreach(bool eventFirst in new[]{true,false}) {
 var c=new Counter();c.Sample(0,120,160,1);c.Hit(0,20);
 if(eventFirst)c.SpendEvent(4.99,50);else c.Sample(4.99,70,160,1);
 c.Advance(5);Check(c.Spent==50,"first signal charged before boundary");
 if(eventFirst)c.Sample(5.01,70,160,1);else c.SpendEvent(5.01,50);
 c.Hit(5.1,100);Check(c.Spent==0,"paired debit crossing window cannot charge twice");
 c.SpendEvent(5.3,50);c.Sample(5.31,20,160,1);Check(c.Spent==50,"independent later cast still counted");
 }
 var f=new Counter();f.Sample(0,100,150,1);f.SpendEvent(.1,50);f.Sample(.2,50,150,1);
 f.Resolved(1,80,40,1,1,6,0,true,true,false,rune:true,hero:7);f.Returned(1.02,40,7,5,55,false);f.Advance(6);f.LostFocusSource();
 Check(f.FocusValid && f.Recovered==5 && f.Net==45,"HUD teardown preserves finished result");
 f.Hit(7,22);Check(!f.FocusValid,"no stale HUD after teardown");
 }
 static void Main(){
 DoubleCharge();
 DeliveryTests();
 CreditBoundaryTests();
 BoundaryTests();
 InnateRegression();
 var full=new Counter();full.Configure(new[]{"History=true","Breakdown=true","Expanded=true","Focus=true"});
 foreach(int school in new[]{1,4,5,6,7,9,0}) {
  full.Resolved(1,111,12,10,1,school,0,true,true,false,true,1,1,true,true);
  full.Resolved(1,222,12,10,1,school,1,true,true,false,false,1,1,false,true);
 }
 full.Advance(7);var fullRows=full.Lines(7);
 Check(fullRows.Length==Counter.MaxRows && fullRows[2]=="DMG|1554|777", "all seven types stay within panel bounds");
 Check(Array.Exists(fullRows,x=>x=="incl. Rune|0|777") && Array.Exists(fullRows,x=>x=="incl. DoT|1554|777"),"overlapping slices are labeled as included");
 Console.WriteLine("WORST "+string.Join(";",fullRows));
 CritReadability();
 var auto=new Counter(); auto.Configure(new[]{"History=true","Breakdown=true","Expanded=false","Focus=true"});
 auto.Sample(1,42,100,1);auto.Resolved(1.05,31,9,1,1,6,0,true,true,false,rune:true,hero:7);auto.Sample(1.2,62,100,1);auto.Returned(1.2,9,7,20,62,false);
 Check(auto.Lines(7).Length==2 && auto.Lines(7)[1].Contains("+20"),"auto gain for free runes");
 auto.ToggleVisibility(true); auto.ToggleVisibility(false);Check(auto.Lines(7).Length==10,"all stats pinned");
 auto.ToggleVisibility(true);Check(!auto.Visible,"hide pinned view");
 FreeTests();
 HideKeyTest();
 BreakdownTests();
 PanelTests();
 Modes();
 FocusTests();
 HistoryTests();
 var c=new Counter();
 c.Hit(0,0);c.Hit(1,-5);Check(c.Hits==0,"ignore misses");
 c.Hit(5,120);c.Hit(5,45);c.Hit(9.999,70);
 Check(c.Hits==3 && c.Total==235,"simultaneous hits and delayed tick");
 Check(c.Left(30)==0 && c.Total==235,"hold result until next attack");
 c.Hit(10,100);Check(c.Total==100 && c.Hits==1,"window ends exactly after 5s, not 5s from last hit");
 c.Clear();Check(c.Total==0 && c.Hits==0,"manual reset");
 c.Hit(11,28);Check(c.Left(12)==4 && c.Total==28,"next hit starts window");
 c.Clear();
 c.Resolved(30, 43.5, 1, 21, 2, 1, 0, true, true, false);
 c.Resolved(30, 43.5, 1, 21, 2, 1, 0, true, true, false);
 c.Resolved(30, 21.75, 1, 21, 2, 1, 1, true, true, false);
 c.Resolved(30, 43.5, 1, 21, 3, 1, 0, true, true, false);
 Check(c.Hits==3 && c.Total==108.75,"dedupe repeated delivery, keep siblings and other targets");
 c.Resolved(31, 123, 2, 22, 1, 1, 0, true, true, true);
 c.Resolved(31, 123, 2, 22, 2, 1, 0, false, true, false);
 c.Resolved(31, 123, 2, 22, 3, 1, 0, true, false, false);
 Check(c.Hits==3,"discard incoming, non-local or blocked hits");
 c.Resolved(35, 29, 1, 21, 2, 1, 0, true, true, false);
 Check(c.Hits==1 && c.Total==29,"new measurement clears deduplication");
 c.ToggleVisibility(true);c.ToggleVisibility(true);Check(c.Visible && c.Expanded && c.Total==29,"no repeat on hold");
 c.ToggleVisibility(false);c.ToggleVisibility(true);Check(!c.Visible && c.Hits==1,"hide without reset");
 }
}