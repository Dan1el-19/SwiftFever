# SwiftFever – Performance-Optimized Multiplayer for Transport Fever 3

**Play Transport Fever 3 together with lower sync overhead, a Midnight Cobalt WPF Bento launcher, and an ultra-compact in-game HUD — based on [MPFever](https://github.com/dkdknight/MPFever) by dkdknight.**

[![Latest release](https://img.shields.io/github/v/release/Dan1el-19/SwiftFever?label=download)](https://github.com/Dan1el-19/SwiftFever/releases/latest)
[![CI](https://img.shields.io/github/actions/workflow/status/Dan1el-19/SwiftFever/ci.yml?branch=swift&label=CI)](https://github.com/Dan1el-19/SwiftFever/actions/workflows/ci.yml)
[![Game Build](https://img.shields.io/badge/Transport%20Fever%203-build%2040444-3B82F6)](#before-you-start)
[![License: GPL-3.0-or-later](https://img.shields.io/badge/license-GPL--3.0--or--later-green)](LICENSE)

Each player runs their own copy of Transport Fever 3. SwiftFever replays every player's actions across all connected games at the same game step, checks state hashes with tiered lightweight checks, and keeps companies, infrastructure, and simulation pace aligned.

> **Branch & upstream base:** Active SwiftFever development lives on **`swift`** (`0.9.7.3`, synced with upstream **MPFever `0.9.7`**), while `main` mirrors `dkdknight/MPFever` for clean rebases. Always back up your savegames before long sessions.

---

## Contents

- [What SwiftFever changes over MPFever](#what-swiftfever-changes-over-mpfever)
  - [Performance profiles (`Vanilla` / `Relaxed` / `Swift`)](#performance-profiles-vanilla--relaxed--swift)
  - [Midnight Cobalt WPF Bento launcher & diagnostics](#midnight-cobalt-wpf-bento-launcher--diagnostics)
  - [Ultra-compact in-game HUD & Build-Safe Pause](#ultra-compact-in-game-hud--build-safe-pause)
  - [Opt-out & tuning flags](#opt-out--tuning-flags)
- [Before you start](#before-you-start)
- [Install and play](#install-and-play)
- [Multiplayer features](#multiplayer-features)
- [Relay & dedicated server](#relay--dedicated-server)
- [Troubleshooting & diagnostics](#troubleshooting--diagnostics)
- [Building, testing & releases](#building-testing--releases)
- [Privacy & upstream code signing note](#privacy--upstream-code-signing-note)
- [Credits and license](#credits-and-license)

---

## What SwiftFever changes over MPFever

### Performance profiles (`Vanilla` / `Relaxed` / `Swift`)

Selectable in **Settings**, directly from the launcher's dashboard switcher, or via `MPFEVER_SWIFT_PROFILE` (`vanilla`, `relaxed`, `swift`; legacy `MPFEVER_PRIVATE_FAST=0` maps to `vanilla`). When hosting, the host's profile is sent in the session payload so all guests run with the same check cadence.

| Setting | `Vanilla` | `Relaxed` *(default)* | `Swift` |
|---|---|---|---|
| **Check cadence** | Full check every `10 s` | **Fast Pulse** `18 s` · **Structural Audit** `50 s` (`15 s` when apart) | **Fast Pulse** `28 s` · **Structural Audit** `80 s` (`15 s` when apart) |
| **Fast Pulse scope** | — | `counts` (entity totals), `stations`, `lines` only (zero heavy component reads; escalates immediately to Structural Audit on counter mismatch) | Same as `Relaxed` |
| **Structural Audit rotation** | Upstream 7-group rotation | 9-group rotation (`vehicles` and `edgeObjects`+`townBuildings`+`persons` separated) | Same as `Relaxed` |
| **Vehicle hashing** | Full `MOVE_PATH.dyn` dump | Lightweight (`state`, `stopIndex`, `line` via `MPFEVER_VEH_LIGHT=1`) | Lightweight (`MPFEVER_VEH_LIGHT=1`) |
| **Heavy diagnostic dumps** | Upstream defaults | Disabled by default (`SDUMP=0`, `SDUMPAFTER=0`, `INDDIGEST=0`, `STEPSDIGEST=0`, `PERSONDIGEST=0`) | Disabled by default |
| **Soft drift policy (Option B)** | Auto-resync on persistent drift | Warn-only on `DriftParts`-only diffs (max once every `180 s`); hard structural diffs still auto-resync after 2 confirmations | Same as `Relaxed` |
| **`costWarn` / terrain `al`/`ar`** | `0.12 s` / strict | `0.25 s` / strict | `0.35 s` / relaxed non-zero `al`/`ar` tolerance in `SIM.townClose` |

You can also click **`Check now`** on the launcher's `Sync` card while hosting to trigger a full Structural Audit on the next cycle.

### Midnight Cobalt WPF Bento launcher & diagnostics

- **Isolated WPF Bento dashboard:** Rendered via built-in `.NET Framework 4.8` WPF (`PresentationFramework` / `ElementHost`) with zero extra DLLs in the release archive. Preserves legacy `--dev`, `--server`, and `MPFEVER_CONNCARD=1` views for tests and dedicated servers.
- **Unified header & telemetry grid:** Combines launch/session controls, speed selector (`II`, `x1`, `x2`, `x4`), `⚙ Settings` (now housing `auto-launch` so the header stays clean), and language picker above the Bento telemetry cards (`Players`, `Speed`, `Actions relayed`, elevated `Sync`).
- **Live telemetry strip:** Displays rolling **Fast / Audit** average check timings (`ms`), **Stability** (`resyncs` + Option B drift count), **Game RAM** (`TransportFever3.exe` working set vs system RAM), and an inline **`Vanilla` / `Relaxed` / `Swift`** switcher.
- **Recent Hosts & default relay (`Recent Hosts ▾`):** Stores up to 5 recent hosts/relays (`swift.recentHosts`) with pin (`★`), copy, host-field fill, set-as-default-relay, and remove actions.
- **Interactive log console:** Filter pills (`All`, `Sync & Resync`, `Warnings & Errors`, `Chat`), live search box, **`Collapse`** toggle for consecutive repeating lines (`×N`), **`Logs folder`**, **`Copy`**, **`Clear`**, and **`Report a problem`**.
- **Post-session Summary & Analyzer (`Summary`):** Parses `launcher-*.log` (or the live buffer) into duration, profile, exit/crash code, categorized resync timeline, Option B drift count, and **Mod & Habit Warnings** (non-native/scripted proposals, `x2`/`x4` heavy terrain/large builds, `it belongs to company` refusals), with one-click Markdown export (automatically highlighted after sessions > 15 min).
- **Streamlined exit dialog:** Simplified to **`Quit SwiftFever`** and **`Close`**.

### Ultra-compact in-game HUD & Build-Safe Pause

Implemented in `mod/mpfever_1/content/mpfever_swiftfever.lua` with minimal hooks so upstream MPFever updates rebase cleanly:

- **`416px` HUD & `240px` Mini card:** Midnight Cobalt palette (`#0D111A` at 94% opacity) across the Quick View window, **The Hub**, pause menu cards, and the bottom HUD bar pill (`SwiftFever`). Uses native `ToggleButtonGroup` segmented tabs & speed controls (`II`, `x1`, `x2`, `x4`), a right-aligned `FPS · Pace` column, auto-height `Session` layout (when `<= 6` players), and a single-row action strip (`Resync` + map pings `Here`, `Warn`, `Build`, `Last`).
- **Toast-free chat:** The floating top-left `ChatToast` popup is disabled by default; chat messages and system notices remain in the `Chat` tab with an unread counter on the bottom bar pill.
- **Smart Resync Guard & Stage Banner:** During resynchronization (`sync == "resync"`), shows a compact top banner with live stage progress (`Saving host world…`, `Transferring delta X%…`, `Reloading world…`) and blocks outgoing `makeWorldBuildProposalCmd` / `TerrainEdit` commands until reload completes.
- **Build-Safe Pause (`buildsafe=1`, toggleable in in-game `Settings`):** Automatically pauses the game (`(Build-Safe)`) when opening/using the modular construction editor (`modulebuilder`) or executing terrain edits / large builds (`>= 6` segments, `>= 8` nodes, modular placements, or `> 100 KB` proposals) at `x2` or `x4` speed, then restores the previous speed when the editor exits/cancels or after inactivity (`2.5 s` general / `0.8 s` after `builder.proposalApply`). Manual speed changes cancel auto-resume.

### Opt-out & tuning flags

| Variable | Effect |
|---|---|
| `MPFEVER_SWIFT_PROFILE` | Force `vanilla`, `relaxed`, or `swift` (overrides saved setting and `MPFEVER_PRIVATE_FAST`). |
| `MPFEVER_DRIFTRESYNC=1` | Re-enable automatic resync on `DriftParts`-only drift while running `Relaxed` or `Swift`. |
| `MPFEVER_VEH_LIGHT=0` | Restore full `MOVE_PATH.dyn` vehicle hashing in `Relaxed` / `Swift`. |
| `MPFEVER_WPFUI=0` | Fall back to the classic WinForms launcher UI. |
| `MPFEVER_SWIFTUI=0` | Disable SwiftFever's in-game overlay overrides and restore the stock MPFever HUD. |
| `MPFEVER_CHATTOAST=1` | Re-enable the floating top-left `ChatToast` popup. |
| `MPFEVER_WINTABS=native` | Use the native tab widget instead of `ToggleButtonGroup` in the in-game Quick View. |
| `MPFEVER_CONNCARD=1` | Show the legacy left-hand Connection card in the launcher. |

---

## Before you start

| Requirement | Why |
|---|---|
| **Transport Fever 3 on Windows (Steam, GOG, or Epic Games Store)** | Cross-store multiplayer works out of the box (join via IP/relay address on any store, or Steam invites on Steam). |
| **Game build 40444 (compatible)** | Works with **Transport Fever 3 build 40444** (current) as well as earlier builds **40425**, **40423**, and **40420**. Every player in a session must run the exact same game build. |
| **Same DLCs on every PC** | Deluxe / pre-order packs add entities only on PCs that own them, which causes drift unless switched off in the savegame's mods or matched across players. |
| **Same SwiftFever / mod versions** | All players need the same SwiftFever build and the same world/gameplay mods (interface-only `personal` mods can stay local). |

---

## Install and play

1. Download the latest `MPFever-<version>.zip` from [Releases](https://github.com/Dan1el-19/SwiftFever/releases/latest) (or build from source with `build.bat`).
2. **Extract the entire folder** somewhere accessible and always run `MPFever.exe` from inside that folder (never move the `.exe` out alone — it needs `winhttp.dll` and `mod/mpfever_1` next to it).
3. Launch `MPFever.exe` — it detects `TransportFever3.exe`, installs the mod and native proxy (`winhttp.dll`), and starts the game (or waits for **Start Transport Fever 3** unless `auto-launch` is enabled in **Settings**).
4. On the game's main menu, open **Multiplayer** to host a savegame (co-op or separate companies) or join a host/relay address or public server.
5. In-game, click **`SwiftFever`** on the bottom HUD bar to toggle the `416px` overlay, shrink to the `240px` Mini card, or open **The Hub** for company, rules, trade, and rankings pages.

**Ports:** By default TCP port `28090` is used (UPnP attempted automatically). If your ISP uses CGNAT, use IPv6, manual port forwarding, or the included `mpfever-relay` (see [docs/RELAY.md](docs/RELAY.md)).

---

## Multiplayer features

SwiftFever preserves all core MPFever gameplay systems intact:

- **Two modes:** Shared company (co-op) or One company per player (independent money, vehicles, lines, loans, track/station/depot sharing rules & tolls, auctions, mergers, and experimental AI competitors).
- **Full build & action replication:** Roads, tracks, trams, signals, stations, depots, terrain edits, trees, bulldozer, vehicle purchases, line assignments, speed & pause, plus build previews in player colours.
- **Self-healing sync:** Periodic state comparison and automatic money/desync recovery, plus manual **Resync** for the host.
- **Mod Hub & optional rules (`0.6`):** Auto-checks mods in the lobby, exposes optional gameplay modules (journals, rankings, market shares, territories, tenders, trade, stocks, permissions), and supports 13 game languages (FR/EN in code + 11 translations).

---

## Relay & dedicated server

- **Dedicated server (`--server`):** Run a headless or windowed world host on a dedicated Windows machine via `MPFever-<version>-server.zip` (`start-server.bat`). See [docs/SERVER.txt](docs/SERVER.txt).
- **Relay (`relay/`):** Lightweight `.NET 9` TCP relay (`mpfever-relay`, published as `Relay-MPFever-<version>-win-x64.zip`, `Relay-MPFever-<version>-linux-x64.tar.gz`, and Docker) allowing hosts behind NAT/CGNAT to share a stable relay endpoint without opening inbound router ports. See [docs/RELAY.md](docs/RELAY.md).

---

## Troubleshooting & diagnostics

| Symptom | Check |
|---|---|
| Repeated resyncs without building | Verify every player has the exact same game build (`40444`), identical DLCs, and matching non-personal mods. Open **`Summary`** in the launcher to inspect resync causes and mod/habit warnings. |
| `MPFever.exe is not in a version folder` / `winhttp.dll missing` | Extract the full release zip rather than running `MPFever.exe` standalone. |
| `nvngx` / native signatures mismatch after a game patch | Verify signatures against your `TransportFever3.exe` using `python tools\mksigs.py check "<path>\TransportFever3.exe"`. |

To gather logs after an issue, click **`Report a problem`** in the launcher or in the in-game `Settings` tab.

---

## Building, testing & releases

Windows 10/11 with Visual Studio 2022+ (*Desktop development with C++* + *.NET Framework 4.8*), Python 3 with `lupa` (`pip install lupa`), and `.NET 9` SDK (for `relay/`):

```bat
build.bat
```

Automated checks (`python tests\run_all.py --exe launcher\bin\Release\MPFever.exe`):
- `tests\check_repo.py` — 4-file version alignment (`build.bat`, `MainForm.cs`, `mpfever_common.lua`, `CHANGELOG.txt`), `_content.json`, JSON/Python/Lua 5.2 validation, UTF-8 & conflict-marker checks.
- `tests\test_swift.py`, `tests\test_swift_hud.py`, `tests\test_sync.py` — SwiftFever profiles (`Vanilla`/`Relaxed`/`Swift`), 9-group audit rotation, `SIM.townClose`, Build-Safe Pause, Resync Guard, and upstream sync helpers.
- `tests\test_lockstep.py`, `tests\test_companies.py`, `tests\test_assets.py` — simulated lockstep, company economics, and asset sync.
- `tests\test_locals.py`, `tests\test_lang.py` — Lua 5.2 local variable limit & 11-language translation coverage (13 total with FR/EN).
- `MPFever.exe --selftest` — launcher self-tests (relay, client/server config, updates, UPnP, report redaction, SwiftFever profiles, session analyzer, and recent hosts).

**Fork release & upstream sync automation:**
- **Auto-updater (`launcher/Updater.cs`):** Checks `Dan1el-19/SwiftFever` published GitHub Releases and updates in-place from `MPFever-<version>.zip` / `MPFever-<version>-server.zip`.
- **Releases:** `python3 tools/swiftfever_release.py` (or **Actions → SwiftFever Release**) bumps the 4th version segment, updates `docs/CHANGELOG.txt`, tags `v<version>`, builds Windows/Linux relay + game zips, and generates `SHA256SUMS.txt`.
- **Upstream sync:** `.github/workflows/swiftfever-upstream-sync.yml` checks `dkdknight/MPFever` (`main`) daily at `18:00 UTC` via `tools/swiftfever_sync.py`, runs a trial rebase + `build.bat` verification, and opens a PR/Draft Release or an `upstream-sync` conflict issue if manual resolution is needed.

---

## Privacy & upstream code signing note

SwiftFever collects no analytics or accounts. Network connections are limited to explicit multiplayer sessions/relays, optional GitHub release update checks (`autoupdate=0` disables), `api.ipify.org`, UPnP, and optional public server list queries (see [docs/PRIVACY.txt](docs/PRIVACY.txt)).

*Upstream signing note:* SignPath Foundation accepted MPFever for upstream official releases built from `dkdknight/MPFever`. Fork builds on `Dan1el-19/SwiftFever` are unsigned unless signed locally or via your own CI pipeline.

---

## Credits and license

**SwiftFever** is maintained by **[Dan1el-19](https://github.com/Dan1el-19/SwiftFever)**, based on **[MPFever](https://github.com/dkdknight/MPFever)** by **[dkdknight](https://github.com/dkdknight)** and the upstream contributors:

- **[dkdknight](https://github.com/dkdknight)** — creator and maintainer of MPFever.
- **[SlikerDev](https://github.com/SlikerDev)** — dedicated server, auto-updates, IPv6, launcher foundation, 13-language translations, in-game window & chat.
- **[Steelworm](https://github.com/Steelworm)** — build timing fixes, builder lead, deep issue analyses.
- **[ampynjord](https://github.com/ampynjord)** — `mpfever-relay` and relay hosting support.
- **[Juliansgith](https://github.com/Juliansgith)** — TPF3-MP order fixes, smooth pacing, signatures, company rules, faster saves/connections (MIT).

Licensed under the **[GNU General Public License v3](LICENSE)** (`GPL-3.0-or-later`; versions up to `0.4.5` and TPF3-MP components remain under MIT — see [NOTICE.txt](NOTICE.txt)).

*SwiftFever and MPFever are not affiliated with Urban Games. Transport Fever 3 is a trademark of its owners.*
