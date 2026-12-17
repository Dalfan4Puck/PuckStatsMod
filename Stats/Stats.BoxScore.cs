using System;
using Codebase;
using UnityEngine;
using UnityEngine.UIElements;

namespace StatsTooltip {
    public partial class Stats {
        // Preserve the game's server identity setting and other mods' header icons.
        private static Texture2D shield;
        private static UI.Window brandedWindow;
        private static bool shieldUnavailable;

        private static void RemoveShield() {
            if (brandedWindow != null && brandedWindow.HeaderIcon.value.texture == shield)
                brandedWindow.HeaderIcon = StyleKeyword.None;
            brandedWindow = null;
        }

        private static void ReleaseShield() {
            RemoveShield();
            if (shield) UnityEngine.Object.Destroy(shield);
            shield = null;
            shieldUnavailable = false;
        }

        private static void UpdateShield(VisualElement window) {
            var panel = window as UI.Window;
            string title = panel?.Title;
            bool show = panel != null && (InPractice || (_serverHasResponded && !string.IsNullOrEmpty(title) &&
                title.IndexOf("PHL", StringComparison.OrdinalIgnoreCase) >= 0));
            if (brandedWindow != null && (!show || panel != brandedWindow)) RemoveShield();
            if (!show || shieldUnavailable || panel.HeaderIcon.value != default(Background)) return;
            if (!shield) {
                try {
                    using var source = typeof(Stats).Assembly.GetManifestResourceStream("StatsTooltip.PHLShield.png");
                    if (source == null) { shieldUnavailable = true; return; }
                    using var bytes = new System.IO.MemoryStream();
                    source.CopyTo(bytes);
                    shield = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(shield, bytes.ToArray(), true))
                        throw new InvalidOperationException("Invalid PHL shield");
                } catch (Exception error) {
                    ReleaseShield();
                    shieldUnavailable = true;
                    Logging.LogError("Could not load scoreboard shield. " + error.Message, _clientConfig);
                    return;
                }
            }
            brandedWindow = panel;
            panel.HeaderIcon = new StyleBackground(shield);
        }

        private static Color BoxColor(PlayerTeam side) => side == PlayerTeam.Blue
            ? new Color(.15f,.25f,.35f,.95f) : new Color(.35f,.20f,.20f,.95f);

        // Build the visual tree only on first use. Keep the labels themselves so
        // a scoreboard delta never needs a selector walk or a new row.
        private abstract class StatBox : VisualElement {
            private IVisualElementScheduledItem ticker;
            internal abstract void Refresh();

            internal void Show() {
                if (visibleCard != this) {
                    CloseCard();
                    visibleCard = this;
                    if (this is PlayerBox) style.visibility = Visibility.Hidden;
                    style.display = DisplayStyle.Flex;
                    BringToFront();
                }
                Refresh();
                if (this is PlayerBox player) UpdateTooltipPosition(player);
                if (negotiatedBoard) return;
                if (ticker == null) ticker = schedule.Execute(RefreshIfVisible).Every(500);
                else ticker.Resume();
            }

            private void RefreshIfVisible() {
                if (visibleCard != this || negotiatedBoard) { ticker?.Pause(); return; }
                if (panel == null || !ShowStats || !StatsLive.Scoreboard || !StatsLive.Scoreboard.IsVisible) {
                    CloseCard();
                    return;
                }
                Refresh();
            }

            internal void Hide() {
                ticker?.Pause();
                style.display = DisplayStyle.None;
            }

            internal const int Width = 304;
            protected static readonly Color Rule = new Color(1,1,1,.18f);
            protected static readonly Color Shade = new Color(0,0,0,.09f);
            protected StatBox(string elementName) {
                name = elementName;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.display = DisplayStyle.None;
                style.minWidth = style.width = style.maxWidth = Width;
                style.height = StyleKeyword.Auto;
                style.flexShrink = 0;
                style.flexDirection = FlexDirection.Column;
                style.alignItems = Align.Stretch;
            }

