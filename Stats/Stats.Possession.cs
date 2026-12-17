using System;
using Codebase;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static readonly PossessionLedger Control = new PossessionLedger(CreditControl, RecordTravel);
        private static Puck _matchPuck;
        private static string _releasePlayer;
        private static Vector3 _releasePoint, _releaseVelocity;
        private static double _releaseTime;
        // Snapshot only on a carrier's loss, in the existing lane scan.
        // Consume on the very next contact. No per-tick proximity checks.
        private static readonly System.Collections.Generic.List<Player> defendersAtLoss = new(6);
        private static double lossStep;

        private static void CreditControl(string id, PlayerTeam team, double seconds) {
            if (_trackingFaceoffOutcome && Control.SecuresDraw(id)) SettleDraw(team);
            // A completed pass adds only team time. Loose time is unassigned.
            if (id != null) {
                _possessionTimeSeconds.TryGetValue(id, out double individual);
                _possessionTimeSeconds[id] = individual + seconds;
                if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.POSSESSION_TIME + id, PossessionLedger.Encode(individual + seconds));
            }
            _teamPossessionTime.TryGetValue(team, out double total);
            _teamPossessionTime[team] = total + seconds;
            if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.TEAM_POSSESSION_TIME + team, PossessionLedger.Encode(total + seconds));
        }

        private static void EndControl() {
            CloseInterval("Stoppage");
            EndChallenge();
            if (duel.Pending) DecideDuel(Time.fixedTimeAsDouble, Control.Owner);
            ClearDuel();
            Control.End(Time.timeAsDouble);
            defendersAtLoss.Clear();
            _releasePlayer = null;
        }

        private static bool IsMatchPuck(Puck puck) =>
            _logic && puck && puck == _matchPuck && !puck.IsReplay;

        private static bool IsLive(Puck puck) {
            if (!IsMatchPuck(puck)) return false;
            var game = StatsLive.Game;
            return game && game.Phase == GamePhase.Play;
        }

        internal static void PossessionDespawned(PuckDespawned e) {
            if (!ReferenceEquals(e.Puck, _matchPuck)) return;
            CloseInterval("Despawned");
            EndControl();
            originPuck = null;
            _matchPuck = null;
        }

        internal static void PossessionTouch(PuckTouched e) {
            if (!IsLive(e.Puck) || !e.Player) return;
            string id = e.Player.SteamId;
            if (string.IsNullOrEmpty(id) || !PlayerUtils.IsPlayingTeam(e.Player.Team)) return;
            NotePlayerImpact();
            ObserveDrag(e.Puck);
            if (push.Block != null) push.Touch(e.Puck, id, e.IsStick, Time.fixedTimeAsDouble);
            if (e.IsStick && id == _releasePlayer) _releasePlayer = null;
            if (Control.Owner != null) {
                challengeStick = null;
                checkEvidence.Contact(id, Time.fixedTimeAsDouble);
                challenge.Touch(id, e.Player.Team == Control.Team, e.IsStick, Time.fixedTimeAsDouble);
            }
            bool nearby = false;
            if (defendersAtLoss.Count != 0) {
                nearby = e.IsStick && lastImpact < lossStep && defendersAtLoss.Contains(e.Player);
                defendersAtLoss.Clear();
            }
            Control.Touch(id, e.Player.Team, e.IsStick, Time.timeAsDouble,
                e.Puck.VelocityBeforeCollisions.sqrMagnitude >= 0.25f * 0.25f, nearby);
            DuelTouch(e, id);
            try { TrackPlayerImpact(e.Puck, e.Player, id, e.IsStick); }
            catch (Exception ex) { Logging.LogError("Puck contact tracking failed. " + ex, ModServerConfig); }
        }

        internal static void PossessionRelease(PuckReleased e) {
            if (!e.IsStick || !IsLive(e.Puck) || !e.Player) return;
            string id = e.Player.SteamId;
            double age = ContactRules.ReleaseAge(e.ReleasedAt, Time.time);
            ObserveDrag(e.Puck);
            double lift = ContactRules.ReleaseStep(Time.fixedTimeAsDouble, age, Time.fixedDeltaTime);
            if (checkEvidence.Waiting && id == challenge.Defender) {
                challengeStick = null;
                checkEvidence = default;
            }
            _flight.Release(id);
            DecideDuel(lift, Control.Owner, lifting: id);
            duel.Release(id, lift, e.Position);
            if (overlapSource != null && FinishOverlap(e, age, lift, id)) return;
            TrackRelease(e, age, lift);
            if (Control.Owner == id) {
                _releasePlayer = id;
                _releasePoint = e.Position;
                _releaseVelocity = e.Velocity;
                _releaseTime = lift;
            } else if (Control.Owner == null && !_awaitingDrawTouch &&
                       _contact != null && _contact.PlayerSteamId == id && _drawTouch != _contact &&
                       (_released == _contact || _attempt?.PlayerSteamId == id)) {
                bool moving = e.Velocity.sqrMagnitude >= 0.25f * 0.25f;
                Control.LooseRelease(id, e.Player.Team, lift,
                    _attempt != null || (moving && IsShot(e.Puck, e.Player, e.Position, e.Velocity)), moving,
                    _contact.ReleaseTime);
            }
        }

        private static bool IsShot(Puck puck, Player player, Vector3 position, Vector3 velocity) {
            // Protect slow goal-bound attempts too. The wider aiming margin alone
            // shouldn't turn a little stickhandling tap into a shot.
            return new FlightPath(puck,position,velocity).Shot(player);
        }

        // Reuse the release-lane check for possession and directed one-touch
        // passes. Only a real loss can also identify nearby defenders.
        private static double PassLaneTime(Puck puck, Player passer, Vector3 position, Vector3 velocity,
                                           bool oneTouch = false, double age = 0) {
            var trajectory = new FlightPath(puck,position,velocity);
            if (trajectory.HorizontalSpeed < 0.25f) return 0;
            double latest = 0;
            Vector3 forward = new Vector3(velocity.x, 0f, velocity.z).normalized;
            Vector3 lostAt = oneTouch ? default : puck.Rigidbody.position;
            var players = PlayerRegistry.GetPlayers();
            for (int i = 0; i < players.Count; ++i) {
                Player other = players[i];
                if (!other || other == passer || !other.IsCharacterSpawned || !other.StickPositioner) continue;
                var stick = other.StickPositioner;
                if (other.Team != passer.Team) {
                    if (!oneTouch && stick.IsWithinReach(lostAt) && !PlayerFunc.IsGoalie(other))
                        defendersAtLoss.Add(other);
                    continue;
                }
                Vector3 offset = stick.RaycastOriginPosition - position;
                float along = Vector3.Dot(offset, forward);
                if (along <= (oneTouch ? 2f : 0f) ||
                    !trajectory.CanReceive(other,stick,offset,forward,along,(float)Math.Max(0,age),
                        oneTouch ? 2f : 6f, out float time)) continue;
                if (oneTouch) return time;
                latest = Math.Max(latest, time);
            }
            // Allow a quarter second for the teammate's movement. Do not
            // charge a giveaway if a loose puck is collected well past them.
            return latest > 0 ? Math.Max(0, _releaseTime + latest + 0.25 - Time.timeAsDouble) : 0;
        }

        internal static void PossessionLost(PuckControlLost e) {
            if (e.Puck != _matchPuck || Control.Owner == null) return;
            if (!IsLive(e.Puck) || !e.Player || e.Reason == PuckControlLossReason.Despawned ||
                e.Reason == PuckControlLossReason.Departed) {
                CloseInterval(e.Reason.ToString());
                EndControl();
                return;
            }
            string id = e.Player.SteamId;
            if (id != Control.Owner) return;
            defendersAtLoss.Clear();
            lossStep = Time.fixedTimeAsDouble;
            float lostAt = CloseInterval(e.Reason.ToString());
            DecideDuel(Time.fixedTimeAsDouble, id);
            double now = Time.timeAsDouble;
            if (ResolvePush(id, e.Reason)) {
                Control.CheckedCarry(id);
                _releasePlayer = null;
            }
            bool released = _releasePlayer == id && now - _releaseTime <= 1.0;
            bool taken = e.Reason == PuckControlLossReason.Taken;
            bool shot = Control.OwnerShot ||
                (!taken && released && IsShot(e.Puck, e.Player, _releasePoint, _releaseVelocity));
            double lane = !shot && !taken && released
                ? PassLaneTime(e.Puck, e.Player, _releasePoint, _releaseVelocity, age: now - _releaseTime) : 0;
            if (lane > 0 && _released?.PlayerSteamId == id && _attempt == null)
                MarkAttempt(_released);
            FinishChallenge(id, e.Reason, shot);
            Control.Lose(id, now, shot, lane > 0, taken, lane,
                released && _releaseVelocity.sqrMagnitude >= 0.25f * 0.25f, lostAt);
            _releasePlayer = null;
        }

        internal static void PossessionGained(PuckControlGained e) {
            if (!IsLive(e.Puck) || !e.Player || string.IsNullOrEmpty(e.Player.SteamId)) return;
            Player winner = e.Player;
            string id = winner.SteamId;
            if (winner.Team != PlayerTeam.Blue && winner.Team != PlayerTeam.Red) return;
            defendersAtLoss.Clear();
            if (overlapSource != null && id != overlapSource.PlayerSteamId) overlapSource = null;
            drawArea = false;
            DecideDuel(Time.fixedTimeAsDouble, id, gained: true);
            ConfirmPlayer(winner);
            // Gain consumes the native loss. The winning touch can already be
            // the most recent PBP row, so retain the cause on the losing row.
            bool nativeTake = Control.PendingNativeTake;
            if (id == Control.Owner && Control.Team == winner.Team) return;
            EndChallenge();
            bool goalie = PlayerFunc.IsGoalie(winner);
            BeginInterval(id, winner.Team, goalie);
            challenge.Gain(id, Time.fixedTimeAsDouble);
            if (_contact?.PlayerSteamId == id) SetCarrierTouch(winner);
            string previous = Control.Gain(id, winner.Team, Time.timeAsDouble, goalie);
            if (previous == null) return;

            Player loser = PlayerRegistry.GetPlayerBySteamId(previous);
            if (!loser || loser.Team != TeamFunc.GetOtherTeam(winner.Team)) return;

            // Keep paired annotations from interrupting a fast subsequent pass.
            var before = _lastEvent;
            int first = _nextPlayByPlayEventId;
            Vector3 pos = e.Puck.Rigidbody.position;
            Vector3 vel = e.Puck.Rigidbody.linearVelocity;
            string team = winner.Team.ToString();
            try {
                RecordPlayByPlayEventInternal(PlayByPlayEventType.Turnover, loser, pos, vel, "failed",
                    skipPossessionReset: true, teamInPossessionOverride: team);
                RecordPlayByPlayEventInternal(PlayByPlayEventType.Takeaway, winner, pos, vel, "successful",
                    skipPossessionReset: true, teamInPossessionOverride: team);
                int n = _playByPlayEvents.Count;
                if (n < 2 || _playByPlayEvents[n - 2].EventId != first ||
                    _playByPlayEvents[n - 1].EventId != first + 1) {
                    _playByPlayEvents.RemoveAll(row => row.EventId >= first &&
                        (row.EventType == PlayByPlayEventType.Takeaway || row.EventType == PlayByPlayEventType.Turnover));
                    return;
                }
                if (nativeTake) _playByPlayEvents[n - 2].LossReason = nameof(PuckControlLossReason.Taken);
            } finally { _lastEvent = before; }
            IncrementCount(_turnovers, previous, Codebase.Constants.TURNOVER);
            IncrementCount(_takeaways, id, Codebase.Constants.TAKEAWAY);
            IncrementCount(_teamTurnovers, loser.Team, Codebase.Constants.TEAM_TURNOVERS);
            IncrementCount(_teamTakeaways, winner.Team, Codebase.Constants.TEAM_TAKEAWAYS);
            if (TraceCounters) {
                LogTurnovers(previous, _turnovers[previous]);
                LogTakeaways(id, _takeaways[id]);
            }
        }
    }
}
