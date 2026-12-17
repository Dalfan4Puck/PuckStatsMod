using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using StatsTooltip;

internal static class PossessionTests {
    internal static void Run(Action<string, bool> check) {
        const PlayerTeam b = PlayerTeam.Blue, r = PlayerTeam.Red;
        PlayerTeam draw = PlayerTeam.None;
        PossessionLedger opening = null;
        opening = new PossessionLedger((id, side, seconds) => {
            if (draw == PlayerTeam.None && opening.SecuresDraw(id)) draw = side;
        });
        // NA Ranked 3126, draw 653. Puck gives Bucky a short control interval.
        opening.Touch("17", b, true, 849.683);
        opening.Touch("22", r, true, 849.803);
        opening.Gain("17", b, 850.218);
        opening.Flush(850.28);
        opening.Lose("17", 850.342, false, false, false);
        check("3126 first touch and 124 ms Blue claim leave draw open", draw == PlayerTeam.None);
        opening.Gain("22", r, 852.355);
        opening.Flush(852.485);
        check("loose time and earlier Blue control do not count for Red", draw == PlayerTeam.None);
        opening.Flush(852.565);
        check("3126 Red carry survives scoreboard reads", draw == r);
        opening.End(854.375);
        opening.Gain("blue wing", b, 855);
        opening.End(856);
        check("subsequent turnover cannot flip a decided draw", draw == r);
        draw = PlayerTeam.None;
        opening.Gain("17", b, 1);
        opening.Lose("17",1.08,false,true,false);
        opening.Touch("wing",b,true,1.15);
        opening.Gain("wing",b,1.18);
        check("quick completed outlet secures the draw for the passer's team", draw == b);
        opening.End(1.21);
        draw = PlayerTeam.None;
        opening.Gain("22",r,3);
        opening.End(3.12);
        opening.Gain("22",r,4);
        opening.End(4.12);
        check("two separate short claims and a whistle leave the draw neutral", draw == PlayerTeam.None);
        opening.Gain("wing", b, 5);
        opening.End(5.2);
        check("a winger can secure possession for the center at the threshold", draw == b);
        double individual = 0, team = 0;
        var ledger = new PossessionLedger((id, side, secs) => {
            team += secs;
            if (id != null) individual += secs;
        });
        bool Near(double x, double y) => Math.Abs(x-y)<1e-6;
        var legs=new List<(string Sender,string To,float Clock,double Seconds)>();
        double flying=0;
        var timed=new PossessionLedger((id,side,dt)=>{if(id==null)flying+=dt;},
            (from,to,side,start,span,end)=>legs.Add((from,to,start,span)));
        timed.Gain("a",b,10);
        timed.Lose("a",11,false,true,false,clock:31.5f);
        timed.Touch("b",b,true,11.4);
        timed.LooseRelease("b",b,11.5,false,true,32);
        check("an unconfirmed relay contributes no flight observation",legs.Count==0);
        timed.Touch("c",b,true,12);
        timed.Gain("c",b,12.1);
        check("relay retains both source clocks",legs.Count==2 && legs[0].Sender=="a" &&
            legs[0].To=="b" && legs[0].Clock==31.5f && legs[1].Sender=="b" && legs[1].To=="c" &&
            legs[1].Clock==32 && Near(legs[0].Seconds,.4) && Near(legs[1].Seconds,.6) && Near(flying,1));
        timed.Lose("c",13,false,true,false,clock:33);
        timed.Touch("x",r,true,13.2);
        timed.Gain("x",r,13.35);
        check("interception does not add team time",legs.Count==2 && Near(flying,1));
        void Reset() { ledger.Clear(); individual = team = 0; }
        string Pressure(bool nearby = true, double delay = .13, bool shot = false, bool stick = true,
                        bool third = false, bool loose = false) {
            var p = new PossessionLedger((_,_,_)=>{});
            p.Gain("carrier",r,0);
            p.Lose("carrier",1,shot,false,false);
            p.Touch("d",b,stick,1+delay,defenderInReach:nearby);
            if (third) p.Touch("other",r,true,1.45);
            return p.Gain("d",b,loose?4:1.8);
        }
        check("opposing stick in reach when carrier loses control", Pressure()=="carrier");
        check("a remote loose pickup cannot take a carrier's turnover",
            Pressure(false)==null && Pressure(delay:.21)==null && Pressure(loose:true)==null);
        check("no pressure credit after shot, body or third touch",
            Pressure(shot:true)==null && Pressure(stick:false)==null && Pressure(third:true)==null);
        void Pass() {
            Reset();
            ledger.Gain("a", b, 0);
            ledger.Lose("a", 1, false, true, false);
        }
        ledger.Gain("a", r, 178.526);
        ledger.Flush(179.0);
        ledger.Flush(179.0);
        ledger.Lose("a", 180.407, true, false, false);
        ledger.Touch("g", b, true, 180.65);
        ledger.Touch("d", b, true, 182.10);
        check("3126 shot and goalie outlet are not a steal", ledger.Gain("d", b, 182.566) == null);
        ledger.Lose("d",183.936,false,false,false);
        ledger.Touch("a",r,true,184.3);
        check("3126 time excludes opponent control and loose puck", Near(individual,3.251) && Near(team,3.251));

        Pass();
        ledger.Touch("c",b,true,1.8);
        check("teammate gains without takeaway", ledger.Gain("c",b,2.2)==null);
        ledger.End(3);
        check("team keeps pass flight, individuals don't",Near(team,3) && Near(individual,1.8));

        Reset();
        ledger.Gain("c", b, 35.829);
        ledger.Lose("c",36.044,false,true,false);
        ledger.Touch("rw",b,true,39.84);
        ledger.LooseRelease("rw",b,40.27,false,true);
        ledger.Touch("ld",b,true,41.77);
        ledger.Gain("ld",b,42.902);
        check("3125 relay keeps both flights without inventing wing control",
            Near(team,.215+3.796+2.632) && Near(individual,.215));

        Reset();
        ledger.LooseRelease("c",b,42.97,false,true);
        ledger.Touch("lw",b,true,45.80);
        ledger.LooseRelease("lw",b,45.82,true,true);
        check("an actual one-timer without control", Near(team,2.83) && individual==0);
        Reset();
        ledger.Gain("a",b,0);
        ledger.Touch("x",r,true,1.1);
        ledger.Shot("a");
        ledger.Lose("a",1.2,false,false,true);
        check("direct recovery after an early block preserves time without a steal",
            ledger.Gain("x",r,1.2)==null && Near(individual,1.2) && !ledger.PendingNativeTake);
        Reset();
        ledger.Gain("a",b,0);
        ledger.Shot("a");
        ledger.Touch("g",r,true,1.1);
        ledger.Lose("a",1.2,false,false,false);
        check("shot stopped before control loss stays out of the turnover totals",
            ledger.Gain("g",r,1.5,true)==null);
        Reset();
        ledger.Shot("a", stopped:true);
        ledger.LooseRelease("g",r,.25,false,true);
        ledger.Touch("g",r,true,.3);
        ledger.LooseRelease("g",r,.34,false,true);
        ledger.Gain("a",b,.35);
        ledger.Touch("g",r,true,.36);
        ledger.Lose("a",.37,false,false,false);
        check("NA 3115 Hxeats delayed 20 ms control after a save keeps the clock without a steal",
            ledger.Gain("g",r,.37,true)==null && Near(individual,.02));
        Reset();
        ledger.Shot("a", stopped:true);
        ledger.Touch("a",b,true,.2);
        ledger.Gain("a",b,.35);
        ledger.Touch("x",r,true,.36);
        ledger.Lose("a",.37,false,false,false);
        check("new attacker touch before late control opens a real rebound contest",
            ledger.Gain("x",r,.37)=="a");
        Reset();
        ledger.Shot("a", stopped:true);
        ledger.End(.1);
        ledger.Gain("a",b,2);
        check("late shot claim cannot survive a whistle", !ledger.OwnerShot);
        Pass();
        ledger.Touch("x",r,true,1.2);
        ledger.Shot("a");
        check("late block corrects a provisional feed",ledger.Gain("x",r,1.5)==null);
        Reset();
        ledger.Gain("a",b,0);
        ledger.Shot("a");
        ledger.Touch("a",b,true,.3);
        ledger.Touch("x",r,true,.4);
        ledger.Lose("a",.5,false,false,false);
        check("recovery on the original stick can start a new contest",ledger.Gain("x",r,.6)=="a");
        Pass();
        ledger.Touch("x",r,true,1.2);
        ledger.Shot("z");
        check("a separate release cannot cancel an interception",ledger.Gain("x",r,1.5)=="a");
        Pass();
        ledger.Touch("x",r,true,1.5);
        check("intercept directed pass",ledger.Gain("x",r,2)=="a");
        void MovingLane() {
            Reset();
            ledger.Gain("a",b,0);
            ledger.Lose("a",1,false,false,false);
            ledger.Touch("x",r,true,3.03);
        }
        MovingLane();
        ledger.Intercepted("a","x");
        ledger.Touch("x",r,true,3.5);
        check("Elite 694 teammate arrives in lane before controlled interception",
            ledger.Gain("x",r,3.93)=="a");
        MovingLane();
        ledger.Intercepted("z","x");
        ledger.Intercepted("a","z");
        check("another player's interception cannot validate a clearance",ledger.Gain("x",r,3.93)==null);
        MovingLane();
        ledger.Intercepted("a","x");
        ledger.Touch("y",r,true,3.25);
        check("third blade breaks the route from breakup to turnover", ledger.Gain("y",r,3.9)==null);
        MovingLane();
        ledger.Intercepted("a","x");
        check("intercepted puck stays loose too long", ledger.Gain("x",r,4.65)==null);
        MovingLane();
        ledger.Intercepted("a","x");
        ledger.Shot("a");
        check("a late shot ruling cancels the interception", ledger.Gain("x",r,3.9)==null);
        Pass();
        ledger.Touch("x",r,true,1.5);
        ledger.Gain("x",r,2);
        check("duplicate gain",ledger.Gain("x",r,2.01)==null);
        ledger.Lose("x",2.1,false,false,true);
        check("native loss survives until the next control gain",ledger.PendingNativeTake);
        check("fast return steal",ledger.Gain("a",b,2.1)=="x");
        check("native loss cannot leak to the following play",!ledger.PendingNativeTake);
        ledger.Lose("a",2.2,false,false,false);
        ledger.Touch("x",r,true,2.3);
        check("unforced clearance",ledger.Gain("x",r,2.9)==null);
        ledger.Touch("a",b,true,3);
        ledger.Lose("x",3.2,false,false,false);
        check("direct pressure",ledger.Gain("a",b,3.4)=="x");
        ledger.Touch("x",r,true,3.5);
        ledger.Lose("a",3.7,false,false,false);
        ledger.Touch("x",r,true,18.6);
        check("stale challenge",ledger.Gain("x",r,19)==null);
        Pass();
        ledger.Touch("g", r,true,1.5);
        check("goalie recovery",ledger.Gain("g",r,1.9,true)==null);
        Pass();
        ledger.Touch("x",r,false,1.2);
        ledger.Touch("c",b,true,1.5);
        check("deflection ends continuity",ledger.Gain("c",b,2)==null && team==1);
        Pass();
        ledger.Touch("x",r,true,1.2);
        ledger.Touch("y",r,true,1.3);
        check("unsettled battle",ledger.Gain("y",r,1.6)==null);
        Pass();
        ledger.Touch("c",b,true,1.5);
        ledger.End(1.6);
        ledger.Gain("c",b,30);
        ledger.Forget("c",31);
        check("phase and disconnect stop clocks",Near(team,2) && Near(individual,2) && ledger.Owner==null);
        Pass();
        ledger.Touch("a",b,true,1.2);
        check("self recovery is not a pass",ledger.Gain("a",b,1.3)==null && Near(team,1));
        Pass();
        ledger.Touch("x",r,true,1.1);
        ledger.Forget("a",1.2);
        check("no turnover after disconnect",ledger.Gain("x",r,1.4)==null);
        Reset();
        ledger.Touch("c",b,true,1);
        ledger.Touch("x",r,true,1.1);
        check("uncontrolled faceoff", ledger.Gain("x",r,1.8)==null && team==0);
        Reset();
        ledger.Gain("center",r,205.963);
        ledger.Touch("wing",b,true,206.60);
        ledger.Touch("defense",b,true,206.90);
        ledger.Lose("center",207.013,false,false,true);
        check("3122 immediate takeover belongs to actual winner",
            ledger.Gain("wing",b,207.013)=="center");
        Reset();
        ledger.Gain("d",r,483);
        ledger.Touch("lw",b,true,484.10);
        ledger.Lose("d",484.44,false,false,false);
        ledger.Touch("lw",b,true,485.37);
        ledger.Touch("lw",b,true,485.97);
        check("3122 sustained challenge",ledger.Gain("lw",b,486.371)=="d");
        Pass();
        ledger.Touch("x",r,true,1.8,false);
        check("pickup from rest",ledger.Gain("x",r,2.3)==null);
        Reset();
        ledger.Gain("a",b,0);
        ledger.Lose("a",1,false,true,false,0.5);
        ledger.Touch("x",r,true,3);
        check("past the pass lane",ledger.Gain("x",r,3.5)==null);
        Reset();
        ledger.Gain("a",b,0);
        ledger.Lose("a",1,false,false,false,moving:false);
        ledger.Touch("b",b,true,4);
        ledger.Gain("b",b,5);
        check("teammate pickup after losing a stationary puck",Near(team,1));
        check("locale-independent clock",PossessionLedger.Encode(12.34)=="12.34" &&
            PossessionLedger.TryDecode("12.34",out double p) && Near(p,12.34) &&
            PossessionLedger.TryDecode("12,34",out double q) && Near(q,12.34));
        check("reject bad clock",!PossessionLedger.TryDecode("NaN",out _) &&
            !PossessionLedger.TryDecode("-3.0",out _));
    }

