using System.Diagnostics;
using UnityEngine;

namespace Codebase {
    /// <summary>
    /// Class containing code for puck functions.
    /// </summary>
    public class PuckFunc {
        /// <summary>
        /// Returns the live world-space puck radius after any scale mods (CompetitivePuckTweaks, etc.).
        /// Reads lossyScale so it stays correct if scale is applied after spawn or changed mid-game.
        /// </summary>
        public static float GetEffectivePuckRadius(Transform puckTransform) {
            if (puckTransform == null)
                return Constants.PUCK_RADIUS;

            float scale = puckTransform.lossyScale.x;
            if (scale <= 0.01f)
                scale = 1f;

            return Constants.PUCK_RADIUS * scale;
        }

        public static float GetEffectivePuckRadius(Puck puck) {
            return GetEffectivePuckRadius(puck != null ? puck.transform : null);
        }

        public static bool PuckIsTipped(string playerSteamId, int maxTippedMilliseconds, LockDictionary<string, Stopwatch> playersCurrentPuckTouch,
            LockDictionary<string, Stopwatch> lastTimeOnCollisionStayOrExitWasCalled) {
            if (!playersCurrentPuckTouch.TryGetValue(playerSteamId, out Stopwatch currentPuckTouchWatch))
                return false;

            if (!lastTimeOnCollisionStayOrExitWasCalled.TryGetValue(playerSteamId, out Stopwatch lastPuckExitWatch))
                return false;

            if (currentPuckTouchWatch.ElapsedMilliseconds - lastPuckExitWatch.ElapsedMilliseconds < maxTippedMilliseconds)
                return true;

            return false;
        }
    }
}
