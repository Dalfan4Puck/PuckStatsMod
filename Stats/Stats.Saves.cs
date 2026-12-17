using System;
using System.Linq;
using Codebase;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static void CheckGoalieImpact(Puck puck, Player goalie, PlayerTeam attack, bool stick) {
            double now = Time.fixedTimeAsDouble;
            if (!stick) NoteGoalieBody(goalie);
            var pending = _checkIfPuckWasSaved[goalie.Team];
            if (pending.HasToCheck) {
                if (pending.ImpactTime == now) pending.HitStick &= stick;
                return;
            }

            // Consume even a wide feed. A pad bounce must never turn that same
            // feed into a second, apparently goal-bound shot.
            if (!_flight.TakeImpact((int)attack, now, out string shooter)) return;
            Vector3 position = puck.Rigidbody.position;
            Vector3 velocity = puck.VelocityBeforeCollisions;
            if (!new FlightPath(puck,IncomingOrigin(puck,position),velocity).OnTarget(attack)) {
                BreakFeed(puck, goalie, shooter, true, stick);
                return;
            }
            Control.Shot(shooter, stopped: true);
            ConfirmEarlyRedirect(shooter, velocity);
            CancelMiss(_released);

            _stopPending = true;
            _checkIfPuckWasSaved[goalie.Team] = new SaveCheck {
                HasToCheck = true, ShooterSteamId = shooter, ShooterTeam = attack,
                Puck = puck, Goalie = goalie, ImpactTime = now, ImpactOrder = ExportOrder.ReserveImpact(ref captureOrder), GameTime = GetCurrentGameTime(),
                Position = position, Velocity = velocity, HitStick = stick, Period = GetCurrentPeriod()
            };
        }

        private static void ResolveSave(PlayerTeam defense, bool reboundTouch, bool horn = false) {
            var check = _checkIfPuckWasSaved[defense];
            if (!check.HasToCheck) return;
            Puck puck = check.Puck;
            if (!puck || !check.Goalie || check.Goalie.Team != defense) {
                _checkIfPuckWasSaved[defense] = new SaveCheck();
                return;
            }

            double age = Time.fixedTimeAsDouble - check.ImpactTime;
            if (!horn && !reboundTouch && age < ScoringRules.SaveDelay) return;
            bool onLine = false, approaching = false;
            if (!reboundTouch) {
                Vector3 pos = puck.Rigidbody.position;
                float pad = PuckFunc.GetEffectivePuckRadius(puck);
                if (GoalMouth.TryGetAttackedBy(check.ShooterTeam, out var mouth))
                    onLine = Math.Abs(mouth.GetDistanceInFront(pos)) <= 0.5f + pad &&
                             mouth.IsWithinOpening(pos, pad);
                approaching = new FlightPath(puck,pos,puck.Rigidbody.linearVelocity).OnTarget(check.ShooterTeam);
            }

            if (!ScoringRules.StopConfirmed(age, reboundTouch, approaching, onLine, horn)) return;
            _checkIfPuckWasSaved[defense] = new SaveCheck();
            RecordStop(check);
        }

        private static void IncrementCount<T>(LockDictionary<T, int> counts, T key, string prefix) {
            if (!counts.TryGetValue(key, out int value)) counts.Add(key, 0);
            counts[key] = value + 1;
            if (LegacyPeers.Count != 0) QueueStatUpdate(prefix + key, (value + 1).ToString());
        }

        private static void UndoCount<T>(LockDictionary<T, int> counts, T key, string prefix) {
            if (!counts.TryGetValue(key, out int value) || value <= 0) return;
            counts[key] = value - 1;
            if (LegacyPeers.Count != 0) QueueStatUpdate(prefix + key, (value - 1).ToString());
        }

        private static void UndoBlockCredit(PlayByPlayEvent block) {
            UndoCount(_blocks, block.PlayerSteamId, Codebase.Constants.BLOCK);
            var sideRow = TeamRow((PlayerTeam)block.PlayerTeam);
            if (sideRow[BoardWire.TeamBlocks] > 0) --sideRow[BoardWire.TeamBlocks];
        }

        // Puck can still credit the shooter after an opponent's uncontrolled
        // deflection. Find that last attacking action only when a goal needs
        // it. A new attacking touch, another draw or a credited stop bounds
        // the search, including a second effort from the same shooter.
        private static void RestoreScoringFlight(string scorer, PlayerTeam side) {
            if (_attempt?.PlayerSteamId == scorer && _attempt.PlayerTeam == (int)side) return;
            PlayByPlayEvent block = null;
            for (int i = _playByPlayEvents.Count - 1; i >= 0; --i) {
                var row = _playByPlayEvents[i];
                if (row.Retracted) continue;
                if (row.Draw != drawNumber || row.EventId <= _lastScoredShotId ||
                    row.EventType == PlayByPlayEventType.Faceoff) return;
                if (row.PlayerTeam != (int)side) {
                    if (row.EventType == PlayByPlayEventType.Block) block = row;
                    continue;
                }
                if (row.EventType == PlayByPlayEventType.Pass) return;
                if (row.EventType == PlayByPlayEventType.Touch) {
                    if (row.PlayerSteamId == scorer) _shooterTouch = row;
                    return;
                }
                if (row.EventType != PlayByPlayEventType.Shot) continue;
                if (row.PlayerSteamId != scorer || (row.Outcome != "blocked" && row.Outcome != "missed")) return;
                _attempt = row;
                if (row.Outcome == "blocked" && block != null && !block.Retracted) {
                    block.Retracted = true;
                    UndoBlockCredit(block);
                }
                return;
            }
        }

        private static PlayByPlayEvent RecordOnTargetShot(string id, PlayerTeam team, string goalieId,
            string outcome, float gameTime, Vector3 position, Vector3 velocity, Player scorer = null, int? period = null) {
            // Match only inside this flight. A rebound by the same shooter can
            // arrive well within the old three-second shot lookup window.
            var shot = _attempt;
            if (shot?.PlayerSteamId != id || shot.PlayerTeam != (int)team ||
                shot.EventId <= _lastScoredShotId) shot = null;
            _attempt = null;
            var touch = shot == null && _shooterTouch?.PlayerSteamId == id &&
                _shooterTouch.EventId > _lastScoredShotId ? _shooterTouch : null;
            CancelMiss(touch);
            Vector3 origin = shot?.Position ?? (touch != null && touch.Released ? touch.ReleasePosition : touch?.Position ?? position);
            string flag = DetermineShotFlag(origin, team);
            if (shot != null) {
                shot.Outcome = outcome;
                shot.Flags = flag;
            } else {
                Player shooter = scorer ? scorer : PlayerRegistry.GetPlayerBySteamId(id);
                if (shooter && shooter.Team != team) shooter = null;
                int nextId = _nextPlayByPlayEventId;
                RecordPlayByPlayEventInternal(PlayByPlayEventType.Shot, shooter, origin,
                    touch?.Velocity ?? velocity, outcome, flag,
                    touch?.PlayerSpeed, false, touch?.GameTime ?? gameTime, periodOverride: period,
                    subjectId: id, subjectTeam: team);
                if (_lastEvent?.EventId != nextId || _lastEvent.EventType != PlayByPlayEventType.Shot || _lastEvent.PlayerSteamId != id) return null;
                shot = _lastEvent;
                ReanchorShot(shot, touch);
                IncrementCount(_shotAttempts, id, Codebase.Constants.SHOT_ATTEMPTS);
                IncrementCount(_teamShotAttempts, team, Codebase.Constants.TEAM_SHOT_ATTEMPTS);
            }

            IncrementCount(_sog, id, Codebase.Constants.SOG);
            IncrementCount(_teamShots, team, Codebase.Constants.TEAM_SHOTS);
            if (TraceCounters) LogSOG(id, _sog[id]);
            if (flag == "HomePlate") {
                IncrementCount(_homePlateSogs, id, Codebase.Constants.HOME_PLATE_SOGS);
                IncrementCount(_teamHomePlateSogs, team, Codebase.Constants.TEAM_HOME_PLATE_SOGS);
                if (!string.IsNullOrEmpty(goalieId))
                    IncrementCount(_homePlateShots, goalieId, Codebase.Constants.HOME_PLATE_SHOTS_FACED);
            }
            _lastScoredShotId = shot.EventId;
            return shot;
        }

        private static void RecordStop(SaveCheck check) {
            string id = check.ShooterSteamId;
            PlayerTeam team = check.ShooterTeam;
            string goalieId = check.Goalie.SteamId;
            var shot = RecordOnTargetShot(id, team, goalieId, "on net", check.GameTime, check.Position, check.Velocity, period: check.Period);
            if (shot == null) return;
            if (!_savePerc.TryGetValue(goalieId, out var sv)) _savePerc.Add(goalieId, (0, 0));
            _savePerc[goalieId] = (sv.Saves + 1, sv.Shots + 1);
            ReconcileGoalieShotsFaced(goalieId);
            if (LegacyPeers.Count != 0) QueueStatUpdate(Codebase.Constants.SAVEPERC + goalieId, _savePerc[goalieId].ToString());
            if (TraceCounters) LogSavePerc(goalieId, _savePerc[goalieId].Saves, _savePerc[goalieId].Shots);

            string parts = check.HitStick ? "Stick" : "Body";
            if (shot.Flags == "HomePlate") {
                parts += ",HomePlate";
                IncrementCount(_homePlateSaves, goalieId, Codebase.Constants.HOME_PLATE_SAVES);
            }
            RecordPlayByPlayEventInternal(PlayByPlayEventType.Save, check.Goalie,
                check.Position, check.Velocity, "successful", parts, gameTimeOverride: check.GameTime, periodOverride: check.Period);
            if (_contact?.PlayerSteamId != goalieId) ClearExchange();
            _confirmed = _shooterTouch = null;
            _savedShot = shot;
            _savedStop = _lastEvent?.EventType == PlayByPlayEventType.Save ? _lastEvent : null;
            if (_savedStop != null) {
                shot.Order = ExportOrder.BeforeImpact(shot.Order, check.ImpactOrder);
                _savedStop.Order = check.ImpactOrder;
            }
            _lastScoredShotId = _nextPlayByPlayEventId - 1;
            if (check.HitStick)
                IncrementCount(_stickSaves, goalieId, Codebase.Constants.STICK_SAVES);
            else
                IncrementCount(_bodySaves, goalieId, Codebase.Constants.BODY_SAVES);
        }
    }
}
