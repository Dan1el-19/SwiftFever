using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MPFever.SwiftUi
{
    sealed class SwiftResyncEvent
    {
        public int Index;
        public string Time = "";
        public double DurationSeconds = -1;
        public string Reason = "";
        public string Category = "";
    }

    sealed class SwiftModSuspect
    {
        public string Severity = "warn";
        public string Title = "";
        public string Detail = "";
    }

    sealed class SwiftSessionSummary
    {
        public string LogPath = "";
        public string StartedAt = "";
        public string EndedAt = "";
        public TimeSpan Duration;
        public string Profile = "";
        public string ExitInfo = "";
        public bool Crashed;
        public int TotalLines;
        public int IgnoredDrifts;
        public readonly List<SwiftResyncEvent> Resyncs = new List<SwiftResyncEvent>();
        public readonly List<SwiftModSuspect> Suspects = new List<SwiftModSuspect>();

        public string ToMarkdown()
        {
            var sb = new StringBuilder();
            sb.AppendLine("## SwiftFever Session Summary");
            sb.AppendLine();

            if (!string.IsNullOrWhiteSpace(LogPath))
                sb.Append("- **Log:** `").Append(Path.GetFileName(LogPath)).AppendLine("`");

            sb.Append("- **Profile:** ").AppendLine(string.IsNullOrWhiteSpace(Profile) ? "Default / unknown" : Profile);

            string timeRange = !string.IsNullOrEmpty(StartedAt) && !string.IsNullOrEmpty(EndedAt)
                ? $"{StartedAt} -> {EndedAt}"
                : (!string.IsNullOrEmpty(StartedAt) ? StartedAt : "unknown");
            string durStr = Duration > TimeSpan.Zero ? FormatDuration(Duration) : "00:00:00";
            sb.Append("- **Duration:** ").Append(durStr).Append(" (`").Append(timeRange).AppendLine("`)");

            string exitLabel = Crashed
                ? "Crashed / Abnormal"
                : (string.IsNullOrEmpty(ExitInfo) ? "Clean / Unknown" : "Clean");
            if (!string.IsNullOrEmpty(ExitInfo))
                sb.Append("- **Exit:** ").Append(exitLabel).Append(" — `").Append(ExitInfo).AppendLine("`");
            else
                sb.Append("- **Exit:** ").AppendLine(exitLabel);

            sb.Append("- **Resyncs:** ").AppendLine(Resyncs.Count.ToString(CultureInfo.InvariantCulture));
            sb.Append("- **Option B Drifts (ignored):** ").AppendLine(IgnoredDrifts.ToString(CultureInfo.InvariantCulture));
            sb.Append("- **Log Lines:** ").AppendLine(TotalLines.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();

            sb.Append("### Resyncs (").Append(Resyncs.Count.ToString(CultureInfo.InvariantCulture)).AppendLine(")");
            if (Resyncs.Count == 0)
            {
                sb.AppendLine("- None recorded.");
            }
            else
            {
                const int maxResyncs = 10;
                int shown = Math.Min(Resyncs.Count, maxResyncs);
                for (int i = 0; i < shown; i++)
                {
                    var r = Resyncs[i];
                    string dur = r.DurationSeconds >= 0
                        ? $" ({r.DurationSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s)"
                        : "";
                    string t = string.IsNullOrEmpty(r.Time) ? "?" : r.Time;
                    string cat = string.IsNullOrEmpty(r.Category) ? "other" : r.Category;
                    string reason = string.IsNullOrEmpty(r.Reason) ? "—" : r.Reason;
                    sb.Append("- **#").Append(r.Index.ToString(CultureInfo.InvariantCulture))
                      .Append("** `").Append(t).Append("` — **").Append(cat).Append("**")
                      .Append(dur).Append(": ").AppendLine(reason);
                }
                if (Resyncs.Count > maxResyncs)
                {
                    sb.Append("- *... and ").Append((Resyncs.Count - maxResyncs).ToString(CultureInfo.InvariantCulture))
                      .AppendLine(" more resync(s).*");
                }
            }

            sb.AppendLine();
            sb.Append("### Mod & Habit Warnings (").Append(Suspects.Count.ToString(CultureInfo.InvariantCulture)).AppendLine(")");
            if (Suspects.Count == 0)
            {
                sb.AppendLine("- None detected.");
            }
            else
            {
                const int maxSuspects = 10;
                int shown = Math.Min(Suspects.Count, maxSuspects);
                for (int i = 0; i < shown; i++)
                {
                    var s = Suspects[i];
                    string sev = (s.Severity ?? "warn").ToUpperInvariant();
                    sb.Append("- **[").Append(sev).Append("] ").Append(s.Title).Append("**");
                    if (!string.IsNullOrWhiteSpace(s.Detail))
                        sb.Append(" — ").Append(s.Detail);
                    sb.AppendLine();
                }
                if (Suspects.Count > maxSuspects)
                {
                    sb.Append("- *... and ").Append((Suspects.Count - maxSuspects).ToString(CultureInfo.InvariantCulture))
                      .AppendLine(" more warning(s).*");
                }
            }

            return sb.ToString().TrimEnd();
        }

        static string FormatDuration(TimeSpan d)
        {
            int totalHours = (int)d.TotalHours;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", totalHours, d.Minutes, d.Seconds);
        }
    }

    static class SwiftSessionAnalyzer
    {
        static readonly Regex TimestampRx = new Regex(@"^\s*(\d{2}):(\d{2}):(\d{2})(?:\.(\d{1,3}))?(?:\s+|$)", RegexOptions.Compiled);
        static readonly Regex ProfileRx = new Regex(@"SwiftFever\s+profile\s*:\s*(.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ExitLineRx = new Regex(@"\b(exited with code|exit code|crashed|EXCEPTION|pathfinder_util\.cpp|Assertion|terminated)\b|closed\s*\(\s*code\b|ferm[eé]\s*\(\s*code\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ExitCodeRx = new Regex(@"(?:exited with code|exit code|closed\s*\(\s*code|ferm[eé]\s*\(\s*code)\s*:?\s*(0x[0-9a-fA-F]+|-?\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex CrashKeywordRx = new Regex(@"\b(crashed|EXCEPTION|pathfinder_util\.cpp|Assertion|terminated|access violation|fatal)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        static readonly Regex ResyncStartFullRx = new Regex(@"===\s*Resynchronisation\s*(?:#|n°)(\d+).*?\((?:difference|écart)\s*:\s*([^)]+)\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ResyncDoneRx = new Regex(@"\bResynchronisation\s*(?:#|n°)(\d+)\b.*?\b(?:done|termin[eé]e|resumed|reloaded|IN SYNC|SYNCHRONE)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex SyncCompleteBareRx = new Regex(@"\b(?:IN SYNC|SYNCHRONE)\b", RegexOptions.Compiled);
        static readonly Regex ResyncInSecRx = new Regex(@"\b(?:in|en)\s+(\d+(?:\.\d+)?)\s*s\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ResyncFallbackRx = new Regex(@"\bResynchronisation\s*(?:#|n°)(\d+)(?:\s*\(([^)]+)\))?", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex ResyncNoiseRx = new Regex(@"\b(?:cancelled|abandonn[eé]e|interrompue|cut short|asked by|demand[eé]e par|no news|sans nouvelles|also waiting|on attend aussi|not possible|impossible)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        static readonly Regex WarnOnlyDriftRx = new Regex(@"slight simulation drift.*warn only", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex PerfDriftRx = new Regex(@"Perf\s*\(\s*5\s*min\s*\)\s*:.*\bdrifts\s*:\s*(\d+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        static readonly Regex SpeedStateRx = new Regex(@"(?:Speed|Vitesse)\s*:\s*x([0124])\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex PausedStateRx = new Regex(@"(?:Speed|Vitesse)\s*:\s*(?:x0|paused?)|\b(?:game paused|partie en pause|paused at)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex BuildSizeRx = new Regex(@"(\d+(?:\.\d+)?)\s*(KB|Ko|MB|Mo|bytes|octets|B)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex NonNativeBuildRx = new Regex(@"\b(?:non-native|non\s+native|scripted)\b|native\s*[:=]\s*false", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex BuildContextRx = new Regex(@"\b(?:makeWorldBuildProposalCmd|worldBuild|proposal|build|construction|station|depot|track|street|act)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        static readonly Regex TransferNoiseRx = new Regex(@"\b(?:savegame|sauvegarde|differences from|différences avec|host game received|partie de l'hôte|session folders|cleaned)\b|\bmod\s+\S+\s+sent\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        sealed class BuildCmdSample
        {
            public double Sec;
            public bool NonNative;
        }

        sealed class HeavyOpSample
        {
            public double Sec;
            public int Speed;
            public string What;
        }

        sealed class ResyncRecord
        {
            public SwiftResyncEvent Event;
            public double StartSec;
        }

        public static SwiftSessionSummary AnalyzeFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
                return new SwiftSessionSummary { LogPath = path ?? "" };

            return AnalyzeLines(ReadLinesShared(path), path);
        }

        static IEnumerable<string> ReadLinesShared(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var sr = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                    yield return line;
            }
        }

        public static SwiftSessionSummary AnalyzeLines(IEnumerable<string> lines, string logPath = "")
        {
            var summary = new SwiftSessionSummary { LogPath = logPath ?? "" };
            if (lines == null) return summary;

            double firstSec = -1;
            double lastSec = -1;
            double prevTodSec = -1;
            double dayOffset = 0;

            int warnOnlyDrifts = 0;
            int perfDriftSum = 0;
            int currentSpeed = 1;
            bool isPaused = false;
            int lineUpdateRefusals = 0;
            bool prevWasLineUpdate = false;

            var resyncRecords = new List<ResyncRecord>();
            var buildSamples = new List<BuildCmdSample>();
            var heavySamples = new List<HeavyOpSample>();

            int lineIndex = 0;
            foreach (var rawLine in lines)
            {
                lineIndex++;
                summary.TotalLines = lineIndex;
                if (string.IsNullOrEmpty(rawLine))
                {
                    prevWasLineUpdate = false;
                    continue;
                }

                string lineTime = "";
                double lineSec = -1;
                string body = rawLine;

                var tm = TimestampRx.Match(rawLine);
                if (tm.Success)
                {
                    int hh = int.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture);
                    int mm = int.Parse(tm.Groups[2].Value, CultureInfo.InvariantCulture);
                    int ss = int.Parse(tm.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (hh <= 23 && mm <= 59 && ss <= 59)
                    {
                        int ms = 0;
                        if (tm.Groups[4].Success)
                        {
                            string frac = tm.Groups[4].Value.PadRight(3, '0');
                            ms = int.Parse(frac, CultureInfo.InvariantCulture);
                        }
                        double tod = hh * 3600.0 + mm * 60.0 + ss + ms / 1000.0;
                        if (prevTodSec >= 0 && prevTodSec - tod > 43200.0)
                            dayOffset += 86400.0;
                        prevTodSec = tod;
                        lineSec = dayOffset + tod;

                        lineTime = rawLine.Substring(tm.Groups[1].Index, tm.Length).Trim();
                        if (firstSec < 0)
                        {
                            firstSec = lineSec;
                            summary.StartedAt = lineTime;
                        }
                        lastSec = lineSec;
                        summary.EndedAt = lineTime;
                        body = rawLine.Substring(tm.Length);
                    }
                }

                // 1. Profile
                var pm = ProfileRx.Match(body);
                if (pm.Success)
                {
                    string prof = pm.Groups[1].Value.Trim();
                    if (!string.IsNullOrEmpty(prof))
                        summary.Profile = prof;
                }

                // 2. Exit / Crash
                if (ExitLineRx.IsMatch(body))
                {
                    summary.ExitInfo = body.Trim();
                    bool hasCrashKw = CrashKeywordRx.IsMatch(body);
                    var cm = ExitCodeRx.Match(body);
                    if (cm.Success)
                    {
                        string codeStr = cm.Groups[1].Value;
                        if (!IsZeroExitCode(codeStr))
                            summary.Crashed = true;
                    }
                    if (hasCrashKw)
                        summary.Crashed = true;
                }

                // 3. Speed & Pause tracking (before checking commands on this line)
                if (PausedStateRx.IsMatch(body))
                {
                    isPaused = true;
                    currentSpeed = 0;
                }
                else
                {
                    var sm = SpeedStateRx.Match(body);
                    if (sm.Success && int.TryParse(sm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int sp))
                    {
                        currentSpeed = sp;
                        isPaused = sp == 0;
                    }
                }

                // 4. Option B drifts
                if (WarnOnlyDriftRx.IsMatch(body))
                    warnOnlyDrifts++;

                var perfMatch = PerfDriftRx.Match(body);
                if (perfMatch.Success && int.TryParse(perfMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dCount))
                    perfDriftSum += dCount;

                // 5. Resync start / completion
                var rDone = ResyncDoneRx.Match(body);
                if (rDone.Success && int.TryParse(rDone.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int doneId))
                {
                    CompleteResync(resyncRecords, doneId, lineSec, body);
                }
                else if (SyncCompleteBareRx.IsMatch(body))
                {
                    CompleteLatestOpenResync(resyncRecords, lineSec, body);
                }
                else if (!ResyncNoiseRx.IsMatch(body))
                {
                    var rFull = ResyncStartFullRx.Match(body);
                    if (rFull.Success && int.TryParse(rFull.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rId))
                    {
                        string reason = rFull.Groups[2].Value.Trim();
                        AddResync(summary, resyncRecords, rId, lineTime, lineSec, reason);
                    }
                    else
                    {
                        var rFall = ResyncFallbackRx.Match(body);
                        if (rFall.Success && int.TryParse(rFall.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fId))
                        {
                            // Avoid duplicating if the latest resync already has this exact ID and is still open
                            bool alreadyOpen = resyncRecords.Any(x => x.Event.Index == fId && x.Event.DurationSeconds < 0);
                            if (!alreadyOpen)
                            {
                                string reason = rFall.Groups[2].Success ? rFall.Groups[2].Value.Trim() : "";
                                AddResync(summary, resyncRecords, fId, lineTime, lineSec, reason);
                            }
                        }
                    }
                }

                // 6. Heuristic 1 sample: makeWorldBuildProposalCmd (non-native vs native)
                if (body.IndexOf("makeWorldBuildProposalCmd", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    bool nonNative = NonNativeBuildRx.IsMatch(body);
                    buildSamples.Add(new BuildCmdSample
                    {
                        Sec = lineSec,
                        NonNative = nonNative,
                    });
                }

                // 7. Heuristic 2 sample: Large build (> 100 KB) or terrainEdit at x2/x4 while not paused
                if (!isPaused && (currentSpeed == 2 || currentSpeed == 4))
                {
                    if (body.IndexOf("terrainEdit", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        heavySamples.Add(new HeavyOpSample
                        {
                            Sec = lineSec,
                            Speed = currentSpeed,
                            What = "terrainEdit",
                        });
                    }
                    else if (BuildContextRx.IsMatch(body) && !TransferNoiseRx.IsMatch(body))
                    {
                        double maxBytes = MaxBytesInLine(body);
                        if (maxBytes > 102400.0)
                        {
                            double kb = maxBytes / 1024.0;
                            heavySamples.Add(new HeavyOpSample
                            {
                                Sec = lineSec,
                                Speed = currentSpeed,
                                What = string.Format(CultureInfo.InvariantCulture, "large build ({0:0.#} KB)", kb),
                            });
                        }
                    }
                }

                // 8. Heuristic 3: makeLineUpdateCmd refused with "it belongs to company"
                bool hasLineUpdate = body.IndexOf("makeLineUpdateCmd", StringComparison.OrdinalIgnoreCase) >= 0;
                bool hasOwnerRefusal = body.IndexOf("it belongs to company", StringComparison.OrdinalIgnoreCase) >= 0;
                if ((hasLineUpdate && hasOwnerRefusal) || (prevWasLineUpdate && hasOwnerRefusal))
                    lineUpdateRefusals++;

                prevWasLineUpdate = hasLineUpdate && !hasOwnerRefusal;
            }

            if (firstSec >= 0 && lastSec >= firstSec)
                summary.Duration = TimeSpan.FromSeconds(lastSec - firstSec);

            summary.IgnoredDrifts = Math.Max(warnOnlyDrifts, perfDriftSum);

            EvaluateSuspects(summary, resyncRecords, buildSamples, heavySamples, lineUpdateRefusals);
            return summary;
        }

        static bool IsZeroExitCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return true;
            if (code.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return ulong.TryParse(code.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ulong v) && v == 0;
            }
            return long.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out long n) && n == 0;
        }

        static void AddResync(SwiftSessionSummary summary, List<ResyncRecord> records, int index, string time, double sec, string reason)
        {
            var ev = new SwiftResyncEvent
            {
                Index = index,
                Time = time,
                DurationSeconds = -1,
                Reason = reason ?? "",
                Category = CategorizeReason(reason),
            };
            summary.Resyncs.Add(ev);
            records.Add(new ResyncRecord { Event = ev, StartSec = sec });
        }

        static void CompleteResync(List<ResyncRecord> records, int index, double endSec, string body)
        {
            for (int i = records.Count - 1; i >= 0; i--)
            {
                if (records[i].Event.Index == index)
                {
                    ApplyResyncDuration(records[i], endSec, body);
                    return;
                }
            }
        }

        static void CompleteLatestOpenResync(List<ResyncRecord> records, double endSec, string body)
        {
            for (int i = records.Count - 1; i >= 0; i--)
            {
                if (records[i].Event.DurationSeconds < 0)
                {
                    ApplyResyncDuration(records[i], endSec, body);
                    return;
                }
            }
        }

        static void ApplyResyncDuration(ResyncRecord rec, double endSec, string body)
        {
            if (rec.Event.DurationSeconds >= 0) return;
            if (rec.StartSec >= 0 && endSec >= rec.StartSec)
            {
                rec.Event.DurationSeconds = Math.Round(endSec - rec.StartSec, 1);
                return;
            }
            var m = ResyncInSecRx.Match(body);
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                rec.Event.DurationSeconds = parsed;
        }

        static string CategorizeReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "other";
            string r = reason.ToLowerInvariant();
            if (r.Contains("town") || r.Contains("ville"))
                return "town stats differ";
            if (r.Contains("removal") || r.Contains("suppression"))
                return "removal differs";
            if (r.Contains("new player") || r.Contains("nouveau joueur"))
                return "new player";
            if (r.Contains("manual") || r.Contains("manuel") || r.Contains("host") || r.Contains("hôte"))
                return "manual";
            if (r.Contains("out of sync") || r.Contains("désynchronis") || r.Contains("stepsdigest")
                || r.Contains("entit") || r.Contains("vehic") || r.Contains("line")
                || r.Contains("edge") || r.Contains("node") || r.Contains("station") || r.Contains("hash"))
                return "OUT OF SYNC";
            return "other";
        }

        static double MaxBytesInLine(string body)
        {
            double max = 0;
            foreach (Match m in BuildSizeRx.Matches(body))
            {
                if (!double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out double val))
                    continue;
                string unit = m.Groups[2].Value.ToLowerInvariant();
                double bytes = val;
                if (unit == "kb" || unit == "ko") bytes = val * 1024.0;
                else if (unit == "mb" || unit == "mo") bytes = val * 1024.0 * 1024.0;
                if (bytes > max) max = bytes;
            }
            return max;
        }

        static void EvaluateSuspects(
            SwiftSessionSummary summary,
            List<ResyncRecord> resyncs,
            List<BuildCmdSample> buildSamples,
            List<HeavyOpSample> heavySamples,
            int lineUpdateRefusals)
        {
            // Heuristic 1: Non-native + native makeWorldBuildProposalCmd pair within ±30 s of a resync
            foreach (var r in resyncs)
            {
                if (r.StartSec < 0) continue;
                bool hasNonNative = false;
                bool hasNative = false;
                for (int i = 0; i < buildSamples.Count; i++)
                {
                    var b = buildSamples[i];
                    if (b.Sec < 0) continue;
                    if (Math.Abs(b.Sec - r.StartSec) <= 30.0)
                    {
                        if (b.NonNative) hasNonNative = true;
                        else hasNative = true;
                    }
                    if (hasNonNative && hasNative) break;
                }
                if (hasNonNative && hasNative)
                {
                    string when = string.IsNullOrEmpty(r.Event.Time) ? "unknown time" : r.Event.Time;
                    summary.Suspects.Add(new SwiftModSuspect
                    {
                        Severity = "high",
                        Title = "Scripted / non-native build before resync",
                        Detail = string.Format(
                            CultureInfo.InvariantCulture,
                            "Non-native + native makeWorldBuildProposalCmd pair detected within 30 s of Resync #{0} ({1}).",
                            r.Event.Index, when),
                    });
                }
            }

            // Heuristic 2: Large build (> 100 KB) or terrainEdit at x2/x4 within ±60 s of a resync
            foreach (var r in resyncs)
            {
                if (r.StartSec < 0) continue;
                HeavyOpSample match = null;
                for (int i = 0; i < heavySamples.Count; i++)
                {
                    var h = heavySamples[i];
                    if (h.Sec < 0) continue;
                    if (Math.Abs(h.Sec - r.StartSec) <= 60.0)
                    {
                        match = h;
                        break;
                    }
                }
                if (match != null)
                {
                    string when = string.IsNullOrEmpty(r.Event.Time) ? "unknown time" : r.Event.Time;
                    summary.Suspects.Add(new SwiftModSuspect
                    {
                        Severity = "high",
                        Title = "Large build or terrain edit at x2/x4 before resync",
                        Detail = string.Format(
                            CultureInfo.InvariantCulture,
                            "Detected {0} while running at x{1} near Resync #{2} ({3}). Pause the game or enable Build-Safe Pause before heavy edits.",
                            match.What, match.Speed, r.Event.Index, when),
                    });
                }
            }

            // Heuristic 3: makeLineUpdateCmd refused with "it belongs to company"
            if (lineUpdateRefusals > 0)
            {
                summary.Suspects.Add(new SwiftModSuspect
                {
                    Severity = "warn",
                    Title = "Line-management mod conflict in separate companies mode",
                    Detail = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} makeLineUpdateCmd call(s) refused with 'it belongs to company' (e.g. Auto Assign Terminals or similar mod).",
                        lineUpdateRefusals),
                });
            }
        }
    }
}
