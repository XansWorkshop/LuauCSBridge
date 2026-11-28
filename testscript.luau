local a = tointeger(1000)
local b = tointeger(773)
local c = tointeger(2)
print(a + b, typeof(a + b))
print(a - b, typeof(a - b))
print(a / b, typeof(a / b))
print(a * b, typeof(a * b))
print(a % b, typeof(a % b))
print(a // b, typeof(a // b))
print(a ^ c, typeof(a ^ c))


print(tointeger(1) == 1)
print(string.format("%X", bit64.bor(tointeger("0xAAAAAAAA00000000"), tointeger("0x0000000012345678"))))