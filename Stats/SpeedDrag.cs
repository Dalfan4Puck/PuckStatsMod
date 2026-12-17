using System;

namespace StatsTooltip {
    // The phl_beta2 preset updates damping before each physics step. Do not
    // assume a server runs that preset based on its name or a loaded mod.
    internal struct SpeedDrag {
        internal const float Base = .30f;
        internal bool Active { get; private set; }

        internal void Observe(float speedSquared, float damping, float dt) {
            if (Math.Abs(dt - .01f) > .00001f || !(speedSquared >= 0 && speedSquared <= 2601)) {
                Active = false;
                return;
            }
            if (speedSquared < 506.25f) {
                // Below 22.5 m/s this cannot identify a preset. Reject a
                // different low speed damping without enabling a stock game.
                if (speedSquared <= 400f && Math.Abs(damping - Base) > .00002f) Active = false;
                return;
            }
            float extra = MathF.Sqrt(speedSquared) - 20f;
            float expected = Base * (1 + .0014f * extra * extra * extra);
            Active = Math.Abs(damping - expected) <= .00002f * expected;
        }

        // Integrate only the high-speed part of a queried lane, never every
        // frame. Horizontal direction is invariant under gravity and drag.
        // No extrapolated board, player or goalie impacts.
        internal static bool TryCross(float y, float vy, float horizontal, float distance,
                                      float gravity, float dt, out float height, out float seconds) {
            height = y;
            seconds = 0;
            if (!(horizontal > 0 && distance >= 0 && dt > 0)) return false;
            if (distance == 0) return true;
            for (int i = 0; i < 160 && horizontal * horizontal + vy * vy > 400f; ++i) {
                float extra = MathF.Sqrt(horizontal * horizontal + vy * vy) - 20f;
                float factor = 1f - dt * Base * (1f + .0014f * extra * extra * extra);
                horizontal *= factor;
                vy = (vy + gravity * dt) * factor;
                if (horizontal <= .25f) return false;
                float advance = horizontal * dt;
                if (advance >= distance) {
                    float last = distance / horizontal;
                    seconds += last;
                    height = Math.Max(0, height + vy * last);
                    return true;
                }
                height += vy * dt;
                if (height < 0) { height = 0; vy = Math.Max(0, vy); }
                distance -= advance;
                seconds += dt;
            }

            // Closed form of the remaining fixed-step velocity recurrence:
            // v[n+1] = (v[n] + gravity * dt) * a. Use double for the
            // difference of near-equal times on short tail segments.
            double a = 1d - dt * Base;
            double span = (double)distance / horizontal;
            double left = 1d - span * Base / a;
            if (horizontal * left < .25) return false;
            double time = dt * Math.Log(left) / Math.Log(a);
            height = (float)Math.Max(0d, height + vy * span + gravity * a / Base * (time - span));
            seconds += (float)time;
            return true;
        }
    }
}
