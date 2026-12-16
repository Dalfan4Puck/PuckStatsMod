using System;
using System.Collections.Generic;

namespace StatsTooltip {
    // Roster columns repeat for hundreds of events. Compare the actual IDs on
    // every sample so substitutions are visible even without a role-change event.
    internal sealed class RosterGroup {
        private readonly Func<string,string> encode;
        private readonly List<string> ids = new List<string>(3);
        private readonly List<string> encoded = new List<string>(3);
        private int used;
        private bool changed;
        private string value = "";
        internal RosterGroup(Func<string,string> encode) { this.encode = encode; }
        internal void Start() { used = 0; }
        internal void Add(string id) {
            if (string.IsNullOrEmpty(id)) return;
            if (used == ids.Count) {
                ids.Add(id);
                encoded.Add(encode(id));
                changed = true;
            } else if (ids[used] != id) {
                ids[used] = id;
                encoded[used] = encode(id);
                changed = true;
            }
            ++used;
        }
        internal string Finish() {
            if (used != ids.Count) {
                ids.RemoveRange(used, ids.Count - used);
                encoded.RemoveRange(used, encoded.Count - used);
                changed = true;
            }
            if (changed) {
                value = used == 0 ? "" : used == 1 ? encoded[0] : string.Join(";", encoded);
                changed = false;
            }
            return value;
        }
    }

    // One pass over the events for all players. A goalie stint cannot turn
    // a skater's primary position into G or move it to the opposing team.
    internal sealed class RosterRole {
        private readonly Dictionary<string, (int Count, float Time)> positions =
            new Dictionary<string, (int, float)>();
        private int blue, red;
        private PlayerTeam first;
        internal string LastName { get; private set; }
        internal PlayerTeam Team => blue > red ? PlayerTeam.Blue : red > blue ? PlayerTeam.Red : first;
        internal void Observe(PlayerTeam team, string position, float time, string name) {
            if (!string.IsNullOrEmpty(name)) LastName = name;
            if (team != PlayerTeam.Blue && team != PlayerTeam.Red) return;
            if (blue + red == 0) first = team;
            if (team == PlayerTeam.Blue) ++blue; else ++red;
            if (string.IsNullOrEmpty(position)) return;
            positions.TryGetValue(position, out var seen);
            positions[position] = (seen.Count + 1, Math.Max(time, seen.Time));
        }
        internal string Position(bool skaterOnly) {
            int most = 0;
            string role = "";
            float latest = 0;
            foreach (var pair in positions) {
                if (skaterOnly && pair.Key == "G") continue;
                if (pair.Value.Count < most || (pair.Value.Count == most && pair.Value.Time <= latest)) continue;
                role = pair.Key;
                most = pair.Value.Count;
                latest = pair.Value.Time;
            }
            return role;
        }
    }

    // MatchStatistics counts physics steps, including the extra Play interval
    // while the clock reads zero. Measure shifts on the same clock as the PBP.
    // The only roster walk during play is at the opening of each draw.
    internal sealed class ShiftClock {
        // The export row holds the same interval. Closing the shift updates
        // it in place, including when several players leave at the whistle.
        internal sealed class Stint {
            internal readonly double Start;
            internal readonly PlayerTeam Team;
            internal readonly bool Goalie;
            internal double Stop = double.PositiveInfinity;
            internal Stint(double at, PlayerTeam team, bool goalie) {
                Start = at;
                Team = team;
                Goalie = goalie;
            }
            internal double Seconds(double end) => Math.Max(0, Math.Min(Stop, end) - Start);
        }
        private readonly Dictionary<string, Stint> entered = new Dictionary<string, Stint>();
        private readonly Dictionary<string, double> elapsed = new Dictionary<string, double>();
        internal bool Running { get; private set; }

        internal void Reset() {
            entered.Clear();
            elapsed.Clear();
            Running = false;
        }
        internal void Start() => Running = true;

