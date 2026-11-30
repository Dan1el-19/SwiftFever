using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using MPFever.SwiftUi;

namespace MPFever
{
    sealed partial class MainForm
    {
        volatile bool swiftQuickRejoin;

        static bool SwiftUiOn => Environment.GetEnvironmentVariable("MPFEVER_SWIFTUI") != "0";

        void SwiftScrubMenuReqPassword(string[] req)
        {
            if (menuGame == null || req == null || req.Length <= 4 || string.IsNullOrEmpty(req[4]) || req[1] != "join")
                return;
            try
            {
                File.WriteAllText(
                    Path.Combine(menuGame.Dir, "menu_req.txt"),
                    req[0] + "\t" + req[1] + "\t" + req[2] + "\t" + req[3] + "\t\n",
                    new UTF8Encoding(false));
            }
            catch { }
        }

        void SwiftMenuState(Dictionary<string, string> ms)
        {
            if (!SwiftUiOn)
                return;

            int port = JoinPort(ConnCardOn, (int)portBox.Value);
            string rejoinAddr = SwiftJoinSecrets.GetRejoinAddr();
            ms["sfRejoinAddr"] = rejoinAddr;
            ms["sfRejoinHasPw"] = (!string.IsNullOrEmpty(rejoinAddr) && SwiftJoinSecrets.HasPassword(rejoinAddr, port)) ? "1" : "0";
            ms["sfSavedPwHosts"] = SwiftJoinSecrets.SavedHostsSummary();
            ms["sfLastTab"] = SwiftJoinSecrets.GetLastTab();
        }

        bool SwiftMenuRequest(string cmd, string arg, string name, string option)
        {
            if (cmd == "sf_forgetpw")
            {
                int port = JoinPort(ConnCardOn, (int)portBox.Value);
                string target = !string.IsNullOrWhiteSpace(arg) ? arg.Trim() : SwiftJoinSecrets.GetRejoinAddr();
                if (!string.IsNullOrEmpty(target))
                    SwiftJoinSecrets.ForgetPassword(target, port);
                MenuStatus();
                return true;
            }

            if (cmd == "sf_rejoin")
            {
                string target = !string.IsNullOrWhiteSpace(arg) ? arg.Trim() : SwiftJoinSecrets.GetRejoinAddr();
                if (string.IsNullOrEmpty(target))
                {
                    MenuStatus();
                    return true;
                }

                if (hostGame != null || clients.Count > 0 || (menuGame != null && menuGame.InGame))
                    EndSession("=== SwiftFever 1-Click Rejoin: ending previous session ===");

                swiftQuickRejoin = true;
                OnMenuRequest("join", target, name, "");
                return true;
            }

            return false;
        }

        void SwiftOnHostStarted()
        {
            if (!autotest && !ServerMode)
                SwiftJoinSecrets.SetLastTab("host");
        }

        string SwiftResolveJoinPassword(string host, int port, string typedOption)
        {
            if (!string.IsNullOrEmpty(typedOption))
                return typedOption;
            if (autotest || ServerMode)
                return null;
            return SwiftJoinSecrets.LookupPassword(host, port);
        }

        void SwiftOnJoinAccepted(string addr, string allTargets, int port, string password)
        {
            if (autotest || ServerMode)
                return;

            if (!string.IsNullOrWhiteSpace(addr))
                SwiftJoinSecrets.SetRejoinAddr(addr.Trim());
            SwiftJoinSecrets.SetLastTab("join");
            if (!string.IsNullOrEmpty(password))
                SwiftJoinSecrets.SavePassword(!string.IsNullOrWhiteSpace(allTargets) ? allTargets : addr, password, port);
            if (menuMode)
                MenuStatus();
        }

        void SwiftOnJoinDenied(string host, int port, Dictionary<object, object> d)
        {
            if (d != null && d.TryGetValue("reason", out var rv) && string.Equals(rv as string, "password", StringComparison.OrdinalIgnoreCase))
            {
                if (SwiftJoinSecrets.ForgetPassword(host, port))
                    Log.Dim("SwiftFever: cleared rejected saved password for host.");
            }
        }

        bool SwiftConsumeQuickRejoin(bool review)
        {
            if (!swiftQuickRejoin)
                return false;
            swiftQuickRejoin = false;
            return review && JoinReviewClear();
        }

        void SwiftResetSession()
        {
            swiftQuickRejoin = false;
        }
    }
}
