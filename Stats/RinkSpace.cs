using UnityEngine;

namespace StatsTooltip
{
    /// <summary>
    /// Shot, zone, and crease tests were written for rink 1, where ice center is the
    /// world origin. Cloned sheets are the same ice shifted in the world. Subtract the
    /// nearest sheet origin so those tests see rink-local coordinates. A sheet whose
    /// origin is the world origin is returned unchanged, so rink 1 stays on the same
    /// numbers the season files were recorded with.
    /// </summary>
    internal static class RinkSpace
    {
        // Vanilla nets sit on these local offsets. Used only to recover a sheet origin
        // from a goal; rink 1 then falls through to the raw world position.
        private const float BlueNetLocalZ = 41.02f;
        private const float RedNetLocalZ = -41.02f;
        private const float NetLocalX = -0.38f;

        private static Goal[] goals = System.Array.Empty<Goal>();
        private static float nextScan;

        internal static Vector3 ToLocal(Vector3 world)
        {
            Vector3 origin = NearestOrigin(world);
            if (origin.sqrMagnitude < 1f)
                return world;
            return new Vector3(world.x - origin.x, world.y, world.z - origin.z);
        }

        private static Vector3 NearestOrigin(Vector3 world)
        {
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 2f;
                goals = Object.FindObjectsByType<Goal>(FindObjectsSortMode.None);
            }

            float best = float.MaxValue;
            Vector3 origin = Vector3.zero;
            if (goals == null)
                return origin;

            for (int i = 0; i < goals.Length; i++)
            {
                Goal goal = goals[i];
                if (goal == null)
                    continue;
                float netZ = goal.Team == PlayerTeam.Blue ? BlueNetLocalZ : RedNetLocalZ;
                Vector3 candidate = new Vector3(
                    goal.transform.position.x - NetLocalX,
                    0f,
                    goal.transform.position.z - netZ);
                float dx = world.x - candidate.x;
                float dz = world.z - candidate.z;
                float d = dx * dx + dz * dz;
                if (d < best)
                {
                    best = d;
                    origin = candidate;
                }
            }

            return origin;
        }
    }
}
