using System;
using System.Collections.Generic;
using System.Linq;

namespace StatsTooltip {
    internal sealed class ExportActivity {
        private readonly HashSet<string> actors = new HashSet<string>();
        internal int Events { get; private set; }
        internal int Players => actors.Count;
        internal bool MeetsLimit => Players >= 8 && Events >= 300;

        internal void Record(string actor) {
            ++Events;
            if (!string.IsNullOrEmpty(actor)) actors.Add(actor);
        }
    }

    internal static class ExportOrder {
        // A shot discovered only when a stop is confirmed needs an order slot
        // before the impact, even when a rebound has already been recorded.
        internal static int ReserveImpact(ref int next) {
            next += 2;
            return next - 1;
        }

        internal static int BeforeImpact(int shot, int impact) => System.Math.Min(shot, impact - 1);

        internal static System.Collections.Generic.IEnumerable<T> Sort<T>(
            System.Collections.Generic.IEnumerable<T> rows, System.Func<T,int> period,
            System.Func<T,float> elapsed, System.Func<T,int> order, System.Func<T,bool> end) =>
            rows.OrderBy(end).ThenBy(period).ThenBy(elapsed).ThenBy(order);

        // Older clocks kept interpolating into the final tick. Preserve the order
        // of those events but stop elapsed time at the next draw or final horn.
        internal static System.Collections.Generic.IEnumerable<(T Row, float Time)> Timeline<T>(
            System.Collections.Generic.IEnumerable<T> rows, System.Func<T,int> period,
            System.Func<T,float> elapsed, System.Func<T,int> order, System.Func<T,bool> end,
            System.Func<T,int> draw, PlayClock clock = null) {
            // A late stop belongs to the play that produced it. A resumed
            // whole-second game clock cannot move the next draw before a goal.
            var sorted = rows.OrderBy(end).ThenBy(period).ThenBy(draw).ThenBy(elapsed).ThenBy(order).ToArray();
            float previous = 0;
            int next = 0;
            float boundary = float.PositiveInfinity;
            for (int i = 0; i < sorted.Length; i++) {
                var row = sorted[i];
                if (i == next) {
                    next++;
                    while (next < sorted.Length && !end(sorted[next]) && period(sorted[next]) == period(row) &&
                           draw(sorted[next]) == draw(row))
                        next++;
                    boundary = next < sorted.Length ? elapsed(sorted[next]) : float.PositiveInfinity;
                }
                float t = elapsed(row);
                if (clock != null) t = clock.Display(period(row), t);
                if (t > boundary && t - boundary <= 1f) t = boundary;
                previous = System.Math.Max(previous, t);
                yield return (row, previous);
            }
        }
    }

    // One incoming puck can generate many stick and body callbacks in one physics step.
    // Only a new skater contact can start another flight. Collision exits never do.
    internal sealed class ShotFlight {
        private double lastImpact = double.NegativeInfinity;
        private bool released;
        internal string Shooter { get; private set; }
        internal int Team { get; private set; }

        internal void Start(string shooter, int team, double step) {
            if (step <= lastImpact) return;
            Shooter = shooter;
            Team = team;
            released = false;
        }

        internal void Release(string player) {
            if (player == Shooter) released = true;
        }

        internal bool Unreleased(string player) => !released && player != null && player == Shooter;

        // A puck still on the attacker's blade can point through the opening
        // for a single step while being carried. Let the normal stick check
        // rules handle that challenge. Keep slow released shots and fast
        // attempts stopped before the shooter's release callback.
        internal bool CanBlock(float horizontalSquared) =>
            Shooter != null && (released || horizontalSquared >= 12f * 12f);

        internal bool TakeImpact(int attackingTeam, double step, out string shooter) {
            shooter = Shooter;
            Shooter = null;
            lastImpact = step;
            return Team == attackingTeam && !string.IsNullOrEmpty(shooter);
        }

        internal void Reset() {
            Shooter = null;
            released = false;
            lastImpact = double.NegativeInfinity;
        }
    }

