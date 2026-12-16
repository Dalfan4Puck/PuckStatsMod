using System;
using System.Collections.Generic;

namespace PHL
{
    // Cross-mod string event bus for PHL mods on B1572+, which removed the string
    // EventManager API.
    //
    // Copy this file verbatim into each mod. Every copy compiles to its own internal
    // type, but they all keep the listener table in the same AppDomain slot using
    // only BCL types, so every mod that includes it shares one bus.
    //
    // Canonical copy: DALF MOD LIBRARY/shared/PHL.ModEventBus.cs. Change the slot
    // name only together with every copy.
    //
    // Mod-to-mod messages only. Do not re-publish vanilla game events here: if two
    // mods bridged the same event, every listener would see it twice. Subscribe to
    // the typed EventManager messages instead.
    internal static class ModEventBus
    {
        private const string Slot = "PHL.ModEventBus.v1";

        private static Dictionary<string, List<Action<Dictionary<string, object>>>> Table
        {
            get
            {
                AppDomain domain = AppDomain.CurrentDomain;
                var table = domain.GetData(Slot) as Dictionary<string, List<Action<Dictionary<string, object>>>>;
                if (table != null) return table;

                // A static lock field would be per copy; typeof(object) is shared by all.
                lock (typeof(object))
                {
                    table = domain.GetData(Slot) as Dictionary<string, List<Action<Dictionary<string, object>>>>;
                    if (table == null)
                    {
                        table = new Dictionary<string, List<Action<Dictionary<string, object>>>>();
                        domain.SetData(Slot, table);
                    }
                    return table;
                }
            }
        }

        internal static void AddEventListener(string eventName, Action<Dictionary<string, object>> handler)
        {
            if (string.IsNullOrEmpty(eventName) || handler == null) return;
            var table = Table;
            lock (table)
            {
                if (!table.TryGetValue(eventName, out var list))
                {
                    list = new List<Action<Dictionary<string, object>>>();
                    table[eventName] = list;
                }
                if (!list.Contains(handler)) list.Add(handler);
            }
        }

        internal static void RemoveEventListener(string eventName, Action<Dictionary<string, object>> handler)
        {
            if (string.IsNullOrEmpty(eventName) || handler == null) return;
            var table = Table;
            lock (table)
            {
                if (table.TryGetValue(eventName, out var list)) list.Remove(handler);
            }
        }

        internal static void TriggerEvent(string eventName, Dictionary<string, object> message)
        {
            if (string.IsNullOrEmpty(eventName)) return;

            Action<Dictionary<string, object>>[] snapshot;
            var table = Table;
            lock (table)
            {
                if (!table.TryGetValue(eventName, out var list) || list.Count == 0) return;
                snapshot = list.ToArray();
            }

            for (int i = 0; i < snapshot.Length; i++)
            {
                try { snapshot[i](message); }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[PHL.ModEventBus] " + eventName + " listener failed: " + ex.Message);
                }
            }
        }
    }
}
