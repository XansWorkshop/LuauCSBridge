--!nocheck
const ExtendableType = ManagedType("Luau.API.Tests.ExtendableType")
const MyCustomType = ExtendableType:Extend("MyCustomType", function (api)
	function api:MyMethod(value)
		local result = self.base:MyMethod(value) * 2
		self.base:ThisCantBeCalledUsingBase() -- Should error
		return result
	end

	return function (this, value)
		this.SomeProperty = string.reverse(value)
	end
end)
const No = MyCustomType:Extend("MyCustomerTypeButNotLikeAPatron", function (api)
	return nil
end)


local instance = ExtendableType("Property")
print(instance.SomeProperty) -- Should output "Property"
print(instance:MyMethod(5)) -- Should output 5
print(instance:ThisCantBeCalledUsingBase()) -- Should output true

instance = MyCustomType("Property")
print(instance.SomeProperty) -- Should output "Property", backwards
print(instance:MyMethod(5)) -- Should not complete execution

