using System;
using System.Collections.Generic;
using System.Text;
using Codebase;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private const string BoardChannel = Constants.MOD_NAME + ".board1";
        private static readonly HashSet<ulong> LegacyPeers = new HashSet<ulong>();
        private sealed class ReaderState {
            internal readonly BoardWire Sent = new BoardWire();
            internal double Next, NextDetail;
            internal bool LastOverlay;
        }
        private static readonly Dictionary<ulong, ReaderState> BoardPeers = new Dictionary<ulong, ReaderState>();
        private static readonly BoardWire Board = new BoardWire();
        private static readonly byte[] BoardBuffer = new byte[BoardWire.MaxBytes];
        private static double boardSnapshotExpires, columnSnapshotExpires, nextBoardPoll, nextHandshakeCheck;
        private static bool feedDisplay, checkDisplay, negotiatedBoard, lastPollOverlay, overlayChanged;
        private static double nextDetail, repeatDetail;
        private static string lastDetail, waitingDetail;
        private static readonly Action<string, int[], int> ApplyRow = ApplyBoardRow;

        // Keep v1 offsets fixed. Feed fields follow the original row on 2.05 peers.
        private static class Columns {
            internal static readonly LockDictionary<string, int>[] Players = {
                _sog, _shotAttempts, _homePlateSogs, _stickSaves, _bodySaves, _homePlateSaves,
                _homePlateShots, _blocks, _hits, _takeaways, _turnovers, _passes, _puckTouches,
                _exits, _entries, _puckBattleWins, _puckBattleLosses
            };
            internal static readonly LockDictionary<PlayerTeam, int>[] Teams = {
                _teamShots, _teamShotAttempts, _teamHomePlateSogs, _teamPasses, _teamPuckBattleWins,
                _teamPuckBattleLosses, _teamFaceoffWins, _teamFaceoffTotal, _teamTakeaways,
                _teamTurnovers, _teamExits, _teamEntries
            };
        }

        private static void ResetBoardGame() {
            Board.Reset();
            if (!ServerFunc.IsDedicatedServer()) {
                byPlayer.Clear(); bySide.Clear();
                stickChecks.Clear(); teamChecks.Clear();
            }
            nextDetail = repeatDetail = 0;
            lastDetail = waitingDetail = null;
            columnSnapshotExpires = boardSnapshotExpires = nextBoardPoll = 0;
            foreach (var state in BoardPeers.Values) {
                state.Sent.Reset();
                state.Next = state.NextDetail = 0;
            }
        }

        private static void DisconnectBoard() {
            StopQueueLookup();
            ReleaseScoreHover();
            Practice.Stop();
            ReleaseShield();
            feedDisplay = checkDisplay = negotiatedBoard = lastPollOverlay = false;
            nextHandshakeCheck = 0;
            BoardPeers.Clear();
            LegacyPeers.Clear();
            ResetBoardGame();
        }

        private static void SendBoard(ulong target, int size) {
            using (var writer = new FastBufferWriter(size, Allocator.Temp)) {
                writer.WriteBytesSafe(BoardBuffer, size);
                NetworkManager.Singleton.CustomMessagingManager.SendNamedMessage(
                    BoardChannel, target, writer, NetworkDelivery.ReliableFragmentedSequenced);
            }
        }

        private static void EnableBoard(ulong client, int capability) {
            LegacyPeers.Remove(client);
            BoardPeers[client] = new ReaderState();
            BoardPeers[client].Sent.Negotiate(capability);
            // Only this explicit capability response enables pulls on an upgraded client.
            BoardBuffer[0] = (byte)capability;
            SendBoard(client, 1);
        }

        private static void PollBoard() {
            if (!negotiatedBoard) return;
            double now = Time.unscaledTimeAsDouble;
            if (now < nextBoardPoll && !lastPollOverlay) return;
            var scoreboard = StatsLive.Scoreboard;
            bool overlay = !scoreboard || !scoreboard.IsVisible;
            if (overlay && now < nextBoardPoll) return;
            lastPollOverlay = overlay;
            nextBoardPoll = now + STAT_BATCH_INTERVAL_SECONDS;
            if (overlay && !_clientConfig.LogClientSideStats) {
                // A subsequent visible Render wakes the board. Do not poll a closed UI.
                nextBoardPoll = double.PositiveInfinity;
                return;
            }
            var manager = NetworkManager.Singleton;
            if (!manager || !manager.IsConnectedClient || manager.CustomMessagingManager == null) return;
            BoardBuffer[0] = !overlay && checkDisplay ? (byte)4 :
                _clientConfig.LogClientSideStats ? (byte)2 : (byte)1;
            SendBoard(NetworkManager.ServerClientId, 1);
            // A stationary pointer does not generate a new UI enter event.
            if (!overlay && visibleCard is PlayerBox tip) HoverDetail(tip.Id);
        }

        private static void HoverDetail(string id) {
            if (!negotiatedBoard || string.IsNullOrEmpty(id)) return;
            double now = Time.unscaledTimeAsDouble;
            if (lastDetail == id && now < repeatDetail) { waitingDetail = null; return; }
            waitingDetail = id;
            if (now >= nextDetail) SendHover(now);
        }

        private static void SendHover(double now) {
            var id = waitingDetail;
            waitingDetail = null;
            if (!(visibleCard is PlayerBox tip) || tip.Id != id ||
                !StatsLive.Scoreboard || !StatsLive.Scoreboard.IsVisible ||
                !NetworkManager.Singleton || !NetworkManager.Singleton.IsConnectedClient) return;
            int count = Encoding.UTF8.GetByteCount(id);
            if (count < 1 || count > 64) return;
            nextDetail = now + .14;
            repeatDetail = now + 1;
            lastDetail = id;
            BoardBuffer[0] = 3;
            Encoding.UTF8.GetBytes(id, 0, id.Length, BoardBuffer, 1);
            SendBoard(NetworkManager.ServerClientId, 1 + count);
        }

        private static void SnapshotPlayer(string id) {
            if (Control.Owner == id) Control.Flush(Time.timeAsDouble);
            var row = Board.Row(id);
            for (int i = 0; i < Columns.Players.Length; i++)
                row[i] = Columns.Players[i].TryGetValue(id, out int value) ? value : 0;
            _savePerc.TryGetValue(id, out var saves);
            row[BoardWire.SaveIndex] = saves.Saves;
            row[BoardWire.FacedIndex] = saves.Shots;
            _possessionTimeSeconds.TryGetValue(id, out double seconds);
            byPlayer.Snapshot(id, row, BoardWire.PlayerFeeds);
            row[BoardWire.PlayerChecks] = CountOf(stickChecks, id);
            row[BoardWire.FinalPoints] = finalPoints != null && finalPoints.TryGetValue(id, out double rating)
                ? BoardWire.EncodePoints(rating) : 0;
            row[BoardWire.PossessionIndex] = (int)Math.Round(seconds * 100);
        }

        private static int[] TeamRow(PlayerTeam side) =>
            Board.Row(side == PlayerTeam.Blue ? BoardWire.Blue : BoardWire.Red);

        private static void SnapshotBoard(double now, bool overlay, bool columns) {
            if ((overlay || columns) && now >= columnSnapshotExpires) {
                // Only public scoreboard columns. Shared for simultaneous Tab opens.
                foreach (var stat in _sog)
                    if (!string.IsNullOrEmpty(stat.Key)) Board.Row(stat.Key)[0] = stat.Value;
                foreach (var stat in _savePerc) {
                    if (string.IsNullOrEmpty(stat.Key)) continue;
                    var goalie = Board.Row(stat.Key);
                    goalie[BoardWire.SaveIndex] = stat.Value.Saves;
                    goalie[BoardWire.FacedIndex] = stat.Value.Shots;
                }
                columnSnapshotExpires = now + .5;
            }
            if (now < boardSnapshotExpires) return;
            Control.Flush(Time.timeAsDouble);
            foreach (var team in PlayLogicTeams) {
                var row = TeamRow(team);
                for (int i = 0; i < Columns.Teams.Length; i++)
                    row[i] = Columns.Teams[i].TryGetValue(team, out int n) ? n : 0;
                _teamPossessionTime.TryGetValue(team, out double seconds);
                bySide.Snapshot(team, row, BoardWire.TeamFeeds);
                row[BoardWire.TeamChecks] = FeedTotals<PlayerTeam>.Get(teamChecks, team);
                row[12] = (int)Math.Round(seconds * 100);
            }
            boardSnapshotExpires = now + .5;
        }

        private static void ReceiveBoard(ulong client, FastBufferReader reader) {
            int bytes = reader.Length - reader.Position;
            if (bytes < 1 || bytes > BoardBuffer.Length) return;
            try {
                if (client != NetworkManager.ServerClientId) {
                    if (bytes > 65 || !BoardPeers.TryGetValue(client, out var peer)) return;
                    reader.ReadValueSafe(out byte request);
                    double now = Time.unscaledTimeAsDouble;
                    string focus = null;
                    bool overlay = request == 2;
                    bool columns = request == 4 && peer.Sent.IncludeChecks;
                    if (request == 3) {
                        if (bytes <= 1 || now < peer.NextDetail) return;
                        peer.NextDetail = now + .07;
                        var key = BoardBuffer;
                        reader.ReadBytesSafe(ref key, bytes - 1);
                        focus = Encoding.UTF8.GetString(key, 0, bytes - 1);
                        if (focus == BoardWire.Blue || focus == BoardWire.Red ||
                            !PlayerRegistry.GetPlayerBySteamId(focus)) return;
                        SnapshotPlayer(focus);
                    } else {
                        if (bytes != 1 || (request != 1 && !overlay && !columns)) return;
                        if (now < peer.Next && !(peer.LastOverlay && !overlay)) return;
                        peer.Next = now + 1;
                        peer.LastOverlay = overlay;
                        SnapshotBoard(now, overlay, columns);
                    }
                    int size = Board.Delta(peer.Sent, BoardBuffer, overlay, focus, columns);
                    if (size > 0) {
                        SendBoard(client, size);
                        Board.Delta(peer.Sent, null, overlay, focus, columns);
                    }
                    return;
                }
                if (bytes == 1) {
                    reader.ReadValueSafe(out byte hello);
                    if (hello <= 2) {
                        feedDisplay = hello >= 1;
                        checkDisplay = hello >= 2;
                        negotiatedBoard = true;
                        nextBoardPoll = 0;
                        PollBoard();
                    }
                    return;
                }
                if (!negotiatedBoard) return;
                var buffer = BoardBuffer;
                reader.ReadBytesSafe(ref buffer, bytes);
                overlayChanged = false;
                Board.Decode(buffer, bytes, ApplyRow);
                if (overlayChanged && visibleCard is TeamBox teams && StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible)
                    teams.Refresh();
                if (overlayChanged && _clientConfig.LogClientSideStats) QueueClientExport();
            } catch (Exception ex) {
                Logging.LogError("Scoreboard sync failed: " + ex.Message, ModServerConfig);
            }
        }

        private static void ApplyBoardRow(string id, int[] row, int mask) {
            if (row.Length == BoardWire.TeamFields) {
                PlayerTeam team = id == BoardWire.Blue ? PlayerTeam.Blue : PlayerTeam.Red;
                for (int i = 0; i < Columns.Teams.Length; i++)
                    if ((mask & (1 << i)) != 0) Columns.Teams[i][team] = row[i];
                bySide.Apply(team, row, BoardWire.TeamFeeds, mask);
                if ((mask & (1 << BoardWire.TeamChecks)) != 0) teamChecks[team] = row[BoardWire.TeamChecks];
                if ((mask & (1 << 12)) != 0) _teamPossessionTime[team] = row[12] / 100.0;
                overlayChanged = true;
                return;
            }
            for (int i = 0; i < Columns.Players.Length; i++)
                if ((mask & (1 << i)) != 0) Columns.Players[i][id] = row[i];
            byPlayer.Apply(id, row, BoardWire.PlayerFeeds, mask);
            if ((mask & (1 << BoardWire.PlayerChecks)) != 0) stickChecks[id] = row[BoardWire.PlayerChecks];
            if ((mask & (1 << BoardWire.PossessionIndex)) != 0)
                _possessionTimeSeconds[id] = row[BoardWire.PossessionIndex] / 100.0;
            int saves = row[BoardWire.SaveIndex], faced = row[BoardWire.FacedIndex];
            if ((mask & BoardWire.OverlayMask) != 0) {
                _savePerc[id] = (saves, faced);
                overlayChanged = true;
            }
            if (visibleCard is PlayerBox tip && tip.Id == id && StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible)
                tip.Refresh();
            if ((mask & (BoardWire.OverlayMask | 1)) != 0 && checkDisplay &&
                StatsLive.Scoreboard && StatsLive.Scoreboard.IsVisible &&
                _playerTooltipPointerHandlers.TryGetValue(id, out var hooks)) hooks.Sync(id);
        }
    }
}
