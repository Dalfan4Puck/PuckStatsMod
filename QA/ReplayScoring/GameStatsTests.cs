using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using StatsTooltip;

static class GameStatsTests {
    public static void Run() {
        static void Check(bool ok, string label) {
            if (!ok) throw new Exception(label);
            Console.WriteLine("PASS  " + label);
        }
        string folder = Directory.CreateTempSubdirectory("puck-comparison-").FullName;
        try {
            const string reference = "20261213_040706";
            string prefix = Path.Combine(folder, "Test_" + reference), file = prefix + "_gamestats.json";
            string official = prefix + "_stats.json", plays = prefix + "_playbyplay.csv";
            File.WriteAllText(official,"official");
            File.WriteAllText(plays,"plays");
            var rows = new List<PlayerResult> {
                new PlayerResult { steamId = "001", team = PlayerTeam.Blue,
                    skater = new SkaterStatistics { goals=1, primaryAssists=1, shotsOnGoal=2,
                        faceoffsWon=3, blockedShots=4, distanceSkated=51.25f, hits=2 },
                    goalie = new GoalieStatistics { secondaryAssists=1, shotsOnGoal=1, saves=7, goalsAgainst=1 } },
                new PlayerResult { steamId = "001", team = PlayerTeam.Red, skater=null, goalie=null }
            };
            void Write(bool snapshot, GameResult result) =>
                GameStatsExport.Write(prefix, reference, "2.08", snapshot, result, rows);
            Write(true,null);
            var game = JObject.Parse(File.ReadAllText(file));
            var p = game["players"][0];
            Check((string)game["gameReferenceId"]==reference && (string)game["source"]=="game" &&
                (string)game["modVersion"]=="2.08" && (bool)game["isSnapshot"] &&
                (string)game["resultSource"]=="playerTotals" && (string)game["winningTeam"]=="Blue",
                "native comparison preserves game key and identifies provisional scores");
            Check((string)p["steamId"]=="001" && (int)p["totalGoals"]==1 && (int)p["totalAssists"]==2 &&
                (int)p["totalShotsOnGoal"]==3 && (int)p["skater"]["faceoffsWon"]==3 &&
                (int)p["goalie"]["saves"]==7 && (float)p["skater"]["distanceSkated"]==51.25f,
                "Puck skater and goalie splits and combined totals");
            Check((string)game["players"][1]["team"]=="Red" && (int)game["players"][1]["totalGoals"]==0,
                "team switch and missing roles stay distinct");
            Write(false,new GameResult { winningTeam=PlayerTeam.Red, blueScore=1, redScore=3, forfeit=true });
            game = JObject.Parse(File.ReadAllText(file));
            Check(!(bool)game["isSnapshot"] && (bool)game["forfeit"] && (int)game["redScore"]==3 &&
                (string)game["winningTeam"]=="Red" && (string)game["resultSource"]=="gameResult",
                "final forfeit replaces snapshot with official result");
            Check(Directory.GetFiles(folder).Length==3 && File.ReadAllText(official)=="official" &&
                File.ReadAllText(plays)=="plays", "comparison leaves both authoritative files intact");
            Directory.CreateDirectory(file+".tmp");
            try { Write(true,null); throw new Exception("blocked write succeeded"); }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            Check(JToken.DeepEquals(game,JObject.Parse(File.ReadAllText(file))),"failed comparison preserves previous complete file");
            rows.Clear();
            try { Write(false,null); throw new Exception("empty registry exported"); }
            catch (InvalidDataException) { }
        } finally {
            Directory.Delete(folder,true);
        }
    }
}
