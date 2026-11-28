using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.Integration;
using MPFever.SwiftUi;
using static MPFever.L;

namespace MPFever
{
    /// <summary>Hosts the isolated WPF Midnight Cobalt Bento view inside MainForm via ElementHost.
    /// Opt-out via MPFEVER_WPFUI=0 restores the WinForms UI cleanly.</summary>
    sealed class SwiftWpfHost : IDisposable
    {
        public static bool Enabled => Environment.GetEnvironmentVariable("MPFEVER_WPFUI") != "0";

        public ElementHost Host { get; }
        readonly SwiftDashboardView view;

        SwiftWpfHost(ElementHost host, SwiftDashboardView view)
        {
            Host = host;
            this.view = view;
        }

        public static SwiftWpfHost TryCreate(SwiftUiCallbacks callbacks)
        {
            if (!Enabled) return null;
            try
            {
                var view = new SwiftDashboardView(callbacks);
                var host = new ElementHost
                {
                    Dock = DockStyle.Fill,
                    Child = view.Root,
                    BackColor = Theme.Bg,
                };
                return new SwiftWpfHost(host, view);
            }
            catch (Exception ex)
            {
                Log.Dim("SwiftFever WPF UI fallback to WinForms: " + ex.Message);
                return null;
            }
        }

        public void Apply(SwiftUiSnapshot snapshot) => view.Apply(snapshot);

        public void AppendLog(string line, LogLevel level, Func<string, LogLevel, Color> colorOf)
        {
            bool timed = line.Length > 13 && line[2] == ':' && line[12] == ' ';
            string time = timed ? line.Substring(0, 8) : "";
            string text = timed ? line.Substring(13) : line;
            view.AppendLog(time, text, colorOf(text, level), level);
        }

        public void ClearLogs() => view.ClearLogs();

        public void Dispose()
        {
            try { Host.Child = null; } catch { }
            try { Host.Dispose(); } catch { }
        }
    }

    sealed partial class MainForm
    {
        SwiftWpfHost wpfHost;
        readonly List<Tuple<string, LogLevel>> wpfLogHistory = new List<Tuple<string, LogLevel>>();

        void AttachSwiftWpf(bool showLeft)
        {
            wpfHost = null;
            if (showLeft || autotest || !SwiftWpfHost.Enabled) return;

            wpfHost = SwiftWpfHost.TryCreate(new SwiftUiCallbacks
            {
                Launch = LaunchFromButton,
                StartSession = StartSession,
                StartAgain = () => StartAgain(updateInstalled),
                Pause = () => Pause(T("hôte", "host")),
                SetSpeed = sp => SetSpeed(sp, T("hôte", "host")),
                OpenSettings = OpenSettings,
                CheckNow = () =>
                {
                    if (relay == null || !started || resyncing || detRunning) return;
                    forceAuditNext = true;
                    Log.Dim("Manual structural audit requested.");
                },
                OpenLogsFolder = () =>
                {
                    try { Process.Start("explorer.exe", "\"" + Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs") + "\""); }
                    catch (Exception ex) { Log.W(ex.Message); }
                },
                ClearLogs = () =>
                {
                    logBox.Clear();
                    logLines = 0;
                    wpfLogHistory.Clear();
                },
                ReportProblem = () => new Thread(() => Report(false)) { IsBackground = true, Name = "Report" }.Start(),
                OpenUrl = url =>
                {
                    try { Process.Start(url); }
                    catch (Exception ex) { Log.W(ex.Message); }
                },
                GetLanguages = BuildSwiftLanguageOptions,
                ChooseLanguage = ChooseLanguage,
                SelectProfile = key =>
                {
                    bool guest = relay == null && clients.Count > 0 && Options.HostSession != null;
                    if (guest) return;
                    var kind = SwiftProfiles.Parse(key);
                    SwiftProfiles.Save(kind);
                    foreach (var g in games.ToList()) g.WriteSettings();
                    var spec = SwiftProfiles.GetSpec(kind);
                    Log.Dim("SwiftFever profile set to " + spec.DisplayName + " (applies on next game launch)");
                    SyncSwiftWpf();
                },
                OpenSummary = () =>
                {
                    try
                    {
                        string logPath = GetLatestSessionLogPath();
                        SwiftSessionSummary summary = !string.IsNullOrEmpty(logPath) && File.Exists(logPath)
                            ? SwiftSessionAnalyzer.AnalyzeFile(logPath)
                            : SwiftSessionAnalyzer.AnalyzeLines(wpfLogHistory.Select(x => x.Item1));
                        if (string.IsNullOrWhiteSpace(summary.Profile))
                            summary.Profile = CurrentSwiftSpec.DisplayName;
                        offerSessionSummary = false;
                        SyncSwiftWpf();
                        SwiftSummaryWindow.ShowFor(summary, this);
                    }
                    catch (Exception ex) { Log.W("Session summary: " + ex.Message); }
                },
                GetRecentHosts = () => SwiftRecentHosts.Load(),
                CopyHostAddress = addr =>
                {
                    try { if (!string.IsNullOrWhiteSpace(addr)) Clipboard.SetText(addr.Trim()); }
                    catch { }
                },
                SetDefaultRelay = addr =>
                {
                    if (string.IsNullOrWhiteSpace(addr)) return;
                    string clean = addr.Trim();
                    SaveSetting("relay", clean);
                    SwiftRecentHosts.Record(clean, "Relay");
                    Log.Dim("Default relay set to " + clean);
                    SyncSwiftWpf();
                },
                TogglePinHost = addr => { SwiftRecentHosts.TogglePin(addr); },
                RemoveRecentHost = addr => { SwiftRecentHosts.Remove(addr); },
                ConnectRecentHost = addr =>
                {
                    if (string.IsNullOrWhiteSpace(addr)) return;
                    string clean = addr.Trim();
                    hostBox.Text = clean;
                    try { Clipboard.SetText(clean); } catch { }
                },
            });
            if (wpfHost == null) return;

            foreach (Control c in Controls) c.Visible = false;
            Controls.Add(wpfHost.Host);
            wpfHost.Host.BringToFront();

            foreach (var entry in wpfLogHistory)
                wpfHost.AppendLog(entry.Item1, entry.Item2, LogColor);
            SyncSwiftWpf();
        }

