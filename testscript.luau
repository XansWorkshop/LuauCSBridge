local MyType = {}
function MyType:__iter()
	return function (privateState, publicState)
		if publicState <= 10 then
			if publicState == 5 then
				privateState.a = "a except not this time"
			end
			return publicState + 1, privateState.a, privateState.b, privateState
		else
			return nil
		end
	end, {a = "a", b = "b"}, 1
end

return setmetatable(MyType, MyType)

