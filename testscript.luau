const CustomEvent = ManagedType "Luau.API.Types.CustomEvent"

local event, fire = CustomEvent()

event.Event:Connect(function (...)
	print(...)
end)

function DoOtherThing()
	fire(1, 2, 3)
end

function DoThing()
	DoOtherThing()
end

DoThing()
