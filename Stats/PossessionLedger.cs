using System;
using System.Globalization;

namespace StatsTooltip {
    // One ledger for the live match puck. Time is simulation seconds. No wall clock,
    // per-frame player scan, overlap, or retrospective edits to player totals.
    internal sealed class PossessionLedger {
        // A direct feed has the same travel limit as a tooltip pass. Allow the
        // receiver a separate window to meet Puck's hold / tap requirement.
        private const double FlightLimit = 6.0;
        private const double SecureLimit = 1.5;
        private const double ChallengeLimit = 0.6;
        private const double PressureLimit = 0.2;
        private const double DrawHoldSeconds = 0.2;
        private readonly Action<string, PlayerTeam, double> credit;
        internal delegate void Travel(string sender, string recipient, PlayerTeam team, float start, double duration, double end);
        private readonly Travel travel;
        private float leftClock, relayClock;
        internal string Owner { get; private set; }
        internal PlayerTeam Team { get; private set; } = PlayerTeam.None;
        private double since, gainedAt;
        // A draw can generate a native three-tap claim while both centers
        // are still fighting for the puck. Require one continuous carry past
        // the 200 ms challenge window, or confirmed team travel on a pass.
        // Flushing a scoreboard snapshot must never restart that window.
        internal bool SecuresDraw(string creditedPlayer) =>
            creditedPlayer == null || (Owner == creditedPlayer && since >= gainedAt + DrawHoldSeconds);
        private string challenger;
        private double challengedAt;
        private string passer, receiver, relay;
        private double relayAt;
        private PlayerTeam sendingTeam;
        private double leftAt, firstTouch, lastTouch, interceptUntil;
        private bool directed, contested, taken;
        internal bool PendingNativeTake => taken;
        internal bool OwnerShot { get; private set; }
        internal void CheckedCarry(string id) {
            if (id == Owner) OwnerShot = false;
        }
        private string stoppedShooter;

        internal PossessionLedger(Action<string, PlayerTeam, double> add, Travel record = null) {
            credit = add;
            travel = record;
        }

        internal static string Encode(double seconds) => seconds.ToString("F2", CultureInfo.InvariantCulture);
        internal static bool TryDecode(string text, out double value) {
            // Older servers formatted decimal seconds in their own locale.
            return double.TryParse(text?.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out value) && value >= 0 && !double.IsInfinity(value);
        }

        internal void Flush(double now) {
            if (Owner == null || now <= since) return;
            double duration = now - since;
            since = now;
            credit(Owner, Team, duration);
        }

        internal void End(double now) {
            Flush(now);
            Clear();
        }

        internal void Clear() {
            stoppedShooter = null;
            ClearExchange();
        }

        // A goalie can release and retouch a rebound before the shooter's
        // delayed claim. Ending that loose exchange must preserve the stop.
        private void ClearExchange() {
            Owner = passer = receiver = challenger = relay = null;
            Team = PlayerTeam.None;
            directed = contested = taken = OwnerShot = false;
        }

        // A shot can be stopped while its shooter is still the controller.
        // Keep timing that interval, but don't award a steal when it ends.
        // Conversely, a delayed impact may settle a loose release.
        internal void Shot(string shooter, bool stopped = false) {
            if (shooter == null) return;
            if (Owner == shooter) OwnerShot = true;
            else if (Owner == null && passer == shooter) ClearExchange();
            // A prior three-tap claim can mature after a save or block. If
            // the shooter hasn't touched it again, keep the native time but
            // don't treat the recovery of that shot as a new challenge.
            if (stopped && Owner != shooter) stoppedShooter = shooter;
        }

        internal void Forget(string id, double now) {
            if (id == null) return;
            if (id == stoppedShooter) stoppedShooter = null;
            if (id == Owner || id == passer || id == receiver) End(now);
            else if (id == challenger) challenger = null;
        }

