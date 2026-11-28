"""Offline test of the SwiftFever performance profiles (Vanilla / Relaxed / Swift):
  - R.hashFast fast-pulse mode in mpfever_refs.lua (counts, stations, lines only; zero heavy component reads);
  - MPFEVER_VEH_LIGHT=1 lightweight vehicles hash in mpfever_refs.lua (no MOVE_PATH dumpFn call, deterministic signature);
  - Upstream default compatibility when MPFEVER_SWIFT_PROFILE / MPFEVER_VEH_LIGHT / R.hashFast are unset or vanilla;
  - 9-group structural rotation in simHash (mpfever_bridge.script.lua) under relaxed / swift / legacy MPFEVER_PRIVATE_FAST=1 with R.hashAuditN;
  - costWarn thresholds (0.12 vanilla, 0.25 relaxed, 0.35 swift) in simHash;
  - SIM.townClose non-zero al/ar terrain alignment relaxation in swift mode only;
  - Launcher wiring: Updater.Repo, SwiftProfiles, Core.cs ApplySwiftEnv/GetWorkingSetMb, Options.cs, MainForm, SelfTest.

Run: python tests/test_swift.py
"""
import os
import re
import sys

try:
    import lupa.lua52 as lupa
except ImportError:
    print("lupa is not installed (pip install lupa): test skipped")
    sys.exit(0)

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
REFS = os.path.join(ROOT, "mod", "mpfever_1", "content", "mpfever_refs.lua")
BRIDGE = os.path.join(ROOT, "mod", "mpfever_1", "content", "mpfever_bridge.script.lua")
CORE = os.path.join(ROOT, "launcher", "Core.cs")
OPTIONS = os.path.join(ROOT, "launcher", "Options.cs")
SWIFT_PROFILES = os.path.join(ROOT, "launcher", "SwiftUi", "SwiftProfiles.cs")
MAINFORM = os.path.join(ROOT, "launcher", "MainForm.cs")
UPDATER = os.path.join(ROOT, "launcher", "Updater.cs")
SELFTEST = os.path.join(ROOT, "launcher", "SelfTest.cs")

fails = []


def check(name, cond, got=""):
    print(f"{'ok  ' if cond else 'FAIL'} {name}" + (f": {got}" if got != "" and not cond else ""))
    if not cond:
        fails.append(name)


def read(path):
    return open(path, encoding="utf-8-sig").read().replace("\r\n", "\n")


