using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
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
            view.AppendLog(time, text, colorOf(text, level));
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
                SetAutoLaunch = on =>
                {
                    autoLaunchShown = false;
                    autoLaunchBox.Checked = on;
                    autoLaunchShown = true;
                    SaveSetting("autolaunch", on ? "1" : "0");
                },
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
            bool showGuide = gameMissing || gameClosed || installing || waitingLaunch;
            var guideColor = gameMissing ? Theme.Danger : installing ? Theme.Info : gameClosed ? Theme.Warning : Theme.Accent;
            string guideText = (hint?.Text ?? "").Replace("\n\n", "  ").Replace("\n", " ");

            var snap = new SwiftUiSnapshot
            {
                BrandName = ForkBrand.AppName,
                Subtitle = ForkBrand.Subtitle,
                Version = Version,
                RoleText = header.RoleText,
                RoleColor = header.RoleColor,

                ShowBusy = busyBar.Visible,
                ShowLaunch = launchBtn.Visible,
                LaunchEnabled = launchBtn.Enabled,
                LaunchText = launchBtn.Text,

                ShowStart = startBtn.Visible,
                StartEnabled = startBtn.Enabled,
                StartText = startBtn.Text,

                ShowAgain = againBtn.Visible,
                AgainText = againBtn.Text,

                ShowSpeed = pauseBtn.Visible,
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
                ShowAutoLaunch = !ServerMode && !autotest && MenuModeDefault && (waitingLaunch || installing) && !gameClosed,
                AutoLaunchChecked = autoLaunchBox.Checked,
                AutoLaunchText = autoLaunchBox.Text,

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
