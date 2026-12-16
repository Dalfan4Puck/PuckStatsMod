using System;
using System.Collections.Generic;
using Codebase;
using Unity.Netcode;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static bool InPractice {
            get {
                var network = NetworkManager.Singleton;
                return network && network.IsHost && network.IsConnectedClient && GlobalStateManager.Server.IsPractice;
            }
        }

        // The standalone Practice host has no dedicated Tooltip server. Never treat
        // an unmodded remote host, including a public practice server, as local.
        private static bool ShowStats => _serverHasResponded || InPractice;
        private static class Practice {
            private sealed class Skater {
                internal int Touches, Active;
                internal double Start, Total;
                internal double Held => Total + (Active > 0 ? Math.Max(0,Time.timeAsDouble - Start) : 0);
            }
            private static EventListener events;
            private static readonly Skater Blue = new Skater(), Red = new Skater();
            private static Skater Side(PlayerTeam team) =>
                team == PlayerTeam.Blue ? Blue : team == PlayerTeam.Red ? Red : null;
            private static readonly Dictionary<string,Skater> Players = new Dictionary<string,Skater>();
            private static readonly Dictionary<Puck,(Skater player,Skater side)> Active = new Dictionary<Puck,(Skater,Skater)>();
            private static Skater Get(string id) {
                if (!Players.TryGetValue(id,out var row)) Players[id] = row = new Skater();
                return row;
            }
            internal static void Start() {
                if (events != null) return;
                events = new EventListener();
                events.Subscribe<PuckTouched>(e => {
                    if (e.IsStick && e.Player && !string.IsNullOrEmpty(e.Player.SteamId) && e.Puck && !e.Puck.IsReplay)
                        Get(e.Player.SteamId).Touches++;
                });
                events.Subscribe<PuckControlGained>(e => {
                    if (!e.Puck || e.Puck.IsReplay || !e.Player || string.IsNullOrEmpty(e.Player.SteamId)) return;
                    End(e.Puck);
                    var row = Get(e.Player.SteamId);
                    var side = Side(e.Player.Team);
                    Active[e.Puck] = (row,side);
                    if (row.Active++ == 0) row.Start = Time.timeAsDouble;
                    if (side != null && side.Active++ == 0) side.Start = Time.timeAsDouble;
                });
                events.Subscribe<PuckControlLost>(e => End(e.Puck));
                events.Subscribe<PuckDespawned>(e => End(e.Puck));
            }
            private static void End(Puck puck) {
                if (ReferenceEquals(puck,null) || !Active.TryGetValue(puck,out var row)) return;
                Active.Remove(puck);
                if (--row.player.Active == 0) row.player.Total += Math.Max(0,Time.timeAsDouble - row.player.Start);
                if (row.side != null && --row.side.Active == 0) row.side.Total += Math.Max(0,Time.timeAsDouble - row.side.Start);
            }
            internal static void Stop() {
                events?.Dispose();
                events = null;
                Active.Clear();
                Players.Clear();
                Blue.Active = Red.Active = 0;
                Blue.Total = Red.Total = 0;
            }
            internal static int Touches(string id) => Players.TryGetValue(id,out var row) ? row.Touches : 0;
            internal static double Held(string id) => Players.TryGetValue(id,out var row) ? row.Held : 0;
            internal static double Held(PlayerTeam team) => Side(team)?.Held ?? 0;
        }
    }
}
