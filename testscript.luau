--!strict
const AllMembersTest = ManagedType "Luau.API.Tests.AllMembersTest"
type AllMembersTest = Instance & typeof(AllMembersTest)

local instance: AllMembersTest = AllMembersTest("a", "b")
print(instance[1])
print(instance[2])
print(instance[3])
instance[1] = 123
instance[2] = 69
instance[3] = 420
print(instance[1])
print(instance[2])
print(instance[3])