        internal Stint Set(string id, bool active, double at, PlayerTeam team = default, bool goalie = false) {
            if (!Running || string.IsNullOrEmpty(id)) return null;
            if (entered.TryGetValue(id, out var stint)) {
                if (active && team == stint.Team && goalie == stint.Goalie) return null;
                stint.Stop = at;
                Add(id, stint.Seconds(at));
                entered.Remove(id);
            }
            if (!active) return null;
            var opened = new Stint(at,team,goalie);
            entered.Add(id, opened);
            return opened;
        }
        private void Add(string id, double duration) {
            if (duration <= 0) return;
            elapsed.TryGetValue(id, out double previous);
            elapsed[id] = previous + duration;
        }
        internal void Stop(double at) {
            foreach (var pair in entered) {
                pair.Value.Stop = at;
                Add(pair.Key, pair.Value.Seconds(at));
            }
            entered.Clear();
            Running = false;
        }

        // Export can run before the final phase notification. Reading an
        // open shift must neither close it nor accumulate its seconds twice.
        internal void ApplyTo(Dictionary<string, double> totals, double end) {
            if (end <= 0) return;
            foreach (var pair in elapsed) totals[pair.Key] = Math.Min(pair.Value, end);
            foreach (var pair in entered) {
                elapsed.TryGetValue(pair.Key, out double previous);
                double seconds = previous + pair.Value.Seconds(end);
                if (seconds > 0) totals[pair.Key] = Math.Min(seconds, end);
            }
        }
    }

    // Last resort for a player with neither live shifts nor a native record.
    internal sealed class RosterClock {
        private readonly Dictionary<string, double> recorded;
        private readonly Dictionary<string, string[]> missing = new Dictionary<string, string[]>();
        private readonly Dictionary<string, double> estimates = new Dictionary<string, double>();
        private HashSet<string> previous = new HashSet<string>();
        private HashSet<string> current = new HashSet<string>();
        private double since;
        private bool started;

        internal RosterClock(Dictionary<string, double> native) => recorded = native;

        internal static HashSet<string> Ids(string field) {
            var ids = new HashSet<string>();
            if (string.IsNullOrEmpty(field)) return ids;
            foreach (string part in field.Split(';')) {
                string id = part.Trim();
                if (id.Length >= 3 && id[0] == '=' && id[1] == '"' && id[id.Length - 1] == '"')
                    id = id.Substring(2, id.Length - 3);
                if (id.Length != 0) ids.Add(id);
            }
            return ids;
        }

        private bool Read(string field) {
            if (string.IsNullOrEmpty(field)) return false;
            if (!missing.TryGetValue(field, out string[] ids)) {
                var players = Ids(field);
                players.RemoveWhere(recorded.ContainsKey);
                ids = players.Count == 0 ? Array.Empty<string>() : new string[players.Count];
                players.CopyTo(ids);
                missing.Add(field, ids);
            }
            foreach (var id in ids) current.Add(id);
            return true;
        }

        // Roster fields swap sides with the acting team. Pool all six fields before
        // comparing snapshots so that a switch of possession cannot split a shift.
        internal void Sample(double at, string af, string ad, string ag, string bf, string bd, string bg) {
            if (at < 0) return;
            current.Clear();
            bool any = Read(af) | Read(ad) | Read(ag) | Read(bf) | Read(bd) | Read(bg);
            if (!any) return;  // No roster was captured for this row.
            if (started && previous.SetEquals(current)) return;
            if (started) {
                Accumulate(at);
                since = at;
            }
            (current, previous) = (previous, current);
            started = true;
        }

        private void Accumulate(double at) {
            foreach (var id in previous) {
                estimates.TryGetValue(id, out double secs);
                estimates[id] = secs + Math.Max(0, at - since);
            }
        }

        internal void Finish(double at) {
            Accumulate(at);
            foreach (var pair in estimates) if (!recorded.ContainsKey(pair.Key)) recorded.Add(pair.Key, pair.Value);
        }
    }
}