        List<SwiftLangOption> BuildSwiftLanguageOptions()
        {
            var list = new List<SwiftLangOption>();
            LoadSettings().TryGetValue("lang", out var saved);
            bool auto = L.Normalize(saved) == null;
            var autoCode = L.Detect("", out var autoSource);
            list.Add(new SwiftLangOption
            {
                Code = "auto",
                Label = T("Automatique", "Automatic") + "  –  " + L.NameOf(autoCode) + " (" + SourceText(autoSource) + ")",
                Checked = auto,
                SeparatorAfter = true,
            });
            foreach (var lang in L.All)
            {
                list.Add(new SwiftLangOption
                {
                    Code = lang.Code,
                    Label = lang.Name,
                    Checked = !auto && lang.Code == L.Code,
                });
            }
            return list;
        }

        void AppendSwiftWpfLog(string line, LogLevel level)
        {
            wpfLogHistory.Add(Tuple.Create(line, level));
            if (wpfLogHistory.Count > 3500) wpfLogHistory.RemoveRange(0, 500);
            wpfHost?.AppendLog(line, level, LogColor);
        }

        void SyncSwiftWpf()
        {
            if (wpfHost == null || header == null) return;

            // Compute launch/session button visibility directly from state (never from hidden WinForms controls,
            // because Control.Visible returns false whenever any parent WinForms container is hidden).
            bool player = !ServerMode && !autotest;
            bool inSession = started || clients.Count > 0;
            bool showBusy = player && installing;
            bool showLaunch = player && waitingLaunch && !gameClosed;
            bool showStart = !ServerMode && !gameClosed && !waitingLaunch && !installing && (ConnCardOn || !inSession);
            bool showAgain = !ServerMode && gameClosed;
            bool showSpeed = !(player && (waitingLaunch || installing) && !gameClosed);

            // Show live role pill only during an active session/game menu (never show the idle READY badge).
            bool activeRole = ServerMode || relay != null || clients.Count > 0 || menuMode;

            // Only show the status pill for real notices (installing / game missing / game closed);
            // never show the verbose "game no longer starts by itself" popup during waitingLaunch.
            bool showGuide = gameMissing || gameClosed || installing;
            var guideColor = gameMissing ? Theme.Danger : installing ? Theme.Info : Theme.Warning;
            string guideText = showGuide ? (hint?.Text ?? "").Replace("\n\n", "  ").Replace("\n", " ") : "";

            double fMs, aMs; int totalDrifts;
            lock (perfGate) { fMs = perfAvgFastMs; aMs = perfAvgAuditMs; totalDrifts = perfTotalDrifts; }
            string perfText = (fMs >= 0 || aMs >= 0)
                ? ((fMs >= 0 ? string.Format(CultureInfo.InvariantCulture, "{0:0} ms", fMs) : "—")
                   + " / "
                   + (aMs >= 0 ? string.Format(CultureInfo.InvariantCulture, "{0:0} ms", aMs) : "—"))
                : "— / —";
            bool hasSessionTelemetry = relay != null || clients.Count > 0 || resyncId > 0 || totalDrifts > 0;
            string stabilityText = hasSessionTelemetry
                ? string.Format(CultureInfo.InvariantCulture, "{0} resyncs · Option B: {1}", resyncId, totalDrifts)
                : "—";
            bool guest = relay == null && clients.Count > 0 && Options.HostSession != null;
            var activeProf = CurrentSwiftProfile;
            var activeSpec = SwiftProfiles.GetSpec(activeProf);
            string profTip = SwiftProfiles.UiDescription(activeProf) + (guest ? " (" + SwiftProfiles.UiNote(true) + ")" : "");
            string relayAddr = "";
            try { relayAddr = RelayConf(LoadSettings(), "relay").Trim(); } catch { }

            var snap = new SwiftUiSnapshot
            {
                BrandName = ForkBrand.AppName,
                Subtitle = ForkBrand.Subtitle,
                Version = Version,
                RoleText = activeRole ? header.RoleText : "",
                RoleColor = header.RoleColor,

                ShowBusy = showBusy,
                ShowLaunch = showLaunch,
                LaunchEnabled = !installing,
                LaunchText = launchBtn.Text,

                ShowStart = showStart,
                StartEnabled = startBtn.Enabled,
                StartText = startBtn.Text,

                ShowAgain = showAgain,
                AgainText = againBtn.Text,

                ShowSpeed = showSpeed,
                SpeedEnabled = pauseBtn.Enabled,
                PauseText = pauseBtn.Text,
                PauseActive = pauseBtn.Active,
                X1Active = x1Btn.Active,
                X2Active = x2Btn.Active,
                X4Active = x4Btn.Active,

                SettingsText = settingsBtn.Text,
                LanguageText = langBtn.Text,

                ShowGuide = showGuide && !string.IsNullOrWhiteSpace(guideText),
                GuideText = guideText,
                GuideDotColor = guideColor,

                Players = TileState(playersTile),
                Speed = TileState(speedTile),
                Actions = TileState(actionsTile),
                Sync = TileState(syncTile),

                ShowCheckNow = relay != null && started,
                CheckNowEnabled = checkNowBtn.Enabled,
                CheckNowText = checkNowBtn.Text,

                LogTitle = T("Journal", "Log"),
                StatusText = status?.Text ?? "",
                FolderText = T("Dossier des journaux", "Logs folder"),
                CopyText = T("Copier", "Copy"),
                ClearText = T("Effacer", "Clear"),
                ReportText = T("Signaler un problème", "Report a problem"),
                GamePath = gameLabel?.Text ?? "",

                PerfMetricsText = perfText,
                StabilityText = stabilityText,
                GameRamText = GameRamDisplay(),
                ActiveProfileKey = activeSpec.Key,
                ProfileReadOnly = guest,
                ProfileTooltip = profTip,
                HighlightSummary = offerSessionSummary,
                CurrentRelayAddress = relayAddr,
                SummaryBtnText = L.Code == "pl" ? "Podsumowanie" : "Summary",
                RecentHostsBtnText = (L.Code == "pl" ? "Ostatnie hosty" : "Recent Hosts") + "  ▾",
            };
            wpfHost.Apply(snap);
        }

        static SwiftTileState TileState(StatTile t) => t == null ? new SwiftTileState() : new SwiftTileState
        {
            Title = t.TitleText,
            Value = t.ValueText,
            Detail = t.DetailText,
            DotColor = t.DotColor,
            ValueColor = t.ValueColor,
        };
    }
}
