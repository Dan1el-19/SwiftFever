"""Offline tests for Etap 5: In-Game Lua HUD & Build-Safe Pause:
  - Zero backslash (chr(92)) characters in mpfever_swiftfever.lua;
  - SF.isBuildCommand / SF.shouldBlockBuild / SF.resyncStageText (Smart Resync Queue);
  - SF.formatSpeedToast / SF.parseSpeedToastOffset / SF.nextSpeedSeq (Compact Speed / Pause Toast);
  - SF.checkBuildSafeTrigger / SF.estimateProposalSize (Build-Safe Pause);
  - Runtime hook wiring via SF.applySession (U.sfBeforeSendCommand, U.sfOnStatus, package.loaded["mpfever_sf_gui_event"]);
  - Source wiring checks in mpfever_ui.script.lua and mpfever_bridge.script.lua.

Needs lupa (pip install lupa). Run: python tests/test_swift_hud.py
"""
import os
import sys

try:
    import lupa.lua52 as lupa
except ImportError:
    print("lupa is not installed (pip install lupa): test skipped")
    sys.exit(0)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
CONTENT = os.path.join(ROOT, "mod", "mpfever_1", "content")
SWIFT_LUA = os.path.join(CONTENT, "mpfever_swiftfever.lua")
UI_LUA = os.path.join(CONTENT, "mpfever_ui.script.lua")
BRIDGE_LUA = os.path.join(CONTENT, "mpfever_bridge.script.lua")

fails = []


def check(name, cond, got=""):
    print(f"{'ok  ' if cond else 'FAIL'} {name}" + (f": {got}" if got != "" and not cond else ""))
    if not cond:
        fails.append(name)


def read(path):
    return open(path, encoding="utf-8-sig").read().replace("\r\n", "\n")


def load_sf():
    L = lupa.LuaRuntime(unpack_returned_tuples=True)
    L.execute("""
ENV = {}
MOCK_CLOCK = 100.0
os.getenv = function(k) return ENV[k] end
os.clock = function() return MOCK_CLOCK end
package = package or { loaded = {} }
package.loaded = package.loaded or {}
SF = (function()
""" + read(SWIFT_LUA) + """
end)()
""")
    return L


