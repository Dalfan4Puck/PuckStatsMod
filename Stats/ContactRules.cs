using System;
using UnityEngine;

namespace StatsTooltip {
    // Puck calls a release after merging short interruptions in contact.
    // Keep the original instant, including if notification crosses a clock tick.
    internal static class ContactRules {
        internal static double ReleaseAge(float released, float now) =>
            released > 0 && now > released ? Math.Min(1.0, now - released) : 0;

        internal static float ReleaseClock(float touch, float now, double age) =>
            Math.Max(touch, now - (float)age);

        // ReleasedAt is a float from the fixed physics clock. Quantize the
        // delay, not the absolute uptime. A single step can flush two lifts.
        internal static double ReleaseStep(double step, double age, float delta) =>
            age > 0 && delta > 0 ? step - Math.Round(age / delta) * delta : step;

        internal static float Horizontal(Vector3 v) => v.x*v.x + v.z*v.z;

        // A short push in reach of the carrier can point through a distant
        // goal. Only reconsider a skater block. Never filter goalie contacts.
        internal static bool ClosePush(double age, float travel2, float speed2, float distance, float seconds) =>
            age >= 0 && age <= .250001 && travel2 < 4f && speed2 < 144f &&
            distance > 6f && seconds > 2f;

        // A quick brush of the original carrier's blade during the check
        // may continue the defender's clearance. A new turn or trap ends it.
        internal static bool Glance(Vector3 before, Vector3 after) {
            float speed = Horizontal(before);
            float dot = before.x * after.x + before.z * after.z;
            return speed > 0 && Horizontal(after) >= .64f * speed &&
                dot > 0 && dot * dot >= .9567727f * speed * Horizontal(after);
        }

        // A falling puck can lose all of its vertical speed on the ice. Only
        // count the part of the change a stick needs to direct across the rink.
        internal static float Redirection(Vector3 before, Vector3 after) {
            float change = Horizontal(after - before);
            if (change < 4f) return 0;
            float initial = Horizontal(before);
            if (initial < 4f) return change;
            float final = Horizontal(after);
            float dot = before.x*after.x + before.z*after.z;
            // A firm trap, acceleration or 12-degree turn is meaningful even
            // if the player never held it for the native half-second.
            return final <= .64f * initial || final >= 1.3225f * initial ||
                   dot <= 0 || dot*dot <= .9567727f * initial * final ? change : 0;
        }

        internal static bool Dislodge(Vector3 before, Vector3 after, Vector3 impulse, float mass = .375f) {
            if (Horizontal(before) > 144f || !(mass > 0f)) return false;
            float change = Redirection(before, after);
            if (change <= 0) return false;
            // Require the stick's own horizontal impulse along the observed
            // change to explain at least 1 m/s and a quarter of that change.
            // The sign of a reported contact depends on the reporting actor.
            float projection = impulse.x*(after.x-before.x) + impulse.z*(after.z-before.z);
            return projection*projection >= mass*mass * change * Math.Max(1f, change*.0625f);
        }
    }

    // Keep the earliest real surface hit since a blade touched the puck. A
    // later bank, between a physical lift and its callback, is still a pass.
    internal struct BladeWindow {
        private double surface;
        internal void Begin(double step, double lastImpact) =>
            surface = step == lastImpact ? step : double.PositiveInfinity;
        internal void Impact(double step) { if (step < surface) surface = step; }
        internal bool Mixed(double lift, float delta) => surface <= lift + .5 * delta;
    }

    // One official touch plus one or more impulses from that same stick.
    // Puck and CollisionReporter can receive the first callback in either
    // order. A merge of two separated taps must not join their impulses.
    internal struct CheckEvidence {
        internal const double Window = .050001;
        private string defender;
        private Vector3 incoming, impulse;
        private double first, last;
        private bool official, closed;
        internal bool Waiting => official && !closed;
        internal bool Active(double step, float delta, double surface) =>
            Waiting && step >= last && step - first <= Window &&
            step - last <= delta + .000001 && surface < first;

