"""Offline tests for SwiftFever Auto-Remember Password & 1-Click Rejoin:
  - Static & security contract checks (zero backslash in Lua, no new bare T/Tf outside SF.applySession,
    no password keys in menu_state.txt, menu_req.txt password scrubbing, DPAPI IsProtected guard,
    Reporter.Redact.secret coverage, untouched review lines + SwiftConsumeQuickRejoin wiring,
    SwiftJoinSecrets.RunSelfTest() in SelfTest.RunSwiftProfile(), mpfever_menu.lua cardPlace/Rejoin hooks);
  - Lua 5.2 runtime checks via lupa (SF.menuText PL/FR/EN/fallback, SF.shortAddr, SF.hasSavedPassword,
    SF.rejoinBarPlace across 10 resolutions x standard/deluxe + old mode, SF.renderRejoinBar,
    SF.renderJoinPasswordRow).

Run: python tests/test_swift_rejoin.py
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
CONTENT = os.path.join(ROOT, "mod", "mpfever_1", "content")
SWIFT_LUA = os.path.join(CONTENT, "mpfever_swiftfever.lua")
MENU_LUA = os.path.join(CONTENT, "mpfever_menu.lua")
SECRETS_CS = os.path.join(ROOT, "launcher", "SwiftUi", "SwiftJoinSecrets.cs")
BRIDGE_CS = os.path.join(ROOT, "launcher", "SwiftUi", "SwiftRejoinBridge.cs")
MAINFORM_CS = os.path.join(ROOT, "launcher", "MainForm.cs")
REPORTER_CS = os.path.join(ROOT, "launcher", "Reporter.cs")
SELFTEST_CS = os.path.join(ROOT, "launcher", "SelfTest.cs")

fails = []


def check(name, cond, got=""):
    print(f"{'ok  ' if cond else 'FAIL'} {name}" + (f": {got}" if got != "" and not cond else ""))
    if not cond:
        fails.append(name)


def read_opt(path):
    if not os.path.isfile(path):
        return None
    with open(path, encoding="utf-8-sig") as f:
        return f.read().replace("\r\n", "\n")


def body(src, start, end_markers):
    if not src:
        return ""
    i = src.find(start)
    if i < 0:
        return ""
    j = -1
    for em in end_markers:
        k = src.find(em, i + len(start))
        if k >= 0 and (j < 0 or k < j):
            j = k
    return src[i:j] if j > i else src[i:]


def run_static_checks():
    sf_src = read_opt(SWIFT_LUA)
    menu_src = read_opt(MENU_LUA)
    secrets_src = read_opt(SECRETS_CS)
    bridge_src = read_opt(BRIDGE_CS)
    main_src = read_opt(MAINFORM_CS)
    reporter_src = read_opt(REPORTER_CS)
    selftest_src = read_opt(SELFTEST_CS)

    # 1. Zero backslash characters in Lua files (TF3 / Lua 5.2 safety)
    check("mpfever_swiftfever.lua: zero backslash characters",
          sf_src is not None and chr(92) not in sf_src)
    check("mpfever_menu.lua: zero backslash characters",
          menu_src is not None and chr(92) not in menu_src)

    # 2. SF.menuText used and no new bare T(/Tf( calls outside SF.applySession
    check("mpfever_swiftfever.lua defines SF.menuText",
          sf_src is not None and re.search(r"(?:function\s+SF\.menuText\b|SF\.menuText\s*=)", sf_src) is not None)
    if sf_src is not None:
        m_apply = re.search(r"^function\s+SF\.applySession\b.*?^end\b", sf_src, re.S | re.M)
        check("mpfever_swiftfever.lua contains SF.applySession block", m_apply is not None)
        if m_apply:
            outside = sf_src[:m_apply.start()] + "\n" + sf_src[m_apply.end():]
            outside_clean = re.sub(r"(?m)^\s*--.*$", "", outside)
            bare_calls = []
            for m in re.finditer(r"(?<![\w.])(?:C\.)?(?:T|Tf)\(\s*([\"'])(.*?)\1\s*,\s*([\"'])(.*?)\3", outside_clean):
                bare_calls.append(m.group(4))
            # Pre-existing helper calls before SF.applySession only reference keys already in lang.json
            allowed_preexisting = {"Host: %s", "In sync", "Out of sync", "host"}
            unexpected = [c for c in bare_calls if c not in allowed_preexisting]
            after_apply = re.sub(r"(?m)^\s*--.*$", "", sf_src[m_apply.end():])
            after_bare = re.findall(r"(?<![\w.])(?:C\.)?(?:T|Tf)\(", after_apply)
            check("mpfever_swiftfever.lua: zero bare T(/Tf( calls outside SF.applySession",
                  len(unexpected) == 0 and len(after_bare) == 0,
                  f"unexpected={unexpected}, after_apply={after_bare}")
    else:
        check("mpfever_swiftfever.lua: zero bare T(/Tf( calls outside SF.applySession", False, "file missing")

    # 3. Zero-Password-in-UI/State in MenuStatus() and SwiftMenuState()
    menu_status_src = body(main_src, "void MenuStatus()", ["void MenuLoop()", "void CheckMissingMods()"])
    check("MainForm.cs MenuStatus() calls SwiftMenuState(ms)",
          bool(menu_status_src) and "SwiftMenuState(ms)" in menu_status_src)

    check("launcher/SwiftUi/SwiftRejoinBridge.cs exists", bridge_src is not None)
    swift_menu_state_src = body(bridge_src, "void SwiftMenuState(", ["bool SwiftMenuRequest(", "void SwiftScrubMenuReqPassword(", "string SwiftResolveJoinPassword("])
    if not swift_menu_state_src and bridge_src:
        swift_menu_state_src = body(bridge_src, "SwiftMenuState(", ["\n        internal ", "\n        void ", "\n        bool ", "\n        string "])

    pw_key_pat = re.compile(r'\[\s*"(?:pw|password|sfpw|sfpassword)"\s*\]', re.I)
    check("MenuStatus() never writes password keys to menu_state.txt",
          bool(menu_status_src) and pw_key_pat.search(menu_status_src) is None)
    check("SwiftMenuState() never writes password keys to menu_state.txt",
          bool(swift_menu_state_src) and pw_key_pat.search(swift_menu_state_src) is None)
    check("SwiftMenuState() writes sfRejoinAddr, sfRejoinHasPw, sfSavedPwHosts, sfLastTab",
          bool(swift_menu_state_src)
          and all(f'"{k}"' in swift_menu_state_src for k in ("sfRejoinAddr", "sfRejoinHasPw", "sfSavedPwHosts", "sfLastTab")))

    # 4. SwiftScrubMenuReqPassword in SwiftRejoinBridge.cs and MenuLoop()
    menu_loop_src = body(main_src, "void MenuLoop()", ["void OnMenuRequest("])
    check("SwiftScrubMenuReqPassword exists in SwiftRejoinBridge.cs",
          bridge_src is not None and re.search(r"\bSwiftScrubMenuReqPassword\s*\(", bridge_src) is not None)
    check("MainForm.cs MenuLoop() calls SwiftScrubMenuReqPassword",
          bool(menu_loop_src) and "SwiftScrubMenuReqPassword" in menu_loop_src)

    # 5. SecretStore.IsProtected guard before saving swift.joinSecrets
    check("launcher/SwiftUi/SwiftJoinSecrets.cs exists", secrets_src is not None)
    has_is_protected = (secrets_src is not None
                        and "SecretStore.IsProtected" in secrets_src
                        and "swift.joinSecrets" in secrets_src
                        and re.search(r"SecretStore\.IsProtected\s*\(.*?(?:SaveSetting|SaveSecrets|JoinSecretsKey|\"swift\.joinSecrets\")",
                                      secrets_src, re.S) is not None)
    check("SwiftJoinSecrets.cs guards swift.joinSecrets persistence with SecretStore.IsProtected", has_is_protected)

    # 6. Reporter.cs Redact.secret covers swift\.joinSecrets
    check(r"Reporter.cs Redact.secret redacts swift\.joinSecrets",
          reporter_src is not None
          and re.search(r"Regex\s+secret\s*=\s*new\s+Regex\([^;]*swift\\\.joinSecrets", reporter_src) is not None)

    # 7. SwiftConsumeQuickRejoin wired above untouched review lines in MainForm.cs
    always_line = 'bool always = Environment.GetEnvironmentVariable("MPFEVER_REVIEWALWAYS") != "0";'
    review_line = 'if (review && (always || !JoinReviewClear()) && reviewAccepted != key)'
    idx_always = main_src.find(always_line) if main_src else -1
    check("MainForm.cs preserves untouched review lines",
          main_src is not None and idx_always >= 0 and review_line in main_src)
    check("MainForm.cs wires SwiftConsumeQuickRejoin immediately above untouched review lines",
          idx_always >= 0 and "SwiftConsumeQuickRejoin" in main_src[max(0, idx_always - 600):idx_always])

    # 8. SwiftJoinSecrets.RunSelfTest() in SelfTest.cs RunSwiftProfile()
    run_swift_src = body(selftest_src, "static bool RunSwiftProfile()", ["\n        static ", "\n    }\n"])
    check("SelfTest.cs RunSwiftProfile() invokes SwiftJoinSecrets.RunSelfTest()",
          bool(run_swift_src) and "SwiftJoinSecrets.RunSelfTest()" in run_swift_src)

    # 9. mpfever_menu.lua preserves cardPlace & FloatingLayoutChild mouseTransparent
    check("mpfever_menu.lua preserves local function cardPlace(how, deluxe)",
          menu_src is not None and re.search(r"^\tlocal function cardPlace\(how, deluxe\)\n.*?^\tend\n", menu_src, re.S | re.M) is not None)
    check("mpfever_menu.lua preserves FloatingLayoutChild mouseTransparent line",
          menu_src is not None and "FloatingLayoutChild{ h = place.h, v = place.v, item = builtin.Component{ mouseTransparent = true, " in menu_src)

    # 10. mpfever_menu.lua wires sf_rejoin, sf_forgetpw, pwGen, skipInitialLeave, and nil-SF fallback
    check("mpfever_menu.lua wires sf_rejoin", menu_src is not None and "sf_rejoin" in menu_src)
    check("mpfever_menu.lua wires sf_forgetpw", menu_src is not None and "sf_forgetpw" in menu_src)
    check("mpfever_menu.lua wires pwGen", menu_src is not None and "pwGen" in menu_src)
    check("mpfever_menu.lua wires skipInitialLeave", menu_src is not None and "skipInitialLeave" in menu_src)
    check("mpfever_menu.lua guards SF usage with clean fallback when SF is nil",
          menu_src is not None
          and re.search(r'pcall\([^)]*mpfever_swiftfever(?:\.lua)?["\']\)', menu_src) is not None
          and re.search(r'(?:SF\s+and\s+SF\.renderRejoinBar|if\s+SF\b[^\n]*renderRejoinBar)', menu_src) is not None
          and re.search(r'(?:SF\s+and\s+SF\.renderJoinPasswordRow|if\s+SF\b[^\n]*renderJoinPasswordRow)', menu_src) is not None)

    return sf_src, menu_src


def run_lua_checks(lupa, sf_src, menu_src):
    if sf_src is None or menu_src is None:
        check("Lua files present for runtime checks", False)
        return

    L = lupa.LuaRuntime(unpack_returned_tuples=True)
    L.execute("""
