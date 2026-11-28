using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using static MPFever.L;

namespace MPFever
{
    /// <summary>Shown over the launcher once the game is closed: thanks, and the ways to support, rate or report. Escape or
    /// « Close » keeps the launcher open (Cancel), « Quit MPFever » closes everything (Abort), « Report a problem » asks the
    /// launcher for a report (Retry). Starting the game again is the launcher window's own button (issue #94). The links open
    /// in the browser and leave the window as it is.</summary>
    sealed class ThanksDialog : Form
    {
        public const string KofiUrl = "https://ko-fi.com/knighthd";
        public const string NexusUrl = "https://www.nexusmods.com/transportfever3/mods/4?tab=posts";
        public const string GitHubUrl = ForkBrand.AuthorUrl;
        public const string DiscordUrl = "https://discord.gg/DfMxFUQZCR";

        public ThanksDialog()
        {
            var S = (Func<int, int>)Theme.S;
            Text = ForkBrand.AppName;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Ui(9.75f);
            var icon = Theme.AppIcon();
            if (icon != null) Icon = icon;
            HandleCreated += (s, e) => Theme.DarkTitleBar(Handle);
            ClientSize = new Size(S(460), S(156));

            var card = new Card { Dock = DockStyle.Fill, Padding = new Padding(S(22), S(20), S(22), S(18)) };
            var title = new Label { Text = T("Merci d'avoir joué avec MPFever !", "Thanks for playing with MPFever!"), AutoSize = false, Height = S(36), Font = Theme.Semibold(13f), ForeColor = Theme.Text };

            var close = Btn(ButtonKind.Secondary, T("Fermer", "Close"), () => DialogResult = DialogResult.Cancel);
            close.Margin = Padding.Empty;
            var quit = Btn(ButtonKind.Primary, T("Tout fermer", "Quit MPFever"), () => DialogResult = DialogResult.Abort);
            quit.Margin = new Padding(0, 0, S(8), 0);
            var bottom = Row(S(42), FlowDirection.RightToLeft, close, quit);
            bottom.Dock = DockStyle.Bottom;

            card.Controls.Add(bottom);
            Ui.StackTop(card, title);
            var outer = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(14)) };
            outer.Controls.Add(card);
            Controls.Add(outer);
            CancelButton = close;
        }

        static ModernButton Btn(ButtonKind kind, string label, Action click)
        {
            var b = new ModernButton(kind) { Text = label, Height = Theme.S(38) };
            b.Fit();
            b.Margin = new Padding(0, 0, Theme.S(8), 0);
            b.Click += (s, e) => click();
            return b;
        }

        static FlowLayoutPanel Row(int height, FlowDirection dir, params Control[] items)
        {
            var p = new FlowLayoutPanel { Height = height, FlowDirection = dir, WrapContents = false, Margin = Padding.Empty, Padding = new Padding(0, Theme.S(2), 0, Theme.S(2)) };
            p.Controls.AddRange(items);
            return p;
        }

        internal static void Open(string url)
        {
            try { Process.Start(url); }
            catch (Exception ex) { Log.W(ex.Message); }
        }
    }
}
