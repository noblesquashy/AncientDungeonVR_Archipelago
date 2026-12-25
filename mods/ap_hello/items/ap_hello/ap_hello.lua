-- AP Hello: roadmap step 2 load test.
-- Every line it logs starts with "[APHELLO:ap_hello]" so we can grep Player.log for it.
-- It also checks, read-only, which standard Lua globals exist (io, os, require ...),
-- a first look at the step 3 sandbox question. It never opens files or sockets.

function Tag()
	return "[APHELLO:" .. tostring(pickup.id) .. "] "
end

function Say(msg)
	logging.Log(Tag() .. msg)
end

function ADVR.onLoad()
	pickup.weight = 0              -- never rolls naturally; grant it with: applyupgrade ap_hello
	pickup.maxAmount = 1
	pickup.amountUses = -1
	pickup.price = 1
	pickup.tier = 1
	pickup.spawnsIn = {relicPool.SPECIAL}
	pickup.supportedInMultiplayer = true

	Say("onLoad ran")
	ProbeGlobals()
end

function ProbeGlobals()
	local names = {"io", "os", "require", "load", "loadfile", "dofile", "loadstring",
		"package", "string", "table", "math", "coroutine", "bit32", "json", "print", "_G"}
	-- NOTE: ADVR replaces Lua's type() with its C# Type binding, so we can't call type() here.
	-- tostring() shows nil for a missing global, "function: ..." / "table: ..." otherwise.
	for _, name in ipairs(names) do
		local ok, result = pcall(function() return _G[name] end)
		Say("global " .. name .. " = " .. (ok and tostring(result) or ("error: " .. tostring(result))))
	end
	local ok, msg = pcall(function()
		return "io.open = " .. tostring(io and io.open) .. ", io.write = " .. tostring(io and io.write)
			.. ", os.time = " .. tostring(os and os.time) .. ", os.getenv = " .. tostring(os and os.getenv)
			.. ", os.execute = " .. tostring(os and os.execute)
	end)
	Say(ok and msg or ("io/os probe error: " .. tostring(msg)))
end

function ADVR.onPickup()
	Say("onPickup started")
	-- pcall so a failure inside the game's RegisterItem gets logged with its message
	local ok, err = pcall(function() pickup.RegisterItem() end)
	if ok then
		Say("onPickup ran: relic granted to local player")
	else
		Say("RegisterItem failed: " .. tostring(err))
	end
end

function ADVR.onPickupProxies()
	pickup.RegisterItemNoSync()
	Say("onPickupProxies ran: another player got this relic")
end

-- Global events: do they reach a relic nobody has picked up yet?
-- Each one logs only the first time, to keep the log readable.
SeenEvents = {}

function Once(name, msg)
	if not SeenEvents[name] then
		SeenEvents[name] = true
		Say("first " .. name .. (msg or ""))
	end
end

function ADVR.onGlobalTick()
	Once("onGlobalTick")
end

function ADVR.onRunStart(inLoadRoutine)
	Say("onRunStart (inLoadRoutine=" .. tostring(inLoadRoutine) .. ")")
end

function ADVR.onPrePickupTaken(item)
	local id = "?"
	pcall(function() id = item.rolledItem.id end)
	Say("onPrePickupTaken: " .. tostring(id))
	return true -- never block the pickup
end

function ADVR.onPickupTaken(item)
	local id = "?"
	pcall(function() id = item.rolledItem.id end)
	Say("onPickupTaken: " .. tostring(id))
end