ENV = {}
MOCK_CLOCK = 100.0
os.getenv = function(k) return ENV[k] end
os.clock = function() return MOCK_CLOCK end
package = package or { loaded = {} }
package.loaded = package.loaded or {}
SF = (function()
""" + sf_src + """
end)()
""")

    check("mpfever_swiftfever.lua loads cleanly in Lua 5.2", bool(L.eval("type(SF) == 'table'")))

    # 1. SF.menuText for pl, fr, en, and unknown fallback (de -> en)
    has_menu_text = bool(L.eval("type(SF.menuText) == 'function'"))
    check("SF.menuText is exported as a function", has_menu_text)
    if has_menu_text:
        probe_keys = [
            "rejoin", "rejoin_tip", "rejoin_tip_pw", "rejoinTip",
            "saved_pw_placeholder", "pwSaved", "pw_saved", "savedPw",
            "forget_pw", "forget_pw_tip", "forget", "forgetTip",
        ]
        matched_keys = []
        distinct_lang_key = False
        for k in probe_keys:
            en_v = L.eval(f'SF.menuText("en", "{k}")')
            fr_v = L.eval(f'SF.menuText("fr", "{k}")')
            pl_v = L.eval(f'SF.menuText("pl", "{k}")')
            de_v = L.eval(f'SF.menuText("de", "{k}")')
            if isinstance(en_v, str) and en_v != "" and en_v != k:
                matched_keys.append(k)
                if de_v != en_v:
                    check(f"SF.menuText('de', '{k}') falls back to 'en'", False, f"de={de_v!r}, en={en_v!r}")
                if isinstance(pl_v, str) and isinstance(fr_v, str) and pl_v != "" and fr_v != "" and (pl_v != en_v or fr_v != en_v):
                    distinct_lang_key = True
        check("SF.menuText translates pl/fr/en and falls back unknown 'de' -> 'en'",
              len(matched_keys) >= 1 and distinct_lang_key,
              f"matched_keys={matched_keys}, distinct={distinct_lang_key}")

    # 2. SF.shortAddr
    short_cases = [
        ("1.2.3.4:28090", None, "1.2.3.4"),
        ("1.2.3.4:28095", None, "1.2.3.4:28095"),
        ("[2001:db8::1]:28090", None, "2001:db8::1"),
        ("steam:76561198000000000,192.168.1.5:28090", None, "192.168.1.5"),
    ]
    for addr, max_len, expected in short_cases:
        got = L.eval(f'SF.shortAddr("{addr}")') if max_len is None else L.eval(f'SF.shortAddr("{addr}", {max_len})')
        check(f"SF.shortAddr({addr!r}) == {expected!r}", got == expected, repr(got))

    trunc = L.eval('SF.shortAddr("very-long-dedicated-server.example.org:28090", 20)')
    check("SF.shortAddr truncates long host to <= 20 chars with ellipsis",
          isinstance(trunc, str) and len(trunc) <= 20 and (trunc.endswith("\u2026") or trunc.endswith("...")),
          repr(trunc))

    # 3. SF.hasSavedPassword
    pw_cases = [
        ("1.2.3.4", "1.2.3.4:28090", True),
        ("[2001:0db8::1]:28090", "[2001:db8::1]:28090", True),
        ("2001:db8::1", "[2001:db8::1]:28090", True),
        ("Host.Example.COM", "host.example.com:28090", True),
        ("steam:76561198000000000,1.2.3.4:28090", "steam:76561198000000000", True),
        ("9.9.9.9", "1.2.3.4:28090", False),
        ("", "1.2.3.4:28090", False),
    ]
    for addr, saved, expected in pw_cases:
        got = bool(L.eval(f'SF.hasSavedPassword("{addr}", "{saved}")'))
        check(f"SF.hasSavedPassword({addr!r}, {saved!r}) == {expected}", got is expected, repr(got))

    # 4. SF.rejoinBarPlace geometry across 10 resolutions x (False, True) deluxe + old mode
    m = re.search(r"^\tlocal function cardPlace\(how, deluxe\)\n.*?^\tend\n", menu_src, re.S | re.M)
    check("cardPlace extracted from mpfever_menu.lua", m is not None)
    if m:
        L.execute(m.group(0).replace("local function cardPlace", "function cardPlace", 1))
        card_place_lua = L.eval("function(how, deluxe) local p = cardPlace(how, deluxe) return p.h, p.v, p.padding[1], p.padding[2], p.padding[3], p.padding[4] end")
        bar_place_lua = L.eval("""function(how, deluxe)
            local p = SF.rejoinBarPlace(how, deluxe)
            return p.h, p.v, p.padding[1], p.padding[2], p.padding[3], p.padding[4], p.w or p.width, p.height or p.bh or p.barH
        end""")

        MARGIN = 5
        ROWS_W = 1205
        ROW_H = 324
        CARD_W, CARD_H = 316, 181

        def logo_block(deluxe):
            return -18 + (297.5 if deluxe else 272) + (36 if deluxe else 28)

        def rect_overlap(a, b):
            return a[0] < b[2] and b[0] < a[2] and a[1] < b[3] and b[1] < a[3]

        def compute_layout(sw, sh, deluxe, how=None):
            s = min(sw / 1920, sh / 1080)
            W, H = sw / s, sh / s
            ch, cv, cpt, cpr, cpb, cpl = card_place_lua(how, deluxe)
            ciw, cih = cpl + CARD_W + 2 * MARGIN + cpr, cpt + CARD_H + 2 * MARGIN + cpb
            cx = ch * (W - ciw) if ch >= 0 else 0
            cy = cv * (H - cih) if cv >= 0 else 0
            card = (cx + cpl + MARGIN, cy + cpt + MARGIN, cx + cpl + MARGIN + CARD_W, cy + cpt + MARGIN + CARD_H)

            bh_v, bv, bpt, bpr, bpb, bpl, bw_opt, bh_opt = bar_place_lua(how, deluxe)
            bar_w = bw_opt if bw_opt is not None else 316
            bar_h = bh_opt if bh_opt is not None else ((66.5 - 5 - bpb) if how != "old" else 48)
            biw, bih = bpl + bar_w + bpr, bpt + bar_h + bpb
            bx = bh_v * (W - biw) if bh_v >= 0 else 0
            by = bv * (H - bih) if bv >= 0 else 0
            bar = (bx + bpl, by + bpt, bx + bpl + bar_w, by + bpt + bar_h)

            block_h = logo_block(deluxe) + 2 * ROW_H
            top = (H - block_h) / 2
            gx = (W - ROWS_W) / 2
            grid_top = top + logo_block(deluxe)
            grid = (gx + MARGIN, grid_top + MARGIN, gx + ROWS_W - MARGIN, grid_top + 2 * ROW_H - MARGIN)
            bar_l = (W - 1698) / 2
            others = {
                "Multiplayer card": card,
                "game cards grid": grid,
                "top bar left": (bar_l, 48, bar_l + 360, 48 + 54 + 2 * 26 + 40),
                "top bar buttons": (bar_l + 1698 - 320, 48, bar_l + 1698, 48 + 54),
                "version line": (W - 260, H - 48, W, H),
                "logo": ((W - 676) / 2, top - 18, (W + 676) / 2, top - 18 + (297.5 if deluxe else 272)),
            }
            return W, H, card, bar, others

        SCREENS = [
            (1280, 720), (1600, 900), (1920, 1080), (2560, 1440), (1920, 1200),
            (2560, 1080), (3440, 1440), (5120, 1440), (5120, 1334), (1280, 1024),
        ]
        for sw, sh in SCREENS:
            for deluxe in (False, True):
                W, H, card, bar, others = compute_layout(sw, sh, deluxe)
                inside = bar[0] >= 16 and bar[1] >= 16 and bar[2] <= W - 16 and bar[3] <= H - 16
                aligned_x = abs(bar[0] - card[0]) < 0.01 and abs(bar[2] - card[2]) < 0.01
                gap_y = abs(bar[1] - card[3] - 10) < 0.01
                hits = [n for n, r in others.items() if rect_overlap(bar, r)]
                sane_h = 36 <= (bar[3] - bar[1]) <= 60
                tag = f"{sw}x{sh}{' deluxe' if deluxe else ''}"
                check(f"SF.rejoinBarPlace {tag}: inside screen, aligned under card (gap 10), zero overlap",
                      inside and aligned_x and gap_y and not hits and sane_h,
                      f"bar={bar} card={card} W={W:.1f} H={H:.1f} hits={hits}")

        _, _, _, old_bar, _ = compute_layout(1920, 1080, False, "old")
        check("SF.rejoinBarPlace('old') at 1920x1080 sits at (29, 292)",
              abs(old_bar[0] - 29) < 0.01 and abs(old_bar[1] - 292) < 0.01,
              repr(old_bar[:2]))

    # 5. SF.renderRejoinBar and SF.renderJoinPasswordRow
    L.execute("""