def main():
    # 1. Zero backslash characters in mpfever_swiftfever.lua and our added hook lines (Lua 5.2 / TF3 safety)
    sf_src = read(SWIFT_LUA)
    check("mpfever_swiftfever.lua: zero backslash characters", "\\" not in sf_src)

    # 2. Source wiring checks for minimal hooks
    ui_src = read(UI_LUA)
    br_src = read(BRIDGE_LUA)
    check("mpfever_ui.script.lua hooks U.sfBeforeSendCommand", "U.sfBeforeSendCommand" in ui_src)
    check("mpfever_ui.script.lua hooks U.sfOnStatus", "U.sfOnStatus" in ui_src)
    check("mpfever_ui.script.lua throttles pollStatus at 0.15s", "now - U.statusAt < 0.15" in ui_src)
    check("mpfever_ui.script.lua includes buildsafe = true in loadPrefs", "buildsafe = true" in ui_src)
    check("mpfever_ui.script.lua persists buildsafe in saveGlobalPrefs", 'buildsafe=' in ui_src)
    check("mpfever_ui.script.lua passes react, builtin, defaultWindowApi to applySession",
          "react = react, builtin = builtin, defaultWindowApi = defaultWindowApi" in ui_src)
    check("mpfever_ui.script.lua hooks U.sfOnToolAction in getActionParams",
          "U.sfOnToolAction" in ui_src)
    check("mpfever_bridge.script.lua hooks mpfever_sf_gui_event in guiHandleEvent",
          'package.loaded["mpfever_sf_gui_event"]' in br_src)
    check("mpfever_bridge.script.lua sends build_safe speed_req on native modulebuilder deferred build",
          'send("speed_req", { speed = 0, reason = "build_safe" })' in br_src)

    L = load_sf()

    # 3. 5.1 Smart Resync Queue helpers
    check("SF.shouldBlockBuild blocks makeWorldBuildProposalCmd during resync",
          bool(L.eval('SF.shouldBlockBuild({ sync = "resync" }, "makeWorldBuildProposalCmd")')))
    check("SF.shouldBlockBuild blocks makeTerrainEditCmd during resync",
          bool(L.eval('SF.shouldBlockBuild({ sync = "resync" }, "makeTerrainEditCmd")')))
    check("SF.shouldBlockBuild blocks *TerrainEdit* during resync",
          bool(L.eval('SF.shouldBlockBuild({ sync = "resync" }, "customTerrainEditToolCmd")')))
    check("SF.shouldBlockBuild allows makeWorldBuildProposalCmd when sync == ok",
          not bool(L.eval('SF.shouldBlockBuild({ sync = "ok" }, "makeWorldBuildProposalCmd")')))
    check("SF.shouldBlockBuild allows makeGameSetSpeedCmd during resync",
          not bool(L.eval('SF.shouldBlockBuild({ sync = "resync" }, "makeGameSetSpeedCmd")')))

    L.execute("sfT = function(fr, en) return en end; sfTf = function(fr, en, ...) return string.format(en, ...) end")
    check("SF.resyncStageText saving",
          L.eval('SF.resyncStageText({ resync_stage = "saving" }, sfT, sfTf)') == "Saving host world\u2026")
    check("SF.resyncStageText sending with %",
          L.eval('SF.resyncStageText({ resync_stage = "sending", resync_pct = "42" }, sfT, sfTf)') == "Transferring delta 42%\u2026")
    check("SF.resyncStageText sending without %",
          L.eval('SF.resyncStageText({ resync_stage = "sending" }, sfT, sfTf)') == "Transferring world\u2026")
    check("SF.resyncStageText loading",
          L.eval('SF.resyncStageText({ resync_stage = "loading" }, sfT, sfTf)') == "Reloading world\u2026")
    check("SF.resyncStageText fallback",
          L.eval('SF.resyncStageText({}, sfT, sfTf)') == "Synchronizing session\u2026")

    # 4. 5.2 Speed / Pause Toast helpers
    t_pause, c_pause = L.eval('SF.formatSpeedToast({ speed = "0", speed_by = "Daniel" }, sfT)')
    check("SF.formatSpeedToast pause with player", t_pause == "II Daniel" and c_pause == "Warning", f"{t_pause}/{c_pause}")
    t_empty, c_empty = L.eval('SF.formatSpeedToast({ speed = "0", speed_by = "" }, sfT)')
    check("SF.formatSpeedToast pause empty fallback", t_empty == "II Pause" and c_empty == "Warning", f"{t_empty}/{c_empty}")
    t_auto, c_auto = L.eval('SF.formatSpeedToast({ speed = 0, speed_by = "Autosave" }, sfT)')
    check("SF.formatSpeedToast Autosave", t_auto == "II Autosave" and c_auto == "Warning", f"{t_auto}/{c_auto}")
    t_bs, c_bs = L.eval('SF.formatSpeedToast({ speed = 0, speed_by = "Build-Safe" }, sfT)')
    check("SF.formatSpeedToast Build-Safe", t_bs == "II Build-Safe" and c_bs == "Warning", f"{t_bs}/{c_bs}")
    t_x1, c_x1 = L.eval('SF.formatSpeedToast({ speed = "1", speed_by = "Daniel" }, sfT)')
    check("SF.formatSpeedToast x1", t_x1 == "> Daniel (x1)" and c_x1 in ("Ok", "Info"), f"{t_x1}/{c_x1}")
    t_x2, c_x2 = L.eval('SF.formatSpeedToast({ speed = "2", speed_by = "Daniel" }, sfT)')
    check("SF.formatSpeedToast x2", t_x2 == ">> Daniel (x2)" and c_x2 in ("Ok", "Info"), f"{t_x2}/{c_x2}")
    t_x4, c_x4 = L.eval('SF.formatSpeedToast({ speed = "4", speed_by = "Daniel" }, sfT)')
    check("SF.formatSpeedToast x4", t_x4 == ">>> Daniel (x4)" and c_x4 in ("Ok", "Info"), f"{t_x4}/{c_x4}")

    # SF.nextSpeedSeq state machine
    L.execute("seqState = {}")
    check("SF.nextSpeedSeq ignores unstarted",
          not bool(L.eval('SF.nextSpeedSeq(seqState, { started = "0", speed_seq = "1" }, 10)')))
    check("SF.nextSpeedSeq ignores initial sequence on load",
          not bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "ok", speed_seq = "3" }, 10)')))
    check("SF.nextSpeedSeq triggers on increment and sets untilAt",
          bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "ok", speed_seq = "4" }, 20)'))
          and abs(float(L.eval("seqState.untilAt")) - 23.5) < 1e-6)
    check("SF.nextSpeedSeq returns false on unchanged seq",
          not bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "ok", speed_seq = "4" }, 21)')))
    check("SF.nextSpeedSeq suppresses during resync",
          not bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "resync", speed_seq = "5" }, 25)')))
    check("SF.nextSpeedSeq suppresses first sequence right after resync",
          not bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "ok", speed_seq = "5" }, 30)')))
    check("SF.nextSpeedSeq triggers on next increment after resync",
          bool(L.eval('SF.nextSpeedSeq(seqState, { started = "1", sync = "ok", speed_seq = "6" }, 35)'))
          and abs(float(L.eval("seqState.untilAt")) - 38.5) < 1e-6)

    # SF.parseSpeedToastOffset & SF.speedToastWidth
    dx, dy = L.eval("SF.parseSpeedToastOffset(nil)")
    check("SF.parseSpeedToastOffset default", abs(dx - 0.855) < 1e-6 and abs(dy - 0.895) < 1e-6, f"{dx},{dy}")
    cx, cy = L.eval('SF.parseSpeedToastOffset("0.80, 0.85")')
    check("SF.parseSpeedToastOffset custom", abs(cx - 0.80) < 1e-6 and abs(cy - 0.85) < 1e-6, f"{cx},{cy}")
    lx, ly = L.eval('SF.parseSpeedToastOffset("-0.5, 1.5")')
    check("SF.parseSpeedToastOffset clamps [0.0, 0.96]", abs(lx - 0.0) < 1e-6 and abs(ly - 0.96) < 1e-6, f"{lx},{ly}")
    bx, by = L.eval('SF.parseSpeedToastOffset("invalid")')
    check("SF.parseSpeedToastOffset invalid falls back to default", abs(bx - 0.855) < 1e-6 and abs(by - 0.895) < 1e-6, f"{bx},{by}")
    w_short = int(L.eval('SF.speedToastWidth("> Daniel (x1)")'))
    w_long = int(L.eval('SF.speedToastWidth(">>> VeryLongPlayerName (x4)")'))
    check("SF.speedToastWidth scales compactly within [96, 200]", 96 <= w_short < w_long <= 200 and w_short < 140, f"{w_short},{w_long}")

    # 5. 5.3 Build-Safe Pause helpers
    check("SF.checkBuildSafeTrigger disabled when buildsafe != 1",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "0" }, { started = "1", sync = "ok", speed = "2" }, { kind = "modulebuilder" }))')))
    check("SF.checkBuildSafeTrigger false for normal build on x1",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "1" }, { kind = "build", size = 500 }))')))
    check("SF.checkBuildSafeTrigger false for large build on x1",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "1" }, { kind = "build", size = 200000 }))')))
    check("SF.checkBuildSafeTrigger true for modulebuilder on x1",
          bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "1" }, { kind = "modulebuilder" }))')))
    check("SF.checkBuildSafeTrigger false for modulebuilder when paused (speed 0)",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "0" }, { kind = "modulebuilder" }))')))
    check("SF.checkBuildSafeTrigger true for terrain on x2",
          bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "2" }, { kind = "terrain" }))')))
    check("SF.checkBuildSafeTrigger false for terrain on x1",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "1" }, { kind = "terrain" }))')))
    check("SF.checkBuildSafeTrigger true for large build (>102400) on x4",
          bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "4" }, { kind = "build", size = 102401 }))')))
    check("SF.checkBuildSafeTrigger true for large flag build on x2",
          bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "ok", speed = "2" }, { kind = "build", large = true }))')))
    check("SF.checkBuildSafeTrigger false during resync",
          not bool(L.eval('(SF.checkBuildSafeTrigger({ buildsafe = "1" }, { started = "1", sync = "resync", speed = "4" }, { kind = "modulebuilder" }))')))
    check("SF.estimateProposalSize measures table proposal safely",
          int(L.eval('SF.estimateProposalSize({ args = { { addedNodes = { 1, 2, 3 }, text = string.rep("x", 300) } } })')) > 300)

    # SF.inspectNativeProposal classification
    check("SF.inspectNativeProposal ignores 1-segment small street build",
          L.eval('SF.inspectNativeProposal("streetBuilder", { { proposal = { addedSegments = { 1 }, addedNodes = { 1, 2 } } } })') is None)
    check("SF.inspectNativeProposal detects large road/track build (6+ segments)",
          L.eval('SF.inspectNativeProposal("trackBuilder", { { proposal = { addedSegments = { 1,2,3,4,5,6 }, addedNodes = { 1,2 } } } }).kind') == "build")
    check("SF.inspectNativeProposal detects new modular station placement as large build",
          L.eval('SF.inspectNativeProposal("constructionBuilder", { { toAdd = { { fileName = "station/rail/modular_station.con", params = { modules = { [1] = {} } } } } } }).kind') == "build")
    check("SF.inspectNativeProposal detects modular station edit (toAdd + toRemove + modules) as modulebuilder",
          L.eval('SF.inspectNativeProposal("constructionBuilder", { { toAdd = { { params = { modules = { [1] = {} } } } }, toRemove = { 42 } } }).kind') == "modulebuilder")

    # 6. Runtime hook wiring via SF.applySession
    L.execute("""
MOCK_LOGS = {}
MOCK_LINES = {}
MOCK_WINS = {}
MOCK_PREFS = { buildsafe = "1" }
local noop = function() return {} end
local K_mock = {
  WIN_W = 600, BODY_H = 440, INNER_W = 572, TEXT_W = 556, CARD_W = 548, CARD_TEXT_W = 524,
  V = 1, H = 2, PANELS = {}, ICON_SETTINGS = "i", ICON_ALERT = "a",
  builtin = {
    type = { Orientation = { Vertical = 1, Horizontal = 2 }, ScrollBarPolicy = { AlwaysOff = 0, AsNeeded = 1 } },
    Component = noop, BoxLayout = noop, TextView = noop, Button = noop, CheckBox = noop, Window = function(t) return t end,
  },
  rgba = function() return {0,0,0,1} end,
  color = function() return {0,0,0,1} end,
  panel = function() return {} end,
  style = function() return {} end,
  box = noop, col = noop, row = noop, gap = noop, disc = noop, dot = noop,
  text = noop, muted = noop, colored = noop, btn = noop, section = noop, rect = noop,
}
U_mock = {
  kit = K_mock,
  TABS = { session = noop, settings = noop },
  loadPrefs = function() return MOCK_PREFS end,
  saveGlobalPrefs = function() end,
  saveAutoOpen = function() end,
  winChanged = function() end,
  settingsRows = function() end,
  reportLabel = function() return "Report" end,
  oldMenus = function() return false end,
  dotsOn = function() return true end,
  status = { started = "1", sync = "ok", speed = "1", speed_seq = "2" },
  tabStrip = noop,
  chatBody = noop,
}
C_mock = {
  Tf = function(fr, en, ...) return string.format(en, ...) end,
  marshal = function(x) return x end,
  ser = function(x) return type(x) == "table" and (x.big or "small") or tostring(x) end,
}
local wapi_mock = {
  addSingletonWindow = function(r) MOCK_WINS[r] = (MOCK_WINS[r] or 0) + 1 end,
  removeAllWindows = function(r) MOCK_WINS[r] = 0 end,
}
local react_mock = {
  RegisterWrapperRecipe = function(name, base, fn) return { name = name, fn = fn } end,
  useState = function(v) return { old = function() return v end, set = function() end } end,
  onStepTimer = function() end,
}
SF.applySession(U_mock, C_mock, {
  T = function(fr, en) return en end,
  log = function(s) MOCK_LOGS[#MOCK_LOGS + 1] = s end,
  syncLine = function() return "ok", "success" end,
  linkLine = function() return nil, nil end,
  playerCount = function() return 1 end,
  requestInvite = noop,
  requestReport = noop,
  sendLine = function(kind, payload) MOCK_LINES[#MOCK_LINES + 1] = { kind = kind, payload = payload } end,
  myChatName = function() return "Me" end,
  sendChat = noop,
  react = react_mock,
  builtin = K_mock.builtin,
  defaultWindowApi = function() return wapi_mock end,
})
""")

    check("SF.applySession registers U.SfResyncBanner and U.SfSpeedToast",
          bool(L.eval("U_mock.SfResyncBanner ~= nil and U_mock.SfSpeedToast ~= nil")))

    # Resync status opens banner and blocks build commands (logged once)
    L.execute("""
U_mock.status = { started = "1", sync = "resync", resync_stage = "sending", resync_pct = "50", speed = "1", speed_seq = "2" }
U_mock.sfOnStatus(U_mock.status)
CB_CALLED = 0
BLK1 = U_mock.sfBeforeSendCommand({ name = "makeWorldBuildProposalCmd", args = { {} } }, function() CB_CALLED = CB_CALLED + 1 end)
BLK2 = U_mock.sfBeforeSendCommand({ name = "makeTerrainEditCmd", args = { {} } }, function() CB_CALLED = CB_CALLED + 1 end)
""")
    check("U.sfOnStatus opens SfResyncBanner on resync",
          int(L.eval("MOCK_WINS[U_mock.SfResyncBanner] or 0")) == 1)
    check("U.sfBeforeSendCommand blocks builds during resync and invokes callbacks",
          bool(L.eval("BLK1 and BLK2")) and int(L.eval("CB_CALLED")) == 2)
    check("U.sfBeforeSendCommand logs resync guard once per resync",
          int(L.eval("(function() local n=0; for _,s in ipairs(MOCK_LOGS) do if s:find('resync guard: blocked', 1, true) then n=n+1 end end; return n end)()")) == 1)

    # Exiting resync closes banner & suppresses first speed_seq
    L.execute("""
U_mock.status = { started = "1", sync = "ok", speed = "2", speed_seq = "3", speed_by = "Daniel" }
U_mock.sfOnStatus(U_mock.status)
""")
    check("U.sfOnStatus closes SfResyncBanner when sync != resync",
          int(L.eval("MOCK_WINS[U_mock.SfResyncBanner] or 0")) == 0)
    check("U.sfOnStatus suppresses first speed_seq after resync",
          int(L.eval("MOCK_WINS[U_mock.SfSpeedToast] or 0")) == 0)

    # Next speed_seq opens speed toast
    L.execute("""
U_mock.status = { started = "1", sync = "ok", speed = "2", speed_seq = "4", speed_by = "Daniel" }
U_mock.sfOnStatus(U_mock.status)
""")
    check("U.sfOnStatus opens SfSpeedToast on subsequent speed_seq increment",
          int(L.eval("MOCK_WINS[U_mock.SfSpeedToast] or 0")) == 1)

    # Build-Safe GUI event hook + debounce + native proposal + tool action + U.lastSpeedReq sync
    L.execute("""
MOCK_LINES = {}
MOCK_CLOCK = 200.0
U_mock.status = { started = "1", sync = "ok", speed = "1", speed_seq = "4" }
U_mock.lastSpeedReq = nil
package.loaded["mpfever_sf_gui_event"]("action-modulebuilder", "click", {})
package.loaded["mpfever_sf_gui_event"]("action-modulebuilder", "click", {})
""")
    check("guiHandleEvent hook sends speed_req=0 (build_safe) once within debounce window and updates lastSpeedReq",
          int(L.eval("#MOCK_LINES")) == 1
          and int(L.eval("MOCK_LINES[1].payload.speed")) == 0
          and L.eval("MOCK_LINES[1].payload.reason") == "build_safe"
          and int(L.eval("U_mock.lastSpeedReq")) == 0)

    L.execute("""
MOCK_LINES = {}
MOCK_CLOCK = 205.0
U_mock.status = { started = "1", sync = "ok", speed = "2", speed_seq = "4" }
U_mock.sfOnToolAction("ACTION_TERRAIN_MODIFIER_RAISE", {})
""")
    check("U.sfOnToolAction pauses terrain tool at x2",
          int(L.eval("#MOCK_LINES")) == 1 and int(L.eval("MOCK_LINES[1].payload.speed")) == 0)

    L.execute("""
MOCK_LINES = {}
MOCK_CLOCK = 210.0
U_mock.status = { started = "1", sync = "ok", speed = "2", speed_seq = "4" }
package.loaded["mpfever_sf_gui_event"]("streetBuilder", "builder.proposalPrepareForApply", { { proposal = { addedSegments = { 1 }, addedNodes = { 1 } } } })
""")
    check("guiHandleEvent ignores small proposal at x2",
          int(L.eval("#MOCK_LINES")) == 0)

    L.execute("""
MOCK_LINES = {}
MOCK_CLOCK = 215.0
U_mock.status = { started = "1", sync = "ok", speed = "2", speed_seq = "4" }
package.loaded["mpfever_sf_gui_event"]("trackBuilder", "builder.proposalPrepareForApply", { { proposal = { addedSegments = { 1,2,3,4,5,6 }, addedNodes = { 1,2 } } } })
""")
    check("guiHandleEvent pauses large proposal at x2",
          int(L.eval("#MOCK_LINES")) == 1 and int(L.eval("MOCK_LINES[1].payload.speed")) == 0)

    print(f"\n{len(fails)} failure(s)" if fails else "\nall passed")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
