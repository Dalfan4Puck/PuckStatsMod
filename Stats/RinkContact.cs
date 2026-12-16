using System.Globalization;
using UnityEngine;

namespace StatsTooltip {
    // The puck can reach the back mesh a few ticks after the goal line.
    internal struct ScoreContactWindow {
        internal GamePhase Phase { get; private set; }
        private double start;
        internal void Enter(GamePhase phase, double now) {
            if (phase == Phase) return;
            start = Phase == GamePhase.Play ? now : double.NegativeInfinity;
            Phase = phase;
        }
        internal bool Allows(GamePhase phase, double now) =>
            Phase == phase && (phase == GamePhase.RedScore || phase == GamePhase.BlueScore) &&
            now >= start && now - start <= .5;
    }

    // Physics observations only. Keep the existing CSV width and skip all roster work.
    internal readonly struct RinkContact {
        internal readonly string Surface;
        internal readonly Vector3 Point, Local, Incoming, Outgoing, Normal;
        internal RinkContact(string surface, Vector3 point, Vector3 local, Vector3 incoming,
                             Vector3 outgoing, Vector3 normal) {
            Surface = surface;
            Point = point;
            Local = local;
            Incoming = incoming;
            Outgoing = outgoing;
            Normal = normal;
        }

        internal static string Frame(int capsuleAxis) =>
            capsuleAxis == 1 ? "post" : capsuleAxis == 0 ? "crossbar" : "frame";

        internal static bool Moving(Vector3 v) => v.sqrMagnitude >= .01f; // 0.1 m/s

        // Continuous collision detection can report Enter again when the puck
        // is already moving away from the boards. Keep the incoming impact.
        internal static bool Impact(float normalSpeed, Vector3 impulse) =>
            normalSpeed < -.025f || (normalSpeed <= .025f && impulse.sqrMagnitude > .000001f);

        private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        internal string Csv(string game, int id, int period, float elapsed, bool sharedStep, bool scored = false,
                            string original = "") {
            string flags = string.Join("|", Surface, F(Outgoing.x), F(Outgoing.y), F(Outgoing.z),
                                      F(Normal.x), F(Normal.y), F(Normal.z));
            if (sharedStep) flags += "|shared";
            if (scored) flags += "|scored";
            return string.Join(",", game, id.ToString(), period.ToString(),
                elapsed.ToString("F3", CultureInfo.InvariantCulture), "", "", "", "",
                "rinkimpact", "", "", flags, F(Point.x), F(Point.y), F(Point.z),
                "", "", "", "", "", "", "", // no player, force or scalar speed
                "", "", "", "", "", "",     // no lineup
                Local.x == Point.x ? "" : F(Local.x), Local.z == Point.z ? "" : F(Local.z),
                F(Incoming.x), F(Incoming.y), F(Incoming.z), "", "", original);
        }
    }
}
