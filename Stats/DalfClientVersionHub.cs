using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace StatsTooltip
{
    // Shared across CompTweaksUnlimited, NetworkPerfServer, and StatsTooltip over
    // PHL.ModEventBus. Keep the Event_* names and dictionary keys identical in all
    // copies.
    //
    // Each server-side mod claims itself and reports per-client handshake results.
    // The highest-priority live hub waits for names + late Hellos, then sends one
    // chat line listing every outdated or missing required mod.
    internal static class DalfClientVersionHub
    {
        internal const string EventReport = "Event_Dalf_ClientModVersion";
        internal const string EventClaim = "Event_Dalf_VersionHubClaim";
        internal const string EventRelease = "Event_Dalf_VersionHubRelease";

        internal const string KeyCtu = "ctu";
        internal const string KeyNetPerf = "networkperf";
        internal const string KeyStats = "stats";

        internal const int PriorityCtu = 30;
        internal const int PriorityNetPerf = 20;
        internal const int PriorityStats = 10;

        private const float GraceSec = 22f;
        private const float NameWaitSec = 15f;
        private const string ChatColor = "#e67e22";

        private static readonly Dictionary<string, Claim> _claims = new Dictionary<string, Claim>();
        private static readonly Dictionary<string, Dictionary<string, object>> _ownClaims = new Dictionary<string, Dictionary<string, object>>();
        private static readonly Dictionary<ulong, ClientWatch> _clients = new Dictionary<ulong, ClientWatch>();
        private static readonly Queue<string> _broadcasts = new Queue<string>();

        private static Action<Dictionary<string, object>> _onReport;
        private static Action<Dictionary<string, object>> _onClaim;
        private static Action<Dictionary<string, object>> _onRelease;
        private static Action<ClientConnectedToServer> _onClientConnected;
        private static Action<ClientDisconnectedFromServer> _onClientDisconnected;

        private static bool _started;
        private static int _myPriority;
        private static int _leaderPriority;
        private static GameObject _host;

        private struct Claim
        {
            public string DisplayName;
            public string RequiredVersion;
            public int Priority;
        }

        private sealed class ClientWatch
        {
            public ulong ClientId;
            public float ConnectedAt;
            public bool Flushed;
            public readonly Dictionary<string, ClientModReport> Reports = new Dictionary<string, ClientModReport>();
        }

        private struct ClientModReport
        {
            public string ClientVersion;
            public string Status;
        }

        internal static void Start(int priority, string modKey, string displayName, string requiredVersion)
        {
            if (!_started)
            {
                _started = true;
                _myPriority = priority;
                _leaderPriority = priority;
                _onReport = OnReportEvent;
                _onClaim = OnClaimEvent;
                _onRelease = OnReleaseEvent;
                _onClientConnected = OnClientConnectedToServer;
                _onClientDisconnected = OnClientDisconnectedFromServer;
                PHL.ModEventBus.AddEventListener(EventReport, _onReport);
                PHL.ModEventBus.AddEventListener(EventClaim, _onClaim);
                PHL.ModEventBus.AddEventListener(EventRelease, _onRelease);
                EventManager.Subscribe(_onClientConnected);
                EventManager.Subscribe(_onClientDisconnected);
                EnsureHost();
            }

            if (_myPriority < priority) _myPriority = priority;
            if (_leaderPriority < priority) _leaderPriority = priority;

            Dictionary<string, object> claim = new Dictionary<string, object>
            {
                { "priority", priority },
                { "modKey", modKey ?? string.Empty },
                { "displayName", displayName ?? modKey ?? "?" },
                { "requiredVersion", requiredVersion ?? string.Empty },
            };
            _ownClaims[modKey ?? string.Empty] = claim;
            PHL.ModEventBus.TriggerEvent(EventClaim, claim);
        }

        internal static void Stop()
        {
            if (!_started) return;
            PHL.ModEventBus.RemoveEventListener(EventReport, _onReport);
            PHL.ModEventBus.RemoveEventListener(EventClaim, _onClaim);
            PHL.ModEventBus.RemoveEventListener(EventRelease, _onRelease);
            EventManager.Unsubscribe(_onClientConnected);
            EventManager.Unsubscribe(_onClientDisconnected);

            foreach (string key in new List<string>(_ownClaims.Keys))
                PHL.ModEventBus.TriggerEvent(EventRelease, new Dictionary<string, object> { { "modKey", key } });

            _started = false;
            _claims.Clear();
            _ownClaims.Clear();
            _clients.Clear();
            _broadcasts.Clear();
            DestroyHost();
        }

        internal static void Report(ulong clientId, string modKey, string clientVersion, bool outdated)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>
            {
                { "clientId", clientId },
                { "modKey", modKey ?? string.Empty },
                { "clientVersion", clientVersion ?? string.Empty },
                { "status", outdated ? "outdated" : "ok" },
            };
            PHL.ModEventBus.TriggerEvent(EventReport, payload);
        }

        internal static bool IsOutdated(string clientVersion, string requiredVersion)
        {
            if (string.IsNullOrEmpty(clientVersion) || clientVersion == "1")
                return true;
            if (clientVersion == requiredVersion)
                return false;

            Version client;
            Version required;
            if (Version.TryParse(clientVersion, out client) && Version.TryParse(requiredVersion, out required))
                return client < required;

            int clientBuild, requiredBuild;
            if (TryBuildOrdinal(clientVersion, out clientBuild) && TryBuildOrdinal(requiredVersion, out requiredBuild))
                return clientBuild < requiredBuild;

            return clientVersion != requiredVersion;
        }

        internal static void Pump()
        {
            if (!_started) return;

            float now = Time.unscaledTime;
            List<ulong> due = null;
            foreach (KeyValuePair<ulong, ClientWatch> kv in _clients)
            {
                ClientWatch watch = kv.Value;
                if (watch.Flushed) continue;
                if (now - watch.ConnectedAt < GraceSec) continue;
                if (due == null) due = new List<ulong>();
                due.Add(kv.Key);
            }

            if (due != null && IsLeader())
            {
                for (int i = 0; i < due.Count; i++)
                    TryFlush(due[i], now);
            }

            FlushChat();
        }

        private static bool IsLeader()
        {
            return _myPriority >= _leaderPriority;
        }

        private static void OnClaimEvent(Dictionary<string, object> message)
        {
            if (message == null) return;
            object rawKey, rawName, rawVer, rawPri;
            if (!message.TryGetValue("modKey", out rawKey)) return;
            string key = rawKey as string;
            if (string.IsNullOrEmpty(key)) return;

            Claim claim;
            claim.DisplayName = message.TryGetValue("displayName", out rawName) ? (rawName as string ?? key) : key;
            claim.RequiredVersion = message.TryGetValue("requiredVersion", out rawVer) ? (rawVer as string ?? string.Empty) : string.Empty;
            claim.Priority = 0;
            if (message.TryGetValue("priority", out rawPri) && rawPri != null)
                claim.Priority = Convert.ToInt32(rawPri);

            bool isNew = !_claims.ContainsKey(key);
            _claims[key] = claim;
            if (claim.Priority > _leaderPriority) _leaderPriority = claim.Priority;

            // A hub that started after us missed our claim. Answer once per new key;
            // hubs that already know us ignore the repeat, so this settles in one round.
            if (isNew && !_ownClaims.ContainsKey(key))
            {
                foreach (Dictionary<string, object> own in new List<Dictionary<string, object>>(_ownClaims.Values))
                    PHL.ModEventBus.TriggerEvent(EventClaim, own);
            }
        }

        private static void OnReleaseEvent(Dictionary<string, object> message)
        {
            if (message == null) return;
            object rawKey;
            if (!message.TryGetValue("modKey", out rawKey)) return;
            string key = rawKey as string;
            if (string.IsNullOrEmpty(key) || _ownClaims.ContainsKey(key)) return;
            if (!_claims.Remove(key)) return;

            _leaderPriority = _myPriority;
            foreach (KeyValuePair<string, Claim> kv in _claims)
                if (kv.Value.Priority > _leaderPriority) _leaderPriority = kv.Value.Priority;
        }

        private static void OnReportEvent(Dictionary<string, object> message)
        {
            if (message == null) return;
            object rawId, rawKey, rawVer, rawStatus;
            if (!message.TryGetValue("clientId", out rawId) || rawId == null) return;
            ulong clientId = Convert.ToUInt64(rawId);
            if (IsHostId(clientId)) return;

            string key = message.TryGetValue("modKey", out rawKey) ? (rawKey as string ?? string.Empty) : string.Empty;
            if (string.IsNullOrEmpty(key)) return;

            ClientWatch watch = EnsureWatch(clientId, Time.unscaledTime);
            ClientModReport report;
            report.ClientVersion = message.TryGetValue("clientVersion", out rawVer) ? (rawVer as string ?? string.Empty) : string.Empty;
            report.Status = message.TryGetValue("status", out rawStatus) ? (rawStatus as string ?? "ok") : "ok";
            watch.Reports[key] = report;
        }

        private static void OnClientConnectedToServer(ClientConnectedToServer message)
        {
            if (IsHostId(message.ClientId)) return;
            EnsureWatch(message.ClientId, Time.unscaledTime);
        }

        private static void OnClientDisconnectedFromServer(ClientDisconnectedFromServer message)
        {
            _clients.Remove(message.ClientId);
        }

        private static ClientWatch EnsureWatch(ulong clientId, float now)
        {
            ClientWatch watch;
            if (_clients.TryGetValue(clientId, out watch)) return watch;
            watch = new ClientWatch { ClientId = clientId, ConnectedAt = now };
            _clients[clientId] = watch;
            return watch;
        }

        private static void TryFlush(ulong clientId, float now)
        {
            ClientWatch watch;
            if (!_clients.TryGetValue(clientId, out watch) || watch.Flushed) return;

            string name = ResolveName(clientId);
            if (string.IsNullOrEmpty(name) && now - watch.ConnectedAt < GraceSec + NameWaitSec)
                return;
            if (string.IsNullOrEmpty(name)) name = "client " + clientId;

            List<string> problems = new List<string>();
            foreach (KeyValuePair<string, Claim> kv in _claims)
            {
                ClientModReport report;
                if (watch.Reports.TryGetValue(kv.Key, out report))
                {
                    if (report.Status == "ok") continue;
                    string seen = string.IsNullOrEmpty(report.ClientVersion) ? "unknown" : report.ClientVersion;
                    problems.Add(kv.Value.DisplayName + " (client " + seen + ", server " + kv.Value.RequiredVersion + ")");
                }
                else
                {
                    problems.Add(kv.Value.DisplayName + " (missing, server " + kv.Value.RequiredVersion + ")");
                }
            }

            watch.Flushed = true;
            if (problems.Count == 0) return;

            _broadcasts.Enqueue(name + " has an outdated or missing required mod: " + string.Join("; ", problems.ToArray()));
        }

        private static void FlushChat()
        {
            if (_broadcasts.Count == 0) return;
            ChatManager chat = StatsLive.Chat;
            if (chat == null)
            {
                _broadcasts.Clear();
                return;
            }

            while (_broadcasts.Count > 0)
            {
                string text = _broadcasts.Dequeue();
                try { chat.Server_BroadcastChatMessage(text, ChatColor); }
                catch (Exception) { /* chat not ready this frame */ }
            }
        }

        private static string ResolveName(ulong clientId)
        {
            try
            {
                Player player = PlayerRegistry.GetPlayerByClientId(clientId);
                if (player == null) return null;
                string name = player.Username;
                return string.IsNullOrEmpty(name) ? null : name;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsHostId(ulong clientId)
        {
            NetworkManager nm = NetworkManager.Singleton;
            return nm != null && nm.IsServer && !nm.IsClient && clientId == nm.LocalClientId;
        }

        private static bool TryBuildOrdinal(string version, out int build)
        {
            build = 0;
            if (string.IsNullOrEmpty(version)) return false;
            int i = version.LastIndexOf("-b", StringComparison.OrdinalIgnoreCase);
            if (i < 0 || i + 2 >= version.Length) return false;
            return int.TryParse(version.Substring(i + 2), out build);
        }

        private static void EnsureHost()
        {
            if (_host != null) return;
            _host = new GameObject("DalfClientVersionHub");
            UnityEngine.Object.DontDestroyOnLoad(_host);
            _host.hideFlags = HideFlags.HideAndDontSave;
            _host.AddComponent<DalfClientVersionHubHost>();
        }

        private static void DestroyHost()
        {
            if (_host == null) return;
            UnityEngine.Object.Destroy(_host);
            _host = null;
        }
    }

    internal sealed class DalfClientVersionHubHost : MonoBehaviour
    {
        private void Update()
        {
            DalfClientVersionHub.Pump();
        }
    }
}
