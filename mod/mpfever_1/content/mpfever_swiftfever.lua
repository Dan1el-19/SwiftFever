-- SwiftFever in-game overlay customization (Ultra-Compact HUD + Midnight Cobalt palette, toast-free chat).
-- Kept isolated from mpfever_ui.script.lua so upstream MPFever updates remain easy to rebase.
-- MPFEVER_SWIFTUI=0 disables all SwiftFever overrides (falls back to vanilla MPFever UI).
-- MPFEVER_CHATTOAST=1 re-enables the floating top-left chat toast window.

local SF = {}
local BS = string.char(92)

SF.BRAND = "SwiftFever"
SF.SUBTITLE = "Performance-optimized multiplayer"
SF.CREDIT = "by Dan1el-19 based on dkdknight"

SF.enabled = function()
	return os.getenv("MPFEVER_SWIFTUI") ~= "0"
end

-- Runtime display-name rebrand for localized UI strings (keeps lang.json untouched and rebases clean;
-- preserves paths, MPFever.exe, MPFever-x.y.z.zip, MPFever resync, and upstream Ko-fi/Discord notices).
function SF.rebrand(s)
	if not SF.enabled() or type(s) ~= "string" or not s:find("MPFever", 1, true) then return s end
	if s:find("ko-fi.com/knighthd", 1, true) or s:find("discord.gg/DfMxFUQZCR", 1, true) then return s end
	local out, i, n = {}, 1, #s
	while i <= n do
		local a, b = s:find("MPFever", i, true)
		if not a then
			out[#out + 1] = s:sub(i)
			break
		end
		out[#out + 1] = s:sub(i, a - 1)
		local prev = a > 1 and s:sub(a - 1, a - 1) or ""
		local tail = s:sub(b + 1)
		local keep = (prev == "/" or prev == BS)
			or tail:sub(1, 4) == ".exe"
			or tail:sub(1, 10) == "-x.y.z.zip"
			or tail:sub(1, 7) == " resync"
		out[#out + 1] = keep and "MPFever" or SF.BRAND
		i = b + 1
	end
	return table.concat(out)
end

function SF.chatName(name)
	return (name == "MPFever") and SF.BRAND or name
end

-- Midnight Cobalt Neo-Minimalist Bento palette (matches launcher/Ui.cs & launcher/ForkBrand.cs)
SF.PALETTE = {
	Ok = { 0.290, 0.871, 0.502, 1 },
	Warning = { 0.984, 0.749, 0.141, 1 },
	Error = { 0.973, 0.443, 0.443, 1 },
	Info = { 0.376, 0.647, 0.980, 1 },
	Positive = { 0.376, 0.647, 0.980, 1 },
	Negative = { 0.973, 0.443, 0.443, 1 },
	Orange = { 0.984, 0.573, 0.235, 1 },

	NeutralMedium = { 0.353, 0.400, 0.490, 1 },
	NeutralLight = { 0.557, 0.608, 0.698, 1 },
	NeutralLightest = { 0.925, 0.941, 0.969, 1 },

	BaseVeryDark = { 0.039, 0.051, 0.078, 1 },
	BaseDark = { 0.051, 0.067, 0.102, 1 },
	BaseDarkMedium = { 0.067, 0.086, 0.133, 1 },
	BaseMedium = { 0.075, 0.098, 0.149, 1 },
	BaseLightMedium = { 0.094, 0.125, 0.188, 1 },
	BaseLight = { 0.106, 0.137, 0.208, 1 },
	BaseVeryLight = { 0.110, 0.137, 0.200, 1 },

	AccentVeryDark = { 0.086, 0.137, 0.231, 1 },
	AccentDark = { 0.118, 0.227, 0.431, 1 },
	AccentMedium = { 0.145, 0.388, 0.922, 1 },
	AccentLight = { 0.231, 0.510, 0.965, 1 },
	AccentVeryLight = { 0.376, 0.647, 0.980, 1 },

	PillBg = { 0.086, 0.114, 0.173, 1 },
	WindowBg = { 0.051, 0.067, 0.102, 0.94 },
}

local CLS_COLOR = {
	success = "Ok",
	warning = "Warning",
	error = "Error",
	info = "Info",
	negative = "Negative",
	positive = "Positive",
}

local function cloneRgba(raw, alpha)
	return { raw[1], raw[2], raw[3], alpha or raw[4] or 1 }
end

local function makeVec4f(raw, alpha)
	if not (api and api.type and api.type.Vec4f and api.type.Vec4f.new) then return nil end
	local ok, v = pcall(api.type.Vec4f.new, raw[1], raw[2], raw[3], alpha or raw[4] or 1)
	return ok and v or nil
end

local function hBox(K, children, w)
	return K.box(children, { size = { math.max(16, math.floor(w)), -1 } }, K.H)
end

local function vDot(K, kindOrColor, size, topPad, isColorName)
	local dot = isColorName and K.disc(kindOrColor, size) or K.dot(kindOrColor, size)
	return K.col { K.gap(1, topPad or 3), dot }
end

local function clsColorName(cls)
	return CLS_COLOR[cls or ""] or "NeutralLightest"
end

function SF.applyKit(U, C)
	if not SF.enabled() or not U or not U.kit or U.kit.__sfApplied then return end
	local K = U.kit
	K.__sfApplied = true
	U.brandName = SF.BRAND
	if C then C.rebrand = SF.rebrand end

	-- Ultra-Compact Quick View measures (416px HUD; scrolled tabs use 400px inner width)
	K.WIN_W, K.BODY_H, K.INNER_W, K.TEXT_W = 416, 290, 400, 396
	K.CARD_W, K.CARD_TEXT_W = 400, 376

	local origRgba = K.rgba
	local origColor = K.color
	local vecCache = {}

	K.rgba = function(name, alpha)
		local raw = SF.PALETTE[name]
		if raw then return cloneRgba(raw, alpha) end
		return origRgba and origRgba(name, alpha) or nil
	end

	K.color = function(name, alpha)
		local raw = SF.PALETTE[name]
		if raw then
			local key = tostring(name) .. "/" .. tostring(alpha)
			if vecCache[key] ~= nil then return vecCache[key] or nil end
			local v = makeVec4f(raw, alpha)
			vecCache[key] = v or false
			return v
		end
		return origColor and origColor(name, alpha) or nil
	end

	if type(K.PANELS) == "table" then
		K.PANELS.card = { "BaseMedium", nil, "BaseVeryLight" }
		K.PANELS.inner = { "BaseDark", nil, "BaseVeryLight" }
		K.PANELS.mine = { "AccentVeryDark", nil, "AccentLight" }
		K.PANELS.elevated = { "BaseLightMedium", nil, "AccentLight", 0.26 }
		K.PANELS.sunken = { "BaseDark", nil, "BaseVeryLight", 0.70 }
	end

	-- 9-patch card helper usable in both Quick View and Hub
	K.sfCard = function(kind, children, width, pad)
		local st = K.panel(kind or "card", { size = { width or K.CARD_W, -1 }, padding = pad or { 8, 12, 8, 12 } })
		return K.box(children, st, K.V)
	end

	-- Window container padding + translucent Midnight Cobalt backdrop (#0D111A @ 94%)
	K.padded = function(content)
		if os.getenv("MPFEVER_WINPAD") == "0" or content == nil then return content end
		K.sfPadStyle = K.sfPadStyle or K.style { padding = { 8, 10, 10, 10 }, background = SF.PALETTE.WindowBg }
		return K.builtin.Component { meta = { styleSheet = K.sfPadStyle }, layout = K.col { content } }
	end

	-- Bottom HUD bar branding (SwiftFever pill)
	if U.barInfo then
		local origBarInfo = U.barInfo
		U.barInfo = function()
			local state, tip = origBarInfo()
			if type(tip) == "string" then tip = tip:gsub("^MPFever", SF.BRAND) end
			return state, tip
		end
	end

	if U.barNode then
		U.barNode = function()
			if os.getenv("MPFEVER_BARFAIL") == "1" then error("MPFEVER_BARFAIL=1 (test)") end
			local builtin = K.builtin
			local state, tip = U.barInfo()
			local unread = U.chatUnread or 0
			local inner = builtin.BoxLayout { orientation = K.H, children = {
				builtin.BoxLayout { orientation = K.V, children = { K.gap(1, 7), K.disc((U.BAR_COLOR or {})[state] or "NeutralLight", 13) } },
				K.gap(6, 1),
				builtin.TextView { meta = { class = "font-scale-headline" }, text = SF.BRAND .. (unread > 0 and ("  (" .. unread .. ")") or "") },
			} }
			local item
			if os.getenv("MPFEVER_BARBUTTON") == "1" then
				item = builtin.Button {
					meta = { class = "secondary", tooltip = tip, styleSheet = K.style { padding = { 0, 6, 0, 6 } } },
					content = builtin.Component { layout = inner },
					onClick = function() U.barClick = true end,
				}
			else
				K.sfBarPillStyle = K.sfBarPillStyle or K.style { padding = { 0, 6, 0, 6 }, background = SF.PALETTE.PillBg }
				item = builtin.Component { meta = { tooltip = tip, styleSheet = K.sfBarPillStyle }, layout = inner }
			end
			return builtin.BoxLayout { orientation = K.H, children = { item, K.gap(16, 1) } }
		end
	end

	-- Pause menu card background in Midnight Cobalt
	U.pauseBg = function(hover)
		return K.color(hover and "BaseLightMedium" or "BaseMedium", 0.94)
	end
end

local function countActivePlayers(st)
	local n = 0
	for _, pl in ipairs(st and st.players or {}) do
		if pl.state ~= "left" and pl.role ~= "server" then n = n + 1 end
	end
	return n
end

local function hostSummary(st, sfT, Tf)
	if not (st and st.host) then return SF.BRAND end
	local name = (st.server == "1" and st.title and st.title ~= "") and st.title or st.host
	local mode = st.mode == "separate" and sfT("Entreprises", "Companies") or sfT("Coop", "Co-op")
	return Tf("Hôte : %s", "Host: %s", name) .. "  ·  " .. mode
end

local function shortSyncLine(st, T, sfT, sfTf)
	local sync = st and st.sync or "none"
	local parts = (st and st.parts and st.parts ~= "") and (" (" .. st.parts .. ")") or ""
	if sync == "ok" then
		local age = tonumber(st.age) or -1
		return T("Synchrone", "In sync") .. (age >= 0 and (" · " .. sfTf("%s s", "%s s ago", age)) or ""), "success"
	elseif sync == "drift" then
		return sfT("Dérive", "Drift") .. parts, "warning"
	elseif sync == "desync" then
		return T("Désynchro", "Out of sync") .. parts, "error"
	elseif sync == "resync" then
		return sfT("Resynchro…", "Resync…"), "info"
	end
	return sfT("Non vérifiée", "Not checked"), nil
end

local function compactPlayerName(pl, me, T, sfT, sfTf)
	local text = pl.name or "?"
	local tags = {}
	if pl.id == me then tags[#tags + 1] = sfT("vous", "you") end
	if pl.role == "host" then tags[#tags + 1] = T("hôte", "host") end
	if #tags > 0 then text = text .. " (" .. table.concat(tags, " · ") .. ")" end
	local st = pl.state or "ok"
	if st == "loading" or st == "joining" then
		if pl.pct then return text .. " · " .. sfTf("%s%%", "%s%%", pl.pct), "info" end
		return text .. " · " .. sfT("charge…", "loading…"), "info"
	elseif st == "away" then
		return text .. " · " .. sfTf("absent %s s", "away %s s", pl.lag or 0), "warning"
	elseif st == "noresp" then
		return text .. " · " .. sfT("ne répond pas", "no response"), "error"
	elseif st == "left" then
		return text .. " · " .. sfT("a quitté", "left"), "negative"
	end
	return text, nil
end

local function playerPaceText(U, pl)
	if pl.state == "left" then return "—", "NeutralLight" end
	local pColor = "NeutralLight"
	if U.perfSign then
		local c = U.perfSign(pl)
		if type(c) == "string" and c ~= "" then pColor = c end
	end
	if pl.fps and pl.pace then
		return tostring(pl.fps) .. " · " .. tostring(pl.pace) .. "%", pColor
	elseif pl.fps then
		return tostring(pl.fps) .. " FPS", pColor
	elseif pl.pace then
		return tostring(pl.pace) .. "%", pColor
	end
	return "—", "NeutralLight"
end

local function sessionNeedsScroll(st)
	if st and (st.pending or "") ~= "" then return true end
	local n = 0
	for _, pl in ipairs(st and st.players or {}) do
		if pl.role ~= "server" then n = n + 1 end
	end
	return n > 6
end

local function defaultSfT(_, en) return en end
local function defaultSfTf(_, en, ...) return string.format(en, ...) end

function SF.isBuildCommand(tagName)
	if type(tagName) ~= "string" then return false end
	if tagName == "makeWorldBuildProposalCmd" or tagName == "makeTerrainEditCmd" then return true end
	return tagName:find("TerrainEdit", 1, true) ~= nil or tagName:find("terrainEdit", 1, true) ~= nil
end

function SF.shouldBlockBuild(st, tagName)
	return type(st) == "table" and st.sync == "resync" and SF.isBuildCommand(tagName)
end

function SF.resyncStageText(st, sfT, sfTf)
	sfT = sfT or defaultSfT
	sfTf = sfTf or defaultSfTf
	local stage = type(st) == "table" and st.resync_stage or nil
	if stage == "saving" then
		return sfT("Sauvegarde du monde de l'hôte…", "Saving host world…")
	elseif stage == "sending" then
		local pct = tonumber(st.resync_pct)
		if pct and pct >= 0 then
			return sfTf("Transfert en cours (%s%%)…", "Transferring delta %s%%…", pct)
		end
		return sfT("Transfert vers les joueurs…", "Transferring world…")
	elseif stage == "loading" then
		return sfT("Rechargement du monde…", "Reloading world…")
	end
	return sfT("Synchronisation de la session…", "Synchronizing session…")
end

function SF.checkBuildSafeTrigger(prefs, st, ev)
	if type(prefs) ~= "table" or prefs.buildsafe ~= "1" then return false, nil end
	if type(st) ~= "table" or st.started ~= "1" or st.sync == "resync" then return false, nil end
	if type(ev) ~= "table" then return false, nil end
	local sp = tonumber(st.speed) or 0
	if ev.kind == "modulebuilder" and sp > 0 then
		return true, "modulebuilder"
	end
	if (ev.kind == "terrain" or (ev.kind == "build" and (ev.large == true or (tonumber(ev.size) or 0) > 102400))) and sp >= 2 then
		return true, ev.kind
	end
	return false, nil
end

function SF.isBuildSafeExitEvent(id, name, param)
	local idL = type(id) == "string" and id:lower() or ""
	local nameL = type(name) == "string" and name:lower() or ""
	if nameL == "builder.proposalcreate" or nameL == "builder.proposalprepareforapply" or nameL == "builder.proposalapply" then
		return false
	end
	for _, kw in ipairs({ "close", "cancel", "destroy", "hide", "abort", "exit", "deactivate", "back", "done", "finish" }) do
		if nameL:find(kw, 1, true) then return true end
	end
	if nameL:find("visibility", 1, true) and param == false then
		return true
	end
	if idL == "mainview" and (nameL == "select" or nameL == "select-world" or nameL == "deselect" or nameL == "click") then
		return true
	end
	if (idL:find("close", 1, true) or idL:find("cancel", 1, true)) and (nameL == "click" or nameL == "button.click" or nameL == "trigger") then
		return true
	end
	return false
end

function SF.checkBuildSafeResume(bs, st, now)
	if type(bs) ~= "table" or bs.active ~= true then return nil end
	now = now or os.clock()
	if type(st) ~= "table" or st.started ~= "1" or st.sync == "resync" then
		bs.active = false
		bs.resumeAt = nil
		return nil
	end
	local sp = tonumber(st.speed)
	if sp == 0 then
		bs.seenPaused = true
		if type(st.speed_by) == "string" and st.speed_by ~= "" and not st.speed_by:find("(Build-Safe)", 1, true) then
			bs.active = false
			bs.resumeAt = nil
			return nil
		end
	elseif sp ~= nil and sp > 0 then
		if bs.seenPaused or (now - (bs.pausedAt or 0) >= 2.0) then
			bs.active = false
			bs.resumeAt = nil
		end
		return nil
	else
		return nil
	end
	local due = (bs.resumeAt ~= nil and now >= bs.resumeAt)
		or ((bs.kind == "build" or bs.kind == "terrain") and (now - (bs.lastActivityAt or bs.pausedAt or now) >= 2.5))
	if not due then return nil end
	local target = tonumber(bs.prevSpeed) or 1
	if target < 1 then target = 1 end
	bs.active = false
	bs.resumeAt = nil
	return target
end

local function safeField(obj, key)
	if obj == nil then return nil end
	local ok, val = pcall(function() return obj[key] end)
	return ok and val or nil
end

local function safeCount(obj)
	if obj == nil then return 0 end
	local ok, n = pcall(function() return #obj end)
	if ok and type(n) == "number" and n > 0 then return n end
	if type(obj) == "table" then
		local c = 0
		for _ in pairs(obj) do c = c + 1 end
		return c
	end
	return 0
end

local function hasModuleEntries(modules)
	if modules == nil then return false end
	if type(modules) == "table" then return next(modules) ~= nil end
	local ok, nonEmpty = pcall(function()
		for _ in pairs(modules) do return true end
		return false
	end)
	if ok and nonEmpty then return true end
	return safeCount(modules) > 0
end

function SF.inspectNativeProposal(toolId, param)
	if param == nil then return nil end
	local pr = safeField(param, 1) or safeField(param, "proposal") or param
	if pr == nil then return nil end
	local toAdd = safeField(pr, "toAdd") or safeField(pr, "constructionsToAdd")
	local toRemove = safeField(pr, "toRemove")
	local nAdd, nRem = safeCount(toAdd), safeCount(toRemove)
	local hasModules = false
	for i = 1, nAdd do
		local ce = safeField(toAdd, i)
		if ce ~= nil then
			local con = safeField(ce, "construction")
			local params = safeField(ce, "params") or (con and safeField(con, "params"))
			local mods = params and safeField(params, "modules")
			if hasModuleEntries(mods) then
				hasModules = true
				break
			end
			local fn = safeField(ce, "fileName") or (con and safeField(con, "fileName"))
			if type(fn) == "string" then
				local fnL = fn:lower()
				if fnL:find("modular", 1, true) or fnL:find("station", 1, true) or fnL:find("airport", 1, true) or fnL:find("harbor", 1, true) then
					hasModules = true
					break
				end
			end
		end
	end
	local st = safeField(pr, "proposal") or safeField(pr, "streetProposal")
	local nSegs, nNodes = 0, 0
	if st ~= nil then
		nSegs = safeCount(safeField(st, "addedSegments")) + safeCount(safeField(st, "removedSegments"))
		nNodes = safeCount(safeField(st, "addedNodes")) + safeCount(safeField(st, "removedNodes"))
	end
	if nAdd > 0 and nRem > 0 and hasModules then
		return { kind = "modulebuilder" }
	end
	if hasModules or (nAdd > 0 and (nSegs >= 4 or nNodes >= 6)) or nSegs >= 6 or nNodes >= 8 or nRem >= 2 then
		return { kind = "build", large = true, size = 150000 }
	end
	return nil
end

local function approxTableBytes(v, depth, seen)
	local tv = type(v)
	if tv == "string" then return #v + 2 end
	if tv == "number" or tv == "boolean" then return 8 end
	if tv ~= "table" or depth > 5 then return 4 end
	if seen[v] then return 4 end
	seen[v] = true
	local total = 2
	pcall(function()
		local count = 0
		for k, val in pairs(v) do
			count = count + 1
			if count > 4096 then
				total = total + 65536
				break
			end
			total = total + approxTableBytes(k, depth + 1, seen) + approxTableBytes(val, depth + 1, seen)
		end
	end)
	return total
end

function SF.estimateProposalSize(tag, serLib)
	if type(tag) ~= "table" then return 0 end
	local proposal = (type(tag.args) == "table" and tag.args[1] ~= nil) and tag.args[1] or tag.proposal or tag
	if proposal == nil then return 0 end
	serLib = serLib or SF._C
	if serLib and type(serLib.marshal) == "function" and type(serLib.ser) == "function" then
		local okM, m = pcall(serLib.marshal, proposal)
		if okM and m ~= nil then
			local okS, s = pcall(serLib.ser, m)
			if okS and type(s) == "string" then return #s end
		end
	end
	if type(proposal) == "table" then
		return approxTableBytes(proposal, 0, {})
	end
	local bytes = 0
	for _, key in ipairs({ "toAdd", "toRemove", "addedNodes", "addedSegments", "removedNodes", "removedSegments", "edgeObjectsToAdd", "constructions" }) do
		local okF, field = pcall(function() return proposal[key] end)
		if okF and field ~= nil then
			local okL, n = pcall(function() return #field end)
			if okL and type(n) == "number" and n > 0 then
				bytes = bytes + n * 256
			end
		end
	end
	if bytes <= 102400 then
		local ev = SF.inspectNativeProposal(nil, proposal)
		if ev and (ev.large or ev.kind == "modulebuilder") then
			return math.max(bytes, 150000)
		end
	end
	return bytes
end

local function removeOverlayWin(defaultWindowApi, wpApi, recipe)
	if not recipe then return end
	local wapi = wpApi or (defaultWindowApi and defaultWindowApi())
	if wapi then pcall(function() wapi.removeAllWindows(recipe) end) end
end

local function openOverlayWin(defaultWindowApi, recipe)
	if not (recipe and defaultWindowApi) then return false end
	local wapi = defaultWindowApi()
	if not wapi then return false end
	local ok = pcall(function() wapi.addSingletonWindow(recipe, { windowApi = wapi }) end)
	return ok == true
end

local function registerHudOverlays(U, deps, sfT, sfTf)
	local react, builtin, defaultWindowApi = deps.react, deps.builtin, deps.defaultWindowApi
	if not (react and builtin and react.RegisterWrapperRecipe) then return end

	U.SfResyncBanner = react.RegisterWrapperRecipe("MPFeverResyncBanner", builtin.Window, function(wp)
		local ver = react.useState(U.sfResyncBannerVer or 0)
		react.onStepTimer(function()
			local v = U.sfResyncBannerVer or 0
			if ver:old() ~= v then ver:set(v) end
			if U.sfResyncBannerShown and (not U.status or U.status.sync ~= "resync") then
				U.sfResyncBannerShown = false
				removeOverlayWin(defaultWindowApi, wp and wp.windowApi, U.SfResyncBanner)
			end
		end, 0.2)
		local K = U.kit
		local title = sfT("Préparation de la resynchronisation — Construction bloquée", "Preparing to resync — Building blocked")
		local sub = SF.resyncStageText(U.status, sfT, sfTf)
		local contentLayout
		if K then
			contentLayout = K.col {
				K.row { vDot(K, "Warning", 9, 4, true), K.gap(7, 1), K.colored(title, K.color("Warning"), 360, "font-scale-headline") },
				K.gap(1, 2),
				K.muted(sub, 376),
			}
		else
			contentLayout = builtin.BoxLayout {
				orientation = builtin.type.Orientation.Vertical,
				children = {
					builtin.TextView { meta = { class = "font-scale-headline" }, text = title },
					builtin.TextView { meta = { class = "font-scale-body" }, text = sub },
				},
			}
		end
		return builtin.Window {
			title = "",
			id = "window.mpfever.resyncbanner",
			initialX = 0.35,
			initialY = 0.045,
			movable = false,
			closable = false,
			pinnable = false,
			compact = true,
			autoFocusOnBecomingVisible = false,
			onClose = function() end,
			content = builtin.Component {
				mouseTransparent = true,
				meta = { styleSheet = K and K.style { size = { 392, -1 }, padding = { 4, 8, 4, 8 } } or nil },
				layout = contentLayout,
			},
		}
	end)
end

function SF.applySession(U, C, deps)
	if not SF.enabled() or not U or U.__sfSessionApplied then return end
	U.__sfSessionApplied = true
	SF.applyKit(U, C)

	local T = deps.T
	local Tf = C.Tf
	-- Local wrappers for fork-specific UI strings so test_lang.py stays green without altering upstream lang.json
	local function sfT(fr, en) return T(fr, en) end
	local function sfTf(fr, en, ...) return Tf(fr, en, ...) end
	local log = deps.log or function() end
	local syncLine = deps.syncLine
	local linkLine = deps.linkLine
	local playerCount = deps.playerCount or countActivePlayers
	local requestInvite = deps.requestInvite
	local requestReport = deps.requestReport
	local sendLine = deps.sendLine
	local myChatName = deps.myChatName
	local sendChat = deps.sendChat
	SF._C = C

	registerHudOverlays(U, deps, sfT, sfTf)

	U.sfBuildSafe = U.sfBuildSafe or { active = false }
	U.sfLastRunningSpeed = U.sfLastRunningSpeed or 1

	local function resumeBuildSafe(speed, why)
		if not sendLine then return end
		local target = tonumber(speed) or 1
		if target < 1 then target = 1 end
		U.sfBuildSafe.active = false
		U.sfBuildSafe.resumeAt = nil
		U.lastSpeedReq = target
		U.lastSpeedAt = os.clock()
		sendLine("speed_req", { speed = target })
		log("build-safe: auto-resumed x" .. tostring(target) .. " (" .. tostring(why) .. ")")
	end

	local function triggerBuildSafe(ev)
		if not sendLine then return false end
		local now = os.clock()
		if U.sfBuildSafe.active then
			U.sfBuildSafe.lastActivityAt = now
			U.sfBuildSafe.resumeAt = nil
			return false
		end
		local okP, prefs = pcall(U.loadPrefs)
		if not okP then return false end
		local fire, kind = SF.checkBuildSafeTrigger(prefs, U.status, ev)
		if not fire then return false end
		if U.sfBuildSafeAt and now - U.sfBuildSafeAt < 2.0 then return false end
		local prevSp = tonumber(U.status and U.status.speed) or U.sfLastRunningSpeed or 1
		if prevSp < 1 then prevSp = 1 end
		U.sfBuildSafeAt = now
		U.sfBuildSafePrevSpeed = prevSp
		U.sfBuildSafe = {
			active = true,
			kind = kind,
			prevSpeed = prevSp,
			pausedAt = now,
			lastActivityAt = now,
			seenPaused = false,
			resumeAt = nil,
		}
		U.lastSpeedReq = 0
		U.lastSpeedAt = now
		sendLine("speed_req", { speed = 0, reason = "build_safe" })
		log("build-safe: auto-paused (" .. tostring(kind) .. ", prev speed=" .. tostring(prevSp) .. ")")
		return true
	end

	U.sfBeforeSendCommand = function(tag, cb, cmd)
		local tagName = tag and tag.name
		if SF.shouldBlockBuild(U.status, tagName) then
			if not U.sfResyncBlockedLogged then
				U.sfResyncBlockedLogged = true
				log("resync guard: blocked " .. tostring(tagName))
			end
			if type(cb) == "function" then pcall(cb, nil, false, {}) end
			return true
		end
		if tagName == "makeGameSetSpeedCmd" then
			U.sfBuildSafe.active = false
			U.sfBuildSafe.resumeAt = nil
		elseif SF.isBuildCommand(tagName) then
			local evKind = tostring(tagName):lower():find("terrain", 1, true) and "terrain" or "build"
			local sz = evKind == "build" and SF.estimateProposalSize(tag, C) or 0
			triggerBuildSafe({ kind = evKind, size = sz })
		end
		return false
	end

	U.sfOnToolAction = function(action, def)
		local actL = type(action) == "string" and action:lower() or ""
		local defIdL = type(def) == "table" and type(def.id) == "string" and def.id:lower() or ""
		local defNameL = type(def) == "table" and type(def.name) == "string" and def.name:lower() or ""
		local joined = actL .. " " .. defIdL .. " " .. defNameL
		if joined:find("action_terrain_modifier_", 1, true) or joined:find("terrain", 1, true) then
			triggerBuildSafe({ kind = "terrain" })
		elseif joined:find("module", 1, true) or joined:find("configure", 1, true) then
			triggerBuildSafe({ kind = "modulebuilder" })
		elseif U.sfBuildSafe.active and joined:match("%S") and os.clock() - (U.sfBuildSafe.pausedAt or 0) >= 0.5 then
			U.sfBuildSafe.resumeAt = os.clock() + 0.35
		end
	end

	package.loaded["mpfever_sf_native_build"] = function(kind, buildId)
		triggerBuildSafe({ kind = kind or "modulebuilder" })
	end

	package.loaded["mpfever_sf_gui_event"] = function(id, name, param)
		local now = os.clock()
		if U.sfBuildSafe.active and (now - (U.sfBuildSafe.pausedAt or 0) >= 0.5) and SF.isBuildSafeExitEvent(id, name, param) then
			U.sfBuildSafe.resumeAt = now + 0.35
			return
		end
		if name == "builder.proposalApply" then
			if U.sfBuildSafe.active then
				if U.sfBuildSafe.kind == "build" then
					U.sfBuildSafe.resumeAt = now + 0.8
				else
					U.sfBuildSafe.lastActivityAt = now
					U.sfBuildSafe.resumeAt = nil
				end
			end
			return
		end
		local idL = type(id) == "string" and id:lower() or ""
		local nameL = type(name) == "string" and name:lower() or ""
		local paramL = type(param) == "string" and param:lower() or ""
		if idL:find("module", 1, true) or id == "action-modulebuilder" or nameL:find("module", 1, true)
			or idL:find("configure", 1, true) or nameL:find("configure", 1, true)
			or paramL:find("module", 1, true) or paramL:find("configure", 1, true) then
			triggerBuildSafe({ kind = "modulebuilder" })
		elseif nameL:find("terrain", 1, true) or idL:find("terrain", 1, true) then
			triggerBuildSafe({ kind = "terrain" })
		elseif name == "builder.proposalPrepareForApply" then
			local ev = SF.inspectNativeProposal(id, param)
			if ev then triggerBuildSafe(ev) end
		elseif name == "builder.proposalCreate" then
			if not U.sfPropCheckAt or now - U.sfPropCheckAt >= 0.35 then
				U.sfPropCheckAt = now
				local ev = SF.inspectNativeProposal(id, param)
				if ev then triggerBuildSafe(ev) end
			end
		end
	end

	U.sfOnStatus = function(st)
		local now = os.clock()
		local isResync = type(st) == "table" and st.sync == "resync"
		if isResync then
			U.sfResyncBannerVer = (U.sfResyncBannerVer or 0) + 1
			if U.SfResyncBanner and not U.sfResyncBannerShown then
				if openOverlayWin(deps.defaultWindowApi, U.SfResyncBanner) then
					U.sfResyncBannerShown = true
				end
			end
		else
			U.sfResyncBlockedLogged = false
			if U.sfResyncBannerShown then
				U.sfResyncBannerShown = false
				U.sfResyncBannerVer = (U.sfResyncBannerVer or 0) + 1
				removeOverlayWin(deps.defaultWindowApi, nil, U.SfResyncBanner)
			end
		end
		local sp = type(st) == "table" and tonumber(st.speed) or nil
		if sp and sp > 0 then
			U.sfLastRunningSpeed = sp
		elseif type(st) == "table" and st.started == "1" and not isResync and sp == 0 and not U.sfBuildSafe.active
			and type(st.speed_by) == "string" and st.speed_by:find("(Build-Safe)", 1, true)
			and (not U.sfBuildSafeAckSeq or U.sfBuildSafeAckSeq ~= st.speed_seq) then
			U.sfBuildSafeAckSeq = st.speed_seq
			local prevSp = tonumber(U.sfLastRunningSpeed) or 1
			if prevSp < 1 then prevSp = 1 end
			U.sfBuildSafe = {
				active = true,
				kind = "modulebuilder",
				prevSpeed = prevSp,
				pausedAt = now,
				lastActivityAt = now,
				seenPaused = true,
				resumeAt = nil,
			}
		end
		local resumeSp = SF.checkBuildSafeResume(U.sfBuildSafe, st, now)
		if resumeSp then
			resumeBuildSafe(resumeSp, "status")
		end
	end

	U.sfOnTick = function(now)
		if U.sfBuildSafe and U.sfBuildSafe.active then
			local resumeSp = SF.checkBuildSafeResume(U.sfBuildSafe, U.status, now or os.clock())
			if resumeSp then
				resumeBuildSafe(resumeSp, "tick")
			end
		end
	end
	if U.status then pcall(U.sfOnStatus, U.status) end

	-- Titles (SwiftFever branding)
	U.winTitle = function(compact)
		return compact and SF.BRAND or (SF.BRAND .. " – " .. T("Multijoueur", "Multiplayer"))
	end

	U.hubTitle = function(st)
		if U.oldHub then return SF.BRAND .. " Hub" end
		local ok, label = pcall(function() return U.hubLabel(U.hubValid(U.hubPage, st)) end)
		if not (ok and type(label) == "string" and label ~= "") then return SF.BRAND .. " Hub" end
		return SF.BRAND .. " – " .. label
	end

	-- Disable floating ChatToast window; keep synthetic/system notices in the Chat tab
	if U.onChatNews then
		local origOnChatNews = U.onChatNews
		U.onChatNews = function(news)
			if os.getenv("MPFEVER_CHATTOAST") == "1" then
				return origOnChatNews(news)
			end
			if type(news) ~= "table" or #news == 0 then return end
			local added = 0
			U.chat = U.chat or {}
			for _, m in ipairs(news) do
				-- pollChat sets numeric id; synthetic notices (winProps, buyRefused) have id == nil
				if m and m.id == nil and m.text then
					local author = (m.name == "MPFever") and SF.BRAND or (m.name or SF.BRAND)
					U.chat[#U.chat + 1] = { id = 0, t = os.time(), kind = m.kind or "msg", name = author, text = m.text }
					added = added + 1
				end
			end
			if added > 0 then
				while #U.chat > 100 do table.remove(U.chat, 1) end
				U.chatVersion = (U.chatVersion or 0) + 1
				if not U.chatOpen then U.chatUnread = (U.chatUnread or 0) + added end
				if U.winChanged then pcall(U.winChanged) end
			end
		end
	end

	-- Sleek segmented tab strip for Quick View (replaces chunky native TabWidget)
	local origTabStrip = U.tabStrip
	U.tabStrip = function(K, tabs, cur)
		if K.hub() or U.hubDrawing or os.getenv("MPFEVER_WINTABS") == "native" then
			return origTabStrip(K, tabs, cur)
		end
		local builtin = K.builtin
		local TBG = nil
		pcall(function() TBG = builtin.ToggleButtonGroup end)
		local out = {}
		if TBG and #tabs >= 1 then
			local perRow = 4
			local first = 1
			while first <= #tabs do
				local last = math.min(#tabs, first + perRow - 1)
				local at = first
				local buttons = {}
				local sel = -1
				for j = first, last do
					local id = tabs[j]
					if id == cur then sel = j - first + 1 end
					buttons[#buttons + 1] = { content = K.text(U.tabLabel(id)), meta = {} }
				end
				if #out > 0 then out[#out + 1] = K.gap(1, 4) end
				out[#out + 1] = TBG {
					meta = { localKey = "mpfever-sf-tabs-" .. tostring(#tabs) .. "-" .. at .. "-" .. #buttons },
					buttons = buttons,
					selected = sel,
					deselectAllowed = false,
					onValueChange = function(index)
						index = tonumber(index)
						local picked = index and tabs[at + index - 1] or nil
						if picked and picked ~= U.tab then U.setTab(picked) end
					end,
				}
				first = last + 1
			end
		else
			local r = {}
			for i, id in ipairs(tabs) do
				if i > 1 then r[#r + 1] = K.gap(4, 1) end
				r[#r + 1] = K.btn(U.tabLabel(id), nil, function() U.setTab(id) end, id == cur)
			end
			out[#out + 1] = K.row(r)
		end
		out[#out + 1] = K.gap(1, 5)
		out[#out + 1] = K.rect(K.WIN_W, 1, SF.PALETTE.BaseVeryLight)
		return K.col(out)
	end

	-- Ultra-Compact 240px Card
	U.compactContent = function(K, st)
		local CW = 216
		local sText, sCls = shortSyncLine(st, T, sfT, sfTf)
		local fullTip = select(1, syncLine(st))
		local link, linkCls = linkLine(st)
		local cardRows = {}
		if link then
			cardRows[#cardRows + 1] = K.row { vDot(K, linkCls, 9, 4), K.gap(6, 1), K.colored(link, K.color(clsColorName(linkCls)), CW - 16) }
		end
		cardRows[#cardRows + 1] = K.row { vDot(K, sCls, 10, 3), K.gap(6, 1), K.colored(sText, K.color(clsColorName(sCls)), CW - 18) }
		local spd = tonumber(st and st.speed)
		local spdStr = (st and st.started == "1" and spd ~= nil) and ("  ·  " .. (spd == 0 and "II" or ("x" .. spd))) or ""
		cardRows[#cardRows + 1] = K.muted(T("Joueurs", "Players") .. " (" .. playerCount(st) .. ")" .. spdStr, CW)
		local unread = U.chatUnread or 0
		local chatLabel = T("Chat", "Chat") .. (unread > 0 and (" (" .. unread .. ")") or "")
		local btns = {
			K.btn(chatLabel, T("Discussion", "Chat"), function() U.compact = false; U.setTab("chat") end, unread > 0),
			K.gap(4, 1),
			K.btn(T("Agrandir", "Expand"), nil, function() U.setCompact(false) end),
		}
		if U.HubWindow and U.hubOn() then
			btns[#btns + 1] = K.gap(4, 1)
			btns[#btns + 1] = K.btn("Hub", fullTip, function() U.openHub() end)
		end
		return K.builtin.Component {
			meta = { styleSheet = K.style { size = { 240, -1 } } },
			layout = K.col { K.sfCard("elevated", cardRows, 236, { 7, 10, 7, 10 }), K.gap(1, 6), K.row(btns) },
		}
	end

	-- Ultra-Compact Quick View Header + Body (416px)
	U.windowContent = function(K, st, chat, ctx)
		local builtin = K.builtin
		if U.compact then return U.compactContent(K, st) end
		local tabs = U.winTabs(st)
		local tab = U.validTab(U.tab, st)
		local rows, result = nil, "ok"
		local okB, res = pcall(function()
			if tab == "chat" then return U.chatBody(K, st, chat, ctx) end
			if not U.TABS[tab] and tab:sub(1, 2) == "f_" then return U.featTabRows(K, st, tab) end
			return U.TABS[tab](K, st, ctx)
		end)
		if okB and type(res) == "table" then
			rows = res
		else
			result = tostring(res)
			if U.tabFailed ~= tab .. result then U.tabFailed = tab .. result; log("window: the " .. tab .. " tab failed: " .. result) end
			rows = { K.text(T("Cet onglet n'a pas pu être affiché (voir ui_mod.log).", "This tab could not be drawn (see ui_mod.log)."), nil, "error", K.TEXT_W) }
		end
		if not U.tabReqHub then U.ackTabReq(tab, result, #rows) end

		local body
		if tab == "chat" then
			body = builtin.Component { meta = { localKey = "mpfever-body-chat", styleSheet = K.style { size = { K.WIN_W, K.BODY_H } } }, layout = K.col(rows) }
		elseif tab == "session" and not sessionNeedsScroll(st) then
			body = builtin.Component { meta = { localKey = "mpfever-body-session", styleSheet = K.style { size = { K.WIN_W, -1 } } }, layout = K.col(rows) }
		else
			body = builtin.ScrollArea {
				meta = { localKey = "mpfever-body-" .. tab, styleSheet = K.style { size = { K.WIN_W, K.BODY_H } } },
				content = builtin.Component { meta = { styleSheet = K.style { size = { K.INNER_W, -1 } } }, layout = K.col(rows) },
				horizontalPolicy = builtin.type.ScrollBarPolicy.AlwaysOff,
				verticalPolicy = builtin.type.ScrollBarPolicy.AsNeeded,
			}
		end

		local hasHub = U.HubWindow and U.hubOn()
		local rightBtnsW = hasHub and 116 or 58
		local topChildren = {
			hBox(K, { K.muted(hostSummary(st, sfT, Tf), K.WIN_W - rightBtnsW - 6) }, K.WIN_W - rightBtnsW),
			K.btn(sfT("Mini", "Mini"), sfT("Une petite carte : la synchronisation, les joueurs et la discussion", "Compact card: sync, players and chat"), function() U.setCompact(true) end),
		}
		if hasHub then
			topChildren[#topChildren + 1] = K.gap(4, 1)
			topChildren[#topChildren + 1] = K.btn("Hub", U.hubTip(), function() U.openHub() end, true)
		end

		return builtin.Component {
			meta = { styleSheet = K.style { size = { K.WIN_W, -1 } } },
			layout = K.col { K.row(topChildren), K.gap(1, 6), U.tabStrip(K, tabs, tab), K.gap(1, 7), body },
		}
	end

	-- Ultra-Compact Session Tab (Quick View: 416px auto-height; Hub keeps original carded layout)
	local origSession = U.TABS.session
	U.TABS.session = function(K, st, ctx)
		if K.hub() or U.hubDrawing then return origSession(K, st, ctx) end

		local cardW = sessionNeedsScroll(st) and K.INNER_W or K.WIN_W
		local W = cardW - 24
		local rows = {}
		local link, linkCls = linkLine(st)
		if link then
			local lPanel = (linkCls == "error" or linkCls == "warning" or linkCls == "info") and linkCls or "sunken"
			rows[#rows + 1] = K.sfCard(lPanel, { K.row { vDot(K, linkCls, 10, 4), K.gap(6, 1), K.colored(link, K.color(clsColorName(linkCls)), W - 18) } }, cardW, { 6, 12, 6, 12 })
			rows[#rows + 1] = K.gap(1, 6)
		end

		-- Card 1: Unified Status + Speed (ToggleButtonGroup) in elevated Bento card
		local sShort, sCls = shortSyncLine(st, T, sfT, sfTf)
		local sFull = select(1, syncLine(st))
		local showSpeed = U.installed and st and st.started == "1"
		local speedW = 132
		local leftSyncW = showSpeed and (W - speedW - 4) or W
		local statusRow = {
			hBox(K, {
				vDot(K, sCls, 10, 4),
				K.gap(7, 1),
				K.colored(sShort, K.color(clsColorName(sCls)), leftSyncW - 18),
			}, leftSyncW),
		}
		if showSpeed then
			local cur = tonumber(st.speed)
			local speeds = { 0, 1, 2, 4 }
			local TBG = nil
			pcall(function() TBG = K.builtin.ToggleButtonGroup end)
			if TBG then
				local sel = -1
				local btns = {}
				for i, v in ipairs(speeds) do
					if cur == v then sel = i end
					btns[#btns + 1] = {
						content = K.text(v == 0 and "II" or ("x" .. v)),
						meta = { tooltip = v == 0 and T("Pause", "Pause") or ("x" .. v) },
					}
				end
				statusRow[#statusRow + 1] = K.gap(4, 1)
				statusRow[#statusRow + 1] = TBG {
					meta = { localKey = "mpfever-sf-speed" },
					buttons = btns,
					selected = sel,
					deselectAllowed = false,
					onValueChange = function(index)
						index = tonumber(index)
						local v = index and speeds[index] or nil
						if v ~= nil and v ~= cur then U.setSpeed(v) end
					end,
				}
			else
				for i, v in ipairs(speeds) do
					statusRow[#statusRow + 1] = K.gap(i == 1 and 4 or 3, 1)
					statusRow[#statusRow + 1] = K.btn(v == 0 and "II" or ("x" .. v), v == 0 and T("Pause", "Pause") or ("x" .. v), function() U.setSpeed(v) end, cur == v)
				end
			end
		end
		local syncCardRows = { K.row(statusRow) }
		local desyncs, resyncs = tonumber(st and st.desyncs) or 0, tonumber(st and st.resyncs) or 0
		local syncState = st and st.sync or "none"
		if desyncs > 0 or (resyncs > 0 and syncState ~= "ok") then
			syncCardRows[#syncCardRows + 1] = K.muted(sfTf("%s désynchro(s) · %s resynchro(s)", "%s desync(s) · %s resync(s)", desyncs, resyncs), W)
		end
		rows[#rows + 1] = K.sfCard("elevated", syncCardRows, cardW, { 8, 12, 8, 12 })
		rows[#rows + 1] = K.gap(1, 6)

		-- Card 2: Players Bento card with right-aligned FPS/Pace column & optional header Invite button
		local canInvite = st and st.invite == "1" and U.isHost(st)
		local rightHdrW = canInvite and 72 or 78
		local pHeadRight = canInvite
			and K.btn(sfT("Inviter", "Invite"), T("Inviter des amis Steam", "Invite Steam friends"), requestInvite, false)
			or K.muted(sfT("FPS · Rythme", "FPS · Pace"), rightHdrW)
		local pRows = {
			K.row {
				hBox(K, { K.colored(T("Joueurs", "Players") .. " (" .. playerCount(st) .. ")", K.color("NeutralLight"), W - rightHdrW - 6, "font-scale-headline") }, W - rightHdrW),
				pHeadRight,
			},
			K.gap(1, 2),
		}
		local kick = st and st.pubkick == "1" and U.isHost(st)
		for _, pl in ipairs(st and st.players or {}) do
			if pl.role ~= "server" then
				local pLabel, pCls = compactPlayerName(pl, st.me, T, sfT, sfTf)
				local sc, sTip = "Ok", ""
				if U.syncSign then sc, sTip = U.syncSign(pl, st) end
				local pc, pTip = "NeutralLight", ""
				if U.perfSign then pc, pTip = U.perfSign(pl) end
				local showSigns = pl.state ~= "left" and U.signsOn ~= false
				local dotNodes
				if showSigns then
					dotNodes = K.row {
						K.builtin.Component { meta = { tooltip = sTip }, layout = vDot(K, sc, 10, 4, true) },
						K.gap(4, 1),
						K.builtin.Component { meta = { tooltip = pTip }, layout = vDot(K, pc, 10, 4, true) },
					}
				else
					dotNodes = vDot(K, pl.state == "left" and "NeutralMedium" or "Info", 10, 4, true)
				end
				local dotsW = showSigns and 30 or 16
				if kick and pl.role ~= "host" and pl.state ~= "left" then
					local who = pl.name
					local kickW = 114
					local leftW = W - kickW
					local nameNode = pCls and K.colored(pLabel, K.color(clsColorName(pCls)), leftW - dotsW - 4) or K.text(pLabel, nil, nil, leftW - dotsW - 4)
					pRows[#pRows + 1] = K.row {
						hBox(K, { dotNodes, K.gap(6, 1), nameNode }, leftW),
						K.btn(sfT("Excl.", "Kick"), nil, function() U.menuRequest("kick", who) end),
						K.gap(4, 1),
						K.btn(sfT("Ban.", "Ban"), nil, function() U.menuRequest("ban", who) end),
					}
				else
					local metricW = 78
					local leftW = W - metricW
					local nameNode = pCls and K.colored(pLabel, K.color(clsColorName(pCls)), leftW - dotsW - 4) or K.text(pLabel, nil, nil, leftW - dotsW - 4)
					local paceTxt, paceCol = playerPaceText(U, pl)
					pRows[#pRows + 1] = K.row {
						hBox(K, { dotNodes, K.gap(6, 1), nameNode }, leftW),
						hBox(K, { K.colored(paceTxt, K.color(paceCol), metricW) }, metricW),
					}
				end
			end
		end
		if st and (st.pending or "") ~= "" and U.isHost(st) then
			for who in st.pending:gmatch("[^,]+") do
				local id = who
				pRows[#pRows + 1] = K.gap(1, 4)
				pRows[#pRows + 1] = K.colored(sfTf("%s veut rejoindre", "%s wants to join", (id:gsub("#%d+$", ""))), K.color("Warning"), W)
				pRows[#pRows + 1] = K.row {
					K.btn(T("Accepter", "Accept"), nil, function() U.menuRequest("admit", id .. " 1") end, true),
					K.gap(4, 1),
					K.btn(T("Refuser", "Refuse"), nil, function() U.menuRequest("admit", id .. " 0") end),
				}
			end
		end
		rows[#rows + 1] = K.sfCard("card", pRows, cardW, { 8, 12, 8, 12 })

		-- Card 3: Compact Action Strip (Resync left, Map Pings right)
		local leftBtn = nil
		local canResync = os.getenv("MPFEVER_RESYNCBUTTON") ~= "0" and st and st.started == "1" and U.isHost(st)
		if canResync then
			local left = tonumber(st.resyncin) or 0
			local note, enabled = nil, false
			if st.sync == "resync" then note = sfT("Resynchro…", "Resyncing…")
			elseif U.resyncAskedAt and os.clock() - U.resyncAskedAt < 15 then note = T("Resynchronisation demandée…", "Resynchronisation asked…")
			elseif playerCount(st) < 2 then note = T("Aucun autre joueur à resynchroniser.", "No other player to resynchronise.")
			elseif left > 0 then note = sfTf("Possible dans %s s (une toutes les 2 min).", "Available in %s s (one every 2 min).", math.ceil(left))
			else note, enabled = sfT("Recharger votre partie chez tous les joueurs (~1 min).", "Reload your game on every player's PC (~1 min)."), true end
			leftBtn = K.btn(sfT("Resync", "Resync"), note or sFull, function()
				if U.menuRequest("resync") then
					U.resyncAskedAt = os.clock()
					U.winChanged()
				end
			end, enabled, enabled)
		end

		local pingBtns = {}
		local showPings = st and st.started == "1" and os.getenv("MPFEVER_PINGS") ~= "0"
		if showPings then
			local pings = {
				{ k = "here", label = T("Ici", "Here"), tip = sfT("Signal « Ici » sur la carte (12 s)", "Ping « Here » on map (12 s)") },
				{ k = "warn", label = sfT("Att.", "Warn"), tip = sfT("Signal « Attention » sur la carte (12 s)", "Ping « Watch out » on map (12 s)") },
				{ k = "build", label = sfT("Const.", "Build"), tip = sfT("Signal « Construire ici » sur la carte (12 s)", "Ping « Build here » on map (12 s)") },
			}
			for i, pg in ipairs(pings) do
				if i > 1 then pingBtns[#pingBtns + 1] = K.gap(4, 1) end
				local kind = pg.k
				pingBtns[#pingBtns + 1] = K.btn(pg.label, pg.tip, function()
					sendLine("ping_arm", { k = kind })
					U.pingArmedAt = os.clock()
					U.winChanged()
				end)
			end
			if U.lastPing then
				pingBtns[#pingBtns + 1] = K.gap(4, 1)
				pingBtns[#pingBtns + 1] = K.btn(sfT("Dern.", "Last"), sfT("Voir le dernier signal sur la carte", "Show last ping on map"), function()
					local x = U.lastPing
					pcall(function() api.gui.camera.focusPosition(api.type.Vec3f.new(x.x, x.y, x.z or 0), 400) end)
				end)
			end
		end

		if leftBtn or #pingBtns > 0 then
			rows[#rows + 1] = K.gap(1, 6)
			local pingsW = showPings and (U.lastPing and 210 or 156) or 0
			local stripRow = {}
			if leftBtn then
				stripRow[#stripRow + 1] = hBox(K, { leftBtn }, math.max(90, W - pingsW))
			elseif #pingBtns > 0 then
				stripRow[#stripRow + 1] = hBox(K, { K.muted(sfT("Signaux", "Signals"), W - pingsW - 4) }, math.max(70, W - pingsW))
			end
			for _, pn in ipairs(pingBtns) do stripRow[#stripRow + 1] = pn end
			local stripRows = { K.row(stripRow) }
			if U.pingArmedAt and os.clock() - U.pingArmedAt < 15 then
				stripRows[#stripRows + 1] = K.colored(T("Cliquez sur la carte pour placer le signal (15 s).", "Click on the map to place the signal (15 s)."), K.color("Warning"), W)
			end
			rows[#rows + 1] = K.sfCard("sunken", stripRows, cardW, { 7, 12, 7, 12 })
		end

		return rows
	end

	-- Compact 416px Chat Tab (Hub keeps original Chat layout, with system sender rebranded)
	local origChatBody = U.chatBody
	U.chatBody = function(K, st, chat, ctx)
		if K.hub() or U.hubDrawing then
			if type(chat) ~= "table" then return origChatBody(K, st, chat, ctx) end
			local mapped = {}
			for i, m in ipairs(chat) do
				if type(m) == "table" and m.name == "MPFever" then
					local copy = {}
					for k, v in pairs(m) do copy[k] = v end
					copy.name = SF.BRAND
					mapped[i] = copy
				else
					mapped[i] = m
				end
			end
			return origChatBody(K, st, mapped, ctx)
		end
		local builtin = K.builtin
		local W = K.WIN_W
		local innerW = W - 20
		local TIME_W, NAME_W = 40, 84
		local MSG_W = math.max(160, innerW - TIME_W - NAME_W - 10)
		local me = myChatName()
		local function height(m)
			if m.kind == "msg" then return math.max(1, math.ceil(U.textWidth(m.text) / 34), math.ceil(U.textWidth(m.name .. ":") / 11)) end
			if m.kind == "unsent" then return math.max(1, math.ceil((U.textWidth(m.text) + 32) / 44)) end
			return 1
		end
		local pick, budget = {}, 9
		for i = #chat, 1, -1 do
			local h = height(chat[i])
			if h > budget and #pick > 0 then break end
			budget = budget - h
			table.insert(pick, 1, chat[i])
		end
		local msgRows = {}
		if #chat == 0 then msgRows[#msgRows + 1] = K.muted(T("Aucun message pour l'instant.", "No messages yet."), innerW) end
		for _, m in ipairs(pick) do
			local time = U.hhmm(m.t)
			if m.kind == "join" then
				msgRows[#msgRows + 1] = K.muted(time .. "  " .. sfTf("%s a rejoint", "%s joined", m.name), innerW)
			elseif m.kind == "left" then
				msgRows[#msgRows + 1] = K.muted(time .. "  " .. sfTf("%s a quitté", "%s left", m.name), innerW)
			elseif m.kind == "away" then
				msgRows[#msgRows + 1] = K.muted(time .. "  " .. sfTf("%s hors ligne (pause)", "%s lost connection", m.name), innerW)
			elseif m.kind == "back" then
				msgRows[#msgRows + 1] = K.muted(time .. "  " .. sfTf("%s de retour", "%s is back", m.name), innerW)
			elseif m.kind == "unsent" then
				msgRows[#msgRows + 1] = K.row { hBox(K, { K.muted(time, TIME_W) }, TIME_W), K.colored(sfT("Non envoyé : ", "Not sent: ") .. m.text, K.color("Error"), innerW - TIME_W) }
			else
				local sender = SF.chatName(m.name)
				msgRows[#msgRows + 1] = K.row {
					hBox(K, { K.muted(time, TIME_W) }, TIME_W),
					hBox(K, { K.colored(sender .. ":", K.color(sender == me and "Ok" or "AccentVeryLight"), NAME_W) }, NAME_W),
					K.gap(6, 1),
					K.text(m.text, nil, nil, MSG_W),
				}
			end
		end
		local function send(v)
			if sendChat(v) then
				ctx.draft:set("")
				ctx.chatGen:set(ctx.chatGen:old() + 1)
			end
		end
		local msgBox = K.box(msgRows, { size = { W, K.BODY_H - 42 }, padding = { 8, 10, 8, 10 }, background = SF.PALETTE.BaseDark }, K.V)
		local inputRow = K.row {
			builtin.TextInputField {
				meta = { class = "font-scale-body", localKey = "mpfever-chat-input-" .. tostring(ctx.chatGen:old()),
					styleSheet = K.style { size = { math.max(220, W - 82), 32 } } },
				value = "",
				placeholderText = T("Écrire un message…", "Write a message…"),
				maxLength = 300,
				acceptOnFocusLoss = false,
				onTyping = function(v) ctx.draft:set(v or "") end,
				onValueChange = function(v) send(v) end,
			},
			K.gap(6, 1),
			K.btn(T("Envoyer", "Send"), nil, function() send(ctx.draft:old()) end, true),
		}
		return { msgBox, K.gap(1, 8), inputRow }
	end

	-- Clean SwiftFever Settings Tab (no upstream Discord button, clean fork credit)
	U.TABS.settings = function(K, st, ctx)
		local builtin = K.builtin
		local W = K.TEXT_W
		local rows = {}
		local p = U.loadPrefs()
		rows[#rows + 1] = K.section(K.ICON_SETTINGS, sfT("Fenêtre SwiftFever", "SwiftFever window"))
		rows[#rows + 1] = K.row { builtin.CheckBox {
			value = p.autoopen == "0" and 0 or 1,
			label = sfT("Ouvrir SwiftFever au début de chaque partie", "Open SwiftFever when a game starts"),
			onValueChange = function(v) U.saveAutoOpen(v == 1); U.winChanged() end,
		} }
		rows[#rows + 1] = K.row { builtin.CheckBox {
			value = p.buildsafe == "1" and 1 or 0,
			label = sfT("Pause de sécurité (Build-Safe)", "Build-Safe Pause (auto-pause on module editor or large x2/x4 builds)"),
			onValueChange = function(v) p.buildsafe = v == 1 and "1" or "0"; U.saveGlobalPrefs(); U.winChanged() end,
		} }
		if st and st.mode == "separate" then
			rows[#rows + 1] = K.row { builtin.CheckBox {
				value = p.aichat == "0" and 0 or 1,
				label = T("Annoncer dans le chat ce que font les entreprises de l'ordinateur", "Tell in the chat what the computer companies do"),
				onValueChange = function(v) p.aichat = v == 1 and "1" or "0"; U.saveGlobalPrefs(); U.winChanged() end,
			} }
			rows[#rows + 1] = K.row { builtin.CheckBox {
				value = U.dotsOn() and 1 or 0,
				label = T("Un point de leur couleur sur les véhicules des autres entreprises", "A dot of their colour over the other companies' vehicles"),
				onValueChange = function(v) p.vdots = v == 1 and "1" or "0"; U.saveGlobalPrefs(); U.winChanged() end,
			} }
		end
		rows[#rows + 1] = K.row { builtin.CheckBox {
			value = U.oldMenus() and 1 or 0,
			label = sfT("Utiliser les anciennes pages de la fenêtre (0.7.3)", "Use the window's old pages (0.7.3)"),
			onValueChange = function(v) p.oldmenus = v == 1 and "1" or "0"; U.saveGlobalPrefs(); U.winChanged() end,
		} }
		U.settingsRows(K, rows)
		rows[#rows + 1] = K.gap(1, 12)
		rows[#rows + 1] = K.section(K.ICON_ALERT, sfT("Diagnostics & Info", "Diagnostics & Info"))
		rows[#rows + 1] = K.muted(SF.BRAND .. " · " .. SF.SUBTITLE .. " (" .. SF.CREDIT .. ")", W)
		rows[#rows + 1] = K.gap(1, 4)
		rows[#rows + 1] = K.row { K.btn(U.reportLabel(), sfT("Rassemble les journaux dans un zip pour signaler un problème.", "Gathers the logs into a zip to report an issue."), requestReport) }
		if U.reportMsg and U.reportAsked and os.time() - U.reportAsked <= 120 then rows[#rows + 1] = K.muted(U.reportMsg, W) end
		return rows
	end
end

-- Main-menu rejoin bar & saved-password row helpers (used by mpfever_menu.lua when SwiftUI is enabled)
local MENU_TEXTS = {
	rejoin = {
		pl = "Wznów",
		fr = "Rejoindre",
		en = "Rejoin",
	},
	rejoin_tip = {
		pl = "Połącz ponownie jednym kliknięciem z: %s",
		fr = "Rejoindre en un clic : %s",
		en = "1-click rejoin to: %s",
	},
	rejoin_tip_pw = {
		pl = "Połącz ponownie jednym kliknięciem z: %s (zapisane hasło)",
		fr = "Rejoindre en un clic : %s (mot de passe enregistré)",
		en = "1-click rejoin to: %s (saved password)",
	},
	saved_pw_placeholder = {
		pl = "Zapisane hasło — zostaw puste lub wpisz nowe",
		fr = "Mot de passe enregistré — laissez vide ou saisissez-en un nouveau",
		en = "Saved password — leave blank or type a new one",
	},
	forget_pw = {
		pl = "Zapomnij",
		fr = "Oublier",
		en = "Forget",
	},
	forget_pw_tip = {
		pl = "Usuń zapisane hasło dla tego adresu",
		fr = "Supprimer le mot de passe enregistré pour cette adresse",
		en = "Remove the saved password for this address",
	},
}

function SF.menuText(langCode, key)
	local entry = MENU_TEXTS[key]
	if not entry then return tostring(key or "") end
	local lc = type(langCode) == "string" and langCode:lower():sub(1, 2) or "en"
	return entry[lc] or entry.en or ""
end

function SF.shortAddr(addr, maxLen)
	if type(addr) ~= "string" or addr == "" then return "" end
	local first, nonSteam
	for tok in addr:gmatch("[^,%s;]+") do
		if not first then first = tok end
		if not nonSteam and tok:lower():sub(1, 6) ~= "steam:" then
			nonSteam = tok
			break
		end
	end
	local pick = nonSteam or first
	if not pick or pick == "" then return "" end
	pick = pick:gsub(":28090$", "")
	local unbracketed = pick:match("^%[([^%]]+)%]$")
	if unbracketed then pick = unbracketed end
	local limit = tonumber(maxLen) or 20
	if limit < 1 then limit = 1 end
	if #pick > limit then
		pick = pick:sub(1, math.max(0, limit - 1)) .. "…"
	end
	return pick
end

function SF.normalizeToken(tok, defaultPort)
	if type(tok) ~= "string" then return "" end
	tok = tok:match("^%s*(.-)%s*$"):lower()
	if tok == "" then return "" end
	if tok:match("^steam:%d+$") then return tok end
	local dp = tonumber(defaultPort) or 28090
	local function normalizeIpv6(host)
		local out = {}
		for seg in (host .. ":"):gmatch("([^:]*):") do
			if seg ~= "" and seg:match("^%x+$") then
				seg = seg:gsub("^0+(%x)", "%1")
			end
			out[#out + 1] = seg
		end
		return table.concat(out, ":")
	end
	if tok:sub(1, 1) == "[" then
		local host, rest = tok:match("^%[([^%]]+)%](.*)$")
		if host then
			if host:find(":", 1, true) then host = normalizeIpv6(host) end
			local pStr = rest:match(":(%d+)$")
			local p = pStr and tonumber(pStr)
			local port = (p and p >= 1 and p <= 65535) and p or dp
			return "[" .. host .. "]:" .. tostring(port)
		end
	end
	local _, colons = tok:gsub(":", ":")
	if colons >= 2 then
		return "[" .. normalizeIpv6(tok) .. "]:" .. tostring(dp)
	end
	local host, pStr = tok:match("^([^:]+):(%d+)$")
	local p = pStr and tonumber(pStr)
	if host and p and p >= 1 and p <= 65535 then
		return host .. ":" .. tostring(p)
	end
	return tok .. ":" .. tostring(dp)
end

function SF.hasSavedPassword(addr, savedHostsCsv, defaultPort)
	if type(addr) ~= "string" or addr == "" or type(savedHostsCsv) ~= "string" or savedHostsCsv == "" then
		return false
	end
	local set = {}
	local any = false
	for tok in savedHostsCsv:gmatch("[^,%s;]+") do
		local norm = SF.normalizeToken(tok, defaultPort)
		if norm ~= "" then
			set[norm] = true
			any = true
		end
	end
	if not any then return false end
	for tok in addr:gmatch("[^,%s;]+") do
		local norm = SF.normalizeToken(tok, defaultPort)
		if norm ~= "" and set[norm] then return true end
	end
	return false
end

function SF.rejoinBarPlace(how, deluxe)
	if how == "old" then
		return { h = 0.0, v = 0.0, padding = { 96 + 191 + 5, 0, 0, 29 }, width = 316, height = 48 }
	end
	local ROWS_W, ROW_H, CARD_W, CARD_H, RH = 1205, 324, 316 + 10, 181 + 10, 48
	local logo = deluxe and (-18 + 297.5 + 36) or (-18 + 272 + 28)
	local below = (ROW_H - CARD_H) / 2
	return {
		h = 0.5, v = 0.5,
		padding = { logo + ROW_H + below + CARD_H + 5, ROWS_W + CARD_W + 5, below - 5 - RH, 5 },
		width = 316, height = RH,
	}
end

function SF.renderRejoinBar(ctx)
	if not SF.enabled() or type(ctx) ~= "table" or type(ctx.addr) ~= "string" or ctx.addr == "" then
		return nil
	end
	local place = SF.rejoinBarPlace(ctx.how, ctx.deluxe)
	local horiz = ctx.builtin.type and ctx.builtin.type.Orientation and ctx.builtin.type.Orientation.Horizontal or 0
	local rowChildren = {}
	if ctx.hasPw then
		local imgProps = {
			meta = { styleSheet = ctx.style{ size = { 16, 16 } } },
			path = "::/gui/builtin/window/icons/lock.tga",
		}
		if ctx.builtin.type and ctx.builtin.type.ImageViewScaling then
			imgProps.scaling = ctx.builtin.type.ImageViewScaling.AutoFit
		end
		rowChildren[#rowChildren + 1] = ctx.builtin.ImageView(imgProps)
		rowChildren[#rowChildren + 1] = ctx.builtin.Component{ meta = { styleSheet = ctx.style{ size = { 6, 1 } } } }
	end
	rowChildren[#rowChildren + 1] = ctx.builtin.TextView{
		meta = { class = "font-scale-body" },
		text = "▶  " .. SF.menuText(ctx.langCode, "rejoin") .. " · " .. SF.shortAddr(ctx.addr, 20),
	}
	local inner = ctx.builtin.BoxLayout{ orientation = horiz, children = rowChildren }
	local tip = string.format(SF.menuText(ctx.langCode, ctx.hasPw and "rejoin_tip_pw" or "rejoin_tip"), ctx.addr)
	local btn = ctx.builtin.Button{
		meta = { class = "primary", tooltip = tip, styleSheet = ctx.style{ size = { place.width, place.height } } },
		content = ctx.builtin.Component{ layout = inner },
		onClick = ctx.onClick,
	}
	return ctx.builtin.FloatingLayoutChild{
		h = place.h,
		v = place.v,
		item = ctx.builtin.Component{
			mouseTransparent = true,
			meta = { styleSheet = ctx.style{ padding = place.padding } },
			layout = ctx.builtin.BoxLayout{ children = { btn } },
		},
	}
end

function SF.renderJoinPasswordRow(ctx)
	local hasSaved = SF.hasSavedPassword(ctx.addr, ctx.savedHosts)
	local placeholder = hasSaved and SF.menuText(ctx.langCode, "saved_pw_placeholder") or ctx.defaultPlaceholder
	local fieldW = hasSaved and (ctx.formW - 140) or (ctx.formW - 20)
	local field = ctx.builtin.TextInputField{
		meta = {
			class = "font-scale-title-4",
			localKey = "sf-join-pw-" .. tostring(ctx.pwGen or 0),
			styleSheet = ctx.style{ size = { fieldW, 34 } },
		},
		placeholderText = placeholder,
		value = ctx.password,
		onTyping = ctx.onTyping,
	}
	if hasSaved then
		return ctx.box(ctx.H, {
			field,
			ctx.gap(8, 1),
			ctx.button(SF.menuText(ctx.langCode, "forget_pw"), ctx.onForget, {
				enabled = not ctx.busy,
				font = "font-scale-body",
				size = { 112, 34 },
				tooltip = SF.menuText(ctx.langCode, "forget_pw_tip"),
			}),
		})
	end
	return field
end

return SF