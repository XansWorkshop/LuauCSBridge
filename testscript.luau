--!strict
const AllMembersTest = ManagedType "Luau.API.Tests.AllMembersTest"
type AllMembersTest = Instance & typeof(AllMembersTest)
const AllMembersTest2 = ManagedType "Luau.API.Tests.AllMembersTest2"
type AllMembersTest2 = Instance & typeof(AllMembersTest2)

local instance: AllMembersTest = AllMembersTest("a", "b")
local instance2: AllMembersTest2 = AllMembersTest2()

instance.MethodWithDefaultParameter(instance2) -- Should error