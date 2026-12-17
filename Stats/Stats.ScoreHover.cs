using Codebase;
using UnityEngine;
using UnityEngine.UIElements;

namespace StatsTooltip {
    public partial class Stats {
        private static ScoreHover scoreHover;
        private static StatBox visibleCard;

        private static void CloseCard() {
            visibleCard?.Hide();
            visibleCard = null;
        }

        private static void ReleaseScoreHover() {
            CloseCard();
            foreach (var id in new System.Collections.Generic.List<string>(_playerTooltipPointerHandlers.Keys))
                UnregisterPlayerTooltipPointerHandlers(id);
            scoreHover?.Dispose();
            scoreHover = null;
        }

        private static void BindScoreHover(VisualElement window) {
            if (window == null || !ShowStats) return;
            if (scoreHover == null || scoreHover.Window != window) {
                ReleaseScoreHover();
                scoreHover = new ScoreHover(window);
            }
            scoreHover.Align();
        }

        // The score lives in the HUD behind the scoreboard. One transparent strip
        // in the scoreboard receives input over both scores, the clock and the gaps.
        private sealed class ScoreHover {
            internal readonly VisualElement Window;
            private readonly VisualElement strip;
            private readonly EventListener events = new EventListener();
            private UIGameState hud;
            private Label blue, clock, red, phase;
            private TeamBox card;
            private PlayerBox skater, goalie;
            private IVisualElementScheduledItem retry;
            private int attempts;
            private Vector2 anchor;
            private readonly StyleEnum<Overflow> previousOverflow;

            internal ScoreHover(VisualElement window) {
                Window = window;
                previousOverflow = window.style.overflow;
                window.style.overflow = Overflow.Visible;
                strip = new VisualElement { name = "StatsScoreBar", pickingMode = PickingMode.Position };
                strip.style.position = Position.Absolute;
                strip.style.display = DisplayStyle.None;
                strip.RegisterCallback<PointerEnterEvent>(OnEnter);
                strip.RegisterCallback<PointerLeaveEvent>(OnLeave);
                window.Add(strip);
                window.RegisterCallback<GeometryChangedEvent>(OnLayout);
                events.Subscribe<ViewHidden>(e => {
                    if (e.View is UIScoreboard) {
                        CloseCard();
                        // Reopen wakes one new summary even if the prior 5 s
                        // refresh has not elapsed. The server caps tab spam.
                        lastPollOverlay = true;
                        if (!_clientConfig.LogClientSideStats) nextBoardPoll = double.PositiveInfinity;
                        CancelRetry();
                    } else if (e.View == hud) HideStrip();
                });
            }

            private void HideStrip() {
                strip.style.display = DisplayStyle.None;
                if (card != null && card == visibleCard) CloseCard();
            }

            private void OnLayout(GeometryChangedEvent _) => Align();

            private void UnbindHud() {
                blue?.UnregisterCallback<GeometryChangedEvent>(OnLayout);
                clock?.UnregisterCallback<GeometryChangedEvent>(OnLayout);
                red?.UnregisterCallback<GeometryChangedEvent>(OnLayout);
                phase?.UnregisterCallback<GeometryChangedEvent>(OnLayout);
                blue = clock = red = phase = null;
                hud = null;
            }

            private bool BindHud() {
                if (hud && blue?.panel != null && red?.panel != null && clock?.panel != null)
                    return true;
                UnbindHud();
                hud = StatsLive.GameStateUi;
                if (!hud || hud.View == null) return false;
                blue = hud.View.Q<Label>("BlueScoreLabel");
                clock = hud.View.Q<Label>("TimeLabel");
                red = hud.View.Q<Label>("RedScoreLabel");
                phase = hud.View.Q<Label>("PhaseLabel");
                if (blue == null || red == null || clock == null) {
                    UnbindHud();
                    return false;
                }
                blue.RegisterCallback<GeometryChangedEvent>(OnLayout);
                clock.RegisterCallback<GeometryChangedEvent>(OnLayout);
                red.RegisterCallback<GeometryChangedEvent>(OnLayout);
                phase?.RegisterCallback<GeometryChangedEvent>(OnLayout);
                return true;
            }

