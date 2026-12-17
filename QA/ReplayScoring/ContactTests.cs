using System;
using System.Diagnostics;
using System.Globalization;
using StatsTooltip;
using UnityEngine;

internal static class ContactTests {
    private static readonly Vector3 Incoming = new(-4.484f,.816f,-9.219f);
    private static readonly Vector3 Departing = new(-12.791f,1.208f,2.758f);
    private static readonly Vector3 Impulse = new(.912f,0,-1.861f);

    internal static void Run(Action<string,bool> check) {
        check("3122 only a close push still far from goal can be reviewed",
            ContactRules.ClosePush(7/30d,1.5f*1.5f,6.15f*6.15f,12.26f,3.03f) &&
            !ContactRules.ClosePush(.251,1f,38,12,3) &&
            !ContactRules.ClosePush(.2,4f,38,12,3) &&
            !ContactRules.ClosePush(.2,1f,144,12,3) &&
            !ContactRules.ClosePush(.2,1f,4,2,3) &&
            !ContactRules.ClosePush(.2,1f,38,9,1.5f));
        check("a brush following the poke cannot include a new trap or turn",
            ContactRules.Glance(new(-10.29f,.25f,17.75f),new(-9.38f,.07f,22.6f)) &&
            !ContactRules.Glance(new(10,0,0),new(7.9f,0,0)) &&
            !ContactRules.Glance(new(10,0,0),new(10,0,3)) &&
            !ContactRules.Glance(new(10,0,0),new(-10,0,0)));
        const float old = 100f;
        var lag = ContactRules.ReleaseAge(old,100.1f);
        check("contact merge preserves physical release",Math.Abs(lag-.1)<.0001 &&
              Math.Abs(ContactRules.ReleaseClock(10f,11.045f,lag)-10.945f)<.001);
        check("delayed notification never moves before its own touch",
              ContactRules.ReleaseClock(10.999f,11.02f,.1)==10.999f);
        check("duplicate same-step and nonphysical release times",
              ContactRules.ReleaseAge(101,100)==0 && ContactRules.ReleaseAge(0,100)==0);
        // NA 3126 at 45.8s. Most of the change was the puck hitting the ice.
        Vector3 falling=new(-4.137f,-11.692f,-11.092f),rolling=new(-3.953f,-.024f,-10.503f);
        check("3126 t1374 landing cannot complete a pass",
              (falling-rolling).sqrMagnitude>100 && ContactRules.Redirection(falling,rolling)==0);
        check("3115 t35912 redirect before delayed release and goalie contact",
              ContactRules.Redirection(new(12.071f,0,2.174f),new(-13.615f,3.836f,-32.975f))>4);
        check("694 t13606 first touch into a blocked attempt",
              ContactRules.Redirection(new(-3.168f,0,2.411f),new(-12.925f,3.164f,-21.623f))>4);
        check("slow trap and immediate acceleration",
              ContactRules.Redirection(new(4,0,0),default)>0 && ContactRules.Redirection(default,new(0,0,4))>0);
        check("fast straight-line decay is no redirect",
              ContactRules.Redirection(new(0,0,35),new(0,0,32))==0);
        check("3126 t14418 opposing stick knocks a controlled puck loose",
              ContactRules.Dislodge(Incoming,Departing,Impulse));
        check("694 t5897 a clean release passes a defender at 33 m/s",
              !ContactRules.Dislodge(new(-33.366f,5.165f,-4.811f),new(-31.652f,4.289f,-4.564f),default));
        check("no defender credit for another collider's work",
              !ContactRules.Dislodge(Incoming,Departing,default));
        var c=new StickChallenge();
        c.Gain("wing",478.863);
        c.Touch("wing",true,true,480.567);
        c.Touch("center",false,true,480.60);
        check("3126 t14418 check without recovery",
              c.Disrupted("center",480.60,true) && c.Confirm("wing","center",480.759));
        check("multiple colliders are a single disruption", !c.Disrupted("center",480.61,true));
        check("no check at a later unconnected loss", !c.Confirm("wing","center",481));
        c.Touch("second",false,true,480.63);
        check("3122 t6207 ambiguous challenger",!c.Confirm("wing","center",480.759));
        c.Touch("wing",true,true,481);
        c.Touch("center",false,true,481.1);
        c.Disrupted("center",481.1,false);
        c.Touch("wing",true,true,481.13);
        check("carrier recovers before losing control",!c.Confirm("wing","center",481.2));
        c.Touch("center",false,true,481.15);
        check("second graze cannot reuse first challenge", !c.Confirm("wing","center",481.16));
        c.Disrupted("center",481.15,false);
        c.Touch("body",false,false,481.16);
        check("body interruption",!c.Confirm("wing","center",481.17));
        c.Gain("wing",482);
        c.Touch("other",false,true,482.6);
        check("no check on a late release",!c.Disrupted("other",482.6,false));
        c.Gain("wing",483);
        c.Lift("wing",484);
        c.Touch("other",false,true,484.01);
        check("held stick qualifies at lift",c.Disrupted("other",484.01,false) && c.Confirm("wing","other",484.12));
        c.Gain("receiver",484.2);
        check("new controller resets attribution",!c.Confirm("wing","other",484.21));
        c.Gain("wing",485);
        c.Touch("other",false,true,486);
        c.Lift("wing",486.01);
        check("carrier leaves a sustained contact during the defender's push",
            c.Disrupted("other",486.04,false) && c.Confirm("wing","other",486.1));
        c.Gain("wing",487);
        c.Touch("other",false,true,488);
        c.Lift("wing",488.11);
        check("a much later lift cannot certify the challenger",
            !c.Disrupted("other",488.12,false));
        var ledger=new PossessionLedger((_,_,_)=>{});
        ledger.Gain("carrier",PlayerTeam.Blue,1);
        ledger.Touch("poke",PlayerTeam.Red,true,1.1);
        ledger.Touch("body",PlayerTeam.Red,false,1.15);
        ledger.Lose("carrier",1.2,false,false,false);
        check("incidental body deflection voids old challenger",
              ledger.Gain("poke",PlayerTeam.Red,1.5)==null);
        var prior=CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture=new CultureInfo("de-DE");
        string control=ControlInterval.Csv("sample",4,1,2.125f,2.625f,.5176,"Blue","A","Taken");
        var flightRow=ControlInterval.Csv("sample",5,1,2.625f,3.2f,.5784,"Blue","A","",
            type:"teamtravel",to:"B").Split(',');
        var shiftRow=ControlInterval.Csv("sample",6,1,4,10.75f,6.75,"Red","C","",
            type:"shift",position:"G").Split(',');
        check("measured travel carries both ids and leaves native control empty",flightRow.Length==36 &&
            flightRow[8]=="teamtravel" && flightRow[11]=="end=3.200|ms=578|to=B" &&
            flightRow[21]=="A" && flightRow[33]=="");
        check("goalie interval is separate from control",shiftRow.Length==36 && shiftRow[8]=="shift" &&
            shiftRow[5]=="" && shiftRow[16]=="G" && shiftRow[21]=="C" && shiftRow[33]=="");
        CultureInfo.CurrentCulture=prior;
        string[] cols=control.Split(',');
        check("control spans leave the optional clock empty",cols.Length==36 && cols[35]=="" &&
              cols[3]=="2.125" && cols[8]=="control" && cols[11]=="end=2.625|ms=518" &&
              cols[21]=="A" && cols[33]=="1" && cols[34]=="Taken");
        Console.WriteLine("CONTROL sample bytes "+System.Text.Encoding.UTF8.GetByteCount(control));
    }

