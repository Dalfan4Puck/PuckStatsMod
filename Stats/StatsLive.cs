using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Codebase;
using UnityEngine;
using UnityEngine.UIElements;

namespace StatsTooltip {
    /// <summary>
    /// Lookups and event hooks for the current Puck build. Singletons keep the live
    /// object in a private static field named instance. Player, puck, and game-state
    /// reads go through the registries and GlobalStateManager.
    /// </summary>
    static class StatsLive {
        public static GameManager Game => Singleton<GameManager>();
        public static ChatManager Chat => Singleton<ChatManager>();
        public static AdminManager Admin => Singleton<AdminManager>();

        public static UIScoreboard Scoreboard =>
            UnityEngine.Object.FindAnyObjectByType<UIScoreboard>(FindObjectsInactive.Include);

        public static UIGameState GameStateUi =>
            UnityEngine.Object.FindAnyObjectByType<UIGameState>(FindObjectsInactive.Include);

        public static int TickRate {
            get {
                int frame = Server.FrameRate;
                if (frame > 0)
                    return frame;
                float dt = Time.fixedDeltaTime;
                if (dt <= 0f)
                    return 60;
                return Mathf.Max(1, Mathf.RoundToInt(1f / dt));
            }
        }

        public static string ServerName => Server.Name.ToString();

        public static Server Server {
            get {
                ServerManager manager = Singleton<ServerManager>();
                if (manager == null)
                    return default;

                FieldInfo field = typeof(ServerManager).GetField("Server", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                object raw = field?.GetValue(manager);
                if (raw is Server direct)
                    return direct;

                PropertyInfo value = raw?.GetType().GetProperty("Value");
                if (value?.GetValue(raw) is Server boxed)
                    return boxed;

                return default;
            }
        }

        public static List<Player> GetSpawnedPlayers(PlayerTeam team, bool includeReplay = false) {
            return PlayerRegistry.GetPlayersByTeam(team, includeReplay)
                .Where(player => player != null && player.IsCharacterSpawned)
                .ToList();
        }

        public static VisualElement ScoreboardWindow(UIScoreboard scoreboard) {
            if (scoreboard == null)
                return null;

            try {
                FieldInfo field = typeof(UIScoreboard).GetField("scoreboard", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field?.GetValue(scoreboard) is VisualElement window)
                    return window;
            }
            catch { }

            return scoreboard.View != null ? scoreboard.View.Q("Scoreboard") : null;
        }

        public static VisualElement ScoreboardHeader(UIScoreboard scoreboard) {
            VisualElement window = ScoreboardWindow(scoreboard);
            if (window == null)
                return null;

            VisualElement table = window.Q("Players");
            return table?.Q("TableHeader")
                ?? table?.Q("Header")
                ?? window.Q("Content")?.Q("TableHeader")
                ?? window.Q("Content")?.Q("Header");
        }

        public static Dictionary<Player, VisualElement> PlayerRowMap(UIScoreboard scoreboard) {
            Dictionary<Player, VisualElement> map = new Dictionary<Player, VisualElement>();
            if (scoreboard == null)
                return map;

            foreach (Player player in PlayerRegistry.GetPlayers()) {
                if (player == null)
                    continue;
                if (TryGetPlayerRow(scoreboard, player, out VisualElement row))
                    map[player] = row;
            }

            return map;
        }

        public static bool TryGetPlayerRow(UIScoreboard scoreboard, Player player, out VisualElement row) {
            row = null;
            if (scoreboard == null || player == null)
                return false;

            object rows = typeof(UIScoreboard).GetField("playerRows", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(scoreboard);
            if (rows == null)
                return false;

            MethodInfo tryGet = rows.GetType().GetMethod("TryGetRow");
            if (tryGet == null)
                return false;

            object[] args = { player, null };
            bool found = (bool)tryGet.Invoke(rows, args);
            row = args[1] as VisualElement;
            return found && row != null;
        }

        public static void SortScoreboard(UIScoreboard scoreboard, Comparison<Player> comparison) {
            if (scoreboard == null || comparison == null)
                return;

            object rows = typeof(UIScoreboard).GetField("playerRows", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(scoreboard);
            if (rows == null)
                return;

            MethodInfo sort = rows.GetType().GetMethod("Sort", new[] { typeof(Comparison<Player>) });
            sort?.Invoke(rows, new object[] { comparison });
        }

        static EventListener _gameEvents;

        public static void StartGameEvents() {
            if (_gameEvents != null)
                return;

            _gameEvents = new EventListener();
            _gameEvents.Subscribe<ClientConnectedToServer>(message =>
                ModEventBus.TriggerEvent("Event_Everyone_OnClientConnected", One("clientId", message.ClientId)));
            _gameEvents.Subscribe<ClientDisconnectedFromServer>(message =>
                ModEventBus.TriggerEvent("Event_Everyone_OnClientDisconnected", One("clientId", message.ClientId)));
            _gameEvents.Subscribe<PlayerGameStateChanged>(message =>
                ModEventBus.TriggerEvent("Event_Everyone_OnPlayerGameStateChanged", new Dictionary<string, object> {
                    { "player", message.Player },
                    { "oldGameState", message.OldGameState },
                    { "newGameState", message.NewGameState },
                }));
            _gameEvents.Subscribe<GameStateChanged>(message =>
                ModEventBus.TriggerEvent("Event_Everyone_OnGameStateChanged", new Dictionary<string, object> {
                    { "oldGameState", message.OldGameState },
                    { "newGameState", message.NewGameState },
                }));
            _gameEvents.Subscribe<ClientStopped>(message =>
                ModEventBus.TriggerEvent("Event_OnClientStopped", new Dictionary<string, object> {
                    { "wasHost", message.WasHost },
                }));
            _gameEvents.Subscribe<PlayerDespawned>(message => {
                if (message.Player == null)
                    return;
                Stats.UIScoreboard_RemovePlayer_Patch.Postfix(message.Player);
            });
        }

        public static void StopGameEvents() {
            _gameEvents?.Dispose();
            _gameEvents = null;
        }

        static Dictionary<string, object> One(string key, object value) {
            return new Dictionary<string, object> { { key, value } };
        }

        static T Singleton<T>() where T : UnityEngine.Object {
            Type cursor = typeof(T).BaseType;
            while (cursor != null) {
                if (cursor.IsGenericType) {
                    string name = cursor.GetGenericTypeDefinition().Name;
                    if (name.StartsWith("MonoBehaviourSingleton", StringComparison.Ordinal)
                        || name.StartsWith("NetworkBehaviourSingleton", StringComparison.Ordinal)) {
                        FieldInfo field = cursor.GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
                        T found = field?.GetValue(null) as T;
                        if (found != null)
                            return found;
                    }
                }
                cursor = cursor.BaseType;
            }

            return UnityEngine.Object.FindAnyObjectByType<T>();
        }
    }
}
