using System;
using System.Globalization;
using System.IO;
using StatsTooltip;
using UnityEngine;

internal static class DuelTests {
    internal static void Run(Action<string,bool> check) {
        PuckDuel d = default;
        const PlayerTeam blue = PlayerTeam.Blue, red = PlayerTeam.Red;
        bool A(double t) => d.Touch("A", blue, t, default, 10);
        bool B(double t) => d.Touch("B", red, t, default, 7);
        void Pair() {
            d = default;
            A(1);
            B(1.04);
        }
        check("draw circle applies in rink-local coordinates", PuckDuel.AtDraw(new(0,2,.6f))
             && !PuckDuel.AtDraw(new(2,0,0)));
        check("same team cannot battle", !A(1) && !d.Touch("C", blue, 1.01, default, 8));
        Pair();
        check("one duel for repeated taps", d.Pending && !B(1.05) && !A(1.06) && !B(1.07));
        check("control alone cannot beat an overlapping stick", d.Decide(1.12,"B",true) == null);
        d.Release("A",1.13,default);
        check("retained hold needs separation", d.Decide(1.17,"B") == null);
        check("retained carrier wins once", d.Decide(1.34,"B") == "B" && d.Decide(1.35,"B") == null
              && !B(1.36) && !A(1.38));
        Pair();
        d.Release("A",1.06,default);
        check("challenger secures puck", d.Decide(1.15,"B",true) == "B");
        Pair();
        d.Release("B",1.07,default);
        check("original skater keeps control without new gain", d.Decide(2.3,"A") == "A");
        Pair();
        d.Release("B",1.07,default);
        d.Release("A",1.08,default);
        check("loose puck gives no retention win", d.Decide(1.55,"A") == null);
        check("late recovery excluded", d.Decide(2.2,"A",true) == null && !d.Pending);
        Pair();
        check("third player gain stays neutral", d.Decide(1.1,"C",true) == null && !d.Pending);
        Pair();
        check("third stick closes scrum", !d.Touch("C",blue,1.14,default,3) && !d.Pending);
        Pair();
        d.Interrupt(1.1);
        d.Interrupt(1.11);
        check("repeated body contacts preserve cooldown", !A(1.12) && !B(1.13));
        check("interrupted duel cannot resolve", d.Decide(1.2,"B",true) == null);
        d = default;
        A(1);
        d.Release("A",1.01,default);
        check("short local loose puck challenge", B(1.18));
        d = default;
        A(1);
        d.Release("A",1.01,default);
        check("distance rules out a pass", !d.Touch("B",red,1.14,new(3,0,0),36));
        d = default;
        A(1);
        check("hard shot excluded", !d.Touch("B",red,1.04,default,400));
        d = default;
        A(1);
        d.Release("A",1.01,default);
        check("late collection excluded", !B(1.32));
        d = default;
        A(1);
        d.Release("A",ContactRules.ReleaseStep(1.11,.10000004,.01f),default);
        check("delayed notification does not extend the challenge window",!B(1.26));
        Pair();
        d.Release("A",1.06,default);
        double lift = ContactRules.ReleaseStep(1.33,.1002,.01f);
        check("retention needs real contact or the actual time of separation",
            d.Decide(1.30,"B",false,false) == null && d.Decide(lift,"B") == null);
        d.Release("B",lift,default);
        check("physical outlet survives delayed notification",d.CleanRelease("B",lift));
        BladeWindow blade = default;
        blade.Begin(1.1,1.1);
        check("surface callback before player invalidates a mixed redirect",blade.Mixed(lift,.01f));
        blade.Begin(1.11,1.10);
        blade.Impact(1.23);
        blade.Impact(1.26);
        check("earliest board contact survives the release merge",blade.Mixed(lift,.01f));
        blade.Begin(1.11,1.10);
        blade.Impact(1.24);
        check("a bank after release still counts",!blade.Mixed(lift,.01f));
        Pair();
        d.Release("A",1.06,default);
        d.Release("B",1.06,default);
        check("simultaneous lifts prove no outlet", !d.CleanRelease("B",1.06)
              && !d.CleanRelease("A",1.06) && d.Decide(1.07,"B",true) == null);
        check("new play far away clears stale pair", !d.Touch("A",blue,1.17,new(4,0,0),16) && !d.Pending);
        Pair();
        d.Release("A",1.06,default);
        double laterNotice = ContactRules.ReleaseStep(1.16,.1,.009999993f);
        d.Release("B",laterNotice,default);
        check("an immediate and delayed report of one lift step are still simultaneous",
            !d.CleanRelease("B",laterNotice));
        Pair();
        d.Release("A",1.07,default);
        d.Release("B",1.11,default);
        check("only later release can link to the completed pass or shot",
            d.CleanRelease("B",1.11) && !d.CleanRelease("A",1.07) &&
            !d.CleanRelease("B",1.12) && !d.CleanRelease("C",1.11));
    }

    // Replay contacts are sampled at 30 Hz. Release markers and the native
    // clock alignment are approximate. Use this for review, not ground truth.
    internal static void Replay(string path, Action<string,bool> check) {
        PuckDuel d = default;
        int opened = 0, resolved = 0;
        string owner = null, stamp = null;
        bool draw = false;
        foreach (string line in File.ReadLines(path)) {
            var f = line.Split('\t');
            float F(int i) => float.Parse(f[i], CultureInfo.InvariantCulture);
            double t = double.Parse(f[1], CultureInfo.InvariantCulture);
            string kind = f[2], id = f[3];
            var point = new Vector3(F(4), F(5), F(6));
            var winner = d.Decide(t, kind == "gain" ? id : owner, kind == "gain");
            if (winner != null) {
                Console.WriteLine($"WIN {stamp} {winner} {kind} {f[1]}");
                resolved++;
            }
            switch (kind) {
                case "reset": owner = null; d = default; draw = true; break;
                case "gain": owner = id; draw = false; break;
                case "loss": owner = null; break;
                case "lift":
                case "pass":
                case "shot":
                    d.Release(id,t,point);
                    if (kind != "lift" && d.CleanRelease(id,t)) {
                        Console.WriteLine($"WIN {stamp} {id} {kind} {f[1]}");
                        d.Stop(t);
                        resolved++;
                    }
                    break;
                case "break": d.Interrupt(t); break;
                default:
                    if (draw && PuckDuel.AtDraw(point)) break;
                    draw = false;
                    if (d.Touch(id, kind == "B" ? PlayerTeam.Blue : PlayerTeam.Red, t, point, F(7))) {
                        stamp = $"{f[0]} {f[1]} {d.First} {d.Second}";
                        Console.WriteLine($"OPEN {stamp}");
                        opened++;
                    }
                    break;
            }
        }
        check($"sampled replay review {opened} duels, {resolved} decisions",
              opened > 0 && resolved > 0 && resolved <= opened);
    }
}