    public static void Benchmark() {
        const int N = 1000000;
        long start=0, allocated=0;
        int accepted=0;
        var clock=new Stopwatch();
        for (int k=0;k<5;k++) {
            accepted=0;
            start=GC.GetAllocatedBytesForCurrentThread();
            clock.Restart();
            for (int i=0;i<N;i++) {
                var c=new StickChallenge();
                c.Gain("a",i);
                c.Touch("b",false,true,i+.12);
                if (ContactRules.Dislodge(Incoming,Departing,Impulse) &&
                    c.Disrupted("b",i+.12,false) && c.Confirm("a","b",i+(i%2==0?.2:.5))) accepted++;
            }
            clock.Stop();
            allocated=GC.GetAllocatedBytesForCurrentThread()-start;
            if (accepted!=N/2) throw new Exception("benchmark branch missing");
            if (k>1) Console.WriteLine($"CHECK {N} challenged possessions {clock.Elapsed.TotalMilliseconds:F3}ms {allocated} bytes");
        }
        var a=new Vector3(4,0,0);
        var b=new Vector3(1,0,0);
        var push=new Vector3(-.15f,0,0);
        for(int k=0;k<4;k++) {
            accepted=0;
            start=GC.GetAllocatedBytesForCurrentThread();
            clock.Restart();
            for(int i=1;i<=N;i++) {
                var e=new CheckEvidence();
                e.Contact("a",i);
                e.Observe("a",i,.01f,-1,.375f,a,b,default,true);
                e.Observe("a",i,.01f,-1,.375f,a,b,push,false);
                e.Observe("a",i+.01,.01f,-1,.375f,a,b,push,false);
                if(e.Observe("a",i+.02,.01f,-1,.375f,a,b,push,false))accepted++;
            }
            clock.Stop();
            allocated=GC.GetAllocatedBytesForCurrentThread()-start;
            if(accepted!=N)throw new Exception("lost sustained impulse");
            if(k>0)Console.WriteLine($"GRIP {N} three-step checks {clock.Elapsed.TotalMilliseconds:F3}ms {allocated} bytes");
        }
    }
}
