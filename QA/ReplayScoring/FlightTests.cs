using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using StatsTooltip;
using UnityEngine;

internal static class FlightTests {
    internal static void Check(Action<string,bool> check) {
        SpeedDrag d = default;
        d.Observe(900,.30f,.01f);
        check("stock damping keeps native Puck paths",!d.Active);
        d.Observe(400,.30f,.01f);
        check("slow observations cannot identify a preset",!d.Active);
        d.Observe(900,.72f,.009999993f);
        check("CTU curve recognized by actual damping",d.Active);
        d.Observe(100,.30f,.01f);
        check("slow touches retain a previously identified curve",d.Active);
        d.Observe(900,.72f,.02f);
        check("nonstandard fixed step keeps native trajectories",!d.Active);
        d.Observe(900,.72f,.01f);
        d.Observe(900,.70f,.01f);
        check("unknown speed curves revert to native",!d.Active);
        check("long lane above nominal speed",SpeedDrag.TryCross(.5f,7,38,25,-9.81f,.01f,out float y,out float seconds)
            && seconds>.8f && seconds<1.2f && y>.5f && y<2.7f);
        check("no path to a plane behind the puck",!SpeedDrag.TryCross(.5f,7,38,-25,-9.81f,.01f,out _,out _));
        check("no nonexistent distant arrival",!SpeedDrag.TryCross(.5f,0,15,60,-9.81f,.01f,out _,out _));
        check("sliding puck stays on ice",SpeedDrag.TryCross(.02f,-3,34,25,-9.81f,.01f,out y,out _) && y==0);
        var front=new GoalPosts(new Vector3(-1.62f,.67f,39.846f),new Vector3(1.62f,.67f,39.846f),
            .0648f,new Vector3(0,.8f,40.25924f));
        var back=new GoalPosts(new Vector3(1.62f,.67f,-39.846f),new Vector3(-1.62f,.67f,-39.846f),
            .0648f,new Vector3(0,.8f,-40.25924f));
        check("a straight shot through the centre clears the posts",
            front.Allows(new Vector3(0,0,0),new Vector3(0,0,14)));
        Vector3 aric=new(3.375891f,.076f,37.737404f), feed=new(-9.427179f,0,12.519274f);
        check("3115 cross-crease feed reaches the rear box through the post", !front.Allows(aric,feed));
        check("the far post is tested in either direction and endpoint order",
            !back.Allows(new Vector3(-aric.x,aric.y,-aric.z),new Vector3(-feed.x,0,-feed.z)));
        check("696 same post-bound path on both sides of a goalie touch",
            !front.Allows(new Vector3(3.007554f,.67138f,39.16876f),new Vector3(-24.04107f,1.3528f,13.30006f)) &&
            !front.Allows(new Vector3(2.293102f,.70517f,39.56401f),new Vector3(-23.70478f,.9853f,13.11402f)));
        check("703 Cole Hutson shot clears the post before the deflection",
            back.Allows(new Vector3(-.592636f,.371f,-33.43046f),new Vector3(11.44871f,6.099485f,-35.26088f)));
        check("a puck already inside the goal frame need not pass it twice",
            front.Allows(new Vector3(1.616f,0,39.90f),new Vector3(-12,0,18)));
        check("grazing centre lines require the solid radius but not the full puck radius",
            !front.Allows(new Vector3(1.556f,0,38),new Vector3(0,0,20)) &&
            front.Allows(new Vector3(1.555f,0,38),new Vector3(0,0,20)));
        var rotated=new GoalPosts(new Vector3(75,.67f,-3.62f),new Vector3(75,.67f,-.38f),
            .0648f,new Vector3(75.41f,.8f,-2));
        check("translated rotated frame uses the actual net opening",
            rotated.Allows(new Vector3(68,.5f,-2),new Vector3(15,0,0)) &&
            !rotated.Allows(new Vector3(68,.5f,-.4f),new Vector3(15,0,0)));
        check("unknown geometry defers to the goal mouth",
            default(GoalPosts).Allows(aric,feed) && new GoalPosts(default,default,.0648f,aric).Allows(aric,feed));
    }

    private readonly record struct Sample(int Frames,float Y,float Vy,float Speed,float Distance,float Observed);
    internal static void Audit(string file) {
        var samples=new List<Sample>();
        var groups=new SortedDictionary<int,List<float>>();
        foreach (string row in File.ReadLines(file)) {
            var parts=row.Split('\t');
            float F(int j) => float.Parse(parts[j],CultureInfo.InvariantCulture);
            var test=new Sample((int)F(0),F(1),F(2),F(3),F(4),F(5));
            if (!SpeedDrag.TryCross(test.Y,test.Vy,test.Speed,test.Distance,-9.81f,.01f,out float predicted,out var time))
                throw new Exception("missed reachable lane");
            if (!groups.TryGetValue(test.Frames,out var values)) groups[test.Frames]=values=new List<float>();
            values.Add(Math.Abs(predicted-test.Observed));
            samples.Add(test);
        }
        if (samples.Count<100) throw new Exception("missing flight data");
        foreach(var (length,errors) in groups) {
            errors.Sort();
            float med=errors[errors.Count/2], p90=errors[errors.Count*9/10];
            Console.WriteLine(FormattableString.Invariant($"FLIGHT {length} frames n={errors.Count} median={med:F6}m P90={p90:F6}m max={errors[^1]:F6}m"));
            if (!(med<.001f && p90<.04f)) throw new Exception("flight accuracy regression");
        }
        float sum=0;
        var timer=new Stopwatch();
        for (int run=0;run<3;run++){
            timer.Restart();
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int rep=0;rep<60;rep++)
                foreach(var s in samples) {
                    SpeedDrag.TryCross(s.Y,s.Vy,s.Speed,s.Distance,-9.81f,.01f,out var y,out _);
                    sum+=y;
                }
            bytes=GC.GetAllocatedBytesForCurrentThread()-bytes;
            timer.Stop();
            Console.WriteLine(FormattableString.Invariant($"QUERY {60*samples.Count} paths {timer.Elapsed.TotalMilliseconds:F3}ms {bytes} bytes"));
            if(bytes>0)throw new Exception("flight allocations");
        }
        if(!float.IsFinite(sum))throw new Exception("nonfinite result");
    }
}
