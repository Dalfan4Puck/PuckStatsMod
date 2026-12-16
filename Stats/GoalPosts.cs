using System;
using UnityEngine;

namespace StatsTooltip {
    // The score trigger sits behind the front of the frame. At a sharp
    // angle the centre line may pass through an upright to reach that box.
    internal readonly struct GoalPosts {
        private readonly float x, z, acrossX, acrossZ, forwardX, forwardZ, half, radius2;

        internal GoalPosts(Vector3 left, Vector3 right, float radius, Vector3 inside) {
            this = default;
            float dx = right.x-left.x, dz = right.z-left.z;
            float width = MathF.Sqrt(dx*dx + dz*dz);
            if (!(radius > 0 && width > 2*radius)) return;
            x = (left.x+right.x)*.5f;
            z = (left.z+right.z)*.5f;
            acrossX = dx/width;
            acrossZ = dz/width;
            float depth = (inside.z-z)*acrossX - (inside.x-x)*acrossZ;
            if (MathF.Abs(depth) < .001f) return;
            float sign = depth > 0 ? 1 : -1;
            forwardX = -acrossZ*sign;
            forwardZ = acrossX*sign;
            half = width*.5f;
            radius2 = radius*radius;
        }

        internal bool Allows(Vector3 p, Vector3 v) {
            if (radius2 == 0) return true;
            float dx = x-p.x, dz = z-p.z;
            float depth = dx*forwardX + dz*forwardZ;
            float approach = v.x*forwardX + v.z*forwardZ;
            // The puck may already have glanced off the post and passed it.
            if (depth <= 0 || approach <= 0) return true;
            float lateral = v.x*acrossX + v.z*acrossZ;
            float offset = dx*acrossX + dz*acrossZ;
            // Signed clearance perpendicular to the horizontal path. Compare
            // squared lengths so no angle, square root or physics query is needed.
            // Use only the solid post. An edge of the puck can glance in.
            float clearance = half*approach - MathF.Abs(lateral*depth - offset*approach);
            return clearance > 0 && clearance*clearance > radius2*(approach*approach + lateral*lateral);
        }
    }
}
