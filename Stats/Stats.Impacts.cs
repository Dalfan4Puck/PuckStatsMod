using System.Collections.Generic;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static class RinkLayers {
            internal static readonly int Boards = LayerMask.NameToLayer("Boards");
            internal static readonly int Post = LayerMask.NameToLayer("Goal Post");
            internal static readonly int Frame = LayerMask.NameToLayer("Goal Frame");
            internal static readonly int Net = LayerMask.NameToLayer("Goal Net");
        }

        // Separate from gameplay state so impacts cannot advance possession, change
        // last-touch lookups, qualify a game for export or trigger a client update.
        private sealed class ImpactEvent : PlayByPlayEvent {
            internal RinkContact Contact;
            internal EntityId ColliderId;
            internal bool Shared, Scored;
        }

        private static readonly List<ImpactEvent> impacts = new List<ImpactEvent>();
        private static ScoreContactWindow scoreWindow;
        private static double impactStep = double.NegativeInfinity;
        private static double lastImpact = double.NegativeInfinity;
        private static double lastRebound = double.NegativeInfinity;
        private static BladeWindow blade;
        private static int stepStart;
        private static double playerStep = double.NegativeInfinity;

        private static void NotePlayerImpact() {
            playerStep = Time.fixedTimeAsDouble;
            if (impactStep == playerStep)
                for (int i = stepStart; i < impacts.Count; i++) impacts[i].Shared = true;
        }

        private static bool ObserveRinkImpact(Puck puck, Collision collision, bool scored) {
            Collider other = collision.collider;
            int layer = other.gameObject.layer;
            string surface;
            if (layer == RinkLayers.Boards) {
                if (scored) return true;
                surface = "boards";
            }
            else if (layer == RinkLayers.Net) surface = "net";
            else if (layer == RinkLayers.Post)
                surface = RinkContact.Frame(other is CapsuleCollider capsule ? capsule.direction : -1);
            else if (layer == RinkLayers.Frame) surface = "frame";
            else return false;

            int count = collision.contactCount;
            Vector3 before = puck.VelocityBeforeCollisions;
            if (count == 0 || !RinkContact.Moving(before)) return true;
            double step = Time.fixedTimeAsDouble;
            if (step != impactStep) {
                impactStep = step;
                stepStart = impacts.Count;
            }
            var id = other.GetEntityId();
            for (int i = stepStart; i < impacts.Count; i++)
                if (impacts[i].ColliderId == id) return true;

            // Use one manifold point, the one most directly facing the puck.
            ContactPoint best = collision.GetContact(0);
            float approach = Vector3.Dot(before, best.normal);
            for (int i = 1; i < count; i++) {
                ContactPoint candidate = collision.GetContact(i);
                float dot = Vector3.Dot(before, candidate.normal);
                if (dot < approach) { best = candidate; approach = dot; }
            }
            if (!RinkContact.Impact(approach, collision.impulse)) return true;
            lastImpact = step;
            var after = puck.Rigidbody.linearVelocity;
            if (surface != "boards" || FeedRules.Rebound(before,after)) lastRebound = step;
            blade.Impact(step);
            if (pendingCheck != null && checkStep == step) checkShared = true;
            // The game exposes step velocities. Several simultaneous contacts
            // cannot be separated into independent reflections.
            for (int i = stepStart; i < impacts.Count; i++) impacts[i].Shared = true;
            impacts.Add(new ImpactEvent {
                EventType = PlayByPlayEventType.RinkImpact,
                Period = GetCurrentPeriod(), GameTime = GetCurrentGameTime(),
                ColliderId = id, Scored = scored, Shared = impacts.Count != stepStart || step == playerStep,
                Contact = new RinkContact(surface, best.point, RinkSpace.ToLocal(best.point),
                                          before, after, best.normal)
            });
            return true;
        }
    }
}
