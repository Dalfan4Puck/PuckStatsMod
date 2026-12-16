using System;
using UnityEngine;

namespace StatsTooltip {
    // One live match puck. Feed logical stick events, not every collider.
    internal struct PuckDuel {
        private struct Stick {
            internal string Id;
            internal PlayerTeam Team;
            internal Vector3 Point;
            internal double At;
            internal bool On;
        }

        private Stick first, second;
        private double challenged, quietUntil;
        internal string First => first.Id;
        internal string Second => second.Id;
        internal bool Pending => second.Id != null;
        internal bool Includes(string id) => id != null && (first.Id == id || second.Id == id);

        internal static bool AtDraw(Vector3 local) => local.x * local.x + local.z * local.z <= 2.25f;

        internal bool Touch(string id, PlayerTeam team, double now, Vector3 point, float incomingSquared) {
            if (string.IsNullOrEmpty(id) || (team != PlayerTeam.Blue && team != PlayerTeam.Red)) {
                this = default;
                return false;
            }
            if (now < quietUntil) return false;
            if (Pending && !first.On && !second.On) {
                var last = first.At > second.At ? first : second;
                if (now - last.At > .35 || (point - last.Point).sqrMagnitude > 1.25f * 1.25f)
                    this = default;
            }
            if (Pending) {
                if (!Includes(id)) {
                    // A scrum is not evidence for an individual loss.
                    Stop(now);
                    return false;
                }
                if (id == first.Id) first.On = true;
                else second.On = true;
                challenged = now;
                return false;
            }

            var current = new Stick { Id = id, Team = team, Point = point, At = now, On = true };
            // A close poke can follow a release immediately. Two sticks along
            // the trajectory of a fast shot/pass alone do not establish a duel.
            if (first.Id == null || first.Team == team || first.Id == id ||
                incomingSquared > 12f * 12f || (!first.On &&
                (now - first.At > .2 || (point - first.Point).sqrMagnitude > 1.25f * 1.25f))) {
                first = current;
                return false;
            }
            second = current;
            challenged = now;
            return true;
        }

        internal void Release(string id, double now, Vector3 point) {
            if (first.Id == id) Lift(ref first, now, point);
            else if (second.Id == id) Lift(ref second, now, point);
        }

        private static void Lift(ref Stick stick, double now, Vector3 point) {
            if (!stick.On) return;
            stick.On = false;
            stick.Point = point;
            stick.At = now;
        }

        // Simultaneous releases have no reliable order.
        internal bool CleanRelease(string id, double now) {
            if (!Pending || !Includes(id)) return false;
            var mine = id == first.Id ? first : second;
            var other = id == first.Id ? second : first;
            return !mine.On && !other.On && mine.At == now && now - other.At > .0001 && now >= challenged;
        }

        internal void Interrupt(double now) {
            if (Pending) Stop(now);
            else first = default;
        }

        internal void Stop(double now) {
            this = default;
            quietUntil = now + .35;
        }

        // Run before each contact change, gain, loss or stoppage. No timer.
        // A long uninterrupted hold can be recognized on its closing callback.
        internal string Decide(double now, string owner, bool gained = false, bool holding = true) {
            if (!Pending) return null;
            if (!first.On && !second.On && now - Math.Max(first.At, second.At) > 1) {
                this = default;
                return null;
            }
            if (owner == null) return null;
            if (!Includes(owner)) {
                Stop(now);
                return null;
            }
            var mine = first.Id == owner ? first : second;
            var other = first.Id == owner ? second : first;
            if (other.On) return null;
            bool won = gained
                ? mine.On || (mine.At > other.At && now - mine.At <= .25)
                : holding && mine.On && now - Math.Max(challenged, other.At) >= .2;
            if (!won) return null;
            Stop(now);
            return owner;
        }
    }
}
