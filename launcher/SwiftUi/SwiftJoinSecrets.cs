using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace MPFever.SwiftUi
{
    /// <summary>DPAPI-protected storage for remembered join passwords, last rejoin address, and last active menu tab.</summary>
    static class SwiftJoinSecrets
    {
        public const string SecretsKey = "swift.joinSecrets";
        public const string RejoinAddrKey = "swift.rejoinAddr";
        public const string LastTabKey = "swift.lastTab";
        public const int MaxEntries = 16;

        internal static Func<string, string> ProtectFunc = SecretStore.Protect;
        internal static Func<string, string> UnprotectFunc = SecretStore.Unprotect;

        /// <summary>Parses a host spec into deduplicated canonical endpoint keys preserving order.</summary>
        public static List<string> NormalizeEndpoints(string spec, int defaultPort = 28090)
        {
            var result = new List<string>();
            if (string.IsNullOrWhiteSpace(spec))
                return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tokens = spec.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var raw in tokens)
            {
                string s = raw.Trim();
                if (s.Length == 0)
                    continue;

                if (SteamNet.IsSteamId(s, out ulong sid))
                {
                    string steamEp = "steam:" + sid.ToString(CultureInfo.InvariantCulture);
                    if (seen.Add(steamEp))
                        result.Add(steamEp);
                    continue;
                }

                string host;
                int port = defaultPort;

                if (s.StartsWith("[", StringComparison.Ordinal))
                {
                    int close = s.IndexOf(']');
                    if (close > 1)
                    {
                        host = s.Substring(1, close - 1).Trim();
                        if (close + 1 < s.Length && s[close + 1] == ':')
                        {
                            string pStr = s.Substring(close + 2);
                            if (int.TryParse(pStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) && p >= 1 && p <= 65535)
                                port = p;
                        }
                    }
                    else
                    {
                        host = s;
                    }
                }
                else if (IPAddress.TryParse(s, out var bareIp))
                {
                    host = bareIp.ToString();
                }
                else if (s.Count(ch => ch == ':') == 1)
                {
                    int colon = s.IndexOf(':');
                    string hPart = s.Substring(0, colon);
                    string pPart = s.Substring(colon + 1);
                    if (int.TryParse(pPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out int p) && p >= 1 && p <= 65535)
                    {
                        host = hPart;
                        port = p;
                    }
                    else
                    {
                        host = s;
                    }
                }
                else
                {
                    host = s;
                }

                host = host.Trim();
                if (host.Length == 0)
                    continue;

                if (IPAddress.TryParse(host, out var ip))
                    host = ip.ToString();
                else
                    host = host.ToLowerInvariant();

                string formatted = (host.Contains(":") ? "[" + host + "]" : host) + ":" + port.ToString(CultureInfo.InvariantCulture);
                if (seen.Add(formatted))
                    result.Add(formatted);
            }

            return result;
        }

        static List<KeyValuePair<string, string>> LoadEntries()
        {
            var list = new List<KeyValuePair<string, string>>();
            var st = MainForm.LoadSettings();
            if (!st.TryGetValue(SecretsKey, out var raw) || string.IsNullOrWhiteSpace(raw))
                return list;
            if (!SecretStore.IsProtected(raw))
                return list;

            string payload;
            try { payload = UnprotectFunc(raw); }
            catch { return list; }
            if (string.IsNullOrWhiteSpace(payload))
                return list;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in payload.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int sep = item.IndexOf(':');
                if (sep <= 0 || sep >= item.Length - 1)
                    continue;
                try
                {
                    string ep = Encoding.UTF8.GetString(Convert.FromBase64String(item.Substring(0, sep)));
                    string pw = Encoding.UTF8.GetString(Convert.FromBase64String(item.Substring(sep + 1)));
                    if (!string.IsNullOrEmpty(ep) && !string.IsNullOrEmpty(pw) && seen.Add(ep))
                        list.Add(new KeyValuePair<string, string>(ep, pw));
                }
                catch { }
            }

            return list;
        }

        static bool SaveEntries(List<KeyValuePair<string, string>> entries)
        {
            if (entries == null || entries.Count == 0)
            {
                MainForm.SaveSetting(SecretsKey, "");
                return true;
            }

            string payload = string.Join(",", entries.Select(e =>
                Convert.ToBase64String(Encoding.UTF8.GetBytes(e.Key)) + ":" +
                Convert.ToBase64String(Encoding.UTF8.GetBytes(e.Value))));

            string enc;
            try { enc = ProtectFunc(payload); }
            catch { enc = null; }

            if (!SecretStore.IsProtected(enc))
            {
                Log.W("swift.joinSecrets: DPAPI protection unavailable, password not saved");
                return false;
            }

            MainForm.SaveSetting(SecretsKey, enc);
            return true;
        }

        /// <summary>Saves a password for all normalized endpoints in addrSpec, keeping up to MaxEntries LRU.</summary>
        public static bool SavePassword(string addrSpec, string password, int defaultPort = 28090)
        {
            var eps = NormalizeEndpoints(addrSpec, defaultPort);
            if (eps.Count == 0 || string.IsNullOrEmpty(password))
                return false;

            var entries = LoadEntries();
            var epSet = new HashSet<string>(eps, StringComparer.OrdinalIgnoreCase);
            entries.RemoveAll(e => epSet.Contains(e.Key));

            for (int i = eps.Count - 1; i >= 0; i--)
                entries.Insert(0, new KeyValuePair<string, string>(eps[i], password));

            if (entries.Count > MaxEntries)
                entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);

            return SaveEntries(entries);
        }

        /// <summary>Looks up the saved password for the first matching normalized endpoint, or null if none.</summary>
        public static string LookupPassword(string addrSpec, int defaultPort = 28090)
        {
            var eps = NormalizeEndpoints(addrSpec, defaultPort);
            if (eps.Count == 0)
                return null;

            var entries = LoadEntries();
            foreach (var ep in eps)
            {
                foreach (var e in entries)
                {
                    if (string.Equals(e.Key, ep, StringComparison.OrdinalIgnoreCase))
                        return e.Value;
                }
            }

            return null;
        }

        /// <summary>Returns true if a saved password exists for any endpoint in addrSpec.</summary>
        public static bool HasPassword(string addrSpec, int defaultPort = 28090) => LookupPassword(addrSpec, defaultPort) != null;

        /// <summary>Removes saved passwords for all matching endpoints in addrSpec.</summary>
        public static bool ForgetPassword(string addrSpec, int defaultPort = 28090)
        {
            var eps = NormalizeEndpoints(addrSpec, defaultPort);
            if (eps.Count == 0)
                return false;

            var entries = LoadEntries();
            var epSet = new HashSet<string>(eps, StringComparer.OrdinalIgnoreCase);
            int removed = entries.RemoveAll(e => epSet.Contains(e.Key));
            if (removed == 0)
                return false;

            SaveEntries(entries);
            return true;
        }

        /// <summary>Returns comma-separated normalized endpoints that have saved passwords (never passwords).</summary>
        public static string SavedHostsSummary()
        {
            var entries = LoadEntries();
            return string.Join(",", entries.Select(e => e.Key));
        }

        public static string GetRejoinAddr()
        {
            var st = MainForm.LoadSettings();
            if (!st.TryGetValue(RejoinAddrKey, out var raw) || string.IsNullOrWhiteSpace(raw))
                return "";
            return raw.Replace("\r", "").Replace("\n", "").Replace("\t", "").Trim();
        }

        public static void SetRejoinAddr(string addr)
        {
            string clean = (addr ?? "").Replace("\r", "").Replace("\n", "").Replace("\t", "").Trim();
            MainForm.SaveSetting(RejoinAddrKey, clean);
        }

        public static string GetLastTab()
        {
            var st = MainForm.LoadSettings();
            return st.TryGetValue(LastTabKey, out var raw) && raw == "join" ? "join" : "host";
        }

        public static void SetLastTab(string tab)
        {
            MainForm.SaveSetting(LastTabKey, tab == "join" ? "join" : "host");
        }

        /// <summary>Self-tests DPAPI secret protection, normalization, LRU eviction, redaction, and rejoin settings.</summary>
        public static bool RunSelfTest()
        {
            bool ok = true;
            void C(bool c, string what) { Log.W((c ? "ok    " : "FAIL  ") + "SwiftJoinSecrets: " + what); ok &= c; }

            string savedSettingsFile = MainForm.SettingsFileForTest;
            var savedProtect = ProtectFunc;
            var savedUnprotect = UnprotectFunc;
            string tempSettings = Path.Combine(Path.GetTempPath(), "swiftjoinsecrets_selftest_" + Guid.NewGuid().ToString("N") + ".txt");

            try
            {
                MainForm.SettingsFileForTest = tempSettings;
                File.WriteAllText(tempSettings, "");

                // 1. Real DPAPI round-trip
                bool saved1 = SavePassword("1.2.3.4", "s3cr!t|;=p@ss");
                string fileText1 = File.ReadAllText(tempSettings);
                bool hasRawDpapi = MainForm.LoadSettings().TryGetValue(SecretsKey, out var raw1) && raw1.StartsWith("dpapi:", StringComparison.Ordinal);
                C(saved1 && hasRawDpapi && !fileText1.Contains("s3cr!t") && LookupPassword("1.2.3.4:28090") == "s3cr!t|;=p@ss",
                    "Real DPAPI round-trip encrypts payload on disk and resolves password");

                // 2. Plaintext refusal when DPAPI fails
                ProtectFunc = s => s;
                bool savedPlain = SavePassword("5.6.7.8", "leaked_plain");
                string fileText2 = File.ReadAllText(tempSettings);
                C(!savedPlain && !fileText2.Contains("leaked_plain") && LookupPassword("5.6.7.8") == null,
                    "Refuses plaintext write when DPAPI protection is unavailable");
                ProtectFunc = SecretStore.Protect;

                // 3. Normalization equivalence
                bool savedV6 = SavePassword("[2001:0db8::1]:28090", "pw_v6");
                bool savedHost = SavePassword("Host.Example.COM", "pw_host");
                bool savedCompound = SavePassword("steam:76561198000000000,1.2.3.4:28090", "pw_compound");
                C(savedV6 && savedHost && savedCompound
                    && LookupPassword("2001:db8::1") == "pw_v6"
                    && LookupPassword("host.example.com:28090") == "pw_host"
                    && LookupPassword("steam:76561198000000000") == "pw_compound"
                    && LookupPassword("1.2.3.4") == "pw_compound",
                    "Normalizes IPv4, IPv6, hostnames, and compound Steam+IP endpoints");

                // 4. ForgetPassword removes password
                bool forgot = ForgetPassword("Host.Example.COM");
                C(forgot && !HasPassword("host.example.com:28090") && LookupPassword("host.example.com:28090") == null
                    && !SavedHostsSummary().Contains("host.example.com"),
                    "ForgetPassword removes target endpoint and updates summary");

                // 5. LRU 16-entry cap
                File.WriteAllText(tempSettings, "");
                for (int i = 1; i <= 18; i++)
                    SavePassword("10.0.0." + i.ToString(CultureInfo.InvariantCulture), "pw_" + i.ToString(CultureInfo.InvariantCulture));
                var summaryList = SavedHostsSummary().Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                C(summaryList.Length == 16
                    && LookupPassword("10.0.0.1") == null && LookupPassword("10.0.0.2") == null
                    && LookupPassword("10.0.0.3") == "pw_3" && LookupPassword("10.0.0.18") == "pw_18",
                    "Enforces 16-entry LRU cap and evicts oldest hosts");

                // 6. Corrupt/foreign DPAPI blob
                UnprotectFunc = _ => null;
                MainForm.SaveSetting(SecretsKey, "dpapi:not-valid-base64");
                C(LookupPassword("10.0.0.18") == null && SavedHostsSummary() == "",
                    "Handles corrupt or foreign DPAPI blobs gracefully without throwing");
                UnprotectFunc = SecretStore.Unprotect;

                // 7. Redact.Text hides swift.joinSecrets
                string redacted = Redact.Text("swift.joinSecrets=dpapi:ABCDEF123456");
                C(!redacted.Contains("ABCDEF123456"),
                    "Redact.Text strips swift.joinSecrets secret values");

                // 8. RejoinAddr and LastTab round-trip
                SetRejoinAddr("  1.2.3.4:28090\r\n\t ");
                string rAddr = GetRejoinAddr();
                SetLastTab("join");
                string tJoin = GetLastTab();
                SetLastTab("host");
                string tHost = GetLastTab();
                C(rAddr == "1.2.3.4:28090" && tJoin == "join" && tHost == "host",
                    "GetRejoinAddr/SetRejoinAddr and GetLastTab/SetLastTab round-trip cleanly");
            }
            finally
            {
                ProtectFunc = savedProtect;
                UnprotectFunc = savedUnprotect;
                MainForm.SettingsFileForTest = savedSettingsFile;
                try { if (File.Exists(tempSettings)) File.Delete(tempSettings); } catch { }
            }

            return ok;
        }
    }
}