    // Replay de-identified transitions using simulation seconds. Archived
    // passes and shot attempts approximate live release classification.
    internal static void Replay(string path) {
        var individual = new Dictionary<string,double>();
        double total = 0, seconds = 0;
        int pairs = 0;
        var model = new PossessionLedger((id,side,dt) => {
            total += dt;
            if (id == null) return;
            individual[id] = individual.GetValueOrDefault(id) + dt;
            seconds += dt;
        });
        foreach (string line in File.ReadLines(path)) {
            var f = line.Split('\t');
            double t = double.Parse(f[0],CultureInfo.InvariantCulture);
            string id = f[2];
            var side = f[3] == "B" ? PlayerTeam.Blue : PlayerTeam.Red;
            switch (f[1]) {
                case "touch": model.Touch(id,side,f[4]=="stick",t); break;
                case "loose": model.LooseRelease(id,side,t,f[4]=="shot",true); break;
                case "lost": model.Lose(id,t,f[4]=="shot",f[4]=="pass",f[4]=="Taken"); break;
                case "gain":
                    string previous = model.Gain(id,side,t,f[4]=="goalie");
                    if (previous!=null) {
                        pairs++;
                        if (Environment.GetEnvironmentVariable("PHL_REVIEW_PAIRS")=="1")
                            Console.WriteLine(FormattableString.Invariant($"STEAL\t{Path.GetFileName(path)}\t{t:R}\t{previous}\t{id}"));
                    }
                    break;
                case "end": model.End(t); break;
                case "expected":
                    if (Math.Abs(t-individual.GetValueOrDefault(id))>.00001)
                        throw new Exception("Controller duration mismatch " + id);
                    break;
                case "limit":
                    if (seconds > total+.00001 || total > t+.00001 || model.Owner != null)
                        throw new Exception("Possession outside live play");
                    break;
            }
        }
        Console.WriteLine(FormattableString.Invariant($"REPLAY {Path.GetFileName(path)} player={seconds:F3} team={total:F3} pairs={pairs}"));
    }
}
