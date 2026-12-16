using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEngine;
using StatsTooltip;

internal static class GripTests {
    internal static void Check(Action<string,bool> check) {
        var e = new CheckEvidence();
        Vector3 a=new(4,0,0), b=new(1,0,0), j=new(-1.12f,0,0);
        bool Contact(string id,double step) {
            e.Contact(id,step);
            return e.Observe(id,step,.01f,-1,.375f,a,b,default,true);
        }
        bool Push(string id, double step, float x=-1.12f, double surface=-1) =>
            e.Observe(id,step,.01f,surface,.375f,a,b,new(x,0,0),false);
        check("stick impulse can precede the official contact",
              !Push("a",1) && Contact("a",1) && !Push("a",1));
        check("stick impulse can follow the official contact",
              !Contact("b",2) && Push("b",2) && !Push("b",2));
        check("different stick never satisfies the window",
              !Push("a",3) && !Contact("b",3) && !Push("a",3.01));
        check("a previous impulse cannot arm a delayed touch",
              !Push("a",4) && !Contact("a",4.01));
        check("one continuous blade can deliver a gradual check",
              !Contact("a",5) && !Push("a",5,-.2f) && !Push("a",5.01,-.1f) &&
              Push("a",5.02,-.2f) && !Push("a",5.02));
        check("a missed physics step breaks continuity",
              !Contact("a",6) && !Push("a",6,-.1f) && !Push("a",6.02));
        check("a surface breaks a pending challenge",
              !Contact("a",7) && !Push("a",7,-.1f) && !Push("a",7.01,-1.12f,7.01));
        check("surface after the first contact and before a later collision",
              !Contact("a",7.5) && !Push("a",7.5,-.1f) && !Push("a",7.51,-1.12f,7.5));
        check("a carrier touch discards a pending challenger",
              !Contact("a",8) && !Push("a",8,-.2f) && !Contact("b",8.01) && !Push("a",8.02));
        check("opposite impulses cancel on the same blade",
              !Contact("a",9) && !Push("a",9,-.2f) && !Push("a",9.01,.3f));
        e=default;
        bool Delay(double start,int count) {
            Contact("a",start);
            for (int n=0;n<count;n++)
                if (Push("a",start+.01*n,-.01f))throw new Exception("tiny push");
            return Push("a",start+.01*count);
        }
        check("the same 50 ms window applies at long uptime",Delay(160000,5) && !Delay(160010,6));
        check("fast pass slowing down may not turn into a check",
            !e.Observe("a",15,.01f,-1,.375f,new(23,0,1),b,default,true) &&
            !Push("a",15) && !Push("a",15.01));
        check("puck landing, weak and sideways forces cannot earn a check",
            !ContactRules.Dislodge(a,b,new(0,-2,0)) &&
            !ContactRules.Dislodge(a,b,new(.12f,0,0)) &&
            !ContactRules.Dislodge(a,b,new(.17f,0,1)));
        check("credit depends on magnitude along the change and the puck's mass",
            ContactRules.Dislodge(a,b,j) && ContactRules.Dislodge(a,b,-j) &&
            !ContactRules.Dislodge(a,b,j,1.2f) && !ContactRules.Dislodge(a,b,j,0) &&
            !ContactRules.Dislodge(a,new(-12,0,0),j));
        check("trial 149 blade slows the puck over two steps",
            ContactRules.Dislodge(new(-11.89f,0,0),new(-6.80f,0,.44f),new(1.35f,0,.23f)));
        OverlapRelease Pair(double end,double rival,bool reversed,Vector3 finish,Vector3 middle) {
            OverlapRelease x=new();
            x.Begin(5000);
            if (reversed) x.Lift(true,5000+end,default,finish,5.5f);
            x.Lift(false,5000+rival,default,middle,5.2f);
            if (!reversed) x.Lift(true,5000+end,default,finish,5.5f);
            return x;
        }
        var shot=new Vector3(-3.1f,2.4f,20);
        var before=new Vector3(-4.4f,1.8f,16.9f);
        foreach(bool backwards in new[]{false,true}) {
            var x=Pair(.17,.03,backwards,shot,before);
            check("3126 qslvr finishes after Bucky, reversed callbacks "+backwards,
                x.Candidate(true,-1,.01f) && x.Clock==5.5f && (x.Velocity-shot).sqrMagnitude==0);
            check("overlap cannot carry through a bank",!x.Candidate(true,5000.12,.01f));
            check("3126 Chitman and Force have no clear shooter",
               !Pair(.1,.07,backwards,new(-6.5f,10.5f,-17.1f),new(-6.6f,11,-17.4f)).Candidate(false,-1,.01f));
            check("694 PrayForLeslie finishes through a poke",Pair(.10,.04,backwards,
                new(-12.5f,4.8f,-31.9f),new(-14.7f,6.3f,-37.5f)).Candidate(true,-1,.01f));
            check("earlier, equal and expired lifts cannot restore the shooter",
                !Pair(.02,.03,backwards,shot,before).Candidate(true,-1,.01f) &&
                !Pair(.03,.03,backwards,shot,before).Candidate(true,-1,.01f) &&
                !Pair(.41,.25,backwards,shot,before).Candidate(true,-1,.01f));
            check("overlap requires a firm release",!Pair(.03,.02,backwards,a,b).Candidate(true,-1,.01f));
        }
    }

    internal static void Replay(string path,string dest) {
        var contacts=new Dictionary<string,List<(int step,bool official,Vector3 before,Vector3 after,Vector3 impulse)>>();
        foreach (var line in File.ReadLines(path)) {
            var f=line.Split('\t');
            if (!contacts.TryGetValue(f[0],out var list)) contacts[f[0]]=list=new();
            if (f[1]=="-1") continue;
            float N(int k)=>float.Parse(f[k],CultureInfo.InvariantCulture);
            Vector3 V(int k)=>new(N(k),0,N(k+1));
            list.Add((int.Parse(f[1]),f[2]=="1",V(3),V(5),V(7)));
        }
        using var output=new StreamWriter(dest);
        output.WriteLine("id,first,reverse");
        foreach (var pair in contacts) {
            int Simulate(bool early) {
                var e=new CheckEvidence();
                int first=-1;
                foreach(var r in pair.Value) {
                    double time=5000+r.step*.01;
                    void Apply(bool touch) {
                        if(touch)e.Contact("a",time);
                        if(!e.Observe("a",time,.01f,-1,.375f,r.before,r.after,
                              touch?default:r.impulse,touch))return;
                        if(first>=0) throw new Exception("duplicate in "+pair.Key);
                        first=r.step;
                    }
                    if(early && r.official) Apply(true);
                    Apply(false);
                    if(!early && r.official) Apply(true);
                }
                return first;
            }
            int first=Simulate(true),other=Simulate(false);
            if(first!=other)throw new Exception("callback order "+pair.Key);
            output.WriteLine($"{pair.Key},{first},{other}");
        }
        Console.WriteLine("GRIP "+contacts.Count+" trials, both callback orders");
    }
}
