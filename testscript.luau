--!nocheck
const ExtendableType = ManagedType("Luau.API.Tests.ExtendableType")
const MyCustomType = ExtendableType:Extend("MyCustomType", function (api)
	function api:MyMethod(value)
		return value * 2
	end

	return function (this)
		this.SomeProperty = "Yeah that's a property."
	end
end)


local instance = ExtendableType()
print(instance.SomeProperty) -- Should output nil
print(instance:MyMethod(5)) -- Should output 5

instance = MyCustomType()
print(instance.SomeProperty) -- Should output "Yeah that's a property."
print(instance:MyMethod(5)) -- Should output 10

