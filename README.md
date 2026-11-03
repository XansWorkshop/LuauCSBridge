# Luau-C# Bridge

This is an experimental platform designed for [Godot: Conservatory Edition](https://github.com/XansWorkshop/conservatory-godot) which implements a Luau layer into C#.

## Requirements

* This operates on our [custom fork of Luau](https://github.com/XansWorkshop/luau), which has a slightly updated API.
* This expects to be running under Godot, but very little code is dependent on Godot API members. Use at your own peril!

# Features

The Luau-C# Bridge offers several key features that set it head and shoulders above other implementations of its type.

## Easy, Controllable API Exposure

Adding C# types, methods, properties, and constructors to the system requires initialization. The initializer system uses a somewhat simple setup, wherein you give it `Assembly` instances, and then one or more special "Candidate Selector" predicates. These predicates filter out members in assemblies, allowing you to control your public API with granularity. These selectors can be stacked together and target their own sections of the codebase at your own desire.

C# members are exposed via namespace. For instance, if a type exposed to Luau is located at `YourNamespace.SomethingElse.YourClass`, then it is accessed in Luau via `YourNamespace.SomethingElse.YourClass`. Scripts can store it in a `local` for convenient access.

## `PushCSMethod()`, `PushManaged()`, `PushEnum()`

The crown jewel of this system. The interoperability layer makes it possible to seamlessly push known managed types (structs and classes) into Luau, and get them out of Luau just as easily.

## Optional Parameter Support

Luau does not natively support method overloading (nor did base Lua). However, in C#, an alternative is provided in the form of optional parameters. Unlike overloads, the Luau bridge **does** support default parameters. Any default parameters present in the C# method signature will be inherited by the Luau function as well, so that `nil` values are interpreted as a desire to use the default value as specified in C#.

## `ValueTuple` Support

Functions that return values of type `ValueTuple<...>` are automatically handled by the system and interpreted as functions that return multiple Luau values. **This even works for oversize tuples** (the kind that return more than 8 values) without any extra effort required on your part.

```cs
public static (int, string) MyFunction() {
	return (5, "Pebbles");
}
```

```lua
local num, str = MyFunction()
print(num) -- 5
print(str) -- Pebbles
```

## Improved Debugging

To assist in debugging, it is possible to dump the stack *values* of Luau into the output. Printed objects are precise, for instance, printing a `function` will print its name and origin, instead of just a memory address:

```lua
local obj = MyCSharpClass.new()
function MySpecialFunction() end
print(typeof(obj.SomeMethod))
print(tostring(obj.SomeMethod))
print(tostring(MySpecialFunction))
```
```
function
C# Method :: MyCSharpClass::SomeMethod @ 0x0123456789ABCDEF
Lua Function :: MySpecialFunction @ 0x0123456789ABCDEF
```

## Rich API

### Classes and Structs

Properties can be exposed as well as methods. Properties and methods both take note as to whether or not they are static, and will raise appropriate error messages for invalid access. The same is true for read-only/write-only properties. Fields cannot be exposed at this time, but it is under consideration.

### `IEnumerable<T>` to `__iter`

It is possible to select one implementation of IEnumerable&lt;T&gt; to export to Luau. The interoperability layer will expose it through Luau's `__iter` metamethod:

```cs
[ExposeToLuau(EnumerableType = typeof(IEnumerable<string>))]
public class MyClass : IEnumerable<string> {
	[LuauConstructor]
	public MyClass() {}

	// No attribute needed here, due to it being in the expose attribute up top.
	public IEnumerator<string> GetEnumerator() {
		for (int i = 0; i < 3; i++) {
			yield return $"String {i}";
		}
	}
}
```

```lua
local myInstance = MyClass() -- Call its constructor.
for ordinal, value in myInstance do -- __iter allows this.
	print(ordinal, value)
end
```

Output:
```
String 1
String 2
String 3
```

### Automatic ToString

The `ToString()` method (instance, returns `string`, parameterless) is exposed in every Luau class. It is possible to print the static type itself, and any instance of that type.

### Operators

All C# operators that have equivalent Luau counterparts can be exposed natively, i.e.

```cs
[LuauMethod]
public static MyType operator +(MyType left, MyType right) { /* ... */ }
```
```lua
local a = MyType()
local b = MyType()
print(a + b) -- This works, __add points to C# operator +
```

Note that due to limitations in Luau, only some comparisons are possible. `__eq` is used for inequality by inverting the result. `__lt` and `__le` (for `<` and `<=` respectively) exist, but greater counterparts do not.

### Type Hierarchy

The Luau types mimic the C# type hierarchy, including virtual method calls and property lookups. All Luau-exposed C# types have a `:GetType()` method and an `:IsA(type)` method.

### Enums

Enums are natively supported in the bridge, including flag operations. Luau does not have bitwise operators, but does expose `bit32`. However, enums can be 64 bit integers, which cannot be cleanly represented in Lua's `number` type.

Enums have the following API:
```lua
enumValue:Combine(a, b, ...) -- Equivalent to a logical OR statement (enumValue | a | b | ...)
enumValue:Filter(a, b, ...) -- Equivalent to a logical AND statement (enumValue & (a | b | ...))
enumValue:HasAnyOf(a, b, ...) -- Equivalent to (enumValue & (a | b | ...)) != 0
enumValue:HasAllOf(a, b, ...) -- Equivalent to (enumValue & (a | b | ...)) == (a | b | ...)
enumValue:HasNoneOf(a, b, ...) -- Equivalent to (enumValue & (a | b | ...)) == 0
enumValue:Invert() -- Equivalent to ~enumValue
```

The Enum class also supports `__iter` which can be used to iterate over every value of a specific type.
```lua
for ordinal, name, value in SomeEnum do
	-- ...
end
```

# Limitations

There are some limitations to this system as well.

## Only Constructed Generic Types

It is not possible to bind to open generic types. That is, you cannot bind to `MyType<>`, because there is no way to guarantee that the generic parameter `T` is supported by Luau. Instead, you have to bind to a specific constructed instance, like `MyType<object>`, which can be exported to Luau because the type is known ahead of time.

## No Tuple Properties

This is somewhat nonsensical anyway.

## Type Count Limitation

The type tag system is used in Luau for registering C# types. The base Luau limit of 128 is very small, in this fork it's expected to be 1024 or greater. You may need to compile Luau yourself if you have too many types.

# API

