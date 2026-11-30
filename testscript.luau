const AllMembersTest = ManagedType "Luau.API.Tests.AllMembersTest"

local instance = AllMembersTest("a", "b")
print(instance.Property)
instance.field = 12345
instance.IntProperty = 12345
instance.TestEvent:Connect(function (i, b)
	print(i, b)
end)
instance:FireEvent(1, true)
instance:MethodWithDefaultParameter()
instance:MethodWithDefaultParameter(69)