MOCK = r"""
ENV = {}
os.getenv = function(k) return ENV[k] end

COMP_READS = {}
DUMP_CALLS = 0

ENTITIES = {
  CONSTRUCTION = { 101, 102 },
  BASE_EDGE = { 201, 202, 203 },
  TRANSPORT_VEHICLE = { 301, 302 },
  TOWN_BUILDING = { 401 },
  STATION = { 501, 502 },
  STATION_GROUP = { 601 },
  LINE = { 701 },
  SIM_PERSON = { 801, 802, 803, 804 },
}

VEHICLES = {
  [301] = { state = 1, stopIndex = 2, line = 701, userStopped = false, sellOnArrival = false },
  [302] = { state = 0, stopIndex = 0, line = -1, userStopped = true, sellOnArrival = false },
}

MOVE_PATHS = {
  [301] = { dyn = { pos = 42, speed = 12 } },
}

NAMES = {
  [501] = "Warszawa",
  [502] = "Krakow",
  [601] = "Warszawa Centralna",
  [701] = "IC 1",
  [301] = "EP09-1",
  [302] = "EU07-2",
}

LINES = {
  [701] = { stops = {} },
}

NODES = { [1] = { x = 0, y = 0, z = 0 }, [2] = { x = 10, y = 20, z = 0 } }
EDGES = {
  [201] = { node0 = 1, node1 = 2, roadTemplate = "r", roadStyle = 1, roadType = 0, type = 0, typeIndex = -1, distance = 10, edgeDecorations = {}, laneConfigs = {} },
  [202] = { node0 = 1, node1 = 2, roadTemplate = "r", roadStyle = 1, roadType = 0, type = 0, typeIndex = -1, distance = 20, edgeDecorations = {}, laneConfigs = {} },
  [203] = { node0 = 1, node1 = 2, roadTemplate = "r", roadStyle = 1, roadType = 0, type = 0, typeIndex = -1, distance = 30, edgeDecorations = {}, laneConfigs = {} },
}
CONSTRUCTIONS = {
  [101] = { fileName = "station/rail.con", transf = { 1,0,0,0, 0,1,0,0, 0,0,1,0, 10,20,0,1 }, params = {} },
  [102] = { fileName = "depot/rail.con", transf = { 1,0,0,0, 0,1,0,0, 0,0,1,0, 30,40,0,1 }, params = {} },
}

local ctNames = {
  CONSTRUCTION = "CONSTRUCTION",
  BASE_EDGE = "BASE_EDGE",
  BASE_NODE = "BASE_NODE",
  BASE_NODE_CONFIG = "BASE_NODE_CONFIG",
  TRANSPORT_VEHICLE = "TRANSPORT_VEHICLE",
  MOVE_PATH = "MOVE_PATH",
  TOWN_BUILDING = "TOWN_BUILDING",
  SIM_PERSON = "SIM_PERSON",
  STATION = "STATION",
  STATION_GROUP = "STATION_GROUP",
  LINE = "LINE",
  NAME = "NAME",
  TICK_EPOCH = "TICK_EPOCH",
  EDGE_OBJECT = "EDGE_OBJECT",
}

api = {
  type = { ComponentType = ctNames },
  engine = {
    entityExists = function(e) return true end,
    getComponent = function(e, ct)
      COMP_READS[ct] = (COMP_READS[ct] or 0) + 1
      if ct == "TRANSPORT_VEHICLE" then return VEHICLES[e] end
      if ct == "MOVE_PATH" then return MOVE_PATHS[e] end
      if ct == "NAME" then return NAMES[e] and { name = NAMES[e] } or nil end
      if ct == "LINE" then return LINES[e] end
      if ct == "BASE_EDGE" then return EDGES[e] end
      if ct == "BASE_NODE" then return NODES[e] and { position = NODES[e] } or nil end
      if ct == "CONSTRUCTION" then return CONSTRUCTIONS[e] end
      return nil
    end,
    forEachEntityWithComponent = function(fn, ct)
      for _, e in ipairs(ENTITIES[ct] or {}) do fn(e) end
    end,
    system = {
      lineSystem = { getLines = function() return ENTITIES.LINE end },
      streetSystem = { getEdgeObject2EdgeMap = function() return {} end },
    },
  },
}

function HS(seed, s)
  local h = seed or 5381
  for i = 1, #s do h = (h * 33 + s:byte(i)) % 4294967296 end
  return h
end

function DUMP(v)
  DUMP_CALLS = DUMP_CALLS + 1
  if type(v) == "table" then
    return "pos=" .. tostring(v.pos) .. ",spd=" .. tostring(v.speed)
  end
  return tostring(v)
end
"""


def make_refs_env():
    L = lupa.LuaRuntime(unpack_returned_tuples=True)
    L.execute(MOCK)
    refs_src = read(REFS)
    L.execute("R = (function()\n" + refs_src + "\nend)()")
    L.execute("R.allEdges = function() return ENTITIES.BASE_EDGE end")
    L.execute("R.allNodes = function() return { 1, 2 } end")
    L.execute("R.tickEpochsOn = function() return true end")
    return L


