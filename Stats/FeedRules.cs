using UnityEngine;

namespace StatsTooltip {
    internal static class FeedRules {
        // Use one snapshot of skating velocity. Beyond half a second the
        // chance of a turn grows quickly, especially on a long bank pass.
        internal const float LeadLimit = .5f;
        internal const float MaxSpeed = 25f;

        internal static float ClosestTime(Vector3 toPlayer, Vector3 incoming, Vector3 skating, float age) {
            float dx = incoming.x - skating.x, dz = incoming.z - skating.z;
            float speed2 = dx*dx + dz*dz;
            if (speed2 <= .01f) return LeadLimit;
            float dot = (toPlayer.x-incoming.x*age)*dx + (toPlayer.z-incoming.z*age)*dz;
            if (dot <= 0) return 0;
            return dot >= speed2*LeadLimit ? LeadLimit : dot/speed2;
        }

        // A loss of possession or a nearby teammate alone is insufficient.
        internal static bool InFlight(double age, Vector3 from, Vector3 point, Vector3 launch) {
            var d = point - from;
            return age >= 0 && age < 6 && d.x*d.x + d.z*d.z >= 4f &&
                   launch.x*launch.x + launch.z*launch.z >= 4f;
        }

        internal static bool Disrupted(Vector3 incoming, Vector3 outgoing) {
            float v2 = ContactRules.Horizontal(incoming), u2 = ContactRules.Horizontal(outgoing);
            if (v2 < 4 || ContactRules.Horizontal(outgoing - incoming) < 4) return false;
            // At least 25% speed loss, or a turn of at least 15 degrees.
            float dot = incoming.x * outgoing.x + incoming.z * outgoing.z;
            return u2 <= .5625f * v2 || dot <= 0 || dot*dot <= .9330127f * v2 * u2;
        }

        // Do not leave a moving skater parked at their last projected
        // position while a slow puck covers the rest of the distance.
        internal static bool WithinForecast(float seconds, float speed2, float reach, float alongSpeed = 0) {
            float rest = seconds - LeadLimit;
            // Motion back along the passing lane shortens the meeting time.
            // Only motion across it or away from the feed adds uncertainty.
            if (alongSpeed < 0) speed2 -= alongSpeed*alongSpeed;
            return rest <= 0 || rest*rest*speed2 <= reach*reach;
        }

        internal static bool Ahead(float along) => along >= -.5f;

        // In a stick battle the puck can pop up or slide under a second
        // teammate's blade without leaving the contest. Half a metre is
        // roughly half of the measured blade span. Never apply a minimum
        // distance to a controlled handoff or an uncontested drop.
        internal static bool StillContested(bool challenged, bool held, double travel,
                                            Vector3 release, Vector3 contact) =>
            challenged && !held && travel >= 0 && travel <= .25 &&
            ContactRules.Horizontal(contact - release) < .5f * .5f;

        // A rim can keep moving up the wall. A reversal or loss of at
        // least half the horizontal speed is a much weaker cue after an
        // uncontrolled redirect. Never cancel a confirmed completion.
        internal static bool Rebound(Vector3 before, Vector3 after) =>
            before.x*after.x + before.z*after.z <= 0 ||
            4f*ContactRules.Horizontal(after) <= ContactRules.Horizontal(before);
    }
}