    // Sample the countdown at game-state changes, even in seconds with no
    // puck contacts. A stoppage freezes the fraction until the next live tick.
    internal sealed class PlayClock {
        private int period, remaining;
        private double whole, fraction, anchor;
        private float lastRead, lastEventTime;
        private readonly System.Collections.Generic.Dictionary<int,float> ends = new(4);
        private bool playing;
        internal void Reset() {
            ends.Clear();
            period = remaining = 0;
            whole = fraction = anchor = 0;
            lastEventTime = lastRead = 0;
            playing = false;
        }

        internal void Observe(int currentPeriod, int tick, double now) {
            if (currentPeriod <= 0 || tick < 0) return;
            bool firstZero = tick == 0 && (period != currentPeriod || remaining != 0);
            if (period == currentPeriod && remaining == 0 && tick > 0) ends.Remove(currentPeriod);
            if (currentPeriod != period) {
                if (period > 0) whole += remaining;
                period = currentPeriod;
                remaining = tick;
                fraction = 0;
                anchor = now;
            } else if (tick != remaining) {
                // A clock correction must never make the event stream go backwards.
                if (tick < remaining) {
                    whole += remaining - tick;
                    fraction = 0;
                }
                remaining = tick;
                anchor = now;
            }
            if (firstZero) ends[currentPeriod] = (float)whole;
            if (!playing) {
                anchor = now;
                lastEventTime = (float)whole;
            }
            playing = true;
        }

        private double Fraction(double now) => playing && remaining > 0
            ? System.Math.Min(.999, fraction + System.Math.Max(0, now - anchor)) : fraction;

        internal void Freeze(double now) {
            EventTime(now);
            fraction = Fraction(now);
            playing = false;
        }

        // Faceoffs resume at a whole tick. Restart the event fraction on
        // that tick instead of saturating at .999 for the rest of the second.
        // Shift totals still use the continuous clock in Read().
        internal float EventTime(double now) {
            if (playing) {
                // Puck can still simulate live contacts with 0 on the HUD.
                double part = Math.Min(.999,Math.Max(0,now-anchor));
                lastEventTime = Math.Max(lastEventTime,(float)(whole+part));
            }
            return lastEventTime;
        }

        internal float Display(int p,float measured) =>
            ends.TryGetValue(p, out float limit) ? Math.Min(limit,measured) : measured;
        internal float MatchLength(float measured) => Display(period,measured);

        // Keep the ordered game clock compatible and only write a second
        // value when the next draw compressed this play's final fraction.
        internal static string Original(float observed, float ordered) =>
            Math.Abs(observed-ordered) < .0005f ? "" :
            observed.ToString("F3",System.Globalization.CultureInfo.InvariantCulture);

        internal float Read(double now) => lastRead = System.Math.Max(lastRead, (float)(whole + Fraction(now)));
    }

    internal static class ScoringRules {
        // Goals are appended by the game's scoring callback. The GWG is the
        // winner's (loser's final total + 1)th goal, including own goals.
        internal static (PlayerTeam Team, int Index) Winner(int count, System.Func<int, string> sideAt) {
            int blue = 0, red = 0;
            for (int i = 0; i < count; ++i) {
                string side = sideAt(i);
                if (side == "Blue") blue++;
                else if (side == "Red") red++;
            }
            if (red == blue) return (PlayerTeam.None, -1);
            var winner = blue > red ? PlayerTeam.Blue : PlayerTeam.Red;
            var name = winner == PlayerTeam.Blue ? "Blue" : "Red";
            int remaining = System.Math.Min(blue, red) + 1;
            for (int i = 0; i < count; ++i) {
                if (sideAt(i) == name && --remaining == 0) return (winner, i);
            }
            return (PlayerTeam.None, -1);
        }

        // Let a live puck roll over the line. A distinct rebound touch ends the
        // previous flight even when it happens before the next server clock tick.
        internal const double SaveDelay = 0.12;
        internal static bool StopConfirmed(double elapsed, bool reboundTouch, bool approaching, bool onLine, bool horn = false) {
            if (elapsed <= 0) return false;
            if (reboundTouch) return true;
            return (horn || elapsed >= SaveDelay) && !approaching && (horn || !onLine || elapsed >= 1.5);
        }

