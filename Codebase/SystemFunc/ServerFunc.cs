using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Codebase {
    /// <summary>
    /// Class containing code for server functions.
    /// </summary>
    public static class ServerFunc {
        /// <summary>
        /// Function that returns true if the instance is a dedicated server.
        /// b1117+ uses ApplicationManager.IsDedicatedGameServer; older builds fall back to headless graphics.
        /// </summary>
        /// <returns>Bool, true if this is a dedicated server.</returns>
        public static bool IsDedicatedServer() {
            try {
                PropertyInfo dedicatedProp = typeof(ApplicationManager).GetProperty(
                    "IsDedicatedGameServer",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (dedicatedProp != null && dedicatedProp.PropertyType == typeof(bool))
                    return (bool)dedicatedProp.GetValue(null);
            }
            catch { }

            return SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;
        }
    }
}
