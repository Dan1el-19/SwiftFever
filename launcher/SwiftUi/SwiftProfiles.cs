using System;

namespace MPFever
{
    public enum SwiftProfileKind { Vanilla, Relaxed, Swift }

    public sealed class SwiftProfileSpec
    {
        public SwiftProfileKind Kind;
        public string Key;
        public string DisplayName;
        public bool TwoLevelChecks;
        public double FastEverySeconds;
        public double AuditEverySeconds;
        public double AuditApartSeconds;
        public bool DriftWarnOnly;
        public bool VehLight;
        public bool DisableHeavyDumps;
        public double CostWarnSeconds;
        public bool RelaxedTownAlign;
    }

    /// <summary>SwiftFever performance profiles (Vanilla / Relaxed / Swift) and localized UI copy.</summary>
    static class SwiftProfiles
    {
        public const string SettingKey = "swift.profile";
        public const string EnvKey = "MPFEVER_SWIFT_PROFILE";

        static readonly SwiftProfileSpec VanillaSpec = new SwiftProfileSpec
        {
            Kind = SwiftProfileKind.Vanilla,
            Key = "vanilla",
            DisplayName = "Vanilla",
            TwoLevelChecks = false,
            FastEverySeconds = 0,
            AuditEverySeconds = 0,
            AuditApartSeconds = 10,
            DriftWarnOnly = false,
            VehLight = false,
            DisableHeavyDumps = false,
            CostWarnSeconds = 0.12,
            RelaxedTownAlign = false,
        };

        static readonly SwiftProfileSpec RelaxedSpec = new SwiftProfileSpec
        {
            Kind = SwiftProfileKind.Relaxed,
            Key = "relaxed",
            DisplayName = "Relaxed",
            TwoLevelChecks = true,
            FastEverySeconds = 18,
            AuditEverySeconds = 50,
            AuditApartSeconds = 15,
            DriftWarnOnly = true,
            VehLight = true,
            DisableHeavyDumps = true,
            CostWarnSeconds = 0.25,
            RelaxedTownAlign = false,
        };

        static readonly SwiftProfileSpec SwiftSpec = new SwiftProfileSpec
        {
            Kind = SwiftProfileKind.Swift,
            Key = "swift",
            DisplayName = "Swift",
            TwoLevelChecks = true,
            FastEverySeconds = 28,
            AuditEverySeconds = 80,
            AuditApartSeconds = 15,
            DriftWarnOnly = true,
            VehLight = true,
            DisableHeavyDumps = true,
            CostWarnSeconds = 0.35,
            RelaxedTownAlign = true,
        };

        public static SwiftProfileSpec GetSpec(SwiftProfileKind kind)
        {
            switch (kind)
            {
                case SwiftProfileKind.Vanilla: return VanillaSpec;
                case SwiftProfileKind.Swift: return SwiftSpec;
                default: return RelaxedSpec;
            }
        }

        public static SwiftProfileKind Parse(string raw)
        {
            var v = (raw ?? "").Trim().ToLowerInvariant();
            if (v == "vanilla") return SwiftProfileKind.Vanilla;
            if (v == "swift") return SwiftProfileKind.Swift;
            return SwiftProfileKind.Relaxed;
        }

        public static SwiftProfileKind Resolve(string profileEnv, string legacyPrivateFastEnv, string savedSetting)
        {
            if (!string.IsNullOrWhiteSpace(profileEnv)) return Parse(profileEnv);
            if (legacyPrivateFastEnv == "0") return SwiftProfileKind.Vanilla;
            if (!string.IsNullOrWhiteSpace(savedSetting)) return Parse(savedSetting);
            return SwiftProfileKind.Relaxed;
        }

        public static SwiftProfileKind Saved()
        {
            MainForm.LoadSettings().TryGetValue(SettingKey, out var s);
            return Parse(s);
        }

        public static void Save(SwiftProfileKind kind)
        {
            MainForm.SaveSetting(SettingKey, GetSpec(kind).Key);
        }

        public static SwiftProfileKind Current()
        {
            string env = Environment.GetEnvironmentVariable(EnvKey);
            if (string.IsNullOrWhiteSpace(env)
                && Options.HostSession != null
                && Options.HostSession.TryGetValue(EnvKey, out var hv)
                && !string.IsNullOrWhiteSpace(hv))
            {
                env = hv;
            }
            string legacy = Environment.GetEnvironmentVariable("MPFEVER_PRIVATE_FAST");
            MainForm.LoadSettings().TryGetValue(SettingKey, out var saved);
            return Resolve(env, legacy, saved);
        }

        public static void ApplyEnv(System.Collections.Specialized.StringDictionary env, bool isAutotest, SwiftProfileKind? overrideProfile = null)
        {
            GameLink.SwiftProfileReader = () => GetSpec(Current()).Key;
            string key = overrideProfile.HasValue ? GetSpec(overrideProfile.Value).Key : GetSpec(Current()).Key;
            GameLink.ApplySwiftEnv(env, isAutotest, key);
        }

        public static string UiHeading()
        {
            if (L.Code == "pl") return "Profil wydajności SwiftFever";
            if (L.Code == "fr") return "Profil de performance SwiftFever";
            return "SwiftFever performance profile";
        }

        public static string UiNote(bool guest)
        {
            if (guest)
            {
                if (L.Code == "pl") return "Wybrany przez hosta sesji (taki sam na wszystkich grach) — obowiązuje od kolejnego wczytania.";
                if (L.Code == "fr") return "Choisi par l'hôte de la partie (identique sur tous les jeux) — appliqué au prochain chargement.";
                return "Chosen by the game's host (synced across all games) — applies from the next game load.";
            }
            if (L.Code == "pl") return "Gdy hostujesz, profil jest wysyłany do innych graczy. Obowiązuje od kolejnego wczytania gry.";
            if (L.Code == "fr") return "Lorsque vous hébergez, ce profil est envoyé aux autres joueurs. Appliqué au prochain chargement.";
            return "When you host, this profile is sent to the other players. Applies from the next game load.";
        }

        public static string UiDescription(SwiftProfileKind k)
        {
            switch (k)
            {
                case SwiftProfileKind.Vanilla:
                    if (L.Code == "pl") return "Ścisłe kontrole oryginalnego MPFever co 10 s, pełna diagnostyka i auto-resync przy dryfie.";
                    if (L.Code == "fr") return "Contrôles stricts MPFever d'origine toutes les 10 s et resync automatique sur dérive.";
                    return "Strict upstream MPFever checks every 10 s, full diagnostics, and automatic resync on drift.";
                case SwiftProfileKind.Swift:
                    if (L.Code == "pl") return "Fast 28 s / Audit 80 s, ostrzeganie o dryfie, lekki hash pojazdów i łagodniejsza tolerancja terenu al/ar (> 0).";
                    if (L.Code == "fr") return "Fast 28 s / Audit 80 s, dérive en avertissement, hachage léger et tolérance terrain al/ar (> 0) assouplie.";
                    return "Fast 28 s / Audit 80 s, warn-only drift, lightweight vehicle hash, and relaxed non-zero al/ar terrain tolerance.";
                default:
                    if (L.Code == "pl") return "Fast 18 s / Audit 50 s, polityka dryfu Option B (tylko ostrzeżenie) i lekki hash pojazdów.";
                    if (L.Code == "fr") return "Fast 18 s / Audit 50 s, dérive Option B en avertissement seul et hachage léger des véhicules.";
                    return "Fast 18 s / Audit 50 s, Option B warn-only drift policy, and lightweight vehicle hash.";
            }
        }
    }
}