            private void CancelRetry() {
                retry?.Pause();
                retry = null;
                attempts = 0;
            }

            internal void Align() {
                if (!StatsLive.Scoreboard || !StatsLive.Scoreboard.IsVisible || Window.panel == null) return;
                if (!BindHud() || !hud.IsVisible || Window.worldBound.width <= 0 ||
                    !(blue.worldBound.width > 0 && red.worldBound.width > 0 && clock.worldBound.width > 0)) {
                    HideStrip();
                    // HUD creation can follow the first scoreboard render on join.
                    if (retry == null && attempts < 8) {
                        attempts++;
                        retry = Window.schedule.Execute(() => { retry = null; Align(); });
                        retry.ExecuteLater(100);
                    }
                    return;
                }
                CancelRetry();
                Rect left = blue.worldBound, time = clock.worldBound, right = red.worldBound;
                float xMin = Mathf.Min(left.xMin, Mathf.Min(time.xMin, right.xMin));
                float xMax = Mathf.Max(left.xMax, Mathf.Max(time.xMax, right.xMax));
                float yMin = Mathf.Min(time.yMin, Mathf.Min(left.yMin, right.yMin));
                float yMax = Mathf.Max(time.yMax, Mathf.Max(left.yMax, right.yMax));
                if (phase != null && phase.worldBound.height > 0 && phase.resolvedStyle.display != DisplayStyle.None)
                    yMax = Mathf.Max(yMax, phase.worldBound.yMax);

                // Convert HUD panel units to scoreboard panel units if their UI scales differ.
                var source = clock.panel.visualTree.worldBound;
                var target = Window.panel.visualTree.worldBound;
                if (!(source.width > 0 && source.height > 0 && target.width > 0 && target.height > 0)) return;
                Vector2 Local(float x, float y) => Window.WorldToLocal(new Vector2(
                    target.xMin + (x - source.xMin) * target.width / source.width,
                    target.yMin + (y - source.yMin) * target.height / source.height));
                var topLeft = Local(xMin, yMin);
                var bottomRight = Local(xMax, yMax);
                strip.style.left = topLeft.x - 5;
                strip.style.top = topLeft.y - 2;
                strip.style.width = bottomRight.x - topLeft.x + 10;
                strip.style.height = bottomRight.y - topLeft.y + 4;
                strip.style.display = DisplayStyle.Flex;
                anchor = Local(time.center.x, yMax);
                Place();
                if (visibleCard is PlayerBox player) UpdateTooltipPosition(player);
            }

            private void Place() {
                if (card == null || visibleCard != card) return;
                card.style.left = anchor.x - StatBox.Width * .5f;
                card.style.top = anchor.y + 8;
            }

            private void OnEnter(PointerEnterEvent _) {
                if (!ShowStats || !StatsLive.Scoreboard || !StatsLive.Scoreboard.IsVisible) return;
                if (card == null) {
                    card = new TeamBox();
                    Window.Add(card);
                }
                card.Show();
                Place();
            }

            internal void ShowPlayer(string id, Player player) {
                PlayerBox tip = PlayerFunc.IsGoalie(player)
                    ? (goalie ??= new PlayerBox(true)) : (skater ??= new PlayerBox(false));
                if (tip.parent != Window) Window.Add(tip);
                tip.Bind(id, player);
                if (!InPractice) HoverDetail(id);
            }

            private void OnLeave(PointerLeaveEvent _) {
                if (visibleCard == card) CloseCard();
            }

            internal void Dispose() {
                CancelRetry();
                events.Dispose();
                UnbindHud();
                Window.UnregisterCallback<GeometryChangedEvent>(OnLayout);
                strip.UnregisterCallback<PointerEnterEvent>(OnEnter);
                strip.UnregisterCallback<PointerLeaveEvent>(OnLeave);
                strip.RemoveFromHierarchy();
                card?.RemoveFromHierarchy();
                skater?.RemoveFromHierarchy();
                goalie?.RemoveFromHierarchy();
                Window.style.overflow = previousOverflow;
            }
        }
    }
}
