const AllMembersTest = CSharpType "Luau.API.Tests.AllMembersTest"

local instance = AllMembersTest("namespace")
print(instance.Property)

local instance = AllMembersTest("namespace", "entry")
print(instance.Property)