        internal static bool CompletedPass(bool sameTeam, bool differentPlayer, bool draw, double seconds) {
            // Two blades sharing one physics step leave no measured flight.
            // A pass taking just one real step is still eligible.
            return sameTeam && differentPlayer && !draw && seconds > 0 && seconds < 6;
        }

        internal static bool Slot(PlayerTeam team, float x, float z) {
            float depth = team == PlayerTeam.Blue ? -z : team == PlayerTeam.Red ? z : 0;
            if (depth < 18f || depth > 40f) return false;
            float halfWidth = depth <= 30f ? 11f : 11f - 0.9f * (depth - 30f);
            return System.Math.Abs(x) <= halfWidth + .01f;
        }

        internal static string DrawOutcome(PlayerTeam side, PlayerTeam winner) =>
            winner == PlayerTeam.None ? "neutral" : side == winner ? "successful" : "failed";

        // Redirects can be quicker than the native control window. Require a
        // meaningful change to the velocity vector, not a grazing contact.
        internal static bool Directed(bool controlled, float speedSquared, float deltaSquared) =>
            speedSquared >= 0.0625f && (controlled || deltaSquared >= 4f);

        internal static bool Receive(bool controlled, bool shot, float deltaSquared) =>
            controlled || shot || deltaSquared >= 4f;

        // Two quick contacts with the defending team can be a ricochet into
        // the goalie. Look for control on either end of a hard, goalward puck.
        internal static bool Parry(PlayerTeam team, bool senderHeld, bool goalieHeld, double travel,
                                   float localZ, float vz, float speedSquared) =>
            !senderHeld && !goalieHeld && travel >= 0 && travel <= .4 && speedSquared >= 144f &&
            (team == PlayerTeam.Blue ? localZ >= 30f && vz > 0 : localZ <= -30f && vz < 0);

        internal static bool Block(bool opponent, bool incoming, bool outgoing) =>
            opponent && incoming && !outgoing;

        internal static (bool exit, bool entry) Crossing(bool continuous, int from, int to) =>
            (continuous && from == -1 && to >= 0, continuous && from <= 0 && to == 1);

        // Blue moves toward negative Z. A puck exactly on the line is neutral.
        private const float BlueLine = 13.11f;
        internal static int Zone(float z, PlayerTeam team) {
            if (System.Math.Abs(z) <= BlueLine) return 0;
            return (z > 0) == (team == PlayerTeam.Blue) ? -1 : 1;
        }

        // Sample only to catch a crossing hidden inside a continuous hold.
        // Require the puck to move 15 cm clear of the line before switching
        // sides. A real touch or release still uses the exact boundary.
        internal static int HeldZone(int previous, float localZ, PlayerTeam team) {
            const float clearance = .15f;
            float depth = team == PlayerTeam.Blue ? -localZ : localZ;
            if (depth < -BlueLine - clearance) return -1;
            if (depth > BlueLine + clearance) return 1;
            return System.Math.Abs(depth) < BlueLine - clearance ? 0 : previous;
        }

        // A later recovery by the same player does not prove a continuous carry.
        internal static bool ZoneLink(bool sameTeam, bool pass, bool samePlayer,
                                      bool held, bool ended, bool nowHeld) =>
            sameTeam && (pass || (samePlayer && held && !ended && nowHeld));

        internal static double Rating(bool goalie, int goals, int assists, int shots, int passes,
            int blocks, int hits, int takes, int losses, int exits, int entries, int saves, int allowed,
            bool winnerGoal, bool won, bool final) {
            double total = (goals + (final && winnerGoal ? 0.5 : 0)) * (goalie ? 175 : 70)
                + assists * 30 + shots * 7.5 + passes * 2.5 + blocks * 5 + hits * 2.5
                + (takes - losses) * 5 + exits + entries + saves * 10;
            if (final && goalie && saves > 0 && allowed == 0) total += 100;
            return final && won ? total * 1.1 : total;
        }
    }
}
