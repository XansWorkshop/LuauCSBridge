const AllMembersTest = CSharpType "Luau.API.Tests.AllMembersTest"

local instance = AllMembersTest()

--[[
print(instance ^ "power text!")
print(instance .. "concat text!")

print(typeof(AllMembersTest))
print(typeof(instance))

print(EnumTest)
print(EnumTestFlags)

print(EnumTest.A)
print(EnumTest.B)
print(EnumTest.C)

print(EnumTestFlags.None)
print(EnumTestFlags.A)
print(EnumTestFlags.B)
print(EnumTestFlags.C)
--]]

local value: integer = AllMembersTest.MAX

print(typeof(value))
print(tostring(value))