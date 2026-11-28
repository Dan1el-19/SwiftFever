using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MPFever.SwiftUi
{
    /// <summary>Midnight Cobalt Bento WPF session summary window loaded from embedded SwiftSummaryWindow.xaml.</summary>
    sealed class SwiftSummaryWindow
    {
        sealed class SuspectRow
        {
            public string Title { get; set; }
            public string Detail { get; set; }
            public Brush SeverityBrush { get; set; }
        }

        sealed class ResyncRow
        {
            public string IndexText { get; set; }
            public string TimeText { get; set; }
            public string CategoryText { get; set; }
            public string ReasonText { get; set; }
            public string DurationText { get; set; }
        }

        static readonly Brush SuccessBrush = FreezeBrush(52, 211, 153);
        static readonly Brush WarningBrush = FreezeBrush(251, 191, 36);
        static readonly Brush DangerBrush = FreezeBrush(248, 113, 113);
        static readonly Brush InfoBrush = FreezeBrush(96, 165, 250);
        static readonly Brush FaintBrush = FreezeBrush(90, 102, 125);
        static readonly Brush MutedBrush = FreezeBrush(142, 155, 178);
        static readonly Brush TextBrush = FreezeBrush(236, 240, 247);

        static readonly Brush SuccessPillBg = FreezeBrush(40, 52, 211, 153);
        static readonly Brush DangerPillBg = FreezeBrush(44, 248, 113, 113);
        static readonly Brush NeutralPillBg = FreezeBrush(255, 22, 32, 51);

        readonly Window window;
        readonly SwiftSessionSummary summary;
        readonly DispatcherTimer copiedTimer;
        readonly TextBlock copiedTxt;

        SwiftSummaryWindow(SwiftSessionSummary sessionSummary)
        {
            summary = sessionSummary ?? new SwiftSessionSummary();

            using (var stream = typeof(SwiftSummaryWindow).Assembly.GetManifestResourceStream("SwiftSummaryWindow.xaml"))
            {
                if (stream == null)
                    throw new InvalidOperationException("Embedded SwiftSummaryWindow.xaml not found");
                window = (Window)XamlReader.Load(stream);
            }

            window.SourceInitialized += (s, e) =>
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd != IntPtr.Zero)
                    Theme.DarkTitleBar(hwnd);
            };

            T Find<T>(string name) where T : class => (T)window.FindName(name);

            var headerSubTxt = Find<TextBlock>("HeaderSubTxt");
            var durationPillTxt = Find<TextBlock>("DurationPillTxt");
            var profilePillTxt = Find<TextBlock>("ProfilePillTxt");
            var exitPill = Find<Border>("ExitPill");
            var exitDot = Find<Ellipse>("ExitDot");
            var exitPillTxt = Find<TextBlock>("ExitPillTxt");

            var resyncDot = Find<Ellipse>("ResyncDot");
            var resyncVal = Find<TextBlock>("ResyncVal");
            var resyncSub = Find<TextBlock>("ResyncSub");

            var driftDot = Find<Ellipse>("DriftDot");
            var driftVal = Find<TextBlock>("DriftVal");

            var suspectDot = Find<Ellipse>("SuspectDot");
            var suspectVal = Find<TextBlock>("SuspectVal");
            var suspectSub = Find<TextBlock>("SuspectSub");

            var suspectBadgeTxt = Find<TextBlock>("SuspectBadgeTxt");
            var noSuspectsTxt = Find<TextBlock>("NoSuspectsTxt");
            var suspectsList = Find<ItemsControl>("SuspectsList");

            var resyncBadgeTxt = Find<TextBlock>("ResyncBadgeTxt");
            var noResyncsTxt = Find<TextBlock>("NoResyncsTxt");
            var resyncsList = Find<ItemsControl>("ResyncsList");

            copiedTxt = Find<TextBlock>("CopiedTxt");
            var copyBtn = Find<Button>("CopyBtn");
            var closeBtn = Find<Button>("CloseBtn");

            copiedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            copiedTimer.Tick += (s, e) =>
            {
                copiedTimer.Stop();
                copiedTxt.Visibility = Visibility.Collapsed;
            };

            copyBtn.Click += (s, e) => CopyMarkdown();
            closeBtn.Click += (s, e) => window.Close();

            Populate(
                headerSubTxt, durationPillTxt, profilePillTxt,
                exitPill, exitDot, exitPillTxt,
                resyncDot, resyncVal, resyncSub,
                driftDot, driftVal,
                suspectDot, suspectVal, suspectSub,
                suspectBadgeTxt, noSuspectsTxt, suspectsList,
                resyncBadgeTxt, noResyncsTxt, resyncsList);
        }

        public static void ShowFor(SwiftSessionSummary summary, System.Windows.Forms.IWin32Window owner = null)
        {
            var ui = new SwiftSummaryWindow(summary);
            if (owner != null && owner.Handle != IntPtr.Zero)
                new WindowInteropHelper(ui.window).Owner = owner.Handle;
            ui.window.ShowDialog();
        }

        void Populate(
            TextBlock headerSubTxt,
            TextBlock durationPillTxt,
            TextBlock profilePillTxt,
            Border exitPill,
            Ellipse exitDot,
            TextBlock exitPillTxt,
            Ellipse resyncDot,
            TextBlock resyncVal,
            TextBlock resyncSub,
            Ellipse driftDot,
            TextBlock driftVal,
            Ellipse suspectDot,
            TextBlock suspectVal,
            TextBlock suspectSub,
            TextBlock suspectBadgeTxt,
            TextBlock noSuspectsTxt,
            ItemsControl suspectsList,
            TextBlock resyncBadgeTxt,
            TextBlock noResyncsTxt,
            ItemsControl resyncsList)
        {
            // Subtitle
            var subParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(summary.LogPath))
                subParts.Add(System.IO.Path.GetFileName(summary.LogPath));
            if (!string.IsNullOrEmpty(summary.StartedAt) && !string.IsNullOrEmpty(summary.EndedAt))
                subParts.Add(summary.StartedAt + " - " + summary.EndedAt);
            else if (!string.IsNullOrEmpty(summary.StartedAt))
                subParts.Add(summary.StartedAt);
            if (summary.TotalLines > 0)
                subParts.Add(summary.TotalLines.ToString(CultureInfo.InvariantCulture) + " lines");
            headerSubTxt.Text = subParts.Count > 0 ? string.Join("  ·  ", subParts) : "No log lines analyzed";

            // Header pills
            durationPillTxt.Text = FormatDuration(summary.Duration);
            profilePillTxt.Text = string.IsNullOrWhiteSpace(summary.Profile) ? "Default" : summary.Profile;

            if (summary.Crashed)
            {
                exitPill.Background = DangerPillBg;
                exitDot.Fill = DangerBrush;
                exitPillTxt.Foreground = DangerBrush;
                exitPillTxt.Text = "Crash / Abnormal";
            }
            else if (!string.IsNullOrEmpty(summary.ExitInfo))
            {
                exitPill.Background = SuccessPillBg;
                exitDot.Fill = SuccessBrush;
                exitPillTxt.Foreground = SuccessBrush;
                exitPillTxt.Text = "Clean exit";
            }
            else
            {
                exitPill.Background = NeutralPillBg;
                exitDot.Fill = MutedBrush;
                exitPillTxt.Foreground = MutedBrush;
                exitPillTxt.Text = "No exit line";
            }
            if (!string.IsNullOrEmpty(summary.ExitInfo))
                exitPill.ToolTip = summary.ExitInfo;

            // Metric 1: Resyncs
            int resyncCount = summary.Resyncs.Count;
            resyncVal.Text = resyncCount.ToString(CultureInfo.InvariantCulture);
            if (resyncCount == 0)
            {
                resyncDot.Fill = SuccessBrush;
                resyncVal.Foreground = TextBrush;
                resyncSub.Text = "No resyncs needed";
            }
            else
            {
                resyncDot.Fill = resyncCount >= 3 ? DangerBrush : WarningBrush;
                resyncVal.Foreground = resyncCount >= 3 ? DangerBrush : WarningBrush;
                var timed = summary.Resyncs.Where(r => r.DurationSeconds >= 0).ToList();
                if (timed.Count > 0)
                {
                    double avg = timed.Average(r => r.DurationSeconds);
                    resyncSub.Text = string.Format(CultureInfo.InvariantCulture, "Avg {0:0.#} s ({1} timed)", avg, timed.Count);
                }
                else
                {
                    resyncSub.Text = resyncCount == 1 ? "1 event recorded" : resyncCount.ToString(CultureInfo.InvariantCulture) + " events recorded";
                }
            }

            // Metric 2: Option B Drifts
            driftVal.Text = summary.IgnoredDrifts.ToString(CultureInfo.InvariantCulture);
            driftDot.Fill = summary.IgnoredDrifts > 0 ? InfoBrush : FaintBrush;

            // Metric 3: Suspects / Warnings
            int suspectCount = summary.Suspects.Count;
            suspectVal.Text = suspectCount.ToString(CultureInfo.InvariantCulture);
            if (suspectCount == 0)
            {
                suspectDot.Fill = SuccessBrush;
                suspectVal.Foreground = TextBrush;
                suspectSub.Text = "No issues flagged";
            }
            else
            {
                bool hasHigh = summary.Suspects.Any(s => string.Equals(s.Severity, "high", StringComparison.OrdinalIgnoreCase));
                var col = hasHigh ? DangerBrush : WarningBrush;
                suspectDot.Fill = col;
                suspectVal.Foreground = col;
                suspectSub.Text = hasHigh ? "High-priority findings" : "Review warnings below";
            }

            // Findings list
            suspectBadgeTxt.Text = suspectCount == 0
                ? "0"
                : suspectCount.ToString(CultureInfo.InvariantCulture) + (suspectCount == 1 ? " finding" : " findings");
            if (suspectCount == 0)
            {
                noSuspectsTxt.Visibility = Visibility.Visible;
                suspectsList.Visibility = Visibility.Collapsed;
            }
            else
            {
                noSuspectsTxt.Visibility = Visibility.Collapsed;
                suspectsList.Visibility = Visibility.Visible;
                suspectsList.ItemsSource = summary.Suspects.Select(s => new SuspectRow
                {
                    Title = s.Title ?? "",
                    Detail = s.Detail ?? "",
                    SeverityBrush = SeverityToBrush(s.Severity),
                }).ToList();
            }

            // Resync timeline list
            resyncBadgeTxt.Text = resyncCount == 0
                ? "0"
                : resyncCount.ToString(CultureInfo.InvariantCulture) + (resyncCount == 1 ? " event" : " events");
            if (resyncCount == 0)
            {
                noResyncsTxt.Visibility = Visibility.Visible;
                resyncsList.Visibility = Visibility.Collapsed;
            }
            else
            {
                noResyncsTxt.Visibility = Visibility.Collapsed;
                resyncsList.Visibility = Visibility.Visible;
                resyncsList.ItemsSource = summary.Resyncs.Select(r => new ResyncRow
                {
                    IndexText = "#" + r.Index.ToString(CultureInfo.InvariantCulture),
                    TimeText = string.IsNullOrEmpty(r.Time) ? "—" : r.Time,
                    CategoryText = string.IsNullOrEmpty(r.Category) ? "other" : r.Category,
                    ReasonText = string.IsNullOrEmpty(r.Reason) ? "No detail recorded" : r.Reason,
                    DurationText = r.DurationSeconds >= 0
                        ? r.DurationSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s"
                        : "—",
                }).ToList();
            }
        }

        void CopyMarkdown()
        {
            try
            {
                Clipboard.SetText(summary.ToMarkdown());
                copiedTxt.Foreground = SuccessBrush;
                copiedTxt.Text = "✓ Report copied to clipboard";
                copiedTxt.Visibility = Visibility.Visible;
                copiedTimer.Stop();
                copiedTimer.Start();
            }
            catch (Exception ex)
            {
                copiedTxt.Foreground = DangerBrush;
                copiedTxt.Text = "Clipboard error: " + ex.Message;
                copiedTxt.Visibility = Visibility.Visible;
                copiedTimer.Stop();
                copiedTimer.Start();
            }
        }

        static Brush SeverityToBrush(string severity)
        {
            if (string.Equals(severity, "high", StringComparison.OrdinalIgnoreCase)
                || string.Equals(severity, "error", StringComparison.OrdinalIgnoreCase))
                return DangerBrush;
            if (string.Equals(severity, "warn", StringComparison.OrdinalIgnoreCase)
                || string.Equals(severity, "warning", StringComparison.OrdinalIgnoreCase))
                return WarningBrush;
            return InfoBrush;
        }

        static string FormatDuration(TimeSpan d)
        {
            if (d <= TimeSpan.Zero) return "00:00:00";
            int totalHours = (int)d.TotalHours;
            return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", totalHours, d.Minutes, d.Seconds);
        }

        static SolidColorBrush FreezeBrush(byte r, byte g, byte b) => FreezeBrush(255, r, g, b);

        static SolidColorBrush FreezeBrush(byte a, byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
            brush.Freeze();
            return brush;
        }
    }
}
