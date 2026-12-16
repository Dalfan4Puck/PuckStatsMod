using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        // Order gameplay and physics callbacks together without a sample loop.
        private static int captureOrder, drawNumber;
        private static PlayByPlayEvent rosterSnapshot;
        private static double rosterStep;
        private static PlayerTeam rosterSide;
        private static readonly RosterGroup[] lines = {
            new RosterGroup(CsvEscape), new RosterGroup(CsvEscape), new RosterGroup(CsvEscape),
            new RosterGroup(CsvEscape), new RosterGroup(CsvEscape), new RosterGroup(CsvEscape)
        };

        private sealed class ControlEvent : PlayByPlayEvent {
            internal double Started, Duration;
            internal float Until;
            internal string To;
            internal ShiftClock.Stint Shift;
        }
        private static readonly List<ControlEvent> intervals = new List<ControlEvent>();
        private static readonly List<ControlEvent> shiftRows = new List<ControlEvent>();
        private static readonly List<ControlEvent> travelRows = new List<ControlEvent>();
        private static ControlEvent currentInterval;

        private static void BeginInterval(string id, PlayerTeam side, bool goalie) {
            CloseInterval("Replaced");
            currentInterval = new ControlEvent {
                EventType = PlayByPlayEventType.Control,
                PlayerPosition = goalie ? "G" : "S",
                PlayerSteamId = id, Team = side == PlayerTeam.Blue ? "Blue" : "Red",
                Period = GetCurrentPeriod(), GameTime = GetCurrentGameTime(), Started = Time.timeAsDouble
            };
            intervals.Add(currentInterval);
        }

        private static float CloseInterval(string reason) {
            if (currentInterval == null) return 0;
            currentInterval.Until = GetCurrentGameTime();
            currentInterval.Duration = Time.timeAsDouble - currentInterval.Started;
            currentInterval.LossReason = reason;
            float closed = currentInterval.Until;
            currentInterval = null;
            return closed;
        }

        // Only confirmed team time is recorded, once, at the point of credit.
        // A one-touch relay can confirm an earlier leg after the puck moves on.
        private static void RecordTravel(string sender, string receiver, PlayerTeam side, float start, double duration, double end) {
            float until = GetCurrentGameTime() - (float)System.Math.Max(0,Time.timeAsDouble - end);
            travelRows.Add(new ControlEvent {
                EventType = PlayByPlayEventType.TeamTravel,
                PlayerSteamId = sender, Team = side == PlayerTeam.Blue ? "Blue" : "Red", To = receiver,
                Period = GetCurrentPeriod(), GameTime = start, Until = until, Duration = duration
            });
        }

        private static void ResetObservations(bool keepTotals = false) {
            rosterSnapshot = null;
            foreach (var line in lines) { line.Start(); line.Finish(); }
            intervals.Clear();
            travelRows.Clear();
            shiftRows.Clear();
            currentInterval = null;
            captureOrder = drawNumber = 0;
            impacts.Clear();
            ResetFeeds(keepTotals);
            EndChallenge();
            checkRows.Clear();
            ClearDuel();
            battleRows.Clear();
            if (!keepTotals) {
                stickChecks.Clear();
                teamChecks.Clear();
                _puckBattleWins.Clear();
                _puckBattleLosses.Clear();
                _teamPuckBattleWins.Clear();
                _teamPuckBattleLosses.Clear();
            }
            scoreWindow = default;
            stepStart = 0;
            impactStep = playerStep = lastImpact = lastRebound = double.NegativeInfinity;
            blade = default;
        }

        private static string DecimalText(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static IEnumerable<(PlayByPlayEvent Row, float Time)> OrderedExport() =>
            ExportOrder.Timeline(_playByPlayEvents.Concat(impacts).Concat(battleRows).Concat(checkRows).Concat(intervals)
                .Concat(feedRows).Concat(travelRows).Concat(shiftRows).Where(r => !r.Retracted &&
                    (!(r is ControlEvent span) || span.Shift == null || span.Shift.Stop > span.Shift.Start)),
                r => r.Period, r => r.ExportTime,
                r => r.ExportIndex, r => r.EventType == PlayByPlayEventType.GameEnd, r => r.Draw, MatchClock);

        private static void CopyRoster(PlayByPlayEvent dest, PlayByPlayEvent src, bool swap = false) {
            dest.TeamForwardsSteamID = swap ? src.OpposingTeamForwardsSteamID : src.TeamForwardsSteamID;
            dest.TeamDefencemenSteamID = swap ? src.OpposingTeamDefencemenSteamID : src.TeamDefencemenSteamID;
            dest.TeamGoalieSteamID = swap ? src.OpposingTeamGoalieSteamID : src.TeamGoalieSteamID;
            dest.OpposingTeamForwardsSteamID = swap ? src.TeamForwardsSteamID : src.OpposingTeamForwardsSteamID;
            dest.OpposingTeamDefencemenSteamID = swap ? src.TeamDefencemenSteamID : src.OpposingTeamDefencemenSteamID;
            dest.OpposingTeamGoalieSteamID = swap ? src.TeamGoalieSteamID : src.OpposingTeamGoalieSteamID;
        }

        // Backfilled shots inherit the shooter's original time and on-ice snapshot.
        private static void ReanchorShot(PlayByPlayEvent shot, PlayByPlayEvent touch) {
            if (touch == null) return;
            shot.Order = touch.Released ? touch.ReleaseOrder : touch.Order;
            shot.GameTime = touch.Released ? touch.ReleaseTime : touch.GameTime;
            shot.Period = touch.Period;
            shot.Position = touch.Released ? touch.ReleasePosition : touch.Position;
            shot.SheetOffset = touch.SheetOffset;
            if (touch.Released) shot.Velocity = touch.Velocity;
            shot.ForceMagnitude = shot.Velocity.magnitude;
            shot.Zone = DetermineEventZone(shot.Position, (PlayerTeam)shot.PlayerTeam);
            if (ReferenceEquals(rosterSnapshot, shot)) rosterSnapshot = null;
            CopyRoster(shot, touch);
            shot.ScoreState = touch.ScoreState;
        }
    }
}
