# Luau-C# Bridge

This is an experimental platform designed for [Godot: Conservatory Edition](https://github.com/XansWorkshop/conservatory-godot) which implements a Luau layer into C#. It is intended for the game's mod loader.

## Requirements

* This operates on a [custom fork of Luau](https://github.com/XansWorkshop/luau), which has a slightly updated API.
* This expects to be running under Godot. However, Godot interop can be disabled for a more general runtime.

# Features

The Luau-C# Bridge offers several key features that set it head and shoulders above other implementations of its type.

## Easy, Safe, Controllable API Exposure

API Exposure is done through a class `MemberAccessMarshal`. This type is responsible for correlating member names into their concrete references, which in turn allows Luau to use them. This system is cached for performance on the Luau end, so the C# layer only needs to be crossed once to load a method into the system.

A default implementation of this exists for convenience wherein types and members are decorated with the `[ExposeToLuau]` attribute. This is the recommended method.

### Sandboxing By Default

Sandboxing is enabled by default as a core feature. Every new script is a child of a shared "global state" (n.b. this is different than Lua's internal global state), but is given its own environment and globals table. If you have written code for Roblox, this is effectively the same way it works, wherein no scripts share an environment.

In the backend, this has a huge benefit, which is that the global state's registry is properly global to *every* state.

### It Also Works The Other Way

Probably the coolest feature of this system. The Luau-C# Bridge features a full interoperability layer between C# and Luau, allowing you to not only use C# features in Luau, but also use Luau features in C#, including:

* `StrongTableReference`, to represent a `table` in C#.
	* Implemented as `IEnumerable<ReadOnlySpan<object>>`; **you can `foreach` loop over a Luau table**, and it will use `__iter` and other features supported purely within Luau, supporting the iterator's ability to return any number of values intrinsically.
	* Supports (Raw)Get/Set; you can read and write to the table like a dictionary, and it supports `__index` and `__newindex`.
* `StrongFunctionReference`, to represent a `function` in C#.
	* Supports `CreateDelegate<TDelegate>` to **allow calling Luau functions as a C# delegate method, with type checking.**
* `StrongUserdataReference`, to represent a non-C# `userdata` in C#.
	* Also supports enumeration like tables, granted it implements the `__iter` metamethod.

There's also some helper types:
* `LuauIterator` is an `IEnumerator`-like implementation which uses `MoveNext()`, but instead of having a `Current` property, it has a `PushValues` method which allows pushing the last result into the Luau stack.
* `LuauEnumerator` is the same thing, but a proper enumerator. Its `Current` property is `ReadOnlySpan<object>` storing the value(s) returned by the Luau iterator on its last call.

### Method Arguments and Pushing C# Functions

The bridge will automatically convert all values on the Luau stack into the appropriate C# type for you. This means it becomes trivially easy to integrate C# methods via the custom `LuauState.PushCSFunction` utility method, which accepts a traditional `MethodInfo`, `ConstructorInfo`, or `Delegate` argument and handles all the hard work of creating the C function for you!

In addition to the automatic argument conversion, **tuple return types are also supported**. A C# method can return `ValueTuple<...>` which will be unpacked in Luau. There is no limit to the size of the tuple, either:

```cs
public (int, string) MyMethod() {
	return (5, "pebbles"); // yooooooo
}
```
```lua
local amount, term = instance:MyMethod()
print(amount, term) -- 5	"pebbles"
```

Finally, C# methods can also accept varargs (`...` in Luau) using the built in `params` keyword:

```cs
public void MyMethod(int something, bool somethingElse, params object?[] additional) { }
```

The array type can be any supported Luau type to impose a type restriction on all the passed arguments. `object?` allows any type.

### Custom Require Behavior

`require()` does not use Luau's built in system. Instead it operates on a custom system driven by a class called `LuauRequireBehavior`.

This class is responsible for intercepting *all* calls to `require()`, including the caching of results and the loading of programs. Thus, you have full control over precisely how `require` works every step of the way. Note that one rule is imposed, which is that `require()` must return one value.

***

## Using C# Types in Luau

To use C# types in Luau, the custom global function `ManagedType()` is used. It accepts one argument, which is the fully qualified name of a C# `Type`. It returns that C# type. To construct the type, you call it, like a function. This mimics the C syntax for stack construction:

```luau
const MyClass = ManagedType("My.Namespace.MyClass")
local instance = MyClass("arguments", 123)
```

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

