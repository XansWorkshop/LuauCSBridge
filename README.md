# Luau-C# Bridge

This is an experimental platform designed for [Godot: Conservatory Edition](https://github.com/XansWorkshop/conservatory-godot) which implements a Luau layer into C#.

## Requirements

* This operates on our [custom fork of Luau](https://github.com/XansWorkshop/luau), which has a slightly updated API.
* This expects to be running under Godot, but very little code is dependent on Godot API members. Use at your own peril!

# Features

The Luau-C# Bridge offers several key features that set it head and shoulders above other implementations of its type.

## Easy, Controllable API Exposure

Adding C# types, methods, properties, and constructors to the system requires initialization. The initializer system uses a somewhat simple setup, wherein you give it `Assembly` instances, and then one or more special "Candidate Selector" predicates. These predicates filter out members in assemblies, allowing you to control your public API with granularity. These selectors can be stacked together and target their own sections of the codebase at your own desire.

If you want a Luau environment to have access to C# stuff, simply call `SetupForCSharpInterop` on your `LuauState` instance and it does all the rest. Once done, members are exposed via namespace. For instance, if a type exposed to Luau is located at `YourNamespace.SomethingElse.YourClass`, then it is accessed in Luau via `YourNamespace.SomethingElse.YourClass`. Scripts can store it in a `local` for convenient access.

## `PushCSMethod()`

This is a method in the C# `LuauState` object (which wraps a `lua_State`), which allows **pushing an entire C# method to the Luau stack, complete with parameter checking and type conversion.**

All exposed (see above) C# methods are compatible with this system. This is probably the most complex bit of wizardry that this library has to offer, featuring **dynamic IL generation for maximum performance** (at the cost of a longer startup time and more memory usage). 

The generated IL wraps the specific arguments for the given C# method precisely, converting it into a cached Luau closure seamlessly in the background with a very low cost for crossing between the Luau/C# boundary. Values are read off of the Luau stack, checked (including with strict type inheritance checks for classes), and iff all types are correct, the original C# method is called. All you have to care about is giving the system your method. It does the hard work of ensuring the types are correct, **including with type inheritance!**

Nullable structs are automatically interpreted as allowing that struct type or `nil`. Likewise, for reference types, C#'s built in `[AllowNull]` attribute can be added to inform the Luau bridge that `nil` is acceptable. Note that due to the fact that it is an opaque implementation, the `?` symbol when Nullable Reference Types has been enabled **will not** be used to tell Luau if a value can be nil. You must explicitly use `[AllowNull]`.

On top of this, methods are given comprehensive and useful error messages, like these examples:
* `Method 'name_here' is an instance method and should be called on an instance of DeclaringTypeName with a ':' symbol, not a '.' symbol.`
* `Attempt to index DeclaringTypeName with a key of type 'luau_type_name'. Properties are strings.`
* `Invalid attempt to access static property 'name_here' from an instance. To use this property, you must use it on the DeclaringTypeName class directly."`
* `Invalid attempt to set property 'name_here' on an instance of DeclaringTypeName. This property is read-only.`
* `DeclaringTypeName has no such property or method named 'name_here'.`
* And more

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

# Limitations

There are some limitations to this system as well.

## Only Constructed Generic Types

It is not possible to bind to open generic types. That is, you cannot bind to `MyType<>`, because there is no way to guarantee that the generic parameter `T` is supported by Luau. Instead, you have to bind to a specific constructed instance, like `MyType<object>`, which can be exported to Luau because the type is known ahead of time.

## No Tuple Properties

This is somewhat nonsensical anyway.

## Type Count Limitation

The type tag system is used in Luau for registering C# types. The base Luau limit of 128 is very small, in this fork it's expected to be 1024 or greater. You may need to compile Luau yourself if you have too many types.