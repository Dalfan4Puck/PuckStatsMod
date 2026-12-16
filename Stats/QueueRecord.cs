using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace StatsTooltip {
    // Only fixed queue names and validated numbers can enter the UI. A response
    // never supplies links, player names, Puck IDs or preformatted text.
    internal sealed class QueueRecord {
        private static readonly string[] Names = { "Ranked", "Advanced", "Elite" };
        internal readonly string[] Skater, Goalie;
        internal readonly double Expires;

        internal QueueRecord(double until, string message) {
            Expires = until;
            Skater = Goalie = new[] { message };
        }

        private QueueRecord(double now, JObject root, int season) {
            Expires = now + 300;
            Skater = Role(root["skater"] as JObject, season, "skater");
            Goalie = Role(root["goalie"] as JObject, season, "goalie");
        }

        internal static bool ValidId(string id) {
            if (id == null || id.Length != 17 || !id.StartsWith("7656", StringComparison.Ordinal)) return false;
            for (int i = 4; i < id.Length; i++) if (id[i] < '0' || id[i] > '9') return false;
            return true;
        }

        private static int Number(JToken t) => t?.Type == JTokenType.Integer &&
            int.TryParse(t.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n <= 99999 ? n : -1;

        private static string[] Role(JObject role, int season, string position) {
            if (role == null) throw new JsonException("Missing role");
            var lines = new string[3];
            int count = 0;
            foreach (string name in Names) {
                if (!(role[name] is JArray record) || record.Count != 2) continue;
                int w = Number(record[0]), l = Number(record[1]);
                if (w < 0 || l < 0 || w+l == 0) continue;
                lines[count++] = FormattableString.Invariant($"S{season} {name}   {w}-{l}   {100d*w/(w+l):F1}%");
            }
            if (count == 0) lines[0] = $"S{season}   No {position} decisions";
            return lines;
        }

        internal static QueueRecord Parse(string json, double now) {
            try {
                if (!string.IsNullOrEmpty(json) && json.Length <= 1024) {
                    using var reader = new JsonTextReader(new StringReader(json)) { MaxDepth = 4 };
                    var root = JObject.Load(reader);
                    int season = Number(root["season"]);
                    if (season > 0 && season < 100 && !reader.Read()) return new QueueRecord(now, root, season);
                }
            } catch (JsonException) { }
            return new QueueRecord(now + 30, "Queue records unavailable");
        }
    }
}
