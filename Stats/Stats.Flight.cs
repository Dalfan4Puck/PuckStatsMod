using UnityEngine;

namespace StatsTooltip {
    public partial class Stats {
        private static SpeedDrag damping;

        // Puck samples VelocityBeforeCollisions before simulation. By the
        // time a stick reports contact, the body may already have moved
        // along its deflected path. Keep one origin for the live shot.
        private static Puck originPuck;
        private static Vector3 originPosition;
        private static double originStep;

        internal static void BeforeFlightStep(float seconds) {
            originPuck = null;
            if (!_logic || _flight.Shooter == null) return;
            Puck puck = _matchPuck;
            if (!puck || !puck.Rigidbody) return;
            originPosition = puck.Rigidbody.position;
            originStep = Time.fixedTimeAsDouble;
            originPuck = puck;
            ObserveHeldZone(puck.CollisionReporter, originPosition.z);
        }

        // A spawn or first touch during this same step can precede the
        // first sample. Never reuse a position from a previous puck or step.
        private static Vector3 IncomingOrigin(Puck puck, Vector3 contact) =>
            ReferenceEquals(puck,originPuck) && originStep == Time.fixedTimeAsDouble
                ? originPosition : contact;

        private struct FrameCache {
            private Goal goal;
            private GoalPosts posts;

            // Cache the two real upright capsules once per goal instance.
            // Unknown or custom geometry leaves the mouth test untouched.
            internal bool Allows(Goal current, Vector3 p, Vector3 v) {
                if (!current) return true;
                if (goal != current) {
                    goal = current;
                    posts = Measure(current);
                }
                return posts.Allows(p,v);
            }

            private static GoalPosts Measure(Goal goal) {
                Vector3 first = default, second = default;
                float radius = 0;
                int count = 0;
                foreach (var post in goal.GetComponentsInChildren<CapsuleCollider>()) {
                    if (post.direction != 1 || !post.enabled || post.isTrigger ||
                        post.gameObject.layer != RinkLayers.Post) continue;
                    var bounds = post.bounds;
                    Vector3 extent = bounds.extents;
                    if (extent.y <= extent.x || Mathf.Abs(extent.x-extent.z) > .001f) return default;
                    if (++count == 1) {
                        first = bounds.center;
                        radius = extent.x;
                    } else if (count == 2 && Mathf.Abs(radius-extent.x) <= .001f) second = bounds.center;
                    else return default;
                }
                return count == 2 ? new GoalPosts(first,second,radius,goal.MouthBounds.center) : default;
            }
        }
        private static FrameCache blueFrame, redFrame;

        private static bool ClearsPosts(PlayerTeam attack, Vector3 p, Vector3 v) =>
            attack == PlayerTeam.Red ? blueFrame.Allows(GoalRegistry.GetGoal(PlayerTeam.Blue),p,v) :
            attack != PlayerTeam.Blue || redFrame.Allows(GoalRegistry.GetGoal(PlayerTeam.Red),p,v);

        // Sample the same pre-simulation state that sets linearDamping. It
        // can differ from both the stored release and the post-contact speed.
        private static void ObserveDrag(Puck puck) {
            float speed2 = puck.VelocityBeforeCollisions.sqrMagnitude;
            if (damping.Active || speed2 >= 506.25f)
                damping.Observe(speed2, puck.Rigidbody.linearDamping, Time.fixedDeltaTime);
        }

