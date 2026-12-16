using System.Collections.Generic;
using Codebase;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        // Export-only annotations cannot change the last play, the list used
        // by the shot tracker, or the minimum event count for game exports.
        private static readonly List<PlayByPlayEvent> battleRows = new List<PlayByPlayEvent>();
        private static PuckDuel duel;
        private static bool drawArea;
        private static PlayByPlayEvent firstDuelRow, secondDuelRow;
        private static PlayByPlayEvent outletSource, outletFirst, outletSecond;

        private static void ClearDuel() {
            duel = default;
            firstDuelRow = secondDuelRow = null;
            outletSource = outletFirst = outletSecond = null;
            drawArea = false;
        }

        private static void DecideDuel(double now, string owner, bool gained = false, string lifting = null) {
            if (!duel.Pending) return;
            // A merged contact can still be logically open for 100 ms after
            // the puck leaves the blade. Only count a real retained hold.
            bool holding = true;
            if (!gained && owner != lifting && duel.Includes(owner)) {
                var player = PlayerRegistry.GetPlayerBySteamId(owner);
                holding = player && player.Stick && _matchPuck && _matchPuck.CollisionReporter &&
                    _matchPuck.CollisionReporter.IsTouching(player.Stick.gameObject);
            }
            string winner = duel.Decide(now, owner, gained, holding);
            if (duel.Pending) return;
            var a = firstDuelRow;
            var b = secondDuelRow;
            firstDuelRow = secondDuelRow = null;
            AwardDuel(a, b, winner);
        }

        private static void AwardDuel(PlayByPlayEvent a, PlayByPlayEvent b, string winner) {
            if (winner == null || a == null || b == null || a.Outcome != "neutral" ||
                b.Outcome != "neutral" || (winner != a.PlayerSteamId && winner != b.PlayerSteamId)) return;
            if (a.PlayerSteamId != winner) (a,b) = (b,a);
            a.Outcome = "successful";
            b.Outcome = "failed";
            IncrementCount(_puckBattleWins, a.PlayerSteamId, Codebase.Constants.PUCK_BATTLE_WINS);
            IncrementCount(_puckBattleLosses, b.PlayerSteamId, Codebase.Constants.PUCK_BATTLE_LOSSES);
            IncrementCount(_teamPuckBattleWins, (PlayerTeam)a.PlayerTeam, Codebase.Constants.TEAM_PUCK_BATTLE_WINS);
            IncrementCount(_teamPuckBattleLosses, (PlayerTeam)b.PlayerTeam, Codebase.Constants.TEAM_PUCK_BATTLE_LOSSES);
        }

        // A later completed pass must match this exact release. A loose clear
        // or an unrelated teammate recovery alone carries no win credit.
        private static void DuelOutlet(PlayByPlayEvent source, double now, bool shot) {
            if (!duel.Pending || source == null) return;
            if (!duel.CleanRelease(source.PlayerSteamId, now)) return;
            if (shot) {
                AwardDuel(firstDuelRow, secondDuelRow, source.PlayerSteamId);
                duel.Stop(now);
                firstDuelRow = secondDuelRow = null;
            } else {
                outletSource = source;
                outletFirst = firstDuelRow;
                outletSecond = secondDuelRow;
            }
        }

        private static void ConfirmDuelOutlet(PlayByPlayEvent source) {
            if (source != outletSource) return;
            AwardDuel(outletFirst, outletSecond, source.PlayerSteamId);
            if (firstDuelRow == outletFirst) {
                duel.Stop(Time.fixedTimeAsDouble);
                firstDuelRow = secondDuelRow = null;
            }
            outletSource = outletFirst = outletSecond = null;
        }

        private static void DuelTouch(PuckTouched e, string id) {
            double now = Time.fixedTimeAsDouble;
            DecideDuel(now, Control.Owner);
            if (outletSource != null && (!e.IsStick || outletSource.PlayerTeam != (int)e.Player.Team ||
                outletSource.PlayerSteamId == id))
                outletSource = outletFirst = outletSecond = null;
            if (!e.IsStick || PlayerFunc.IsGoalie(e.Player)) {
                duel.Interrupt(now);
                firstDuelRow = secondDuelRow = null;
                return;
            }
            var puck = e.Puck;
            Vector3 point = puck.Rigidbody.position;
            if (drawArea) {
                if (PuckDuel.AtDraw(RinkSpace.ToLocal(point))) return;
                drawArea = false;
            }
            if (!duel.Touch(id, e.Player.Team, now, point, puck.VelocityBeforeCollisions.sqrMagnitude)) {
                if (!duel.Pending) firstDuelRow = secondDuelRow = null;
                return;
            }
            Player other = PlayerRegistry.GetPlayerBySteamId(duel.First);
            if (!other || other.Team != TeamFunc.GetOtherTeam(e.Player.Team) || PlayerFunc.IsGoalie(other)) {
                duel.Stop(now);
                return;
            }

            // Publish both perspectives at the same clock position. Leave the
            // gameplay chain untouched, including any pending pass or shot.
            int start = battleRows.Count;
            var owner = Control.Team;
            Vector3 velocity = puck.Rigidbody.linearVelocity;
            void Add(Player p) {
                string flag = owner == PlayerTeam.None ? "" : owner == p.Team ? "defending" : "contesting";
                RecordPlayByPlayEventInternal(PlayByPlayEventType.PuckBattle, p, point, velocity,
                    "neutral", flag, skipPossessionReset: true);
            }
            try {
                Add(other);
                Add(e.Player);
            } finally {
                int written = battleRows.Count - start;
                if (written == 2) {
                    firstDuelRow = battleRows[start];
                    secondDuelRow = battleRows[start + 1];
                } else {
                    if (written == 1) battleRows.RemoveAt(start);
                    duel.Stop(now);
                }
            }
        }
    }
}
