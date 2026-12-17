using System;
using System.Collections.Generic;

namespace Codebase {
    /// <summary>
    /// Stats-private replacement for the removed string EventManager bus. StatsLive
    /// re-publishes typed game events here under their old names; keeping them off
    /// PHL.ModEventBus means another mod's bridge can never double-count them.
    /// Messages to or from other mods go through PHL.ModEventBus.
    /// </summary>
    public static class ModEventBus {
        static readonly Dictionary<string, List<Action<Dictionary<string, object>>>> _listeners =
            new Dictionary<string, List<Action<Dictionary<string, object>>>>();

        public static void AddEventListener(string eventName, Action<Dictionary<string, object>> handler) {
            if (string.IsNullOrEmpty(eventName) || handler == null)
                return;

            if (!_listeners.TryGetValue(eventName, out List<Action<Dictionary<string, object>>> list)) {
                list = new List<Action<Dictionary<string, object>>>();
                _listeners[eventName] = list;
            }

            if (!list.Contains(handler))
                list.Add(handler);
        }

        public static void RemoveEventListener(string eventName, Action<Dictionary<string, object>> handler) {
            if (handler == null || string.IsNullOrEmpty(eventName))
                return;
            if (_listeners.TryGetValue(eventName, out List<Action<Dictionary<string, object>>> list))
                list.Remove(handler);
        }

        public static void TriggerEvent(string eventName, Dictionary<string, object> message) {
            if (string.IsNullOrEmpty(eventName) || !_listeners.TryGetValue(eventName, out List<Action<Dictionary<string, object>>> list))
                return;

            Action<Dictionary<string, object>>[] snapshot = list.ToArray();
            for (int i = 0; i < snapshot.Length; i++) {
                try {
                    snapshot[i](message);
                }
                catch (Exception ex) {
                    UnityEngine.Debug.LogError("[Stats] Mod event " + eventName + " listener failed: " + ex.Message);
                }
            }
        }
    }
}
