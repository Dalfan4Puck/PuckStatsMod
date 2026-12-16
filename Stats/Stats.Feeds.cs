using System.Collections.Generic;
using Codebase;
using HarmonyLib;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        // Only misses require extra state. Attempts = completions + misses.
        private sealed class FeedTotals<TKey> {
            internal readonly LockDictionary<TKey,int> Misses = new LockDictionary<TKey,int>();
            internal readonly LockDictionary<TKey,int> Breakups = new LockDictionary<TKey,int>();
            internal readonly LockDictionary<TKey,int> Pokes = new LockDictionary<TKey,int>();
            internal void Clear() { Misses.Clear(); Breakups.Clear(); Pokes.Clear(); }
            internal static int Get(LockDictionary<TKey,int> values, TKey key) =>
                values.TryGetValue(key, out int n) ? n : 0;
            internal void Snapshot(TKey key, int[] row, int start) {
                row[start] = Get(Misses, key);
                row[start+1] = Get(Breakups, key);
                row[start+2] = Get(Pokes, key);
            }
            internal void Apply(TKey key, int[] row, int start, int mask) {
                if ((mask & (1 << start)) != 0) Misses[key] = row[start];
                if ((mask & (2 << start)) != 0) Breakups[key] = row[start+1];
                if ((mask & (4 << start)) != 0) Pokes[key] = row[start+2];
            }
        }
        private static readonly FeedTotals<string> byPlayer = new FeedTotals<string>();
        private static readonly FeedTotals<PlayerTeam> bySide = new FeedTotals<PlayerTeam>();
        private static readonly List<PlayByPlayEvent> feedRows = new List<PlayByPlayEvent>();
        private static double pokeStep = double.NegativeInfinity;
        private static PlayByPlayEvent lastPoke;

        private static void ResetFeeds(bool keepTotals = false) {
            feedRows.Clear();
            pokeStep = double.NegativeInfinity;
            lastPoke = null;
            if (keepTotals) return;
            byPlayer.Clear();
            bySide.Clear();
        }

        private static void AdjustFeed(PlayByPlayEvent row, LockDictionary<string,int> players,
            LockDictionary<PlayerTeam,int> teams, int change) {
            var team = (PlayerTeam)row.PlayerTeam;
            var id = row.PlayerSteamId;
            players[id] = CountOf(players, id) + change;
            teams[team] = FeedTotals<PlayerTeam>.Get(teams, team) + change;
        }

        // Preserve the original touch and its timing. Completion replaces the
        // provisional miss with the ordinary pass row, at the same release order.
        private static void MarkAttempt(PlayByPlayEvent source) {
            if (source == null || !source.Released || source.EventType != PlayByPlayEventType.Touch ||
                source.MissedFeed != null || source == _drawTouch) return;
            var miss = source.CopyRelease();
            source.MissedFeed = miss;
            feedRows.Add(miss);
            AdjustFeed(miss, byPlayer.Misses, bySide.Misses, 1);
        }

        private static void CancelMiss(PlayByPlayEvent source) {
            var miss = source?.MissedFeed;
            if (miss == null) return;
            source.MissedFeed = null;
            miss.Retracted = true;
            AdjustFeed(miss, byPlayer.Misses, bySide.Misses, -1);
            var defender = miss.Disruption;
            if (defender == null) return;
            defender.Retracted = true;
            AdjustFeed(defender, byPlayer.Breakups, bySide.Breakups, -1);
            if (defender.EventType == PlayByPlayEventType.PokeCheck)
                AdjustFeed(defender, byPlayer.Pokes, bySide.Pokes, -1);
        }

        // Also catch a moving receiver entering the lane after the control-loss
        // snapshot. Use Puck's existing notification, never run a tracking loop.
        [HarmonyPatch(typeof(MatchStatistics), nameof(MatchStatistics.RecordPassAttempted))]
        internal static class PassAttemptPatch {
            [HarmonyPostfix]
            private static void Postfix(MatchStatistics __instance, PlayerSnapshot __0) {
                try {
                    var row = _released;
                    if (row == null || row.MissedFeed != null || !__instance.IsRecording ||
                        !ServerFunc.IsDedicatedServer() || !IsLive(_matchPuck) ||
                        row.PlayerSteamId != __0.SteamId || row.PlayerTeam != (int)__0.Team ||
                        _attempt != null || Time.fixedTimeAsDouble - _releasedAt >= 6) return;
                    MarkAttempt(row);
                } catch (System.Exception ex) {
                    Logging.LogError("Pass attempt tracking failed. " + ex, ModServerConfig);
                }
            }
        }

        // At a potential interception, test the remaining path *before* the
        // deflection. A teammate behind the play must not validate a clearance.
        private static bool ReceiverAhead(Puck puck, PlayByPlayEvent source, Vector3 point, Vector3 incoming) {
            var path = new FlightPath(puck,point,incoming);
            if (path.HorizontalSpeed < 2) return false;
            var forward = new Vector3(incoming.x,0,incoming.z) / path.HorizontalSpeed;
            var players = PlayerRegistry.GetPlayers();
            for (int i = 0; i < players.Count; i++) {
                var p = players[i];
                if (!p || (int)p.Team != source.PlayerTeam || !p.IsCharacterSpawned ||
                    p.SteamId == source.PlayerSteamId || !p.StickPositioner) continue;
                var stick = p.StickPositioner;
                Vector3 offset = stick.RaycastOriginPosition - point;
                float along = Vector3.Dot(offset, forward);
                if (FeedRules.Ahead(along) && path.CanReceive(p,stick,offset,forward,along,0,2f,out _)) return true;
            }
            return false;
        }

        private static void BreakFeed(Puck puck, Player defender, string passer, bool goalie, bool stick) {
            var source = _released;
            if (source == null || source.PlayerSteamId != passer || _attempt != null ||
                source.PlayerTeam == (int)defender.Team || source.MissedFeed?.Disruption != null) return;
            // A carom can happen to point at a teammate. For a loose
            // one-touch bank, require independent evidence of a feed before
            // the defender intervenes. Completions use actual receptions.
            if (lastRebound > _releasedAt && !source.NativeControl && source.MissedFeed == null) return;
            var point = puck.Rigidbody.position;
            var incoming = puck.VelocityBeforeCollisions;
            if (!FeedRules.InFlight(Time.fixedTimeAsDouble - _releasedAt, source.ReleasePosition, point, source.Velocity) ||
                !FeedRules.Disrupted(incoming, puck.Rigidbody.linearVelocity) ||
                !ReceiverAhead(puck, source, IncomingOrigin(puck,point), incoming)) return;

            MarkAttempt(source);
            var miss = source.MissedFeed;
            if (miss == null) return;
            bool poke = goalie && stick;
            int start = feedRows.Count;
            RecordPlayByPlayEventInternal(poke ? PlayByPlayEventType.PokeCheck : PlayByPlayEventType.PassBreakup,
                defender, point, incoming, "successful", stick ? "stick" : "body", skipPossessionReset: true);
            if (feedRows.Count == start) return;
            var row = feedRows[start];
            // The source must receive its CSV id before this link is written.
            row.GameTime = Mathf.Max(row.GameTime, miss.ExportTime);
            row.FeedSource = miss;
            miss.Disruption = row;
            if (stick && !goalie && source.NativeControl)
                Control.Intercepted(passer, defender.SteamId);
            AdjustFeed(row, byPlayer.Breakups, bySide.Breakups, 1);
            if (poke) {
                lastPoke = row;
                pokeStep = Time.fixedTimeAsDouble;
                AdjustFeed(row, byPlayer.Pokes, bySide.Pokes, 1);
            }
        }

        private static void NoteGoalieBody(Player goalie) {
            if (lastPoke == null || lastPoke.Retracted || pokeStep != Time.fixedTimeAsDouble ||
                lastPoke.PlayerSteamId != goalie.SteamId) return;
            lastPoke.EventType = PlayByPlayEventType.PassBreakup;
            lastPoke.Flags = "mixed";
            AdjustFeed(lastPoke, byPlayer.Pokes, bySide.Pokes, -1);
            lastPoke = null;
        }
    }
}