def main():
    # 1. Fast Pulse mode (R.hashFast = true)
    L = make_refs_env()
    for profile in ("relaxed", "swift"):
        L.execute(f"ENV.MPFEVER_SWIFT_PROFILE = '{profile}'; R.hashFast = true; COMP_READS = {{}}; DUMP_CALLS = 0")
        keys = L.eval("(function() local p = R.contentHash(HS, DUMP); local t = {}; for k in pairs(p) do t[#t+1] = k end; table.sort(t); return table.concat(t, ',') end)()")
        check(f"Fast Pulse ({profile}): R.contentHash returns only counts,lines,stations", keys == "counts,lines,stations", keys)

    counts = L.eval("R.contentHash(HS, DUMP).counts")
    check("Fast Pulse: counts matches entity totals (2/3/2/1/2/1)", counts == "2/3/2/1/2/1", counts)

    L.execute("COMP_READS = {}; DUMP_CALLS = 0; R.contentHash(HS, DUMP)")
    heavy_reads = {
        k: int(L.eval(f"COMP_READS.{k} or 0"))
        for k in ("BASE_EDGE", "MOVE_PATH", "BASE_NODE_CONFIG", "CONSTRUCTION", "TOWN_BUILDING", "SIM_PERSON")
    }
    check("Fast Pulse: zero heavy component reads", all(v == 0 for v in heavy_reads.values()), str(heavy_reads))
    check("Fast Pulse: zero dumpFn calls", int(L.eval("DUMP_CALLS")) == 0)

    L.execute("ENTITIES.CONSTRUCTION[#ENTITIES.CONSTRUCTION + 1] = 103")
    counts2 = L.eval("R.contentHash(HS, DUMP).counts")
    check("Fast Pulse: counts detects new construction", counts2 == "3/3/2/1/2/1", counts2)

    # 2. Lightweight vehicles hash (MPFEVER_VEH_LIGHT=1)
    L2 = make_refs_env()
    L2.execute("ENV.MPFEVER_VEH_LIGHT = '1'; R.hashFast = nil; COMP_READS = {}; DUMP_CALLS = 0")
    v1 = L2.eval("R.contentHash(HS, DUMP).vehicles")
    v1_again = L2.eval("R.contentHash(HS, DUMP).vehicles")
    check("MPFEVER_VEH_LIGHT=1: deterministic vehicles signature", v1 == v1_again and v1.startswith("2/"), v1)
    check("MPFEVER_VEH_LIGHT=1: does not read MOVE_PATH", int(L2.eval("COMP_READS.MOVE_PATH or 0")) == 0)
    check("MPFEVER_VEH_LIGHT=1: does not call dumpFn for vehicles", int(L2.eval("DUMP_CALLS")) == 0)

    L2.execute("VEHICLES[301].stopIndex = 3")
    v2 = L2.eval("R.contentHash(HS, DUMP).vehicles")
    check("MPFEVER_VEH_LIGHT=1: detects stopIndex change", v2 != v1, f"{v1} vs {v2}")

    # 3. Upstream default behavior (vanilla / unset, no MPFEVER_VEH_LIGHT)
    L3 = make_refs_env()
    L3.execute("ENV = { MPFEVER_SWIFT_PROFILE = 'vanilla' }; R.hashFast = nil; COMP_READS = {}; DUMP_CALLS = 0")
    p3_has_counts = L3.eval("R.contentHash(HS, DUMP).counts ~= nil")
    check("Vanilla/upstream default: counts part absent when R.hashFast is nil", not p3_has_counts)
    check("Vanilla/upstream default: MOVE_PATH read for vehicles", int(L3.eval("COMP_READS.MOVE_PATH or 0")) > 0)
    check("Vanilla/upstream default: dumpFn called for MOVE_PATH.dyn", int(L3.eval("DUMP_CALLS")) > 0)

    # 4. simHash 9-group rotation & costWarn thresholds
    br = read(BRIDGE)
    sh = br[br.index("local function simHash(terrainSig, reg, n, buildIds, at)"):]
    a = sh.index('\tlocal rot = os.getenv("MPFEVER_HASHROT")')
    b = sh.index("\t-- ((0.7.13) the check's number, for the persons' digest")
    rotcode = sh[a:b]

    L4 = lupa.LuaRuntime(unpack_returned_tuples=True)
    L4.execute("ENV = {}; os.getenv = function(k) return ENV[k] end; R = {}")
    L4.execute("ROT = function(n) " + rotcode + " return R.hashSkip end")

    for label, env_lua in (
        ("MPFEVER_SWIFT_PROFILE='relaxed'", "ENV = { MPFEVER_SWIFT_PROFILE = 'relaxed' }"),
        ("MPFEVER_SWIFT_PROFILE='swift'", "ENV = { MPFEVER_SWIFT_PROFILE = 'swift' }"),
        ("legacy MPFEVER_PRIVATE_FAST='1'", "ENV = { MPFEVER_PRIVATE_FAST = '1' }"),
    ):
        L4.execute(env_lua)
        unskipped_by_audit = []
        for an in range(1, 10):
            L4.execute(f"R.hashAuditN = {an}; R.hashFast = nil")
            kept = L4.eval(f"(function() local s = ROT({an * 3}); local all = {{'conParams','edges','constructions','nodeConfigs','conParams2','edges2','owners','ages','vehicles','edgeObjects','townBuildings','persons'}}; local k = {{}}; for _, p in ipairs(all) do if not s[p] then k[#k+1] = p end end; return table.concat(k, ',') end)()")
            unskipped_by_audit.append(kept)
        check(f"Swift rotation ({label}): 9 distinct structural groups visited sequentially with R.hashAuditN",
              len(set(unskipped_by_audit)) == 9 and "vehicles" in unskipped_by_audit and "edgeObjects,townBuildings,persons" in unskipped_by_audit,
              str(unskipped_by_audit))

    for label, env_lua in (
        ("MPFEVER_SWIFT_PROFILE='vanilla'", "ENV = { MPFEVER_SWIFT_PROFILE = 'vanilla' }"),
        ("unset profile", "ENV = {}"),
    ):
        L4.execute(env_lua + "; R.hashAuditN = nil; R.hashFast = nil")
        up_skipped = L4.eval("(function() local s = ROT(1); return (s.vehicles and 'v' or '') .. (s.edgeObjects and 'e' or '') .. (s.townBuildings and 't' or '') .. (s.persons and 'p' or '') end)()")
        check(f"Upstream rotation ({label}): vehicles/edgeObjects/townBuildings/persons remain unrotated", up_skipped == "", up_skipped)

    # costWarn thresholds extracted directly from simHash
    m_sp = re.search(r'(\tlocal sp = os\.getenv\("MPFEVER_SWIFT_PROFILE"\).*?\tlocal swiftOn = [^\n]+)', sh, re.S)
    m_cw = re.search(r'(\tlocal costWarn = [^\n]+)', sh)
    check("simHash exposes sp/swiftOn and costWarn", m_sp is not None and m_cw is not None)
    if m_sp and m_cw:
        L4.execute("COSTWARN = function()\n" + m_sp.group(1) + "\n" + m_cw.group(1) + "\nreturn costWarn\nend")
        for label, env_lua, expected in (
            ("vanilla", "ENV = { MPFEVER_SWIFT_PROFILE = 'vanilla' }", 0.12),
            ("unset", "ENV = {}", 0.12),
            ("relaxed", "ENV = { MPFEVER_SWIFT_PROFILE = 'relaxed' }", 0.25),
            ("legacy MPFEVER_PRIVATE_FAST='1'", "ENV = { MPFEVER_PRIVATE_FAST = '1' }", 0.25),
            ("swift", "ENV = { MPFEVER_SWIFT_PROFILE = 'swift' }", 0.35),
        ):
            L4.execute(env_lua)
            got = float(L4.eval("COSTWARN()"))
            check(f"costWarn ({label}) == {expected}", abs(got - expected) < 1e-9, got)

    # 5. SIM.townClose non-zero al/ar tolerance in swift profile
    m_tk = re.search(r'^SIM\.TOWNKEYS = [^\n]*\n', br, re.M)
    m_tc = re.search(r'^SIM\.townClose = function\(st, rc\)\n.*?^end\n', br, re.M | re.S)
    check("SIM.TOWNKEYS and SIM.townClose extracted cleanly", m_tk is not None and m_tc is not None)
    if m_tk and m_tc:
        L5 = lupa.LuaRuntime(unpack_returned_tuples=True)
        L5.execute("ENV = {}; os.getenv = function(k) return ENV[k] end; function log() end; SIM = {}\n" + m_tk.group(0) + m_tc.group(0))

        def town_diff(profile, exp_dict, got_dict):
            L5.execute(f"ENV = {{ MPFEVER_SWIFT_PROFILE = '{profile}' }}")
            exp_lua = ", ".join(f"{k} = {v}" for k, v in exp_dict.items())
            got_lua = ", ".join(f"{k} = {v}" for k, v in got_dict.items())
            return L5.eval(f"(function() local st = {{}}; SIM.townClose(st, {{ n = 1, uid = 'u', tok = 'k', at = 1, exp = {{ {exp_lua} }}, got = {{ {got_lua} }} }}); return st.townDiffs and st.townDiffs[1].why or nil end)()")

        # al: 8.418 vs 9.745 -> diff in vanilla and relaxed, nil in swift
        for prof in ("vanilla", "relaxed"):
            d = town_diff(prof, {"al": 8.418}, {"al": 9.745})
            check(f"SIM.townClose ({prof}): al 8.418 vs 9.745 flagged", d is not None and "al 8.418/9.745" in d, str(d))
        d_swift_al = town_diff("swift", {"al": 8.418}, {"al": 9.745})
        check("SIM.townClose (swift): al 8.418 vs 9.745 tolerated (nil)", d_swift_al is None, str(d_swift_al))

        # al: 0.000 vs 20.767 and 20.767 vs 0.000 -> diff in ALL 3 profiles
        for prof in ("vanilla", "relaxed", "swift"):
            d1 = town_diff(prof, {"al": 0.000}, {"al": 20.767})
            d2 = town_diff(prof, {"al": 20.767}, {"al": 0.000})
            check(f"SIM.townClose ({prof}): al 0.000 vs 20.767 flagged", d1 is not None and "al 0.000/20.767" in d1, str(d1))
            check(f"SIM.townClose ({prof}): al 20.767 vs 0.000 flagged", d2 is not None and "al 20.767/0.000" in d2, str(d2))

        # ar: 8.418 vs 9.745 -> diff in vanilla and relaxed, nil in swift
        for prof in ("vanilla", "relaxed"):
            d = town_diff(prof, {"ar": 8.418}, {"ar": 9.745})
            check(f"SIM.townClose ({prof}): ar 8.418 vs 9.745 flagged", d is not None and "ar 8.418/9.745" in d, str(d))
        d_swift_ar = town_diff("swift", {"ar": 8.418}, {"ar": 9.745})
        check("SIM.townClose (swift): ar 8.418 vs 9.745 tolerated (nil)", d_swift_ar is None, str(d_swift_ar))

        # tr: 1 vs 3 -> diff in ALL 3 profiles (only al/ar relaxed)
        for prof in ("vanilla", "relaxed", "swift"):
            d = town_diff(prof, {"tr": 1}, {"tr": 3})
            check(f"SIM.townClose ({prof}): tr 1 vs 3 flagged (only al/ar relaxed)", d is not None and "tr 1.000/3.000" in d, str(d))

    # 6. Launcher source wiring checks
    up = read(UPDATER)
    core = read(CORE)
    opt = read(OPTIONS)
    sp_cs = read(SWIFT_PROFILES)
    mf = read(MAINFORM)
    st = read(SELFTEST)
    check('Updater.Repo points to Dan1el-19/SwiftFever', 'public const string Repo = "Dan1el-19/SwiftFever";' in up)
    check("SwiftProfiles.cs defines SwiftProfileKind, SwiftProfileSpec, SwiftProfiles",
          "enum SwiftProfileKind { Vanilla, Relaxed, Swift }" in sp_cs
          and "class SwiftProfileSpec" in sp_cs
          and "class SwiftProfiles" in sp_cs
          and 'SettingKey = "swift.profile"' in sp_cs
          and 'EnvKey = "MPFEVER_SWIFT_PROFILE"' in sp_cs)
    check("Core.cs applies Swift env defaults in Launch and exposes GetWorkingSetMb",
          "ApplySwiftEnv(psi.EnvironmentVariables," in core
          and "ActiveSwiftProfileKey" in core
          and "SwiftModeActive =>" in core
          and "internal long GetWorkingSetMb()" in core)
    check("Options.cs wires SwiftProfiles into SessionPayload, ModFile, and OptionsDialog",
          "SwiftProfiles.EnvKey" in opt
          and "SwiftProfiles.Save" in opt
          and "SwiftProfiles.UiHeading()" in opt)
    check("MainForm.cs has RequestHashFast and DecideResync Option B",
          "void RequestHashFast()" in mf and "internal static string DecideResync(" in mf)
    check("SelfTest.cs runs RunSwiftProfile", "ok &= RunSwiftProfile();" in st and "static bool RunSwiftProfile()" in st)

    print(f"\n{len(fails)} failure(s)" if fails else "\nall passed")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