        internal void Contact(string id, double step) {
            // Preserve only the corresponding raw callback from this step.
            if (official || first != step || id != defender) this = default;
        }

        internal bool Observe(string id, double step, float delta, double surface, float mass,
                              Vector3 before, Vector3 after, Vector3 push, bool touch) {
            if (string.IsNullOrEmpty(id)) return false;
            if (id != defender || (first != step && !Active(step,delta,surface))) {
                this = default;
                first = step;
                defender = id;
                incoming = before;
            }
            if (closed || surface >= first || ContactRules.Horizontal(incoming) > 144f) {
                closed = true;
                return false;
            }
            last = step;
            if (touch) official = true;
            else impulse += push;
            if (!official || !ContactRules.Dislodge(incoming, after, impulse, mass)) return false;
            closed = true;
            return true;
        }
    }

    // A defender can graze a stickhandling shot before the shooter lets go.
    // The release notifications may be flushed together in either order.
    // Never use callback arrival order as evidence for the last blade.
    internal struct OverlapRelease {
        private double began, first, second;
        private Vector3 previous;
        internal Vector3 Velocity, Position;
        internal float Clock;
        internal bool Complete => first >= 0 && second >= 0;
        internal void Begin(double now) {
            began = now;
            first = second = -1;
        }
        internal void Lift(bool shooter, double time, Vector3 point, Vector3 velocity, float clock) {
            if (shooter) {
                first = time;
                Position = point;
                Velocity = velocity;
                Clock = clock;
            } else {
                second = time;
                previous = velocity;
            }
        }
        internal bool Candidate(bool controlled, double surface, float dt) =>
            Complete && second >= began - .5*dt && first - second > .5*dt &&
            first - began <= .400001 && (surface < began || surface > first + .5*dt) &&
            ContactRules.Horizontal(Velocity) >= 144f &&
            (controlled || ContactRules.Redirection(previous,Velocity)>0);
    }

    // A check is decided at loss. Recovery is an independent decision made
    // by PossessionLedger at gain. Neither decision requires a polling loop.
    internal struct StickChallenge {
        private string owner, defender;
        private double lastCarrier, firstChallenge, changed;
        private bool ambiguous;
        internal string Defender => defender;
        internal void Gain(string id, double step) {
            this = default;
            owner = id;
            lastCarrier = step;
        }

        internal void Touch(string id, bool teammate, bool stick, double step) {
            if (owner == null) return;
            if (!stick || teammate) {
                defender = null;
                ambiguous = false;
                lastCarrier = stick && id == owner ? step : double.NegativeInfinity;
                return;
            }
            if (defender == null) {
                defender = id;
                firstChallenge = step;
                changed = double.NegativeInfinity;
            } else if (id != defender) {
                ambiguous = true;
            }
        }

        internal void Lift(string id, double step) {
            // The carrier can lift during the first few contact steps, before
            // the last small push reaches the disruption threshold.
            if (id == owner && (defender == null || step - firstChallenge <= CheckEvidence.Window) &&
                step > lastCarrier && !double.IsNegativeInfinity(lastCarrier))
                lastCarrier = step;
        }

        internal bool Disrupted(string id, double step, bool carrierOnStick) {
            if (defender == null || defender != id || ambiguous || step - firstChallenge > .25 ||
                double.IsNegativeInfinity(lastCarrier) ||
                (!carrierOnStick && firstChallenge - lastCarrier > .25) ||
                !double.IsNegativeInfinity(changed)) return false;
            changed = step;
            return true;
        }

        internal bool Confirm(string carrier, string player, double loss) =>
            carrier == owner && player == defender && !ambiguous && !double.IsNegativeInfinity(changed) &&
            loss >= changed && loss - firstChallenge <= .25;
    }
}
