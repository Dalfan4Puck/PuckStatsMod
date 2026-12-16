using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using StatsTooltip;

internal static class ReplayClocks {
    private record Mark(int Draw,int Period,string Kind,int Frame,int Order,float Old,float Time);
    internal static void Run(string input,string output) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        using var writer=new StreamWriter(output);
        writer.WriteLine("game,draw,period,kind,frame,order,old,observed,ordered,sourceGameTime");
        int games=0,events=0;
        foreach(var group in File.ReadLines(input).Select(v=>v.Split('\t')).GroupBy(v=>v[0])) {
            var clock=new PlayClock();
            var rows=new List<Mark>();
            int draw=0,period=0;
            double previous=-1;
            foreach(var v in group) {
                int tick=int.Parse(v[1]);
                double now=double.Parse(v[2]);
                string kind=v[3];
                if(now<previous) throw new Exception("Backwards replay");
                previous=now;
                if(kind=="start"||kind=="tick") {
                    period=int.Parse(v[4]);
                    clock.Observe(period,int.Parse(v[5]),now);
                    if(kind=="tick")continue;
                    ++draw;
                }
                if(kind=="stop"){clock.Freeze(now);continue;}
                rows.Add(new Mark(draw,period,kind,tick,rows.Count,clock.Read(now),clock.EventTime(now)));
            }
            float last=-1;
            int index=0;
            foreach(var (r,time) in ExportOrder.Timeline(rows,x=>x.Period,x=>x.Time,x=>x.Order,x=>false,x=>x.Draw,clock)){
                if (r.Order!=index++||time<last) throw new Exception("Lost chronological order "+group.Key);
                var extra=PlayClock.Original(r.Time,time);
                float recovered=extra==""?time:float.Parse(extra);
                if(Math.Abs(recovered-r.Time)>.0006f)throw new Exception("Clock round trip");
                writer.WriteLine($"{group.Key},{r.Draw},{r.Period},{r.Kind},{r.Frame},{r.Order},{r.Old:F4},{r.Time:F4},{time:F3},{extra}");
                ++events;
                last=time;
            }
            if(index!=rows.Count)throw new Exception("Incomplete playback");
            ++games;
        }
        Console.WriteLine($"CLOCK {games} games {events} events");
    }
}
