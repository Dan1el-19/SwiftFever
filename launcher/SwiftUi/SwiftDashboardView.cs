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
        enum LogFilterMode { All, SyncResync, WarnError, Chat }

        sealed class RawLogItem
        {
            public string Time;
            public string Text;
            public System.Drawing.Color Color;
            public bool IsSync;
            public bool IsWarnOrError;
            public bool IsChat;
            public string CollapseKey;
        }

        public UserControl Root { get; }

        readonly SwiftUiCallbacks cb;
        readonly List<RawLogItem> allLogs = new List<RawLogItem>();
        readonly ObservableCollection<SwiftLogEntry> logs = new ObservableCollection<SwiftLogEntry>();
        readonly Dictionary<uint, SolidColorBrush> brushCache = new Dictionary<uint, SolidColorBrush>();

        LogFilterMode filterMode = LogFilterMode.All;
        bool collapseEnabled;
        string searchQuery = "";
        string currentRelayAddress = "";
        string lastCollapsedKey;
        string lastCollapsedBaseText;
        int lastCollapsedCount;

        // Named XAML elements
        readonly TextBlock brandTitleTxt, versionTxt, roleTxt, subtitleTxt;
        readonly Ellipse roleDot, guideDot, playersDot, speedDot, actionsDot, syncDot;
        readonly ProgressBar busyBar;
        readonly Button launchBtn, startBtn, againBtn, pauseBtn, x1Btn, x2Btn, x4Btn;
        readonly Button settingsBtn, langBtn, checkNowBtn, summaryBtn, folderBtn, copyBtn, clearBtn, reportBtn;
        readonly Button profVanillaBtn, profRelaxedBtn, profSwiftBtn, recentHostsBtn;
        readonly Button filterAllBtn, filterSyncBtn, filterWarnBtn, filterChatBtn, collapseBtn, clearSearchBtn;
        readonly Button authorLinkBtn, baseAuthorLinkBtn;
        readonly Border rolePill, speedPill, guidePill, syncCard, syncDotPill, statusPill, profileSwitcher;
        readonly Grid actionSubRow;
        readonly TextBlock guideTxt, playersTitle, playersVal, playersSub, speedTitle, speedVal, speedSub;
        readonly TextBlock actionsTitle, actionsVal, actionsSub, syncTitle, syncVal, syncSub;
        readonly TextBlock perfTxt, stabilityTxt, ramTxt;
        readonly TextBlock logTitleTxt, statusTxt, searchPlaceholder, gamePathTxt;
        readonly TextBox logSearchBox;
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

            perfTxt = Find<TextBlock>("PerfTxt");
            stabilityTxt = Find<TextBlock>("StabilityTxt");
            ramTxt = Find<TextBlock>("RamTxt");
            profileSwitcher = Find<Border>("ProfileSwitcher");
            profVanillaBtn = Find<Button>("ProfVanillaBtn");
            profRelaxedBtn = Find<Button>("ProfRelaxedBtn");
            profSwiftBtn = Find<Button>("ProfSwiftBtn");
            recentHostsBtn = Find<Button>("RecentHostsBtn");

            logTitleTxt = Find<TextBlock>("LogTitleTxt");
            statusPill = Find<Border>("StatusPill");
            statusTxt = Find<TextBlock>("StatusTxt");
            summaryBtn = Find<Button>("SummaryBtn");
            folderBtn = Find<Button>("FolderBtn");
            copyBtn = Find<Button>("CopyBtn");
            clearBtn = Find<Button>("ClearBtn");
            reportBtn = Find<Button>("ReportBtn");
            filterAllBtn = Find<Button>("FilterAllBtn");
            filterSyncBtn = Find<Button>("FilterSyncBtn");
            filterWarnBtn = Find<Button>("FilterWarnBtn");
            filterChatBtn = Find<Button>("FilterChatBtn");
            collapseBtn = Find<Button>("CollapseBtn");
            searchPlaceholder = Find<TextBlock>("SearchPlaceholder");
            logSearchBox = Find<TextBox>("LogSearchBox");
            clearSearchBtn = Find<Button>("ClearSearchBtn");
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

            profVanillaBtn.Click += (s, e) => cb.SelectProfile?.Invoke("vanilla");
            profRelaxedBtn.Click += (s, e) => cb.SelectProfile?.Invoke("relaxed");
            profSwiftBtn.Click += (s, e) => cb.SelectProfile?.Invoke("swift");
            recentHostsBtn.Click += (s, e) => OpenRecentHostsMenu();

            summaryBtn.Click += (s, e) => cb.OpenSummary?.Invoke();
            folderBtn.Click += (s, e) => cb.OpenLogsFolder?.Invoke();
            copyBtn.Click += (s, e) => CopyLogs();
            clearBtn.Click += (s, e) => { ClearLogs(); cb.ClearLogs?.Invoke(); };
            reportBtn.Click += (s, e) => cb.ReportProblem?.Invoke();

            filterAllBtn.Click += (s, e) => SetFilter(LogFilterMode.All);
            filterSyncBtn.Click += (s, e) => SetFilter(LogFilterMode.SyncResync);
            filterWarnBtn.Click += (s, e) => SetFilter(LogFilterMode.WarnError);
            filterChatBtn.Click += (s, e) => SetFilter(LogFilterMode.Chat);
            collapseBtn.Click += (s, e) =>
            {
                collapseEnabled = !collapseEnabled;
                SetTagActive(collapseBtn, collapseEnabled);
                RebuildLogs();
            };
            logSearchBox.TextChanged += (s, e) =>
            {
                string q = (logSearchBox.Text ?? "").Trim();
                bool empty = string.IsNullOrEmpty(logSearchBox.Text);
                searchPlaceholder.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
                clearSearchBtn.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
                if (!string.Equals(searchQuery, q, StringComparison.Ordinal))
                {
                    searchQuery = q;
                    RebuildLogs();
                }
            };
            clearSearchBtn.Click += (s, e) => { logSearchBox.Text = ""; logSearchBox.Focus(); };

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

        static void SetTagActive(Button btn, bool active)
        {
            var tag = active ? "active" : null;
            if (!Equals(btn.Tag, tag)) btn.Tag = tag;
        }

        static void SetSpeedActive(Button btn, bool active) => SetTagActive(btn, active);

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

            SetText(perfTxt, string.IsNullOrEmpty(s.PerfMetricsText) ? "— / —" : s.PerfMetricsText);
            SetText(stabilityTxt, string.IsNullOrEmpty(s.StabilityText) ? "—" : s.StabilityText);
            SetText(ramTxt, string.IsNullOrEmpty(s.GameRamText) ? "—" : s.GameRamText);

            string prof = (s.ActiveProfileKey ?? "relaxed").ToLowerInvariant();
            SetTagActive(profVanillaBtn, prof == "vanilla");
            SetTagActive(profRelaxedBtn, prof == "relaxed");
            SetTagActive(profSwiftBtn, prof == "swift");
            profVanillaBtn.IsEnabled = profRelaxedBtn.IsEnabled = profSwiftBtn.IsEnabled = !s.ProfileReadOnly;
            string profTip = string.IsNullOrEmpty(s.ProfileTooltip) ? null : s.ProfileTooltip;
            if (!Equals(profileSwitcher.ToolTip, profTip)) profileSwitcher.ToolTip = profTip;
            currentRelayAddress = s.CurrentRelayAddress ?? "";
            SetBtn(recentHostsBtn, true, true, string.IsNullOrEmpty(s.RecentHostsBtnText) ? "Recent Hosts ▾" : s.RecentHostsBtnText);

            SetText(logTitleTxt, (s.LogTitle ?? "").ToUpperInvariant());
            bool hasStatus = !string.IsNullOrWhiteSpace(s.StatusText);
            statusPill.Visibility = hasStatus ? Visibility.Visible : Visibility.Collapsed;
            if (hasStatus) SetText(statusTxt, s.StatusText);

            SetBtn(summaryBtn, true, true, string.IsNullOrEmpty(s.SummaryBtnText) ? "Summary" : s.SummaryBtnText);
            var sumTag = s.HighlightSummary ? "highlight" : null;
            if (!Equals(summaryBtn.Tag, sumTag)) summaryBtn.Tag = sumTag;

            SetBtn(folderBtn, true, true, s.FolderText);
            SetBtn(copyBtn, true, true, s.CopyText);
            SetBtn(clearBtn, true, true, s.ClearText);
            SetBtn(reportBtn, true, true, s.ReportText);
            SetText(gamePathTxt, s.GamePath);
        }

        public void AppendLog(string time, string text, System.Drawing.Color color, LogLevel level = LogLevel.Auto)
        {
            bool atBottom = IsAtBottom();
            var item = ClassifyLog(time, text, color, level);
            allLogs.Add(item);
            if (allLogs.Count > 3500)
            {
                allLogs.RemoveRange(0, 500);
                RebuildLogs();
                return;
            }

            if (MatchesFilterAndSearch(item))
            {
                AddDisplayedItem(item);
                if (atBottom && logs.Count > 0)
                    logList.ScrollIntoView(logs[logs.Count - 1]);
            }
        }

        public void ClearLogs()
        {
            allLogs.Clear();
            logs.Clear();
            lastCollapsedKey = null;
            lastCollapsedBaseText = null;
            lastCollapsedCount = 0;
        }

        void SetFilter(LogFilterMode mode)
        {
            if (filterMode == mode) return;
            filterMode = mode;
            SetTagActive(filterAllBtn, mode == LogFilterMode.All);
            SetTagActive(filterSyncBtn, mode == LogFilterMode.SyncResync);
            SetTagActive(filterWarnBtn, mode == LogFilterMode.WarnError);
            SetTagActive(filterChatBtn, mode == LogFilterMode.Chat);
            RebuildLogs();
        }

        void RebuildLogs()
        {
            bool atBottom = IsAtBottom();
            logs.Clear();
            lastCollapsedKey = null;
            lastCollapsedBaseText = null;
            lastCollapsedCount = 0;

            for (int i = 0; i < allLogs.Count; i++)
            {
                var item = allLogs[i];
                if (MatchesFilterAndSearch(item))
                    AddDisplayedItem(item);
            }
            if (atBottom && logs.Count > 0)
                logList.ScrollIntoView(logs[logs.Count - 1]);
        }

        void AddDisplayedItem(RawLogItem item)
        {
            if (collapseEnabled && logs.Count > 0 && item.CollapseKey != null && item.CollapseKey == lastCollapsedKey)
            {
                lastCollapsedCount++;
                logs[logs.Count - 1] = new SwiftLogEntry
                {
                    Time = item.Time,
                    Text = lastCollapsedBaseText + " (×" + lastCollapsedCount + ")",
                    Brush = ToBrush(item.Color),
                };
                return;
            }
            lastCollapsedKey = item.CollapseKey;
            lastCollapsedBaseText = item.Text;
            lastCollapsedCount = 1;
            logs.Add(new SwiftLogEntry
            {
                Time = item.Time,
                Text = item.Text,
                Brush = ToBrush(item.Color),
            });
        }

        bool MatchesFilterAndSearch(RawLogItem item)
        {
            switch (filterMode)
            {
                case LogFilterMode.SyncResync:
                    if (!item.IsSync) return false;
                    break;
                case LogFilterMode.WarnError:
                    if (!item.IsWarnOrError) return false;
                    break;
                case LogFilterMode.Chat:
                    if (!item.IsChat) return false;
                    break;
            }
            if (!string.IsNullOrEmpty(searchQuery))
            {
                bool inText = item.Text != null && item.Text.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                bool inTime = item.Time != null && item.Time.IndexOf(searchQuery, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!inText && !inTime) return false;
            }
            return true;
        }

        static RawLogItem ClassifyLog(string time, string text, System.Drawing.Color color, LogLevel level)
        {
            string t = text ?? "";
            bool isWarnErr = level == LogLevel.Warning || level == LogLevel.Error
                || t.StartsWith("!!!", StringComparison.Ordinal)
                || t.StartsWith("    ~", StringComparison.Ordinal)
                || t.IndexOf("OUT OF SYNC", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("DÉSYNCHRONISÉ", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("WARNING", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("action refused", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("action refusée", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("crashed", StringComparison.OrdinalIgnoreCase) >= 0;

            bool isSync = t.IndexOf("Sync", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Synchronisation", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Resync", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Resynchronisation", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("drift", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("dérive", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("OUT OF SYNC", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("IN SYNC", StringComparison.OrdinalIgnoreCase) >= 0
                || t.IndexOf("Perf (5 min)", StringComparison.OrdinalIgnoreCase) >= 0
                || t.StartsWith("    ~", StringComparison.Ordinal);

            bool isChat = t.StartsWith("[chat]", StringComparison.OrdinalIgnoreCase);

            return new RawLogItem
            {
                Time = time ?? "",
                Text = t,
                Color = color,
                IsSync = isSync,
                IsWarnOrError = isWarnErr,
                IsChat = isChat,
                CollapseKey = BuildCollapseKey(t),
            };
        }

        static string BuildCollapseKey(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "";
            int colon = text.IndexOf(':');
            string actor = colon > 0 && colon < 40 ? text.Substring(0, colon).Trim() : "";
            if (text.IndexOf("it belongs to company", StringComparison.OrdinalIgnoreCase) >= 0)
                return actor + "|belongs_to_company";
            if (text.IndexOf("action refused", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("action refusée", StringComparison.OrdinalIgnoreCase) >= 0)
                return actor + "|action_refused";
            return NormalizeSpaces(text.Trim());
        }

        static string NormalizeSpaces(string s)
        {
            var sb = new StringBuilder(s.Length);
            bool prevSpace = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c))
                {
                    if (!prevSpace) { sb.Append(' '); prevSpace = true; }
                }
                else
                {
                    sb.Append(c);
                    prevSpace = false;
                }
            }
            return sb.ToString();
        }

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

        static ContextMenu CreateDarkMenu(UIElement target, out SolidColorBrush bg, out SolidColorBrush fg, out SolidColorBrush sepBrush)
        {
            bg = new SolidColorBrush(Color.FromRgb(18, 24, 36)); bg.Freeze();
            var border = new SolidColorBrush(Color.FromRgb(38, 51, 77)); border.Freeze();
            fg = new SolidColorBrush(Color.FromRgb(236, 240, 247)); fg.Freeze();
            sepBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59)); sepBrush.Freeze();
            return new ContextMenu
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1),
                Foreground = fg,
                PlacementTarget = target,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 4,
            };
        }

        static MenuItem MakeDarkMenuItem(string header, SolidColorBrush bg, SolidColorBrush fg, bool isChecked = false) => new MenuItem
        {
            Header = header,
            IsChecked = isChecked,
            Foreground = fg,
            Background = bg,
            FontSize = 12.5,
            Padding = new Thickness(6, 4, 12, 4),
        };

        void OpenLanguageMenu()
        {
            var items = cb.GetLanguages?.Invoke();
            if (items == null || items.Count == 0) return;

            var menu = CreateDarkMenu(langBtn, out var bg, out var fg, out var sepBrush);
            foreach (var opt in items)
            {
                var code = opt.Code;
                var mi = MakeDarkMenuItem(opt.Label, bg, fg, opt.Checked);
                mi.Click += (s, e) => cb.ChooseLanguage?.Invoke(code);
                menu.Items.Add(mi);
                if (opt.SeparatorAfter)
                    menu.Items.Add(new Separator { Background = sepBrush, Margin = new Thickness(4, 2, 4, 2) });
            }
            menu.IsOpen = true;
        }

        void OpenRecentHostsMenu()
        {
            var hosts = cb.GetRecentHosts?.Invoke();
            var menu = CreateDarkMenu(recentHostsBtn, out var bg, out var fg, out var sepBrush);

            if (!string.IsNullOrWhiteSpace(currentRelayAddress))
            {
                var cur = MakeDarkMenuItem("Default relay: " + currentRelayAddress, bg, fg, true);
                cur.IsEnabled = false;
                menu.Items.Add(cur);
                menu.Items.Add(new Separator { Background = sepBrush, Margin = new Thickness(4, 2, 4, 2) });
            }

            if (hosts == null || hosts.Count == 0)
            {
                var empty = MakeDarkMenuItem("No recent hosts yet", bg, fg);
                empty.IsEnabled = false;
                menu.Items.Add(empty);
                menu.IsOpen = true;
                return;
            }

            int count = Math.Min(hosts.Count, 5);
            for (int i = 0; i < count; i++)
            {
                var h = hosts[i];
                string addr = h.Address ?? "";
                string label = (h.Pinned ? "★ " : "") + addr
                    + (!string.IsNullOrWhiteSpace(h.Label) ? "  (" + h.Label + ")" : "");
                bool isRelay = !string.IsNullOrWhiteSpace(currentRelayAddress)
                    && string.Equals(addr, currentRelayAddress, StringComparison.OrdinalIgnoreCase);

                var hostItem = MakeDarkMenuItem(label, bg, fg, isRelay);

                var copyMi = MakeDarkMenuItem("Copy address", bg, fg);
                copyMi.Click += (s, e) => cb.CopyHostAddress?.Invoke(addr);
                hostItem.Items.Add(copyMi);

                if (cb.ConnectRecentHost != null)
                {
                    var useMi = MakeDarkMenuItem("Use in host field & copy", bg, fg);
                    useMi.Click += (s, e) => cb.ConnectRecentHost?.Invoke(addr);
                    hostItem.Items.Add(useMi);
                }

                var relayMi = MakeDarkMenuItem("Set as default relay", bg, fg, isRelay);
                relayMi.Click += (s, e) => cb.SetDefaultRelay?.Invoke(addr);
                hostItem.Items.Add(relayMi);

                hostItem.Items.Add(new Separator { Background = sepBrush, Margin = new Thickness(4, 2, 4, 2) });

                var pinMi = MakeDarkMenuItem(h.Pinned ? "Unpin" : "Pin", bg, fg, h.Pinned);
                pinMi.Click += (s, e) => cb.TogglePinHost?.Invoke(addr);
                hostItem.Items.Add(pinMi);

                var removeMi = MakeDarkMenuItem("Remove", bg, fg);
                removeMi.Click += (s, e) => cb.RemoveRecentHost?.Invoke(addr);
                hostItem.Items.Add(removeMi);

                menu.Items.Add(hostItem);
            }
            menu.IsOpen = true;
        }
    }
}
