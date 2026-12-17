using System.Collections.Generic;
using Codebase;
using HarmonyLib;
using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static StickChallenge challenge;
        private static CheckEvidence checkEvidence;
        private static Stick challengeStick;
        private static double checkStep;
        private static bool checkShared;
        private static PlayByPlayEvent carrierTouch, pendingCheck;
        private static readonly List<PlayByPlayEvent> checkRows = new List<PlayByPlayEvent>();
        private static readonly LockDictionary<string, int> stickChecks = new LockDictionary<string, int>();
        private static readonly LockDictionary<PlayerTeam, int> teamChecks = new LockDictionary<PlayerTeam, int>();

        // Retain three references only until the current control spell ends.
        // The original call stands unless the defender's own impulse AND
        // the carrier's prompt loss show this was a disrupted carry.
        private static ContestedPush push;
        private struct ContestedPush {
            internal PlayByPlayEvent Source, Shot, Block;
            internal double At;
            internal bool Measured, Brushed;
            internal void Touch(Puck puck, string id, bool stick, double now) {
                if (!Measured || Brushed || !stick || id != Source.PlayerSteamId || now - At > .100001 ||
                    !ContactRules.Glance(puck.VelocityBeforeCollisions, puck.Rigidbody.linearVelocity))
                    this = default;
                else Brushed = true;
            }
        }

        private static bool ResolvePush(string id, PuckControlLossReason reason) {
            var b = push.Block;
            if (b == null || !push.Measured || b.Retracted || push.Shot.Retracted || push.Shot.Outcome != "blocked" ||
                push.Source.PlayerSteamId != id || push.Source.EventType != PlayByPlayEventType.Touch ||
                Time.fixedTimeAsDouble - push.At > .250001 || lastImpact >= push.At ||
                (reason != PuckControlLossReason.LeftReach && reason != PuckControlLossReason.Taken) ||
                (push.Brushed && (carrierTouch == null || carrierTouch.EventType != PlayByPlayEventType.Touch ||
                    carrierTouch.MissedFeed != null || _attempt != null))) return false;
            // Keep the impact's original order, roster, and player. Reuse
            // the normal check counter and retire just the companion shot.
            push.Shot.Retracted = true;
            UndoCount(_shotAttempts, id, Codebase.Constants.SHOT_ATTEMPTS);
            UndoCount(_teamShotAttempts, (PlayerTeam)push.Shot.PlayerTeam, Codebase.Constants.TEAM_SHOT_ATTEMPTS);
            UndoBlockCredit(b);
            b.EventType = PlayByPlayEventType.StickCheck;
            b.Flags = "stick";
            b.FeedSource = push.Source;
            // The loss belongs to the disrupted touch. Do not assign a
            // second loss to a glancing brush before the controller drops.
            carrierTouch = push.Source;
            AddCheck(b);
            pendingCheck = null;
            if (push.Brushed) ClearExchange();
            return true;
        }

        private static void EndChallenge() {
            push = default;
            challenge = default;
            checkEvidence = default;
            challengeStick = null;
            carrierTouch = pendingCheck = null;
            carrierBlade = null;
        }

        // Installed only on the dedicated server. Ice contact is frequent.
        // Don't inspect it unless a defender's official challenge is pending.
        [HarmonyPatch(typeof(Puck), "OnCollisionStay")]
        private static class Puck_OnCollisionStay_Patch {
            [HarmonyPostfix]
            internal static void Postfix(Puck __instance, Collision collision) {
                var stick = challengeStick;
                if (ReferenceEquals(stick,null) || !ReferenceEquals(__instance,_matchPuck)) return;
                try {
                    if (!checkEvidence.Active(Time.fixedTimeAsDouble,Time.fixedDeltaTime,lastImpact)
                        || !stick || !IsLive(__instance)) {
                        challengeStick = null;
                        return;
                    }
                    if (!ReferenceEquals(collision.gameObject,stick.gameObject) || !stick.Player) return;
                    StickImpulse(__instance,stick.Player,collision.impulse);
                } catch (System.Exception ex) {
                    challengeStick = null;
                    Logging.LogError("Stick contact tracking failed. " + ex, ModServerConfig);
                }
            }
        }

        private static void StickImpulse(Puck puck, Player defender, Vector3 impulse) {
            if (push.Block != null && defender.SteamId == push.Source.PlayerSteamId &&
                ContactRules.Horizontal(impulse) >= puck.Rigidbody.mass * puck.Rigidbody.mass)
                push = default;
            if (carrierTouch == null || Control.Owner == null || defender.Team == Control.Team) return;
            if (!ReferenceEquals(challengeStick,null) && ContactRules.Horizontal(impulse)>0) NotePlayerImpact();
            ObserveCheck(puck, defender, impulse, false);
        }

        private static void ObserveCheck(Puck puck, Player defender, Vector3 impulse, bool official) {
            double step = Time.fixedTimeAsDouble;
            var body = puck.Rigidbody;
            if (checkEvidence.Observe(defender.SteamId, step, Time.fixedDeltaTime, lastImpact, body.mass,
                puck.VelocityBeforeCollisions, body.linearVelocity, impulse, official)) {
                challengeStick = null;
                if (push.Block != null && push.Block.PlayerSteamId == defender.SteamId &&
                    step - push.At <= CheckEvidence.Window) push.Measured = true;
                else RecordCheck(puck, defender, step);
            } else if (official && checkEvidence.Waiting) challengeStick = defender.Stick;
        }

        private static void ChallengeImpact(Puck puck, Player defender) {
            if (carrierTouch == null || Control.Owner == null || defender.Team == Control.Team ||
                defender.Team != TeamFunc.GetOtherTeam(Control.Team) || _contact == null ||
                _attempt != null || _released?.MissedFeed?.Disruption != null) return;
            string id = defender.SteamId;
            if (string.IsNullOrEmpty(id)) return;
            double step = Time.fixedTimeAsDouble;
            var release = _released;
            if (release != null && release.PlayerSteamId == Control.Owner &&
                FeedRules.InFlight(step - _releasedAt, release.ReleasePosition,
                    puck.Rigidbody.position, release.Velocity)) return;
            ObserveCheck(puck, defender, default, true);
        }

        private static void RecordCheck(Puck puck, Player defender, double step) {
            var id = defender.SteamId;
            var owner = PlayerRegistry.GetPlayerBySteamId(Control.Owner);
            if (!owner || !challenge.Disrupted(id, step, owner.Stick &&
                puck.CollisionReporter.IsTouching(owner.Stick.gameObject))) return;
            checkStep = step;
            checkShared = lastImpact == step;
            pendingCheck = null;
            RecordPlayByPlayEventInternal(PlayByPlayEventType.StickCheck, defender,
                puck.Rigidbody.position, puck.VelocityBeforeCollisions, "successful", "stick", skipPossessionReset: true);
            if (pendingCheck != null) pendingCheck.FeedSource = carrierTouch;
        }

        private static void FinishChallenge(string id, PuckControlLossReason reason, bool shot) {
            var source = carrierTouch;
            var row = pendingCheck;
            if (source != null && source.PlayerSteamId == id) source.LossReason = reason.ToString();
            if (!shot && row != null && row.FeedSource == source && source != null && !checkShared &&
                source.EventType == PlayByPlayEventType.Touch && source.MissedFeed == null &&
                (reason == PuckControlLossReason.LeftReach || reason == PuckControlLossReason.Taken) &&
                challenge.Confirm(id, row.PlayerSteamId, Time.fixedTimeAsDouble)) {
                checkRows.Add(row);
                AddCheck(row);
            }
            EndChallenge();
        }

        private static void AddCheck(PlayByPlayEvent row) {
            var team = (PlayerTeam)row.PlayerTeam;
            stickChecks[row.PlayerSteamId] = CountOf(stickChecks, row.PlayerSteamId) + 1;
            teamChecks[team] = FeedTotals<PlayerTeam>.Get(teamChecks, team) + 1;
        }
    }
}
