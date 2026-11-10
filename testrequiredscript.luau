print("I am the test required script, tester of scripts that get required.")
print("I am going to return a function called 'gaming'")
print("I'm also going to deferred-require the original script. Gaming will use its result.")

local getOrCreateTestScript = deferredRequire("F:/Users/Xan/source/godot/luau_cs_bridge/testscript.luau")

local function gaming()
	return getOrCreateTestScript()
end

return gaming