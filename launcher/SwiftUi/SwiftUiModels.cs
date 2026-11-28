using System;
using System.Collections.Generic;
using WpfMedia = System.Windows.Media;

namespace MPFever.SwiftUi
{
    sealed class SwiftLogEntry
    {
        public string Time { get; set; }
        public string Text { get; set; }
        public WpfMedia.Brush Brush { get; set; }
    }

    sealed class SwiftLangOption
    {
        public string Code;
        public string Label;
        public bool Checked;
        public bool SeparatorAfter;
    }

    sealed class SwiftTileState
    {
        public string Title = "";
        public string Value = "—";
        public string Detail = "";
        public System.Drawing.Color DotColor;
        public System.Drawing.Color ValueColor;
    }

    sealed class SwiftUiSnapshot
    {
        public string BrandName = ForkBrand.AppName;
        public string Subtitle = ForkBrand.Subtitle;
        public string Version = "";
        public string RoleText = "";
        public System.Drawing.Color RoleColor;

        public bool ShowBusy;
        public bool ShowLaunch;
        public bool LaunchEnabled;
        public string LaunchText = "";

        public bool ShowStart;
        public bool StartEnabled;
        public string StartText = "";

        public bool ShowAgain;
        public string AgainText = "";

        public bool ShowSpeed;
        public bool SpeedEnabled;
        public string PauseText = "";
        public bool PauseActive;
        public bool X1Active;
        public bool X2Active;
        public bool X4Active;

        public string SettingsText = "";
        public string LanguageText = "";

        public bool ShowGuide;
        public string GuideText = "";
        public System.Drawing.Color GuideDotColor;

        public SwiftTileState Players = new SwiftTileState();
        public SwiftTileState Speed = new SwiftTileState();
        public SwiftTileState Actions = new SwiftTileState();
        public SwiftTileState Sync = new SwiftTileState();

        public bool ShowCheckNow;
        public bool CheckNowEnabled;
        public string CheckNowText = "";

        public string LogTitle = "";
        public string StatusText = "";
        public string FolderText = "";
        public string CopyText = "";
        public string ClearText = "";
        public string ReportText = "";
        public string GamePath = "";

        public string PerfMetricsText = "— / —";
        public string StabilityText = "—";
        public string GameRamText = "—";
        public string ActiveProfileKey = "relaxed";
        public bool ProfileReadOnly;
        public string ProfileTooltip = "";
        public bool HighlightSummary;
        public string CurrentRelayAddress = "";
        public string SummaryBtnText = "";
        public string RecentHostsBtnText = "";
    }

    sealed class SwiftUiCallbacks
    {
        public Action Launch;
        public Action StartSession;
        public Action StartAgain;
        public Action Pause;
        public Action<int> SetSpeed;
        public Action OpenSettings;
        public Action CheckNow;
        public Action OpenLogsFolder;
        public Action ClearLogs;
        public Action ReportProblem;
        public Action<string> OpenUrl;
        public Func<List<SwiftLangOption>> GetLanguages;
        public Action<string> ChooseLanguage;
        public Action<string> SelectProfile;
        public Action OpenSummary;
        public Func<List<SwiftRecentHost>> GetRecentHosts;
        public Action<string> CopyHostAddress;
        public Action<string> SetDefaultRelay;
        public Action<string> TogglePinHost;
        public Action<string> RemoveRecentHost;
        public Action<string> ConnectRecentHost;
    }
}
