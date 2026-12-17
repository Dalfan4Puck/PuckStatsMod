using Codebase;
using HarmonyLib;
using System;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        // References belong to one live puck. A scoreboard refresh, hit or paired
        // annotation cannot become the source of a shot or pass.
        private static PlayByPlayEvent _contact, _released, _pendingPass, _confirmed, _attempt, _shooterTouch;
        private static Vector3 _incoming;
        private static double _releasedAt, _contactAt, _receivedAt;
        private static bool _controlled, challengedAtContact;
        private static PlayByPlayEvent overlapSource;
        private static OverlapRelease overlap;

        private static void ForgetContact(string id) {
            if (overlapSource?.PlayerSteamId == id) overlapSource = null;
            if (carrierTouch?.PlayerSteamId == id || challenge.Defender == id) EndChallenge();
            if (_contact?.PlayerSteamId == id || _pendingPass?.PlayerSteamId == id) ClearExchange();
            if (_confirmed?.PlayerSteamId == id) _confirmed = null;
            if (duel.Includes(id)) ClearDuel();
        }

        private static void ClearExchange() {
            overlapSource = null;
            _contact = _released = _pendingPass = null;
            _controlled = challengedAtContact = false;
        }

        private static void ResetSequence() {
            ClearExchange();
            _shooterTouch = _confirmed = _attempt = null;
            _currentTeamInPossession = PlayerTeam.None;
            _currentPlayInPossession = 0;
            ClearDuel();
        }

        private static string SequenceTeam() => _currentTeamInPossession == PlayerTeam.None
            ? "" : _currentTeamInPossession.ToString();

        private static void AdvanceSequence(PlayerTeam team) {
            if (_currentTeamInPossession != team) {
                _currentTeamInPossession = team;
                _currentPlayInPossession = 0;
            } else ++_currentPlayInPossession;
        }

        private static int ZoneIndex(EventZone zone) => zone == EventZone.Defensive ? -1 :
            zone == EventZone.Offensive ? 1 : 0;

        private static GameObject carrierBlade;
        private static int heldZone;

        private static void SetCarrierTouch(Player player) {
            if (carrierTouch == _contact) return;
            carrierTouch = _contact;
            var stick = player.Stick;
            carrierBlade = stick ? stick.gameObject : null;
            heldZone = ZoneIndex(carrierTouch.Zone);
        }

        // Reuse the pre-simulation puck position. A defender can interrupt a
        // carry before the carrier's delayed release arrives. Check the real
        // collider count only on a potential change of zone. A release
        // notification can trail the actual lift by several physics steps.
        private static void ObserveHeldZone(CollisionReporter contacts, float z) {
            var row = carrierTouch;
            if (row == null || row != _contact || row.EndZone.HasValue) return;
            int zone = ScoringRules.HeldZone(heldZone, z - row.SheetOffset.z, (PlayerTeam)row.PlayerTeam);
            if (zone == heldZone) return;
            if (!carrierBlade || !contacts || !contacts.IsTouching(carrierBlade)) return;
            int from = heldZone;
            heldZone = zone;
            if (from > zone) return;
            if (from == -1) CreditZone(row, true, false, sampled: true);
            if (zone == 1) CreditZone(row, false, false, sampled: true);
        }

        private static void CreditZone(PlayByPlayEvent row, bool exit, bool pass, bool sampled = false) {
            // One of each flag per contact, even if both a sample and the
            // eventual lift confirm it. The box and exported flags must agree.
            if (row.Flags != null && row.Flags.IndexOf(exit ? "DZExit" : "OZEntry",
                    StringComparison.Ordinal) >= 0) return;
            // Keep the original flag. Credit a pass exit to the passer and a
            // pass entry to the receiver, even on a one-timer.
            string flag = exit ? (pass ? "DZExit,passOut" : "DZExit") :
                (pass ? "OZEntry,passIn" : "OZEntry");
            // A hold can start several seconds before the line. Save a
            // clock only when we measured the crossing on the blade.
            if (sampled) flag += (exit ? ",exitAt=" : ",entryAt=") + DecimalText(GetCurrentGameTime());
            row.Flags = string.IsNullOrEmpty(row.Flags) ? flag : row.Flags + "," + flag;
            IncrementCount(exit ? _exits : _entries, row.PlayerSteamId,
                exit ? Codebase.Constants.EXIT : Codebase.Constants.ENTRY);
            IncrementCount(exit ? _teamExits : _teamEntries, (PlayerTeam)row.PlayerTeam,
                exit ? Codebase.Constants.TEAM_EXITS : Codebase.Constants.TEAM_ENTRIES);
        }

        private static void Confirm(PlayByPlayEvent row) {
            if (row == null || _confirmed == row) return;
            var prev = _confirmed;
            bool pass = prev != null && prev.EventType == PlayByPlayEventType.Pass;
            if (prev != null && ScoringRules.ZoneLink(prev.PlayerTeam == row.PlayerTeam, pass,
                prev.PlayerSteamId == row.PlayerSteamId, prev.NativeControl, prev.LossReason != null,
                row.NativeControl)) {
                int from = prev.EndZone ?? ZoneIndex(prev.Zone);
                var crossing = ScoringRules.Crossing(true, from, ZoneIndex(row.Zone));
                if (crossing.exit) CreditZone(pass ? prev : row, true, pass);
                if (crossing.entry) CreditZone(row, false, pass);
            }
            AdvanceSequence((PlayerTeam)row.PlayerTeam);
            row.TeamInPossession = SequenceTeam();
            row.CurrentPlayInPossession = _currentPlayInPossession.ToString();
            row.Outcome = "successful";
            _confirmed = row;
        }

        private static void FinishCarry(PlayByPlayEvent row, Vector3 position) {
            if (row == null || !row.NativeControl || row.EndZone.HasValue) return;
            int end = ScoringRules.Zone(position.z - row.SheetOffset.z, (PlayerTeam)row.PlayerTeam);
            row.EndZone = end;
            var crossing = ScoringRules.Crossing(true, ZoneIndex(row.Zone), end);
            if (crossing.exit) CreditZone(row, true, false);
            if (crossing.entry) CreditZone(row, false, false);
        }

        private static void ConfirmPlayer(Player player) {
            if (_contact == null || player.SteamId != _contact.PlayerSteamId) {
                if (_currentTeamInPossession != player.Team) {
                    _confirmed = null;
                    AdvanceSequence(player.Team);
                }
                return;
            }
            _controlled = true;
            _contact.NativeControl = true;
            if (Control.Owner == player.SteamId) SetCarrierTouch(player);
            CompletePass();
            Confirm(_contact);
        }

        private static void CompletePass() {
            var source = _pendingPass;
            _pendingPass = null;
            if (source == null || source.EventType != PlayByPlayEventType.Touch ||
                Time.fixedTimeAsDouble - _receivedAt > 3.0) return;
            CancelMiss(source);
            source.EventType = PlayByPlayEventType.Pass;
            // A confirmed one-touch outlet can precede any individual carry.
            if (_trackingFaceoffOutcome) {
                // Honor an earlier sustained carry even if nobody opened the board.
                Control.Flush(Time.timeAsDouble);
                SettleDraw((PlayerTeam)source.PlayerTeam);
            }
            ConfirmDuelOutlet(source);
            Confirm(source);
            string id = source.PlayerSteamId;
            IncrementCount(_passes, id, Codebase.Constants.PASS);
            IncrementCount(_teamPasses, (PlayerTeam)source.PlayerTeam, Codebase.Constants.TEAM_PASSES);
            if (TraceCounters) LogPass(id, _passes[id]);
        }

        // One call per native contact. CollisionReporter flushes an outgoing
        // release before the next player's touch and merges collider chatter.
        private static void TrackPlayerImpact(Puck puck, Player player, string id, bool stick) {
            overlapSource = null;
            bool goalie = PlayerFunc.IsGoalie(player);
            bool through = !goalie && CheckSkaterImpact(puck, player, stick);
            if (stick && !goalie && !through) {
                ChallengeImpact(puck, player);
                foreach (var side in PlayLogicTeams) ResolveSave(side, true);
                if (_savedShot != null && _savedShot.PlayerTeam == (int)player.Team)
                    _savedShot = _savedStop = null;
                if (_contact != null && _contact.PlayerTeam != (int)player.Team && _attempt == null &&
                    _flight.Unreleased(_contact.PlayerSteamId)) {
                    overlapSource = _contact;
                    overlap.Begin(Time.fixedTimeAsDouble);
                }
                _flight.Start(id, (int)player.Team, Time.fixedTimeAsDouble);
            }
            if (goalie) CheckGoalieImpact(puck, player, TeamFunc.GetOtherTeam(player.Team), stick);
            if (stick && !through) TrackContact(player, puck);
            else if (goalie || through || _contact?.PlayerTeam != (int)player.Team) {
                if (stick) {
                    // Keep the deflection in the log without replacing the shooter's flight.
                    var previous = _lastEvent;
                    RecordPlayByPlayEventInternal(PlayByPlayEventType.Touch, player, puck.Rigidbody.position,
                        puck.Rigidbody.linearVelocity, "neutral", "deflection", skipPossessionReset: true);
                    _lastEvent = previous;
                    IncrementCount(_puckTouches, id, Codebase.Constants.PUCK_TOUCH);
                    if (TraceCounters) LogPuckTouch(id, _puckTouches[id]);
                }
                ClearExchange();
            }
        }

        private static void TrackContact(Player player, Puck puck) {
            string id = player.SteamId;
            double now = Time.fixedTimeAsDouble;
            if (string.IsNullOrEmpty(id)) return;
            bool same = _contact?.PlayerSteamId == id;
            if (same && _released != null && _released.MissedFeed?.Disruption == null)
                CancelMiss(_released);
            // Preserve distinct taps even when inside the old 400 ms window.
            if (same && now <= _contactAt) return;

            if (!same) {
                _receivedAt = now;
                if (_released != null && now <= _releasedAt && _released.PlayerTeam == (int)player.Team)
                    CancelMiss(_released);
                _pendingPass = _released != null &&
                    ScoringRules.CompletedPass(_released.PlayerTeam == (int)player.Team,
                        _released.PlayerSteamId != id, _released == _drawTouch, now - _releasedAt)
                    ? _released : null;
                if (_pendingPass != null && challengedAtContact &&
                    FeedRules.StillContested(challengedAtContact, _pendingPass.NativeControl, now - _releasedAt,
                                             _pendingPass.ReleasePosition, puck.Rigidbody.position)) {
                    CancelMiss(_pendingPass);
                    _pendingPass = null;
                }
                if (_contact != null && _contact.PlayerTeam != (int)player.Team) _confirmed = null;
            }
            // Save the contest at contact. A delayed release notification may
            // arrive after Puck has already handed control to the other side.
            challengedAtContact = (Control.Owner != null && Control.Team != player.Team) ||
                (_contact != null && _contact.PlayerTeam != (int)player.Team && now - _contactAt <= .2);
            _released = null;
            if (!PlayerFunc.IsGoalie(player) || !_checkIfPuckWasSaved[player.Team].HasToCheck)
                _attempt = null;
            _incoming = puck.VelocityBeforeCollisions;
            blade.Begin(now, lastImpact);
            _controlled = Control.Owner == id;
            _contactAt = now;
            int next = _nextPlayByPlayEventId;
            RecordPlayByPlayEventInternal(PlayByPlayEventType.Touch, player, puck.Rigidbody.position,
                puck.Rigidbody.linearVelocity, "neutral");
            if (_lastEvent?.EventId != next) { ClearExchange(); return; }
            _contact = _lastEvent;
            if (!PlayerFunc.IsGoalie(player)) _shooterTouch = _contact;
            if (_awaitingDrawTouch) {
                _drawTouch = _contact;
                _awaitingDrawTouch = false;
            }
            if (_controlled) ConfirmPlayer(player);
            IncrementCount(_puckTouches, id, Codebase.Constants.PUCK_TOUCH);
            if (TraceCounters) LogPuckTouch(id, _puckTouches[id]);
        }

        // NA 3126 and Elite 694: the shooter's blade stays on through a brief
        // poke. Recover a directed effort only after seeing both real lifts.
        // A tie, a third touch, a block or a new controller ends the window.
        private static bool FinishOverlap(PuckReleased release, double age, double lift, string id) {
            var source = overlapSource;
            if (source == null) return false;
            bool original = id == source.PlayerSteamId;
            if (!original && id != _contact?.PlayerSteamId) return false;
            overlap.Lift(original, lift, release.Position, release.Velocity,
                ContactRules.ReleaseClock(source.GameTime, GetCurrentGameTime(), age));
            if (!overlap.Complete) return false;
            overlapSource = null;
            if (_contact == null || _flight.Shooter != _contact.PlayerSteamId || _attempt != null ||
                _contact.NativeControl || _contact.MissedFeed?.Disruption != null ||
                !overlap.Candidate(source.NativeControl, lastImpact, Time.fixedDeltaTime)) return false;
            var attack = (PlayerTeam)source.PlayerTeam;
            var path = new FlightPath(release.Puck, overlap.Position, overlap.Velocity);
            if (!path.OnTarget(attack)) return false;
            var shooter = original ? release.Player : PlayerRegistry.GetPlayerBySteamId(source.PlayerSteamId);
            if (!shooter || shooter.Team != attack || PlayerFunc.IsGoalie(shooter)) return false;
            CancelMiss(_contact);
            FinishCarry(source, overlap.Position);
            ClearExchange();
            _flight.Start(source.PlayerSteamId, source.PlayerTeam, Time.fixedTimeAsDouble);
            _flight.Release(source.PlayerSteamId);
            _shooterTouch = source;
            _confirmed = null;
            StartAttempt(shooter, overlap.Position, overlap.Velocity, overlap.Clock);
            return true;
        }

        private static void TrackRelease(PuckReleased release, double age, double lift) {
            Player player = release.Player;
            if (_contact == null || _contact.PlayerSteamId != player.SteamId) return;
            // CollisionReporter records where the blade let go before delaying
            // its notification. The current puck position includes shot travel.
            FinishCarry(_contact, release.Position);
            if (_released == _contact || _attempt != null) return;
            float speed2 = ContactRules.Horizontal(release.Velocity);
            float delta2 = blade.Mixed(lift, Time.fixedDeltaTime) ? 0 :
                ContactRules.Redirection(_incoming, release.Velocity);
            bool held = _controlled || Control.Owner == player.SteamId;
            bool shot = (held || delta2 > 0) && !PlayerFunc.IsGoalie(player) && speed2 >= 144f &&
                IsShot(release.Puck, player, release.Position, release.Velocity);
            bool redirect = _pendingPass != null && ScoringRules.Receive(held, shot, delta2);
            if (redirect && PlayerFunc.IsGoalie(player) &&
                ScoringRules.Parry(player.Team,_pendingPass.NativeControl,held,_receivedAt-_releasedAt,
                    _contact.Position.z - _contact.SheetOffset.z,_incoming.z,_incoming.sqrMagnitude)) {
                // Sending an opponent's shot back out is not evidence that the
                // preceding ricochet off a defender was meant for the goalie.
                CancelMiss(_pendingPass);
                _pendingPass = null;
                redirect = false;
            }
            if (redirect) CompletePass();
            if (held || shot || redirect) Confirm(_contact);
            if (shot) {
                StartAttempt(player, release.Position, release.Velocity,
                    ContactRules.ReleaseClock(_contact.GameTime, GetCurrentGameTime(), age));
                if (delta2 >= 4f) DuelOutlet(_attempt, lift, shot: true);
                _confirmed = null;
                return;
            }
            if (!ScoringRules.Directed(held, speed2, delta2) || _drawTouch == _contact) return;
            _released = _contact;
            if (delta2 >= 4f) DuelOutlet(_released, lift, shot: false);
            _releasedAt = lift;
            _released.Released = true;
            _released.ReleaseTime = ContactRules.ReleaseClock(_contact.GameTime, GetCurrentGameTime(), age);
            _released.ReleaseOrder = captureOrder++;
            _released.ReleasePosition = release.Position;
            _released.Velocity = release.Velocity;
            _released.ForceMagnitude = release.Velocity.magnitude;
            // Quick redirects can travel to an open teammate without a native
            // controller. Avoid converting parries and slow dribbles to passes.
            if (!held && speed2 >= 9f && delta2 >= 4f && !PlayerFunc.IsGoalie(player) &&
                PassLaneTime(release.Puck, player, release.Position, release.Velocity,
                    oneTouch: true, age: Time.fixedTimeAsDouble - lift) > 0)
                MarkAttempt(_released);
        }

        private static void StartAttempt(Player shooter, Vector3 position, Vector3 velocity, float? at = null) {
            int next = _nextPlayByPlayEventId;
            RecordPlayByPlayEventInternal(PlayByPlayEventType.Shot, shooter, position, velocity,
                "missed", DetermineShotFlag(position, shooter.Team), gameTimeOverride: at);
            if (_lastEvent?.EventId != next) return;
            _attempt = _lastEvent;
            Control.Shot(shooter.SteamId);
            IncrementCount(_shotAttempts, shooter.SteamId, Codebase.Constants.SHOT_ATTEMPTS);
            IncrementCount(_teamShotAttempts, shooter.Team, Codebase.Constants.TEAM_SHOT_ATTEMPTS);
        }

        // A save or block can happen while the shooter's blade is still on
        // the puck. A genuine first-touch redirect confirms the incoming
        // pass even though Puck has not dispatched the release yet.
        private static void ConfirmEarlyRedirect(string shooter, Vector3 incoming) {
            if (_pendingPass == null || _contact?.PlayerSteamId != shooter ||
                Time.fixedTimeAsDouble - _receivedAt > .4 || blade.Mixed(Time.fixedTimeAsDouble, Time.fixedDeltaTime) ||
                ContactRules.Redirection(_incoming, incoming) <= 0) return;
            _contact.Velocity = incoming;
            _contact.ForceMagnitude = incoming.magnitude;
            CompletePass();
            Confirm(_contact);
        }

        // True means the shot remains live through the defender. The goalie
        // can still make a save on the original shooter in that case.
        private static bool CheckSkaterImpact(Puck puck, Player defender, bool stick) {
            PlayerTeam attack = TeamFunc.GetOtherTeam(defender.Team);
            bool opponent = _flight.Shooter != null && _flight.Team == (int)attack;
            if (!opponent) return false;
            Vector3 pos = puck.Rigidbody.position;
            Vector3 velocity = puck.VelocityBeforeCollisions;
            if (!_flight.CanBlock(ContactRules.Horizontal(velocity))) return false;
            var path = new FlightPath(puck,IncomingOrigin(puck,pos),velocity);
            bool incoming = path.OnTarget(attack);
            if (!incoming) {
                BreakFeed(puck, defender, _flight.Shooter, false, stick);
                return false;
            }
            Control.Shot(_flight.Shooter);
            ConfirmEarlyRedirect(_flight.Shooter, velocity);
            CancelMiss(_released);
            bool outgoing = new FlightPath(puck,pos,puck.Rigidbody.linearVelocity).OnTarget(attack);
            if (!ScoringRules.Block(opponent, incoming, outgoing)) return true;
            if (!_flight.TakeImpact((int)attack, Time.fixedTimeAsDouble, out string id)) return false;
            var closePush = stick && _attempt == null && Control.Owner == id && _released != null &&
                _released == carrierTouch && _released.NativeControl && _released.PlayerSteamId == id &&
                ContactRules.Horizontal(velocity) < 144f &&
                path.SlowPush(attack, _released.ReleasePosition, Time.fixedTimeAsDouble - _releasedAt);
            if (_attempt == null && _contact?.PlayerSteamId == id) {
                Player shooter = PlayerRegistry.GetPlayerBySteamId(id);
                if (shooter) {
                    StartAttempt(shooter, _contact.Position, velocity);
                    if (_attempt != null) ReanchorShot(_attempt, _contact);
                }
            }
            if (_attempt == null || _attempt.PlayerSteamId != id) return false;
            _attempt.Outcome = "blocked";
            Control.Shot(id, stopped: true);
            var shot = _attempt;
            _attempt = _confirmed = _shooterTouch = null;
            ClearExchange();
            RecordPlayByPlayEventInternal(PlayByPlayEventType.Block, defender, pos, velocity,
                "successful", skipPossessionReset: true);
            IncrementCount(_blocks, defender.SteamId, Codebase.Constants.BLOCK);
            TeamRow(defender.Team)[BoardWire.TeamBlocks]++;
            if (closePush && _lastEvent?.EventType == PlayByPlayEventType.Block) {
                push = new ContestedPush { Source = carrierTouch, Shot = shot, Block = _lastEvent,
                    At = Time.fixedTimeAsDouble };
                ObserveCheck(puck, defender, default, true);
            }
            if (TraceCounters) LogBlock(defender.SteamId, _blocks[defender.SteamId]);
            return false;
        }

        [HarmonyPatch(typeof(MatchStatistics), nameof(MatchStatistics.RecordHit))]
        internal static class MatchHitPatch {
            [HarmonyPostfix]
            private static void Postfix(MatchStatistics __instance, PlayerBody playerBody, PlayerBody targetPlayerBody) {
                try {
                    if (!ServerFunc.IsDedicatedServer() || !_logic || !__instance.IsRecording ||
                        !playerBody || !targetPlayerBody || !playerBody.Player || !targetPlayerBody.Player ||
                        !PlayerUtils.IsPlayingTeam(playerBody.Player.Team) ||
                        playerBody.Player.Team == targetPlayerBody.Player.Team) return;
                    string id = playerBody.Player.SteamId;
                    if (string.IsNullOrEmpty(id)) return;
                    IncrementCount(_hits, id, Codebase.Constants.HIT);
                    TeamRow(playerBody.Player.Team)[BoardWire.TeamHits]++;
                    if (TraceCounters) LogHit(id, _hits[id]);
                    var before = _lastEvent;
                    try {
                        Report(playerBody, "successful");
                        Report(targetPlayerBody, "failed");
                    } finally { _lastEvent = before; }
                } catch (Exception ex) { Logging.LogError("Hit tracking failed. " + ex, ModServerConfig); }
            }

            private static void Report(PlayerBody body, string outcome) {
                RecordPlayByPlayEventInternal(PlayByPlayEventType.Hit, body.Player, body.transform.position,
                    body.Rigidbody?.linearVelocity ?? Vector3.zero, outcome, skipPossessionReset: true);
            }
        }

        private static int CountOf(LockDictionary<string, int> values, string id) =>
            values.TryGetValue(id, out int value) ? value : 0;

        private static (string Scorer, PlayerTeam Team) Result(bool mark = false) {
            var winner = ScoringRules.Winner(_goals.Count, i => _goals[i].Team);
            if (finalResult != null && (finalResult.forfeit || finalResult.winningTeam != winner.Team ||
                _goals.Count != finalResult.blueScore + finalResult.redScore))
                winner = (finalResult.winningTeam, -1);
            if (mark) {
                for (int i = 0; i < _goals.Count; ++i) _goals[i].GWG = winner.Index == i;
            }
            return (winner.Index < 0 ? "" : _goals[winner.Index].Scorer ?? "", winner.Team);
        }

        private static double PlayerRating(Player p, string gwg, PlayerTeam winner, bool final) {
            string id = p.SteamId;
            _savePerc.TryGetValue(id, out var result);
            return ScoringRules.Rating(PlayerFunc.IsGoalie(p), (int)p.Goals, (int)p.Assists, CountOf(_sog, id),
                CountOf(_passes, id), CountOf(_blocks, id), CountOf(_hits, id), CountOf(_takeaways, id),
                CountOf(_turnovers, id), CountOf(_exits, id), CountOf(_entries, id), result.Saves,
                result.Shots - result.Saves, gwg == id, winner == p.Team, final);
        }
    }
}
