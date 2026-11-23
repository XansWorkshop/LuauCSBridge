local AllMembersTest = require("Luau.API.Tests.AllMembersTest")

local instance = AllMembersTest()
for ordinal, value in instance do
	print(ordinal, value)
end