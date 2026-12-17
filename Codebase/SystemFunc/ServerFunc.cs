namespace Codebase {
    /// <summary>
    /// Class containing code for server functions.
    /// </summary>
    public static class ServerFunc {
        /// <summary>
        /// Function that returns true if the instance is a dedicated server.
        /// Uses the current role without reflection on physics callbacks.
        /// </summary>
        public static bool IsDedicatedServer() {
            return ApplicationManager.IsDedicatedGameServer;
        }
    }
}
