using System;
using System.Globalization;

namespace StatsTooltip {
    // The league clock stops and resumes on whole seconds. Keep both its end
    // coordinate and actual simulation duration for exact possession totals.
    internal static class ControlInterval {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        internal static string Csv(string game, int id, int period, float start, float end, double seconds,
                                   string team, string escapedId, string reason, string original = "",
                                   string type = "control", string position = "", string to = "") {
            long ms = (long)Math.Round(Math.Max(0, seconds) * 1000);
            string detail = "end=" + Math.Max(start, end).ToString("F3",Inv) + "|ms=" + ms.ToString(Inv);
            if (!string.IsNullOrEmpty(to)) detail += "|to=" + to;
            return string.Join(",", game, id.ToString(Inv), period.ToString(Inv), start.ToString("F3",Inv),
                team, type == "shift" ? "" : team, "", "", type, "", "", detail,
                "", "", "", "", position, "", "", "", "", escapedId,
                "", "", "", "", "", "", "", "", "", "", "", type == "control" ? "1" : "", reason, original);
        }
    }
}
