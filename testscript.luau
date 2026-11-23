local AllMembersTest = require("Luau.API.Tests.AllMembersTest")
print("AllMembersTest type:", AllMembersTest)
AllMembersTest:TestStaticMethod()

local instance = AllMembersTest()
print("field:", instance.field)
print("Property:", instance.Property)
print("GetHashCode():", instance:GetHashCode())
-- instance.ThisIsReadOnlyInLuau = "This will cause an error"

print("TestEvent:", instance.TestEvent)
local connection = instance.TestEvent:Connect(function (intValue, boolValue)
	print("integer", intValue)
	print("boolean:", boolValue)
end)
print("Connection:", connection)
instance:FireEvent(123, true)
connection:Disconnect()
instance:FireEvent(456, false) -- Should not print.