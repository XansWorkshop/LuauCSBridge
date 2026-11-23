import "Luau.API"

local function MyCoolFunction()
	print("The script that declared this function is:", script)
	print("The script running this function right now is: ", LuauScript:GetExecutingScript())
end

return MyCoolFunction

