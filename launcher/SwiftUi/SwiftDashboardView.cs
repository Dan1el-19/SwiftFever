using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MPFever.SwiftUi
{
    /// <summary>Midnight Cobalt Bento WPF view loaded from embedded SwiftDashboard.xaml.</summary>
    sealed class SwiftDashboardView
    {
        public UserControl Root { get; }

        readonly SwiftUiCallbacks cb;
        readonly ObservableCollection<SwiftLogEntry> logs = new ObservableCollection<SwiftLogEntry>();
        readonly Dictionary<uint, SolidColorBrush> brushCache = new Dictionary<uint, SolidColorBrush>();

        // Named XAML elements
        readonly TextBlock brandTitleTxt, versionTxt, roleTxt, subtitleTxt;
        readonly Ellipse roleDot, guideDot, playersDot, speedDot, actionsDot, syncDot;
        readonly ProgressBar busyBar;
        readonly Button launchBtn, startBtn, againBtn, pauseBtn, x1Btn, x2Btn, x4Btn;
        readonly Button settingsBtn, langBtn, checkNowBtn, folderBtn, copyBtn, clearBtn, reportBtn;
        readonly Button authorLinkBtn, baseAuthorLinkBtn;
        readonly Border rolePill, speedPill, guidePill, syncCard, syncDotPill, statusPill;
        readonly Grid actionSubRow;
        readonly TextBlock guideTxt, playersTitle, playersVal, playersSub, speedTitle, speedVal, speedSub;
        readonly TextBlock actionsTitle, actionsVal, actionsSub, syncTitle, syncVal, syncSub;
        readonly TextBlock logTitleTxt, statusTxt, gamePathTxt;
        readonly ListBox logList;

        public SwiftDashboardView(SwiftUiCallbacks callbacks)
        {
            cb = callbacks;
            using (var stream = typeof(SwiftDashboardView).Assembly.GetManifestResourceStream("SwiftDashboard.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("Embedded SwiftDashboard.xaml not found");
                Root = (UserControl)XamlReader.Load(stream);
            }

            T Find<T>(string name) where T : class => (T)Root.FindName(name);

            brandTitleTxt = Find<TextBlock>("BrandTitleTxt");
            versionTxt = Find<TextBlock>("VersionTxt");
            rolePill = Find<Border>("RolePill");
            roleTxt = Find<TextBlock>("RoleTxt");
            roleDot = Find<Ellipse>("RoleDot");
            subtitleTxt = Find<TextBlock>("SubtitleTxt");

            busyBar = Find<ProgressBar>("BusyBar");
            launchBtn = Find<Button>("LaunchBtn");
            startBtn = Find<Button>("StartBtn");
            againBtn = Find<Button>("AgainBtn");
            speedPill = Find<Border>("SpeedPill");
            pauseBtn = Find<Button>("PauseBtn");
            x1Btn = Find<Button>("X1Btn");
            x2Btn = Find<Button>("X2Btn");
            x4Btn = Find<Button>("X4Btn");
            settingsBtn = Find<Button>("SettingsBtn");
            langBtn = Find<Button>("LangBtn");

            actionSubRow = Find<Grid>("ActionSubRow");
            guidePill = Find<Border>("GuidePill");
            guideDot = Find<Ellipse>("GuideDot");
            guideTxt = Find<TextBlock>("GuideTxt");

            playersDot = Find<Ellipse>("PlayersDot");
            playersTitle = Find<TextBlock>("PlayersTitle");
            playersVal = Find<TextBlock>("PlayersVal");
            playersSub = Find<TextBlock>("PlayersSub");

            speedDot = Find<Ellipse>("SpeedDot");
            speedTitle = Find<TextBlock>("SpeedTitle");
            speedVal = Find<TextBlock>("SpeedVal");
            speedSub = Find<TextBlock>("SpeedSub");

            actionsDot = Find<Ellipse>("ActionsDot");
            actionsTitle = Find<TextBlock>("ActionsTitle");
            actionsVal = Find<TextBlock>("ActionsVal");
            actionsSub = Find<TextBlock>("ActionsSub");

            syncCard = Find<Border>("SyncCard");
            syncDotPill = Find<Border>("SyncDotPill");
            syncDot = Find<Ellipse>("SyncDot");
            syncTitle = Find<TextBlock>("SyncTitle");
            syncVal = Find<TextBlock>("SyncVal");
            syncSub = Find<TextBlock>("SyncSub");
            checkNowBtn = Find<Button>("CheckNowBtn");

            logTitleTxt = Find<TextBlock>("LogTitleTxt");
            statusPill = Find<Border>("StatusPill");
            statusTxt = Find<TextBlock>("StatusTxt");
            folderBtn = Find<Button>("FolderBtn");
            copyBtn = Find<Button>("CopyBtn");
            clearBtn = Find<Button>("ClearBtn");
            reportBtn = Find<Button>("ReportBtn");
            logList = Find<ListBox>("LogList");

            gamePathTxt = Find<TextBlock>("GamePathTxt");
            authorLinkBtn = Find<Button>("AuthorLinkBtn");
            baseAuthorLinkBtn = Find<Button>("BaseAuthorLinkBtn");

            logList.ItemsSource = logs;
            authorLinkBtn.Content = ForkBrand.AuthorName;
            baseAuthorLinkBtn.Content = ForkBrand.BaseAuthorName;

            // Wire actions
            launchBtn.Click += (s, e) => cb.Launch?.Invoke();
            startBtn.Click += (s, e) => cb.StartSession?.Invoke();
            againBtn.Click += (s, e) => cb.StartAgain?.Invoke();
            pauseBtn.Click += (s, e) => cb.Pause?.Invoke();
            x1Btn.Click += (s, e) => cb.SetSpeed?.Invoke(1);
            x2Btn.Click += (s, e) => cb.SetSpeed?.Invoke(2);
            x4Btn.Click += (s, e) => cb.SetSpeed?.Invoke(4);
            settingsBtn.Click += (s, e) => cb.OpenSettings?.Invoke();
            langBtn.Click += (s, e) => OpenLanguageMenu();
            checkNowBtn.Click += (s, e) => cb.CheckNow?.Invoke();
            folderBtn.Click += (s, e) => cb.OpenLogsFolder?.Invoke();
            copyBtn.Click += (s, e) => CopyLogs();
            clearBtn.Click += (s, e) => { logs.Clear(); cb.ClearLogs?.Invoke(); };
            reportBtn.Click += (s, e) => cb.ReportProblem?.Invoke();
            authorLinkBtn.Click += (s, e) => cb.OpenUrl?.Invoke(ForkBrand.AuthorUrl);
            baseAuthorLinkBtn.Click += (s, e) => cb.OpenUrl?.Invoke(ForkBrand.BaseAuthorUrl);
        }

        SolidColorBrush ToBrush(System.Drawing.Color c)
        {
            uint key = ((uint)c.A << 24) | ((uint)c.R << 16) | ((uint)c.G << 8) | c.B;
            if (!brushCache.TryGetValue(key, out var b))
            {
                b = new SolidColorBrush(Color.FromArgb(c.A, c.R, c.G, c.B));
                b.Freeze();
                brushCache[key] = b;
            }
            return b;
        }

        static void SetText(TextBlock tb, string text)
        {
            if (tb.Text != text) tb.Text = text ?? "";
        }

        static void SetBtn(Button btn, bool visible, bool enabled, string text)
        {
            var v = visible ? Visibility.Visible : Visibility.Collapsed;
            if (btn.Visibility != v) btn.Visibility = v;
            if (btn.IsEnabled != enabled) btn.IsEnabled = enabled;
            if (text != null && !Equals(btn.Content, text)) btn.Content = text;
        }

        static void SetSpeedActive(Button btn, bool active)
        {
            var tag = active ? "active" : null;
            if (!Equals(btn.Tag, tag)) btn.Tag = tag;
        }

        void ApplyTile(Ellipse dot, TextBlock title, TextBlock val, TextBlock sub, SwiftTileState st)
        {
            dot.Fill = ToBrush(st.DotColor);
            SetText(title, st.Title);
            SetText(val, st.Value);
            val.Foreground = ToBrush(st.ValueColor);
            SetText(sub, st.Detail);
        }

        public void Apply(SwiftUiSnapshot s)
        {
            SetText(brandTitleTxt, s.BrandName);
            SetText(subtitleTxt, s.Subtitle);
            string ver = string.IsNullOrEmpty(s.Version) ? "" : (s.Version.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? s.Version : "v" + s.Version);
            SetText(versionTxt, ver);

            bool hasRole = !string.IsNullOrWhiteSpace(s.RoleText);
            rolePill.Visibility = hasRole ? Visibility.Visible : Visibility.Collapsed;
            if (hasRole)
            {
                SetText(roleTxt, s.RoleText);
                var roleBrush = ToBrush(s.RoleColor);
                roleDot.Fill = roleBrush;
                roleTxt.Foreground = roleBrush;
                rolePill.Background = ToBrush(System.Drawing.Color.FromArgb(42, s.RoleColor.R, s.RoleColor.G, s.RoleColor.B));
            }

            busyBar.Visibility = s.ShowBusy ? Visibility.Visible : Visibility.Collapsed;
            SetBtn(launchBtn, s.ShowLaunch, s.LaunchEnabled, s.LaunchText);
            SetBtn(startBtn, s.ShowStart, s.StartEnabled, s.StartText);
            SetBtn(againBtn, s.ShowAgain, true, s.AgainText);

            speedPill.Visibility = s.ShowSpeed ? Visibility.Visible : Visibility.Collapsed;
            pauseBtn.IsEnabled = x1Btn.IsEnabled = x2Btn.IsEnabled = x4Btn.IsEnabled = s.SpeedEnabled;
            if (!Equals(pauseBtn.Content, s.PauseText)) pauseBtn.Content = s.PauseText;
            SetSpeedActive(pauseBtn, s.PauseActive);
            SetSpeedActive(x1Btn, s.X1Active);
            SetSpeedActive(x2Btn, s.X2Active);
            SetSpeedActive(x4Btn, s.X4Active);

            SetBtn(settingsBtn, true, true, s.SettingsText);
            SetBtn(langBtn, true, true, s.LanguageText);

            actionSubRow.Visibility = s.ShowGuide ? Visibility.Visible : Visibility.Collapsed;
            guidePill.Visibility = s.ShowGuide ? Visibility.Visible : Visibility.Collapsed;
            if (s.ShowGuide)
            {
                guideDot.Fill = ToBrush(s.GuideDotColor);
                SetText(guideTxt, s.GuideText);
            }

            ApplyTile(playersDot, playersTitle, playersVal, playersSub, s.Players);
            ApplyTile(speedDot, speedTitle, speedVal, speedSub, s.Speed);
            ApplyTile(actionsDot, actionsTitle, actionsVal, actionsSub, s.Actions);
            ApplyTile(syncDot, syncTitle, syncVal, syncSub, s.Sync);

            var sd = s.Sync.DotColor;
            bool syncActive = sd != System.Drawing.Color.Empty && sd.ToArgb() != Theme.Faint.ToArgb();
            syncDotPill.Background = syncActive
                ? ToBrush(System.Drawing.Color.FromArgb(46, sd.R, sd.G, sd.B))
                : ToBrush(System.Drawing.Color.FromArgb(255, 32, 42, 61));
            syncCard.BorderBrush = syncActive
                ? ToBrush(System.Drawing.Color.FromArgb(80, sd.R, sd.G, sd.B))
                : Brushes.Transparent;
            SetBtn(checkNowBtn, s.ShowCheckNow, s.CheckNowEnabled, s.CheckNowText);

            SetText(logTitleTxt, (s.LogTitle ?? "").ToUpperInvariant());
            bool hasStatus = !string.IsNullOrWhiteSpace(s.StatusText);
            statusPill.Visibility = hasStatus ? Visibility.Visible : Visibility.Collapsed;
            if (hasStatus) SetText(statusTxt, s.StatusText);

            SetBtn(folderBtn, true, true, s.FolderText);
            SetBtn(copyBtn, true, true, s.CopyText);
            SetBtn(clearBtn, true, true, s.ClearText);
            SetBtn(reportBtn, true, true, s.ReportText);
            SetText(gamePathTxt, s.GamePath);
        }

        public void AppendLog(string time, string text, System.Drawing.Color color)
        {
            bool atBottom = IsAtBottom();
            logs.Add(new SwiftLogEntry { Time = time, Text = text, Brush = ToBrush(color) });
            if (logs.Count > 3500)
            {
                for (int i = 0; i < 500; i++) logs.RemoveAt(0);
            }
            if (atBottom && logs.Count > 0)
            {
                logList.ScrollIntoView(logs[logs.Count - 1]);
            }
        }

        public void ClearLogs() => logs.Clear();

        bool IsAtBottom()
        {
            var sv = FindVisualChild<ScrollViewer>(logList);
            if (sv == null) return true;
            return sv.VerticalOffset >= sv.ScrollableHeight - 2.0;
        }

        static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;
            int n = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T match) return match;
                var nested = FindVisualChild<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        void CopyLogs()
        {
            try
            {
                var picked = logList.SelectedItems.Count > 0
                    ? logList.SelectedItems.Cast<SwiftLogEntry>()
                    : logs;
                var sb = new StringBuilder();
                foreach (var entry in picked)
                {
                    if (!string.IsNullOrEmpty(entry.Time)) sb.Append(entry.Time).Append("  ");
                    sb.AppendLine(entry.Text);
                }
                if (sb.Length > 0) Clipboard.SetText(sb.ToString());
            }
            catch { }
        }

        void OpenLanguageMenu()
        {
            var items = cb.GetLanguages?.Invoke();
            if (items == null || items.Count == 0) return;

            var bg = new SolidColorBrush(Color.FromRgb(18, 24, 36)); bg.Freeze();
            var border = new SolidColorBrush(Color.FromRgb(38, 51, 77)); border.Freeze();
            var fg = new SolidColorBrush(Color.FromRgb(236, 240, 247)); fg.Freeze();
            var sepBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59)); sepBrush.Freeze();

            var menu = new ContextMenu
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Foreground = fg,
                PlacementTarget = langBtn,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 4,
            };

            foreach (var opt in items)
            {
                var code = opt.Code;
                var mi = new MenuItem
                {
                    Header = opt.Label,
                    IsChecked = opt.Checked,
                    Foreground = fg,
                    Background = bg,
                    FontSize = 12.5,
                    Padding = new Thickness(6, 4, 12, 4),
                };
                mi.Click += (s, e) => cb.ChooseLanguage?.Invoke(code);
                menu.Items.Add(mi);
                if (opt.SeparatorAfter)
                {
                    menu.Items.Add(new Separator { Background = sepBrush, Margin = new Thickness(4, 2, 4, 2) });
                }
            }
            menu.IsOpen = true;
        }
    }
}
