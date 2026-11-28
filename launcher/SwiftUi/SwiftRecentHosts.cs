using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MPFever.SwiftUi
{
    sealed class SwiftRecentHost
    {
        public string Address = "";
        public string Label = "";
        public string LastUsedUtc = "";
        public bool Pinned;
    }

    static class SwiftRecentHosts
    {
        public const string SettingKey = "swift.recentHosts";
        public const int MaxEntries = 5;

        public static List<SwiftRecentHost> Load()
        {
            var settings = MainForm.LoadSettings();
            return settings.TryGetValue(SettingKey, out var raw) ? Parse(raw) : new List<SwiftRecentHost>();
        }

        public static void Save(IEnumerable<SwiftRecentHost> list)
        {
            MainForm.SaveSetting(SettingKey, Serialize(list));
        }

        public static List<SwiftRecentHost> Record(string address, string label = null)
        {
            string addr = (address ?? "").Trim();
            if (string.IsNullOrEmpty(addr))
                return Load();

            var list = Load();
            var existing = FindByAddress(list, addr);
            bool pinned = existing != null && existing.Pinned;
            string keptLabel = existing != null ? (existing.Label ?? "") : "";
            string finalLabel = !string.IsNullOrWhiteSpace(label) ? label.Trim() : keptLabel;

            if (existing != null)
                list.Remove(existing);

            list.Insert(0, new SwiftRecentHost
            {
                Address = addr,
                Label = finalLabel,
                LastUsedUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                Pinned = pinned,
            });

            var result = Normalize(list);
            Save(result);
            return result;
        }

        public static List<SwiftRecentHost> TogglePin(string address)
        {
            string addr = (address ?? "").Trim();
            var list = Load();
            if (string.IsNullOrEmpty(addr))
                return list;

            var item = FindByAddress(list, addr);
            if (item == null)
                return list;

            item.Pinned = !item.Pinned;
            var result = Normalize(list);
            Save(result);
            return result;
        }

        public static List<SwiftRecentHost> Remove(string address)
        {
            string addr = (address ?? "").Trim();
            var list = Load();
            if (string.IsNullOrEmpty(addr))
                return list;

            int removed = list.RemoveAll(x => string.Equals((x.Address ?? "").Trim(), addr, StringComparison.OrdinalIgnoreCase));
            if (removed > 0)
                Save(list);
            return list;
        }

        public static List<SwiftRecentHost> Parse(string raw)
        {
            var result = new List<SwiftRecentHost>();
            if (string.IsNullOrWhiteSpace(raw))
                return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var records = SplitEscaped(raw, ';');
            foreach (var rec in records)
            {
                if (string.IsNullOrEmpty(rec)) continue;
                var fields = SplitEscaped(rec, '|');
                string addr = fields.Count > 0 ? Unescape(fields[0]).Trim() : "";
                if (string.IsNullOrEmpty(addr) || !seen.Add(addr))
                    continue;

                string label = fields.Count > 1 ? Unescape(fields[1]) : "";
                string lastUsed = fields.Count > 2 ? Unescape(fields[2]).Trim() : "";
                string pinStr = fields.Count > 3 ? Unescape(fields[3]).Trim() : "";
                bool pinned = pinStr == "1" || string.Equals(pinStr, "true", StringComparison.OrdinalIgnoreCase);

                result.Add(new SwiftRecentHost
                {
                    Address = addr,
                    Label = label,
                    LastUsedUtc = lastUsed,
                    Pinned = pinned,
                });
            }
            return result;
        }

        public static string Serialize(IEnumerable<SwiftRecentHost> list)
        {
            if (list == null) return "";
            var sb = new StringBuilder();
            bool first = true;
            foreach (var item in list)
            {
                if (item == null) continue;
                string addr = (item.Address ?? "").Trim();
                if (string.IsNullOrEmpty(addr)) continue;

                if (!first) sb.Append(';');
                first = false;

                sb.Append(Escape(addr))
                  .Append('|')
                  .Append(Escape(item.Label ?? ""))
                  .Append('|')
                  .Append(Escape((item.LastUsedUtc ?? "").Trim()))
                  .Append('|')
                  .Append(item.Pinned ? "1" : "0");
            }
            return sb.ToString();
        }

        static List<SwiftRecentHost> Normalize(List<SwiftRecentHost> list)
        {
            return list
                .Where(x => x != null && !string.IsNullOrWhiteSpace(x.Address))
                .OrderByDescending(x => x.Pinned)
                .ThenByDescending(x => x.LastUsedUtc ?? "", StringComparer.Ordinal)
                .Take(MaxEntries)
                .ToList();
        }

        static SwiftRecentHost FindByAddress(List<SwiftRecentHost> list, string addr)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals((list[i].Address ?? "").Trim(), addr, StringComparison.OrdinalIgnoreCase))
                    return list[i];
            }
            return null;
        }

        static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '|': sb.Append("\\|"); break;
                    case ';': sb.Append("\\;"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    default: sb.Append(c); break;
                }
            }
            return sb.ToString();
        }

        static List<string> SplitEscaped(string input, char delimiter)
        {
            var parts = new List<string>();
            var current = new StringBuilder();
            bool escaped = false;
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (escaped)
                {
                    current.Append('\\').Append(c);
                    escaped = false;
                    continue;
                }
                if (c == '\\')
                {
                    escaped = true;
                    continue;
                }
                if (c == delimiter)
                {
                    parts.Add(current.ToString());
                    current.Clear();
                    continue;
                }
                current.Append(c);
            }
            if (escaped)
                current.Append('\\');
            parts.Add(current.ToString());
            return parts;
        }

        static string Unescape(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var sb = new StringBuilder(value.Length);
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '\\' && i + 1 < value.Length)
                {
                    char next = value[++i];
                    switch (next)
                    {
                        case '\\': sb.Append('\\'); break;
                        case '|': sb.Append('|'); break;
                        case ';': sb.Append(';'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        default: sb.Append(next); break;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }
}