local function mkNode(kind)
  return function(t)
    t = t or {}
    t._kind = kind
    return t
  end
end
MOCK_BUILTIN = {
  FloatingLayoutChild = mkNode("FloatingLayoutChild"),
  Component = mkNode("Component"),
  BoxLayout = mkNode("BoxLayout"),
  Button = mkNode("Button"),
  TextView = mkNode("TextView"),
  ImageView = mkNode("ImageView"),
  TextInputField = mkNode("TextInputField"),
  type = {
    Orientation = { Horizontal = 1, Vertical = 2 },
    ImageViewScaling = { AutoFit = 1 },
  },
}
MOCK_STYLE = function(t) return t or {} end
MOCK_BOX = function(orientation, children, class, st)
  return MOCK_BUILTIN.Component{
    meta = { class = class, styleSheet = st and MOCK_STYLE(st) or nil },
    layout = MOCK_BUILTIN.BoxLayout{ orientation = orientation, children = children },
  }
end
MOCK_TEXT = function(s, class, width)
  return MOCK_BUILTIN.TextView{ meta = { class = class or "font-scale-body" }, text = s, width = width }
end
MOCK_ICON = function(path, size)
  return MOCK_BUILTIN.ImageView{ meta = { styleSheet = MOCK_STYLE{ size = { size or 24, size or 24 } } }, path = path }
