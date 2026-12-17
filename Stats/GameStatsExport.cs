using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace StatsTooltip {
    // Synchronous, export-only projection of Puck B1572. No per-tick work or retained Unity objects.
    internal static class GameStatsExport {
        internal static void Write(string prefix, string gameReferenceId, string modVersion,
            bool isSnapshot, GameResult result, List<PlayerResult> rows) {
            if (rows.Count == 0) throw new InvalidDataException("Puck's match registry is empty.");
            var players = new List<object>(rows.Count);
            int blue = 0, red = 0;
            foreach (var row in rows) {
                // Puck's total helpers assume both role records exist.
                var skater = row.skater ?? new SkaterStatistics();
                var goalie = row.goalie ?? new GoalieStatistics();
                int totalGoals = skater.goals + goalie.goals;
                if (row.team == PlayerTeam.Blue) blue += totalGoals;
                if (row.team == PlayerTeam.Red) red += totalGoals;
                players.Add(new {
                    row.steamId, team = row.team.ToString(), totalGoals,
                    totalAssists = skater.primaryAssists + skater.secondaryAssists +
                        goalie.primaryAssists + goalie.secondaryAssists,
                    totalShotsOnGoal = skater.shotsOnGoal + goalie.shotsOnGoal,
                    skater, goalie
                });
            }
            // Use the official result for forfeits and goals with no credited skater.
            var json = JsonConvert.SerializeObject(new {
                source = "game", capturedAtUtc = DateTime.UtcNow.ToString("O"),
                gameReferenceId, modVersion, isSnapshot,
                resultSource = result == null ? "playerTotals" : "gameResult",
                winningTeam = result != null ? result.winningTeam.ToString() :
                    blue > red ? "Blue" : red > blue ? "Red" : "",
                blueScore = result?.blueScore ?? blue, redScore = result?.redScore ?? red,
                forfeit = result?.forfeit ?? false, players
            }, Formatting.None);

            // Publish complete files only. A natural finish can replace a manual snapshot.
            string path = prefix + "_gamestats.json";
            string temp = path + ".tmp";
            try {
                File.WriteAllText(temp, json);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            } finally {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
    }
}
