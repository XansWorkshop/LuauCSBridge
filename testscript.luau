--!nocheck
const AllMembersTest = ManagedType("Luau.API.Tests.AllMembersTest")

print(AllMembersTest:RawMethod())
local instance = AllMembersTest("", "")
print(instance:RawMethod())