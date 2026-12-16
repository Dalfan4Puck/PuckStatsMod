using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;

namespace StatsTooltip {
    public partial class Stats {
        // Keep Puck's Steam profile action. A public PHL profile is a separate,
        // explicit click with no HTTP requests during play or while hovering.
        [HarmonyPatch(typeof(UIScoreboard), "GetPlayerContextMenuItems")]
        private static class ProfileMenuPatch {
            [HarmonyPostfix]
            private static void Postfix(Player __0, List<ContextMenuItem> __result) {
                if (__result == null || !__0 || __0.IsBot || !ShowStats) return;
                string id = __0.SteamId;
                if (!QueueRecord.ValidId(id) || PlayerUtils.IsIdentityHidden(id)) return;
                __result.Insert(Math.Min(1, __result.Count), new ContextMenuItem("VIEW PHLSTATS PROFILE", () => {
                    if (Visible(__0,id)) Application.OpenURL("https://phlstats.com/player/" + id);
                }));
                if (MayLoad(id))
                    __result.Insert(Math.Min(2,__result.Count), new ContextMenuItem("LOAD PHL QUEUE RECORDS", () => {
                        if (Visible(__0,id) && MayLoad(id)) LoadRecord(id);
                    }));
            }
            private static bool Visible(Player player, string id) => ShowStats && player && !player.IsBot &&
                player.SteamId == id && !PlayerUtils.IsIdentityHidden(id);
        }

        private static Dictionary<string, QueueRecord> records;
        private static UnityWebRequest lookup;
        private static double nextLookup;

        private static QueueRecord CachedRecord(string id) => records != null &&
            records.TryGetValue(id,out var record) && record.Expires > Time.realtimeSinceStartupAsDouble ? record : null;

        private static bool MayLoad(string id) => _clientConfig.ShowQueueRecords && lookup == null &&
            Time.realtimeSinceStartupAsDouble >= nextLookup && CachedRecord(id) == null;

        private static void LoadRecord(string id) {
            double now = Time.realtimeSinceStartupAsDouble;
            nextLookup = now + 1;
            records ??= new Dictionary<string, QueueRecord>();
            if (records.Count >= 64) records.Clear();
            records[id] = new QueueRecord(now + 10, "Loading queue records...");
            try {
                var request = lookup = UnityWebRequest.Get("https://phlstats.com/api/player/" + id + "/queue-card");
                request.timeout = 4;
                request.redirectLimit = 0;
                request.SendWebRequest().completed += _ => {
                    if (!ReferenceEquals(lookup, request)) return;
                    string body = null;
                    try {
                        if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200 &&
                            request.downloadedBytes <= 1024) body = request.downloadHandler.text;
                    } finally {
                        lookup = null;
                        request.Dispose();
                        FinishRecord(id,body);
                    }
                };
            } catch (Exception) {
                lookup?.Dispose();
                lookup = null;
                FinishRecord(id,null);
            }
        }

        private static void FinishRecord(string id, string json) {
            if (records == null) return;
            records[id] = QueueRecord.Parse(json,Time.realtimeSinceStartupAsDouble);
            if (visibleCard is PlayerBox card && card.Id == id) card.Refresh();
        }

        private static void StopQueueLookup() {
            var request = lookup;
            lookup = null;
            records = null;
            nextLookup = 0;
            if (request == null) return;
            request.Abort();
            request.Dispose();
        }
    }
}
