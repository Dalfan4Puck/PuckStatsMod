using System;
using System.Globalization;
using System.IO;
using StatsTooltip;
using UnityEngine;

// Score isolated decisions, not a reconstruction of unsampled physics steps.
// Incoming and outgoing target flags come from Puck running in solo Practice.
// There are no archive stat labels or visual decisions in the input.
internal static class ReviewCases {
    internal static void Run(string input, string output) {
        int n = 0;
        using var writer = new StreamWriter(output);
        writer.WriteLine("id,kind,decision");
        foreach (var line in File.ReadLines(input)) {
            var f = line.Split('\t');
            float Number(int i) => float.Parse(f[i],CultureInfo.InvariantCulture);
            bool Flag(int i) => f[i] == "1";
            Vector3 Vector(int i) => new(Number(i),Number(i+1),Number(i+2));
            bool yes;
            switch(f[1]) {
                case "block":
                    var incoming = new ShotFlight();
                    incoming.Start("attacker",1,0);
                    if (Flag(13)) incoming.Release("attacker");
                    yes = incoming.CanBlock(Number(14)) && ScoringRules.Block(true,Flag(2),Flag(3));
                    break;
                case "save":
                    yes = Flag(2) && !Flag(4) &&
                        (ScoringRules.StopConfirmed(Number(5),Flag(6),Flag(7),Flag(8)) ||
                         ScoringRules.StopConfirmed(Number(9),Flag(10),Flag(11),Flag(12)));
                    break;
                case "receive":
                    // Conditional on a valid cross-player feed. No native control
                    // callbacks are invented when evaluating the first-touch rule.
                    yes = ScoringRules.Receive(false,false,ContactRules.Redirection(Vector(2),Vector(5)));
                    break;
                case "challenge":
                    var c = new StickChallenge();
                    c.Gain("c",0);
                    c.Touch("d",false,true,Number(11));
                    yes = ContactRules.Dislodge(Vector(2),Vector(5),Vector(8)) &&
                        c.Disrupted("d",Number(11),Flag(12));
                    if (Flag(13)) c.Touch("other",true,true,Number(11)+.001);
                    yes = yes && !Flag(14) && c.Confirm("c","d",Number(11)+Number(15));
                    break;
                default: throw new InvalidDataException("Unknown review kind");
            }
            writer.WriteLine(f[0]+","+f[1]+","+(yes ? "1":"0"));
            ++n;
        }
        Console.WriteLine("REVIEW "+n+" sampled decisions");
    }
}
