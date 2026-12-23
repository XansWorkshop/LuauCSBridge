-- Get the built-in CustomEvent type, alias it as just "CustomEvent".
const CustomEvent = Luau.API.Types.CustomEvent

-- To create the object, I call it:
local myEvent = CustomEvent()

-- Subscribing to an event:
local subscription = myEvent.Event:Connect(function (...)
	-- "Event" is the name of the member in C#. :Connect() is exposed on it.
	print(...)
end)

-- Calling methods (this is true for both static and instance methods, use ':')
myEvent:Fire(1, 2, 3, 4, 5)
subscription:Disconnect() -- Unsubscribe