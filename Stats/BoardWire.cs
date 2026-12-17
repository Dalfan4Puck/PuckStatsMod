using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StatsTooltip {
    // Peer capabilities only append columns. Original field offsets stay fixed.
    // No dependency on Unity so the exact codec is exercised by ReplayScoring.
    internal sealed class BoardWire {
        internal const int MaxBytes = 48000;
        internal const int PlayerFeeds = 20, TeamFeeds = 13;
        internal const int PlayerChecks = PlayerFeeds + 3, TeamChecks = TeamFeeds + 3;
        internal const int TeamBlocks = TeamChecks + 1, TeamHits = TeamChecks + 2;
        internal const int FinalPoints = PlayerChecks + 1;
        internal const int PlayerFields = FinalPoints + 1, TeamFields = TeamHits + 1;
        internal const int SaveIndex = 17, FacedIndex = 18, PossessionIndex = 19;
        internal const string Blue = "@B", Red = "@R";
        internal const int OverlayMask = (1 << SaveIndex) | (1 << FacedIndex);
        internal bool IncludeFeeds = true;
        internal bool IncludeChecks = true;

        // Zero means no final rating. A signed number of twentieths covers
        // negative ratings and all increments after the 10% team bonus.
        // The field stays zero during play and is sent only on a detail pull.
        internal static int EncodePoints(double points) {
            int units = checked((int)Math.Round(points * 20));
            return checked(units < 0 ? -2 * units : 2 * units + 1);
        }

        internal static double DecodePoints(int code) => (code % 2 == 0 ? -(code / 2) : code / 2) / 20d;

        internal static int Capability(string version) {
            switch (version) {
                case "2.08": case "2.07": return 2;
                case "2.06": case "2.05": return 1;
                case "2.04": case "2.03": case "2.02": case "2.01": return 0;
                default: return -1;
            }
        }

        internal void Negotiate(int level) {
            IncludeFeeds = level >= 1;
            IncludeChecks = level >= 2;
        }
        internal readonly Dictionary<string, int[]> Rows = new Dictionary<string, int[]>();
        private readonly Dictionary<ulong, string> identities = new Dictionary<ulong, string>();

        internal int[] Row(string id) {
            if (!Rows.TryGetValue(id, out var row))
                Rows[id] = row = new int[id == Blue || id == Red ? TeamFields : PlayerFields];
            return row;
        }

        internal void Reset() { Rows.Clear(); identities.Clear(); }

        private static void Put(byte[] dst, ref int i, int n) {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            while (n >= 128) {
                dst[i++] = (byte)((n & 127) | 128);
                n >>= 7;
            }
            dst[i++] = (byte)n;
        }

        private static int Read(byte[] src, ref int i, int end) {
            int n = 0;
            for (int shift = 0; shift <= 28 && i < end; shift += 7) {
                int part = src[i++];
                if (shift == 28 && part > 7) break;
                n |= (part & 127) << shift;
                if (part < 128) return n;
            }
            throw new FormatException("Invalid scoreboard integer");
        }

        // null output is the commit pass, made only after a successful reliable send.
        internal int Delta(BoardWire previous, byte[] output, bool overlay, string focus, bool columns = false) {
            int i = 0;
            if (focus != null) {
                if (focus != Blue && focus != Red && Rows.TryGetValue(focus, out var values))
                    RowDelta(focus, values, previous, output, false, ref i);
            } else if (!overlay && !columns) {
                if (Rows.TryGetValue(Blue, out var blue)) RowDelta(Blue, blue, previous, output, false, ref i);
                if (Rows.TryGetValue(Red, out var red)) RowDelta(Red, red, previous, output, false, ref i);
            } else {
                foreach (var item in Rows)
                    RowDelta(item.Key, item.Value, previous, output, true, ref i, columns);
            }
            return i;
        }

        private static void RowDelta(string id, int[] now, BoardWire previous, byte[] output, bool overlay,
                                     ref int i, bool columns = false) {
            bool team = now.Length == TeamFields;
            previous.Rows.TryGetValue(id, out var prior);
            // A visible scoreboard needs the two goalkeeper inputs and SOG.
            // Never include or acknowledge a player's hover-only fields here.
            bool includeShots = columns && !team;
            int first = overlay && !team ? SaveIndex : 0;
            int end = overlay && !team ? FacedIndex + 1 :
                !previous.IncludeFeeds ? (team ? TeamFeeds : PlayerFeeds) :
                previous.IncludeChecks ? now.Length : (team ? TeamChecks : PlayerChecks);
            int mask = 0;
            if (includeShots && now[0] != (prior == null ? 0 : prior[0])) mask = 1;
            for (int j = first; j < end; j++)
                if (now[j] != (prior == null ? 0 : prior[j])) mask |= 1 << j;
            if (mask == 0) return;
            if (output == null) {
                var sent = previous.Row(id);
                if (includeShots) sent[0] = now[0];
                Array.Copy(now, first, sent, first, end - first);
                return;
            }
            if (i + 190 > output.Length) throw new InvalidOperationException("Scoreboard frame too large");
            if (team) output[i++] = (byte)(id == Blue ? 0 : 1);
            else if (id.Length > 0 && id[0] != '0' &&
                ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out ulong number)) {
                output[i++] = 2;
                for (int shift = 0; shift < 64; shift += 8) output[i++] = (byte)(number >> shift);
            } else {
                int length = Encoding.UTF8.GetByteCount(id);
                if (length < 1 || length > 64) throw new FormatException("Invalid scoreboard id");
                output[i++] = (byte)(length + 2);
                i += Encoding.UTF8.GetBytes(id, 0, id.Length, output, i);
            }
            Put(output, ref i, mask);
            if (includeShots && (mask & 1) != 0) Put(output, ref i, now[0]);
            for (int j = first; j < end; j++)
                if ((mask & (1 << j)) != 0) Put(output, ref i, now[j]);
        }

        internal void Decode(byte[] src, int end, Action<string, int[], int> apply) {
            if (end < 0 || end > src.Length || end > MaxBytes) throw new FormatException();
            int i = 0;
            while (i < end) {
                int key = src[i++];
                string id;
                if (key < 2) id = key == 0 ? Blue : Red;
                else if (key == 2) {
                    if (i + 8 > end) throw new FormatException();
                    ulong number = 0;
                    for (int shift = 0; shift < 64; shift += 8) number |= (ulong)src[i++] << shift;
                    if (!identities.TryGetValue(number, out id))
                        identities[number] = id = number.ToString(CultureInfo.InvariantCulture);
                } else {
                    if (key > 66 || i + key - 2 > end) throw new FormatException();
                    id = Encoding.UTF8.GetString(src, i, key - 2);
                    i += key - 2;
                    if (id == Blue || id == Red) throw new FormatException();
                }
                int mask = Read(src, ref i, end);
                var row = Row(id);
                if (mask == 0 || mask >= (1 << row.Length)) throw new FormatException();
                for (int j = 0; j < row.Length; j++)
                    if ((mask & (1 << j)) != 0) row[j] = Read(src, ref i, end);
                apply(id, row, mask);
            }
        }
    }
}