        internal void Touch(string id, PlayerTeam team, bool stick, double now, bool moving = true,
                            bool defenderInReach = false) {
            if (stick && id == stoppedShooter) stoppedShooter = null;
            if (Owner != null) {
                if (stick && id == Owner) OwnerShot = false;
                if (team == Team || !stick) challenger = null;
                else { challenger = id; challengedAt = now; }
                return;
            }
            if (passer == null) return;
            if (receiver == null && !moving) { ClearExchange(); return; }
            // A quick return or redirect is confirmed by the next teammate's
            // stick. Do not carry the original passer into a subsequent giveaway.
            if (relay != null && stick && team == sendingTeam && id != relay &&
                now - relayAt <= FlightLimit) {
                CreditFlight(firstTouch);
                passer = relay;
                leftAt = relayAt;
                leftClock = relayClock;
                receiver = relay = null;
                directed = false;
            }
            if (id == relay) relay = null;
            // A scramble, a self-recovery or a body deflection breaks the link.
            if (!stick || id == passer || (receiver == null && now - leftAt > FlightLimit) ||
                (receiver != null && id != receiver)) {
                ClearExchange();
                return;
            }
            if (receiver == null) {
                receiver = id;
                firstTouch = now;
                if (defenderInReach && team != sendingTeam && now >= leftAt && now-leftAt <= PressureLimit)
                    contested = true;
                if (now > interceptUntil) directed = false;
            } else if (now - lastTouch > SecureLimit) {
                ClearExchange();
                return;
            }
            lastTouch = now;
        }

        // A receiver can skate into the passing lane after the carrier loses
        // reach. This second reading comes from an actual breakup. It never
        // starts a new chain or awards credit before the defender has control.
        internal void Intercepted(string source, string defender) {
            if (passer != null && passer == source && receiver != null && receiver == defender)
                directed = true;
        }

        internal void Lose(string id, double now, bool shot, bool aimedAtTeammate, bool takenAway,
                           double laneSeconds = FlightLimit, bool moving = true, float clock = 0) {
            if (Owner == null || Owner != id) return;
            Flush(now);
            if (shot || OwnerShot) { ClearExchange(); return; }
            passer = Owner;
            sendingTeam = Team;
            leftAt = now;
            leftClock = clock;
            directed = aimedAtTeammate;
            interceptUntil = now + laneSeconds;
            taken = takenAway;
            contested = challenger != null && now - challengedAt <= ChallengeLimit;
            if (!taken && !contested && !moving) { ClearExchange(); return; }
            receiver = contested ? challenger : null;
            firstTouch = lastTouch = now;
            Owner = null;
            Team = PlayerTeam.None;
        }

        // Also support a clean feed straight into a one-timer when neither
        // player had time to become the game's controller.
        internal void LooseRelease(string id, PlayerTeam team, double now, bool shot, bool moving, float clock = 0) {
            if (Owner != null) return;
            if (passer != null && now - leftAt > FlightLimit + SecureLimit) ClearExchange();
            if (passer == null) {
                if (!shot && moving) {
                    passer = id;
                    sendingTeam = team;
                    leftAt = now;
                    leftClock = clock;
                }
                return;
            }
            if (id != receiver || team != sendingTeam || contested || taken) return;
            if (now - firstTouch > SecureLimit) { ClearExchange(); return; }
            if (shot) {
                CreditFlight(firstTouch);
                ClearExchange();
            } else if (moving) {
                relay = id;
                relayAt = now;
                relayClock = clock;
            }
        }

        private void CreditFlight(double end) {
            if (end <= leftAt) return;
            credit(null, sendingTeam, end - leftAt);
            travel?.Invoke(passer,receiver,sendingTeam,leftClock,end-leftAt,end);
        }

        // Returns the previous controller only when the new owner earned a
        // takeaway. This single decision drives both sides of the stat pair.
        internal string Gain(string id, PlayerTeam team, double now, bool goalie = false) {
            if (id == null || (id == Owner && team == Team)) return null;
            bool afterStop = stoppedShooter == id;
            string loser = null;
            if (Owner != null) End(now); // Missing loss: close the clock, do not infer a steal.
            if (passer != null && id != passer) {
                // Three taps can take longer than a hold. A continuous series
                // of touches is stronger evidence than a fixed delay alone.
                bool secured = receiver == id && now - lastTouch <= SecureLimit &&
                               now - firstTouch <= 2 * SecureLimit;
                if (team == sendingTeam) {
                    if (secured && !contested && !taken) CreditFlight(now);
                } else if ((taken && now - leftAt <= 0.1) ||
                           (secured && (contested || (directed && !goalie)))) {
                    loser = passer;
                }
            }
            Clear();
            Owner = id;
            OwnerShot = afterStop;
            Team = team;
            gainedAt = since = now;
            return loser;
        }
    }
}
