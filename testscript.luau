const TestGenericType = ManagedType "Luau.API.Tests.TestGenericType`1"

print(TestGenericType)
--TestGenericType.DoThing(nil)
const TestGenericTypeInt = TestGenericType:MakeGenericType("int")
print(TestGenericTypeInt)
TestGenericTypeInt.DoThing(69)