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

        // StandardGameMode sets the result before announcing GameOver. Read
        // it once, and keep no reference to the native per-player statistics.
        internal static GameResult FinishedResult(int blue, int red) {
            try {
                var manager = Singleton<GameModeManager>();
                if (!manager) return null;
                const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
                var mode = typeof(GameModeManager).GetField("selectedGameMode",flags)?.GetValue(manager);
                if (mode?.GetType().GetField("gameResult",flags)?.GetValue(mode) is GameResult result)
                    return CopyResult(result,blue,red);
            } catch (Exception ex) {
                Debug.LogWarning("Stats Tooltip could not read the final result. " + ex.Message);
            }
            return null;
        }

        internal static GameResult CopyResult(GameResult result, int blue, int red) {
            if (result == null || result.blueScore != blue || result.redScore != red ||
                (result.winningTeam != PlayerTeam.Blue && result.winningTeam != PlayerTeam.Red)) return null;
            return new GameResult { winningTeam = result.winningTeam, forfeit = result.forfeit,
                blueScore = blue, redScore = red };
        }

        private static UIScoreboard currentBoard;
        public static UIScoreboard Scoreboard => currentBoard ? currentBoard :
            (currentBoard = UnityEngine.Object.FindAnyObjectByType<UIScoreboard>(FindObjectsInactive.Include));

        private static readonly FieldInfo RowsField = typeof(UIScoreboard).GetField("playerRows",
            BindingFlags.Instance | BindingFlags.NonPublic);

        public static UIGameState GameStateUi =>
            UnityEngine.Object.FindAnyObjectByType<UIGameState>(FindObjectsInactive.Include);

        public static string ServerName => GlobalStateManager.Server.Name.ToString();
        private static readonly FieldInfo WindowField = typeof(UIScoreboard).GetField("scoreboard",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        public static VisualElement ScoreboardWindow(UIScoreboard scoreboard) {
            if (scoreboard == null)
                return null;

            try {
                if (WindowField?.GetValue(scoreboard) is VisualElement window)
                    return window;
            }
            catch { }

            return scoreboard.View != null ? scoreboard.View.Q("Scoreboard") : null;
        }

        // The current build exposes TableRows<T>. Resolve the private field once
        // per render. Avoid MethodInfo.Invoke, argument arrays and boxing per row.
        public static TableRows<Player> ScoreboardRows(UIScoreboard scoreboard) =>
            scoreboard ? RowsField?.GetValue(scoreboard) as TableRows<Player> : null;

        public static bool TryGetPlayerRow(UIScoreboard scoreboard, Player player, out VisualElement row) {
            row = null;
            var rows = ScoreboardRows(scoreboard);
            return rows != null && player && rows.TryGetRow(player, out row);
        }

        public static void SortScoreboard(UIScoreboard scoreboard, Comparison<Player> comparison) {
            if (comparison != null) ScoreboardRows(scoreboard)?.Sort(comparison);
        }

        static EventListener _gameEvents;

        public static void StartGameEvents() {
            if (_gameEvents != null)
                return;

            _gameEvents = new EventListener();
            if (ServerFunc.IsDedicatedServer()) {
                PhysicsManager.OnBeforeSimulate += Stats.BeforeFlightStep;
                _gameEvents.Subscribe<PuckControlGained>(Stats.PossessionGained);
                _gameEvents.Subscribe<PuckControlLost>(Stats.PossessionLost);
                _gameEvents.Subscribe<PuckTouched>(Stats.PossessionTouch);
                _gameEvents.Subscribe<PuckReleased>(Stats.PossessionRelease);
                _gameEvents.Subscribe<PuckDespawned>(Stats.PossessionDespawned);
                _gameEvents.Subscribe<GameStateChanged>(message =>
                    Stats.Event_Everyone_OnGameStateChanged(message.NewGameState));
                _gameEvents.Subscribe<ClientConnectedToServer>(message => Stats.Event_OnClientConnected(message.ClientId));
                _gameEvents.Subscribe<ClientDisconnectedFromServer>(message => Stats.Event_OnClientDisconnected(message.ClientId));
                _gameEvents.Subscribe<PlayerGameStateChanged>(Stats.Event_OnPlayerRoleChanged);
                _gameEvents.Subscribe<StickSpawned>(message => Stats.UpdateShift(message.Stick.Player, false));
                _gameEvents.Subscribe<StickDespawned>(message => Stats.UpdateShift(message.Stick.Player, true));
                _gameEvents.Subscribe<PlayerDespawned>(message => Stats.UpdateShift(message.Player, true));
            } else {
                _gameEvents.Subscribe<ClientStopped>(message => Stats.Event_Client_OnClientStopped());
            }
            _gameEvents.Subscribe<PlayerDespawned>(message => {
                if (message.Player == null)
                    return;
                Stats.UIScoreboard_RemovePlayer_Patch.Postfix(message.Player);
            });
        }

        public static void StopGameEvents() {
            PhysicsManager.OnBeforeSimulate -= Stats.BeforeFlightStep;
            _gameEvents?.Dispose();
            _gameEvents = null;
        }

        // Reuse the live object until Unity destroys it on a scene change.
        private static class Instance<T> where T : UnityEngine.Object {
            internal static T Current;
            internal static readonly FieldInfo Field = FindField();
            private static FieldInfo FindField() {
                for (Type t = typeof(T).BaseType; t != null; t = t.BaseType) {
                    if (!t.IsGenericType) continue;
                    var field = t.GetField("instance", BindingFlags.Static | BindingFlags.NonPublic);
                    if (field != null && field.FieldType == typeof(T)) return field;
                }
                return null;
            }
        }

        static T Singleton<T>() where T : UnityEngine.Object {
            var current = Instance<T>.Current;
            if (current) return current;
            current = Instance<T>.Field?.GetValue(null) as T;
            if (current) return Instance<T>.Current = current;
            return UnityEngine.Object.FindAnyObjectByType<T>();
        }
    }
}
