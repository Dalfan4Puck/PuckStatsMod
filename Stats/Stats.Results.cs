using System;
using System.Collections.Generic;
using System.Linq;
using Codebase;
using ModServerConfig = StatsTooltip.Configs.ServerConfig;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        // Podium, a direct reset and a return to warmup all close the same
        // match. Only a failed writer should get a second chance at reset.
        private static bool finished, retryExport;
        private static GameResult finalResult;
        // Export-only. Puck already integrates distance during physics steps.
        // Shifts use the scoreboard clock, which can differ at the horn.
        private sealed class IceTime {
            internal bool HasNative, HasShifts;
            internal double Distance, GoalieDistance, GoalieSeconds, GoalieControl;
            internal int GoaliePasses;
            internal void AddNative(RoleStatistics skater, RoleStatistics goalie) {
                double g = goalie?.distanceSkated ?? 0;
                double s = skater?.distanceSkated ?? 0;
                if (s >= 0 && g >= 0 && !double.IsInfinity(s+g)) {
                    HasNative = true;
                    Distance += s+g;
                    GoalieDistance += g;
                }
                GoalieSeconds += goalie?.timeOnIce ?? 0;
            }
            internal void AddShift(bool goalie, double seconds) {
                if (seconds <= 0) return;
                if (!HasShifts) GoalieSeconds = 0;
                HasShifts = true;
                if (goalie) GoalieSeconds += seconds;
            }
        }
        private static Dictionary<string, double> finalPoints;

        private static string EndFlags() {
            const string schema = "feeds1|zones1|spans1|goals1";
            if (finalResult == null) return schema;
            return schema + "|winner=" + finalResult.winningTeam + "|blue=" + finalResult.blueScore +
                "|red=" + finalResult.redScore + (finalResult.forfeit ? "|forfeit" : "");
        }

        private static void FinishGame(bool podium) {
            if (finished && (podium || !retryExport)) return;
            bool natural = podium || finished;
            finished = true;
            retryExport = true;
            var result = ExportGameStats();
            retryExport = result.Failed;
            if (podium) {
                // Small games with exports disabled by the server limit
                // still have a podium. Recorded games use their actual box.
                if (finalPoints == null) {
                    var (goal, team) = Result();
                    var points = new Dictionary<string,double>();
                    foreach (Player p in PlayerRegistry.GetPlayers()) {
                        if (p && PlayerUtils.IsPlayingTeam(p.Team) && !string.IsNullOrEmpty(p.SteamId))
                            points[p.SteamId] = PlayerRating(p, goal, team, true);
                    }
                    SetStars(points, true);
                }
                AnnounceStars();
            }
            if (result.Saved) {
                string ended = natural ? "Game ended." : "Game ended early.";
                AnnounceResult($"{ended} Stats exported - {result.Detail}");
            }
        }

        private static void AnnounceResult(string message) {
            var chat = StatsLive.Chat;
            if (chat) chat.Server_BroadcastChatMessage(message);
        }

        private static void AnnounceStars() {
            var parts = new List<string>(3);
            for (int rank = 1; rank <= 3; ++rank) {
                string id = _stars[rank];
                if (string.IsNullOrEmpty(id)) continue;
                Player player = PlayerRegistry.GetPlayerBySteamId(id);
                if (player) parts.Add($"{GetStarMedalGlyph(rank)} {player.Username}");
                SafeSendDataToAll(STAR, $"{id};{rank}");
                LogStar(id, rank);
            }
            if (parts.Count != 0) AnnounceResult(string.Join(", ", parts));
        }

        private static LockDictionary<int, string> SetStars(Dictionary<string,double> points, bool publish) {
            var stars = publish ? _stars : new LockDictionary<int,string>();
            var best = points.OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal).Take(3);
            int rank = 0;
            foreach (var entry in best) stars[++rank] = entry.Key;
            while (rank < 3) stars[++rank] = "";
            if (publish) finalPoints = points;
            return stars;
        }

        // A manual snapshot must not insert a whistle into the live play,
        // alter the server's final ratings or prevent the natural export.
        private static (bool Saved, bool Failed, string Detail) ExportGameStats(bool forceExport = false) {
            int before = _playByPlayEvents.Count;
            try {
                Control.Flush(Time.timeAsDouble);
                var activity = new ExportActivity();
                float latest = 0;
                int period = 1;
                bool hasEnd = false;
                // 1.38 stored both battle participants in the main list. Keep
                // counting them, without letting telemetry qualify a short game.
                foreach (var row in _playByPlayEvents.Concat(battleRows)) {
                    // A provisional block can be reclassified in place.
                    if (row.Retracted || row.EventType == PlayByPlayEventType.StickCheck) continue;
                    if (row.EventType == PlayByPlayEventType.GameEnd) { hasEnd = true; continue; }
                    activity.Record(row.PlayerSteamId);
                    latest = Math.Max(latest, row.ExportTime);
                    period = Math.Max(period, row.Period);
                }
                int uniquePlayerCount = activity.Players;
                int eventCount = activity.Events;
                bool meetsCriteria = !ModServerConfig.EnableExportLimit || activity.MeetsLimit;
                if (eventCount == 0 || !meetsCriteria) {
                    string reason = eventCount == 0 ? "No recorded plays" :
                        $"{uniquePlayerCount} unique players (need 8+), {eventCount} events (need 300+)";
                    Logging.Log("Export skipped. " + reason, ModServerConfig);
                    return (false, false, reason);
                }
                if (!hasEnd) {
                    var end = new PlayByPlayEvent {
                        EventId = _nextPlayByPlayEventId, EventType = PlayByPlayEventType.GameEnd,
                        Period = Math.Max(period, GetCurrentPeriod()), GameTime = Math.Max(latest, GetCurrentGameTime()),
                        PlayerSteamId = "", PlayerName = "", PlayerPosition = "", Team = "",
                        Zone = EventZone.Neutral, Outcome = "end", Flags = "",
                        TeamInPossession = _currentTeamInPossession == PlayerTeam.None ? "" : _currentTeamInPossession.ToString(),
                        CurrentPlayInPossession = _currentPlayInPossession.ToString(),
                        ScoreState = GetScoreState(PlayerTeam.None), Timestamp = DateTime.UtcNow
                    };
                    CaptureTeamRosterData(end);
                    _playByPlayEvents.Add(end);
                    if (!forceExport) ++_nextPlayByPlayEventId;
                }
                var (goal, winner) = Result(mark: true);
                if (!forceExport && !string.IsNullOrEmpty(goal)) LogGWG(goal);
                if (string.IsNullOrEmpty(_currentGameReferenceId))
                    _currentGameReferenceId = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
                string name = WriteGameStats(goal, winner, !forceExport, uniquePlayerCount, eventCount);
                if (name != null) return (true, false, name);
            } catch (Exception ex) {
                Logging.LogError("Stats export failed. " + ex, ModServerConfig);
            } finally {
                if (forceExport && _playByPlayEvents.Count > before &&
                    _playByPlayEvents[before].EventType == PlayByPlayEventType.GameEnd)
                    _playByPlayEvents.RemoveAt(before);
            }
            return (false, true, "Could not save all files. Check the server log.");
        }
    }
}