        private readonly struct FlightPath {
            private readonly PuckTrajectory native;
            private readonly bool curve;
            private readonly float gravity, dt;
            internal float HorizontalSpeed => native.HorizontalSpeed;

            internal FlightPath(Puck puck, Vector3 start, Vector3 velocity) {
                if (!damping.Active) {
                    native = puck.PredictTrajectory(start,velocity);
                    curve = false;
                    gravity = dt = 0;
                    return;
                }
                Vector3 g = Physics.gravity;
                gravity = g.y;
                dt = Time.fixedDeltaTime;
                bool preset = g.x == 0 && g.z == 0 && g.y < 0 && velocity.sqrMagnitude <= 2601f;
                native = preset ? new PuckTrajectory(start,velocity,SpeedDrag.Base,g) : puck.PredictTrajectory(start,velocity);
                curve = preset && velocity.sqrMagnitude > 400f;
            }

            internal bool TryAt(float distance, out float time, out Vector3 point) {
                point = default;
                if (!curve) {
                    if (!native.TryGetArrivalTime(distance, out time)) return false;
                    point = native.GetPosition(time);
                } else {
                    if (!SpeedDrag.TryCross(native.Start.y,native.Velocity.y,HorizontalSpeed,distance,
                        gravity,dt,out float height,out time)) return false;
                    point = native.Start + native.Velocity * (distance / HorizontalSpeed);
                    point.y = height;
                }
                point.y = Mathf.Max(0,point.y);
                return true;
            }

            // One reach check at a release or interception. Native time
            // and distance forecasts already account for gravity and drag.
            internal bool CanReceive(Player player, StickPositioner stick, Vector3 offset, Vector3 forward,
                                     float along, float age, float limit, out float time) {
                time = 0;
                float across = offset.x*forward.z - offset.z*forward.x;
                if (Mathf.Abs(across) > stick.Reach + FeedRules.LeadLimit*FeedRules.MaxSpeed) return false;
                var motion = SkatingVelocity(player);
                motion.y = 0;
                float speed2 = motion.sqrMagnitude;
                if (!(speed2 > .01f && speed2 <= FeedRules.MaxSpeed*FeedRules.MaxSpeed)) {
                    return TryAt(Mathf.Max(0,along),out time,out var fixedPoint) && time <= limit &&
                        stick.IsWithinReach(fixedPoint);
                }
                float lead = FeedRules.ClosestTime(offset,native.Velocity,motion,age);
                Vector3 crossing;
                if (lead < FeedRules.LeadLimit && native.Velocity.sqrMagnitude <= 400f) {
                    time = age + lead;
                    if (time > limit) return false;
                    crossing = native.GetPosition(time);
                    crossing.y = Mathf.Max(0,crossing.y);
                } else {
                    float alongSpeed = Vector3.Dot(motion,forward);
                    float target = along + lead*alongSpeed;
                    if (!FeedRules.Ahead(target) || !TryAt(Mathf.Max(0,target),out time,out crossing) ||
                        time > limit || !FeedRules.WithinForecast(time-age,speed2,stick.Reach,alongSpeed)) return false;
                    lead = Mathf.Clamp(time-age,0,FeedRules.LeadLimit);
                }
                return stick.IsWithinReach(crossing-motion*lead);
            }

            private static Vector3 SkatingVelocity(Player player) {
                var body = player.PlayerBody;
                var rb = body ? body.Rigidbody : null;
                return rb ? rb.linearVelocity : Vector3.zero;
            }

            internal bool Shot(Player player) {
                if (curve) return Crosses(player.Team,1.25f);
                var release = PuckReleaseClassifier.Classify(PlayerSnapshot.From(player),native);
                return release.IsOnTarget || (release.Kind == PuckReleaseKind.Shot && native.Velocity.sqrMagnitude >= 144f);
            }

            internal bool ReachesMouth(PlayerTeam team) => curve ? Crosses(team,0) :
                PuckReleaseClassifier.IsOnTarget(team,native);

            internal bool OnTarget(PlayerTeam team) => ReachesMouth(team) &&
                ClearsPosts(team,native.Start,native.Velocity);

            internal bool SlowPush(PlayerTeam team, Vector3 from, double age) {
                if (!GoalMouth.TryGetAttackedBy(team, out var mouth)) return false;
                float forward = mouth.GetApproachSpeed(native.Velocity);
                if (forward <= 0) return false;
                float distance = HorizontalSpeed * mouth.GetDistanceInFront(native.Start) / forward;
                return TryAt(distance, out float time, out _) &&
                    ContactRules.ClosePush(age, ContactRules.Horizontal(native.Start - from),
                        ContactRules.Horizontal(native.Velocity), distance, time);
            }

            private bool Crosses(PlayerTeam team, float margin) {
                if (!GoalMouth.TryGetAttackedBy(team,out var mouth)) return false;
                float approach = mouth.GetApproachSpeed(native.Velocity);
                float distance = mouth.GetDistanceInFront(native.Start);
                if (approach <= 0 || distance <= 0) return false;
                float fraction = distance / approach;
                Vector3 crossing = native.Start + native.Velocity * fraction;
                // Reject wide shots before doing any integration.
                crossing.y = 0;
                return mouth.IsWithinOpening(crossing,margin) &&
                    SpeedDrag.TryCross(native.Start.y,native.Velocity.y,HorizontalSpeed,HorizontalSpeed * fraction,
                        gravity,dt,out crossing.y,out _) && mouth.IsWithinOpening(crossing,margin);
            }
        }
    }
}