            protected static VisualElement Row(VisualElement parent, int height, bool divider = false) {
                var row = new VisualElement { pickingMode = PickingMode.Ignore };
                row.style.flexDirection = FlexDirection.Row;
                row.style.height = height;
                row.style.flexShrink = 0;
                row.style.alignItems = Align.Stretch;
                if (divider) {
                    row.style.borderTopColor = Rule;
                    row.style.borderTopWidth = 1;
                }
                parent.Add(row);
                return row;
            }

            protected static Label Cell(VisualElement row, string text, int size, TextAnchor anchor, int width = 0) {
                var cell = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = false };
                cell.style.marginLeft = cell.style.marginRight = cell.style.marginTop = cell.style.marginBottom = 0;
                cell.style.paddingLeft = cell.style.paddingRight = cell.style.paddingTop = cell.style.paddingBottom = 0;
                cell.style.whiteSpace = WhiteSpace.NoWrap;
                cell.style.overflow = Overflow.Hidden;
                cell.style.textOverflow = TextOverflow.Ellipsis;
                cell.style.unityTextAlign = anchor;
                cell.style.color = Color.white;
                cell.style.fontSize = size;
                cell.style.minWidth = 0;
                if (width > 0) { cell.style.width = width; cell.style.flexShrink = 0; }
                else { cell.style.flexBasis = 0; cell.style.flexGrow = 1; }
                row.Add(cell);
                return cell;
            }
        }

        private sealed class PlayerBox : StatBox {
            private readonly Label title, position, first, second, third, shots, passes, touches, possession, rating;
            private readonly Label entries, exits, battles, takeaways, turnovers, checks, blocks, hits;
            private readonly Label stick, body, pokes, goals, assists, breakups;
            private Label[] queueLabels;
            private string[] shownQueue;

            private void ShowRecord(string id) {
                QueueRecord record = _clientConfig.ShowQueueRecords && records != null &&
                    !PlayerUtils.IsIdentityHidden(id) ? CachedRecord(id) : null;
                string[] lines = stick == null ? record?.Skater : record?.Goalie;
                if (lines == shownQueue) return;
                shownQueue = lines;
                if (queueLabels == null) queueLabels = new Label[3];
                for (int i = 0; i < queueLabels.Length; i++) {
                    string content = lines != null && i < lines.Length ? lines[i] : null;
                    if (content == null) {
                        if (queueLabels[i] != null) queueLabels[i].parent.style.display = DisplayStyle.None;
                        continue;
                    }
                    if (queueLabels[i] == null)
                        queueLabels[i] = Cell(Row(this,26,i == 0),"",16,TextAnchor.MiddleCenter);
                    queueLabels[i].text = content;
                    queueLabels[i].parent.style.display = DisplayStyle.Flex;
                }
            }
            private int line;
            private Label Stat(string caption, bool divider = false, int height = 26) {
                var row = Row(this,height,divider);
                if (++line % 2 == 0) row.style.backgroundColor = Shade;
                row.style.paddingLeft = row.style.paddingRight = 13;
                Cell(row,caption,17,TextAnchor.MiddleLeft);
                return Cell(row,"",17,TextAnchor.MiddleRight,86);
            }

            private static Label Summary(VisualElement row, string caption) {
                var group = new VisualElement { pickingMode = PickingMode.Ignore };
                group.style.flexGrow = 1;
                group.style.flexBasis = 0;
                if (row.childCount > 0) {
                    group.style.borderLeftColor = Rule;
                    group.style.borderLeftWidth = 1;
                }
                row.Add(group);
                var key = Cell(group,caption,14,TextAnchor.MiddleCenter);
                key.style.flexGrow = 2;
                var value = Cell(group,"",21,TextAnchor.MiddleCenter);
                value.style.flexGrow = 3;
                return value;
            }

            internal string Id { get; private set; }
            private Player owner;

            internal void Bind(string id, Player player) {
                Id = id;
                owner = player;
                Show();
            }

            internal PlayerBox(bool goalie) : base(goalie ? "StatsGoalie" : "StatsSkater") {
                RegisterCallback<GeometryChangedEvent>(_ => UpdateTooltipPosition(this));
                var header = Row(this,40);
                header.style.paddingLeft = header.style.paddingRight = 13;
                title = Cell(header,"",21,TextAnchor.MiddleLeft);
                position = Cell(header,"",16,TextAnchor.MiddleRight,43);
                var totals = Row(this,56);
                totals.style.backgroundColor = Shade;
                totals.style.paddingTop = totals.style.paddingBottom = 4;
                first = Summary(totals,goalie ? "SV / SA" : "G");
                second = Summary(totals,goalie ? "SV%" : "A");
                third = Summary(totals,goalie ? "GA" : "PTS");
                if (goalie) {
                    stick = Stat("Stick saves",true);
                    body = Stat("Body saves");
                    breakups = Stat("Pass breakups");
                    pokes = Stat("Poke checks");
                    goals = Stat("Goals",true);
                    assists = Stat("Assists");
                }
                shots = Stat("Shots / shot attempts",true);
                passes = Stat("Passes");
                touches = Stat("Touches");
                possession = Stat("Possession");
                if (!goalie) {
                    entries = Stat("Zone entries",true);
                    exits = Stat("Zone exits");
                    battles = Stat("Battles");
                    takeaways = Stat("Takeaways",true);
                    turnovers = Stat("Turnovers");
                    checks = Stat("Stick checks");
                    breakups = Stat("Pass breakups");
                    blocks = Stat("Blocks");
                    hits = Stat("Hits");
                }
                rating = Stat("Star points",true,34);
                rating.style.color = new Color(.99f,.82f,.45f);
            }

            internal override void Refresh() {
                Player player = owner;
                string id = Id;
                if (!player || player.SteamId != id) { CloseCard(); return; }
                Color special = GetColorFromSteamId(id);
                style.backgroundColor = special.r > .5f && !PlayerUtils.IsIdentityHidden(id) ? special : BoxColor(player.Team);
                title.text = PlayerUtils.GetDisplayName(player);
                position.text = GetPlayerPosition(player);
                if (records != null || shownQueue != null) ShowRecord(id);
                int g = (int)player.Goals, a = (int)player.Assists;
                if (InPractice) {
                    RefreshPractice(id,player,g,a);
                    return;
                }
                if (stick != null) {
                    _savePerc.TryGetValue(id, out var sv);
                    first.text = $"{sv.Saves} / {sv.Shots}";
                    second.text = sv.Shots > 0 ? $"{100d * sv.Saves / sv.Shots:F1}%" : "--";
                    third.text = Math.Max(0,sv.Shots-sv.Saves).ToString();
                    stick.text = CountOf(_stickSaves,id).ToString();
                    body.text = CountOf(_bodySaves,id).ToString();
                    goals.text = g.ToString();
                    assists.text = a.ToString();
                    pokes.parent.style.display = feedDisplay ? DisplayStyle.Flex : DisplayStyle.None;
                    if (feedDisplay) pokes.text = CountOf(byPlayer.Pokes,id).ToString();
                } else {
                    first.text = g.ToString();
                    second.text = a.ToString();
                    third.text = (g+a).ToString();
                    entries.text = CountOf(_entries,id).ToString();
                    exits.text = CountOf(_exits,id).ToString();
                    battles.text = $"{CountOf(_puckBattleWins,id)} W   {CountOf(_puckBattleLosses,id)} L";
                    takeaways.text = CountOf(_takeaways,id).ToString();
                    turnovers.text = CountOf(_turnovers,id).ToString();
                    checks.parent.style.display = checkDisplay ? DisplayStyle.Flex : DisplayStyle.None;
                    if (checkDisplay) checks.text = CountOf(stickChecks,id).ToString();
                    blocks.text = CountOf(_blocks,id).ToString();
                    hits.text = CountOf(_hits,id).ToString();
                }
                shots.text = $"{CountOf(_sog,id)} / {CountOf(_shotAttempts,id)}";
                int completed = CountOf(_passes,id);
                passes.text = feedDisplay ? $"{completed} / {completed+CountOf(byPlayer.Misses,id)}" : completed.ToString();
                touches.text = CountOf(_puckTouches,id).ToString();
                _possessionTimeSeconds.TryGetValue(id, out double held);
                possession.text = $"{FormatTimeAsMinutesSeconds(held)}.{(int)(held*10)%10}";
                breakups.parent.style.display = feedDisplay ? DisplayStyle.Flex : DisplayStyle.None;
                if (feedDisplay) breakups.text = CountOf(byPlayer.Breakups,id).ToString();
                rating.text = CalculateCurrentStarPoints(id,player).ToString("F1");
            }

            // Use only native values or actual local observations. A dash is
            // deliberately different from a confirmed zero on a modded server.
            private void RefreshPractice(string id, Player player, int g, int a) {
                const string unknown = "–";
                var row = MatchStatisticsRegistry.GetPlayerResult(id,player.Team);
                var skater = row?.skater;
                var keeper = row?.goalie;
                if (stick != null) {
                    int saves = (int)player.Saves, allowed = (int)player.GoalsAgainst;
                    int faced = saves + allowed;
                    first.text = $"{saves} / {faced}";
                    second.text = faced > 0 ? $"{100d*saves/faced:F1}%" : "--";
                    third.text = allowed.ToString();
                    stick.text = body.text = pokes.text = unknown;
                    goals.text = g.ToString();
                    assists.text = a.ToString();
                } else {
                    first.text = g.ToString();
                    second.text = a.ToString();
                    third.text = (g+a).ToString();
                    entries.text = exits.text = battles.text = unknown;
                    checks.parent.style.display = DisplayStyle.None;
                    takeaways.text = skater?.takeaways.ToString() ?? unknown;
                    turnovers.text = skater?.giveaways.ToString() ?? unknown;
                    blocks.text = skater?.blockedShots.ToString() ?? unknown;
                    hits.text = skater?.hits.ToString() ?? unknown;
                }
                if (keeper != null || skater != null) {
                    int attempts = (skater?.shotAttempts ?? 0) + (keeper?.shotAttempts ?? 0);
                    shots.text = $"{player.ShotsOnGoal} / {attempts}";
                    passes.text = $"{(skater?.passesCompleted ?? 0)+(keeper?.passesCompleted ?? 0)} / {(skater?.passesAttempted ?? 0)+(keeper?.passesAttempted ?? 0)}";
                } else {
                    shots.text = $"{player.ShotsOnGoal} / {unknown}";
                    passes.text = unknown;
                }
                double held = Practice.Held(id);
                touches.text = Practice.Touches(id).ToString();
                possession.text = $"{FormatTimeAsMinutesSeconds(held)}.{(int)(held*10)%10}";
                breakups.text = rating.text = unknown;
            }
        }

        private sealed class TeamBox : StatBox {
            // The column order is independent of which score is hovered.
            private sealed class Side {
                internal readonly PlayerTeam Team;
                internal Label shots, faceoffs, drawShare, passes, breakups, battles, takes, checks,
                    blocks, hits, exits, entries, possession, share;
                internal Side(PlayerTeam team) { Team = team; }
                private int Read(LockDictionary<PlayerTeam,int> values) => FeedTotals<PlayerTeam>.Get(values,Team);
                internal void Refresh(double held, double total) {
                    if (InPractice) {
                        int onTarget = 0, attempts = 0, completedLocal = 0, attempted = 0;
                        bool tracked = false;
                        foreach (var player in PlayerRegistry.GetPlayers()) {
                            if (!player || player.Team != Team || string.IsNullOrEmpty(player.SteamId)) continue;
                            onTarget += (int)player.ShotsOnGoal;
                            var row = MatchStatisticsRegistry.GetPlayerResult(player.SteamId,Team);
                            if (row?.skater == null && row?.goalie == null) continue;
                            tracked = true;
                            attempts += (row.skater?.shotAttempts ?? 0)+(row.goalie?.shotAttempts ?? 0);
                            completedLocal += (row.skater?.passesCompleted ?? 0)+(row.goalie?.passesCompleted ?? 0);
                            attempted += (row.skater?.passesAttempted ?? 0)+(row.goalie?.passesAttempted ?? 0);
                        }
                        shots.text = tracked ? $"{onTarget} / {attempts}" : $"{onTarget} / –";
                        passes.text = tracked ? $"{completedLocal} / {attempted}" : "–";
                        faceoffs.text = drawShare.text = breakups.text = battles.text = takes.text = exits.text = entries.text = "–";
                        possession.text = FormatTimeAsMinutesSeconds(held);
                        share.text = total > 0 ? $"{100*held/total:F0}%" : "–";
                        return;
                    }
                    shots.text = $"{Read(_teamShots)} / {Read(_teamShotAttempts)}";
                    int draws = Read(_teamFaceoffTotal);
                    faceoffs.text = $"{Read(_teamFaceoffWins)} / {draws}";
                    drawShare.text = draws > 0 ? $"{100d * Read(_teamFaceoffWins) / draws:F0}%" : "--";
                    int completed = Read(_teamPasses);
                    passes.text = feedDisplay ? $"{completed} / {completed + Read(bySide.Misses)}" : completed.ToString();
                    if (feedDisplay) breakups.text = Read(bySide.Breakups).ToString();
                    battles.text = Read(_teamPuckBattleWins).ToString();
                    takes.text = Read(_teamTakeaways).ToString();
                    if (checkDisplay) checks.text = Read(teamChecks).ToString();
                    if (checkDisplay) {
                        var summary = TeamRow(Team);
                        blocks.text = summary[BoardWire.TeamBlocks].ToString();
                        hits.text = summary[BoardWire.TeamHits].ToString();
                    }
                    exits.text = Read(_teamExits).ToString();
                    entries.text = Read(_teamEntries).ToString();
                    possession.text = FormatTimeAsMinutesSeconds(held);
                    share.text = total > 0 ? $"{100*held/total:F0}%" : "--";
                }
            }
            private readonly Side blue = new Side(PlayerTeam.Blue), red = new Side(PlayerTeam.Red);
            private void Compare(string key, out Label left, out Label right) {
                var row = Row(this,30);
                if (childCount % 2 == 0) row.style.backgroundColor = Shade;
                left = Cell(row,"",16,TextAnchor.MiddleCenter,69);
                left.style.backgroundColor = BoxColor(PlayerTeam.Blue);
                Cell(row,key,15,TextAnchor.MiddleCenter);
                right = Cell(row,"",16,TextAnchor.MiddleCenter,69);
                right.style.backgroundColor = BoxColor(PlayerTeam.Red);
            }
            internal TeamBox() : base("StatsTeams") {
                style.backgroundColor = new Color(.12f,.12f,.13f,.96f);
                Compare("Team stats",out var l,out var r);
                l.text = "BLUE";
                r.text = "RED";
                Compare("Shots / shot attempts",out blue.shots,out red.shots);
                Compare("Faceoffs won",out blue.faceoffs,out red.faceoffs);
                Compare("Faceoff %",out blue.drawShare,out red.drawShare);
                Compare("Passes",out blue.passes,out red.passes);
                Compare("Pass breakups",out blue.breakups,out red.breakups);
                Compare("Battles won",out blue.battles,out red.battles);
                Compare("Takeaways",out blue.takes,out red.takes);
                Compare("Stick checks",out blue.checks,out red.checks);
                Compare("Blocks",out blue.blocks,out red.blocks);
                Compare("Hits",out blue.hits,out red.hits);
                Compare("Zone exits",out blue.exits,out red.exits);
                Compare("Zone entries",out blue.entries,out red.entries);
                Compare("Possession",out blue.possession,out red.possession);
                Compare("Possession %",out blue.share,out red.share);
            }
            internal override void Refresh() {
                _teamPossessionTime.TryGetValue(PlayerTeam.Blue,out var a);
                _teamPossessionTime.TryGetValue(PlayerTeam.Red,out var b);
                if (InPractice) {
                    a = Practice.Held(PlayerTeam.Blue);
                    b = Practice.Held(PlayerTeam.Red);
                }
                blue.breakups.parent.style.display = feedDisplay ? DisplayStyle.Flex : DisplayStyle.None;
                blue.checks.parent.style.display = blue.blocks.parent.style.display =
                    blue.hits.parent.style.display = checkDisplay ? DisplayStyle.Flex : DisplayStyle.None;
                blue.Refresh(a,a+b);
                red.Refresh(b,a+b);
            }
        }
    }
}