end
MOCK_GAP = function(w, h)
  return MOCK_BUILTIN.Component{ meta = { styleSheet = MOCK_STYLE{ size = { w or 1, h or 1 } } } }
end
MOCK_BUTTON = function(label, onClick, opts)
  opts = opts or {}
  local content = {}
  if opts.icon then content[#content + 1] = MOCK_ICON(opts.icon) end
  content[#content + 1] = MOCK_TEXT(label, opts.font or "font-scale-title-4")
  return MOCK_BUILTIN.Button{
    meta = { class = opts.primary and "primary" or "secondary", enabled = opts.enabled ~= false, tooltip = opts.tooltip },
    content = MOCK_BOX(1, content),
    onClick = onClick,
  }
end
MOCK_INPUT = function(value, placeholder, onTyping, width, extraMeta)
  local m = { class = "font-scale-title-4", styleSheet = MOCK_STYLE{ size = { width or 420, 34 } } }
  if type(extraMeta) == "table" then for k, v in pairs(extraMeta) do m[k] = v end end
  return MOCK_BUILTIN.TextInputField{ meta = m, placeholderText = placeholder, value = value, onTyping = onTyping }
end

function TREE_HAS_STR(node, needle, seen)
  seen = seen or {}
  if type(node) == "string" then return node:find(needle, 1, true) ~= nil end
  if type(node) ~= "table" or seen[node] then return false end
  seen[node] = true
  for k, v in pairs(node) do
    if TREE_HAS_STR(k, needle, seen) or TREE_HAS_STR(v, needle, seen) then return true end
  end
  return false
end

function TREE_FIND_KIND(node, kind, out, seen)
  out = out or {}
  seen = seen or {}
  if type(node) ~= "table" or seen[node] then return out end
  seen[node] = true
  if node._kind == kind then out[#out + 1] = node end
  for _, v in pairs(node) do
    if type(v) == "table" then TREE_FIND_KIND(v, kind, out, seen) end
  end
  return out
end
""")

    L.execute("""
REJOIN_EMPTY = SF.renderRejoinBar({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, icon = MOCK_ICON, gap = MOCK_GAP, button = MOCK_BUTTON,
  addr = "", hasPw = true, lang = "en", langCode = "en", place = SF.rejoinBarPlace(nil, false), onClick = function() end, onRejoin = function() end,
})
ENV.MPFEVER_SWIFTUI = "0"
REJOIN_DISABLED = SF.renderRejoinBar({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, icon = MOCK_ICON, gap = MOCK_GAP, button = MOCK_BUTTON,
  addr = "1.2.3.4:28090", hasPw = true, lang = "en", langCode = "en", place = SF.rejoinBarPlace(nil, false), onClick = function() end, onRejoin = function() end,
})
ENV.MPFEVER_SWIFTUI = nil
REJOIN_LOCK = SF.renderRejoinBar({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, icon = MOCK_ICON, gap = MOCK_GAP, button = MOCK_BUTTON,
  addr = "1.2.3.4:28090", hasPw = true, lang = "en", langCode = "en", place = SF.rejoinBarPlace(nil, false), onClick = function() end, onRejoin = function() end,
})
REJOIN_NOLOCK = SF.renderRejoinBar({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, icon = MOCK_ICON, gap = MOCK_GAP, button = MOCK_BUTTON,
  addr = "1.2.3.4:28090", hasPw = false, lang = "en", langCode = "en", place = SF.rejoinBarPlace(nil, false), onClick = function() end, onRejoin = function() end,
})
""")

    check("SF.renderRejoinBar returns nil when addr == ''", L.eval("REJOIN_EMPTY == nil"))
    check("SF.renderRejoinBar returns nil when ENV.MPFEVER_SWIFTUI == '0'", L.eval("REJOIN_DISABLED == nil"))
    check("SF.renderRejoinBar sets mouseTransparent = true on wrapper Component",
          bool(L.eval("(function() if type(REJOIN_LOCK) ~= 'table' then return false end local w = (REJOIN_LOCK._kind == 'FloatingLayoutChild') and REJOIN_LOCK.item or REJOIN_LOCK; return type(w) == 'table' and w._kind == 'Component' and w.mouseTransparent == true end)()")))
    check("SF.renderRejoinBar includes lock.tga when hasPw == true",
          bool(L.eval("TREE_HAS_STR(REJOIN_LOCK, 'lock.tga')")))
    check("SF.renderRejoinBar omits lock.tga when hasPw == false",
          not bool(L.eval("TREE_HAS_STR(REJOIN_NOLOCK, 'lock.tga')")))

    L.execute("""
FORGET_COUNT = 0
PW_SAVED = SF.renderJoinPasswordRow({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, button = MOCK_BUTTON, input = MOCK_INPUT, gap = MOCK_GAP,
  H = 1, T = function(fr, en) return en end,
  addr = "1.2.3.4", savedHosts = "1.2.3.4:28090", password = "", pwGen = 7, width = 420, formW = 420, lang = "en", langCode = "en",
  busy = false, defaultPlaceholder = "only if the server has one", placeholder = "only if the server has one",
  onTyping = function() end, onForget = function() FORGET_COUNT = FORGET_COUNT + 1 end,
})
PW_UNSAVED = SF.renderJoinPasswordRow({
  builtin = MOCK_BUILTIN, style = MOCK_STYLE, box = MOCK_BOX, text = MOCK_TEXT, button = MOCK_BUTTON, input = MOCK_INPUT, gap = MOCK_GAP,
  H = 1, T = function(fr, en) return en end,
  addr = "9.9.9.9", savedHosts = "1.2.3.4:28090", password = "", pwGen = 8, width = 420, formW = 420, lang = "en", langCode = "en",
  busy = false, defaultPlaceholder = "only if the server has one", placeholder = "only if the server has one",
  onTyping = function() end, onForget = function() FORGET_COUNT = FORGET_COUNT + 1 end,
})
""")

    check("SF.renderJoinPasswordRow uses saved-password placeholder + Forget button when host matches savedHosts",
          bool(L.eval("""(function()
            local ins = TREE_FIND_KIND(PW_SAVED, 'TextInputField')
            local btns = TREE_FIND_KIND(PW_SAVED, 'Button')
            if #ins ~= 1 or #btns ~= 1 then return false end
            local ph = ins[1].placeholderText
            local lk = ins[1].meta and ins[1].meta.localKey
            if type(ph) ~= 'string' or ph == '' or ph == 'only if the server has one' then return false end
            if type(lk) ~= 'string' or not lk:find('7', 1, true) then return false end
            if type(btns[1].onClick) == 'function' then btns[1].onClick() end
            return FORGET_COUNT == 1
          end)()""")))
    check("SF.renderJoinPasswordRow omits Forget button and keeps default placeholder when host does not match savedHosts",
          bool(L.eval("""(function()
            local ins = TREE_FIND_KIND(PW_UNSAVED, 'TextInputField')
            local btns = TREE_FIND_KIND(PW_UNSAVED, 'Button')
            if #ins ~= 1 or #btns ~= 0 then return false end
            local lk = ins[1].meta and ins[1].meta.localKey
            return type(lk) == 'string' and lk:find('8', 1, true) ~= nil and ins[1].placeholderText == 'only if the server has one'
          end)()""")))


def main():
    sf_src, menu_src = run_static_checks()
    try:
        import lupa.lua52 as lupa
    except ImportError:
        print("lupa is not installed (pip install lupa): test skipped")
        sys.exit(1 if fails else 0)

    run_lua_checks(lupa, sf_src, menu_src)
    print(f"\n{len(fails)} failure(s)" if fails else "\nall passed")
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
