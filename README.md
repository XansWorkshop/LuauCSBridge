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

## Luau to C# is Bidirectional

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

## Automatic Method Adapters

### Supported Method Types (Adapters)

The bridge automatically converts values on the Luau stack to their equivalent C# type, and converts C# references/values to their equivalent Luau type as well. (see [Supported C# Types](#supported-c-types) below for the conversions and supported arguments).

With this feature, the bridge is also able to dynamically generate **adapter methods**, `DynamicMethod`-based methods that are compiled on the fly specifically for a desired C# method. The adapter system supports:
* `MethodInfo` (both static and instance methods)
* `ConstructorInfo`
* `Delegate` (including closures, where variables are captured)
* `MulticastDelegate` (including closures, where variables are captured)

### Supported C# Types

Any C# type is technically supported, but some have special handling to make them work in Luau.

* `object` (to push any instance onto the stack that is not explicitly handled below)
* `Type` and `RuntimeTypeHandle` (to push a type declaration onto the stack)
* All C# primitive types (`bool`, `sbyte`, `byte`, `short`, `ushort`, `int`, `uint`, `long`, `ulong`, `nint`, `nuint`, `float`, `double`, `char`) + Additional numeric types `decimal` and `Half`
	* Integer types (including `char`) are pushed as Luau's 64 bit `integer` type.
	* Floating point types are pushed as Luau's `number` type.
	* Bool is pushed as Luau's `boolean` type (obviously).
* `string` and, when enabled, `Godot.StringName` (for Luau's `string` type).
* `byte[]`, `ImmutableArray<byte>`, and `IEnumerable<byte>` (for Luau's `buffer` type).
* `Vector2`, `Vector3`, `Vector4`, `Vector128<float>`, `Quaternion`, `Plane` (for Luau's `vector` type).
* `StrongFunctionReference` (pushes the represented `function` onto the stack).
* `StrongTableReference` (pushes the represented `table` onto the stack).
* `StrongUserdataReference` (pushes the represented `userdata` (or light userdata) onto the stack).
* `LuauState` (this represents `thread` values in Lua, so you can push a custom `LuauState` to serve as a coroutine, for example).
* `Delegate` types, granted they are compatible with `StrongFunctionReference` (no `ref`/`in`/`out` parameters, no `ref struct` parameters, no more than 16 parameters, all types must be supported).
* `KeyValuePair<TKey, TValue>` is supported primarily for the return values below, and cannot be created in Luau.

**Note:** If a C# type is not marked as explicitly allowed by one or more `MemberAccessMarshal`s, attempting to use any members of that type will raise an error. As such, this does mean it is possible to pass any object into Luau, but the object will be unusable if it's not marked as allowed.

## Parameter Conversion

The system **does not** support overloading methods. However, it **does** support methods with default parameters. In cases where `nil` should be allowed, the `[AllowNil]` attribute can be added to parameters, otherwise `nil` values passed into a method (or values that are forgotten) will raise an error, unless they have a default value, in which case the default value will be assumed.

**Generic method parameters are not supported unless a constructed generic method is pushed to the Luau stack.** There is interest in making "erased generic" methods work, wherein the type parameter `T` is assumed to be its constraint (i.e. if I have `where T : Enum` then it just assumes `T = Enum`. This is the same technique Java uses in type erasure of its generics).

### Luau-Specific Types

C# methods can also accept some special parameters. `StrongFunctionReference`, `StrongTableReference`, and `StrongUserdataReference` can be used to accept callbacks, tables, and userdatas (though `object` is recommended here) from Luau. `LuauState` can also be used to accept coroutines as an argument.

### VarArgs

A C# method can have its final parameter set to `params T?[] whateverNameHere` to accept varargs, optionally restricting the type if `T` is not `object` from Luau. In this case, all remaining method arguments that are available from the Luau stack are included in this array.

## Return Value Conversion

### `ValueTuple<...>`

The system also implements multiple-return methods using `ValueTuple<...>`. It is standard for Lua functions to return more than one value, so being able to do this from the C# side is equally important, especially to avoid table allocations.

```cs
public (int, string) MyMethod() {
	return (5, "pebbles"); // yooooooo
}
```
```lua
local amount, term = instance:MyMethod()
print(amount, term) -- 5	"pebbles"
```

### Arrays and `IEnumerable`

Methods can also return any `Array` or `ImmutableArray<T>`. In these cases, the return value will be interpreted into an array-like `table`. Nested arrays and recursive arrays are supported and will be accurately interpreted.

In cases where it is unclear what the return value should be, the system offers the `[ReturnAsTable]` attribute, which instructs the system that if the method's return type is `IEnumerable`, it should turn it into a table, rather than returning the literal object.

## Property and Field Adapters

The system can expose both static and instance properties and fields. Properties can choose to artificially limit their getter/setter as well.

## Event Adapters

The system also supports the exposure of `EventInfo`, through an intermediary type called `EventHandle`, allowing events to be subscribed to and unsubscribed from in Luau. The event API is based heavily upon Roblox's implementation of `RBXScriptSignal`, with an almost exact API.

```luau
-- Subscribe to the event
local connection = myInstance.SomeEvent:Connect(function (arg1, arg2, ...)

end)

connection:Disconnect() -- Unsubscribe from the event
```

Like Roblox's implementation, events **cannot** be fired from Luau by default. The object which declares the event will have to declare a separate method that is exposed to Luau to fire the event.

Also like Roblox, an analogue to their `BindableEvent` Instance exists, called `CustomEvent`. Its API is also nearly identical, but with a vital difference, in that events can be constructed "privately":

```luau
const CustomEvent = ManagedClass "Luau.API.Types.CustomEvent"

local myPublicEvent = CustomEvent()
myPublicEvent.Event:Connect(function (...)
	-- ...
end)
myPublicEvent:Fire(1, 2, 3) -- OK. Fires the event.

-- OR... --

local myPrivateEvent, fire = CustomEvent(true) -- Note the second return value
myPrivateEvent.Event:Connect(function (...)
	-- ...
end)
myPrivateEvent:Fire(1, 2, 3) -- This causes an error. The event is private, so its Fire method cannot be used.
-- Instead:
fire(1, 2, 3) -- This raises the event.
```

## Iterator Support

Types that implement `IEnumerable` automatically implement Luau's `__iter` metamethod, allowing iteration to be performed.

```luau
for ordinal, value in someInstance do

end
```

## Cast and Operator Support

Any supported arithmetic operators between two Luau-supported types are exposed in their equivalent metamethods. Unlike the limitations in methods, **overloading *is* supported by operators** so matching the best suited operator between two types is possible.

Additionally, the supplemental API allows casting types. Applicable cast operators are used to achieve this. Note that at this time, **implicit casts into arithmetic operators are not supported.** To use an operator between two types, there must be an explicit or inherited match.

## Supplemental / Built-In API

> [!NOTE]
> For more information on the built-in API, see the [API.md](API.md) page.

The system offers several custom API members, and improvements over base Luau.

### Loading C# Types

The `ManagedClass` global function is used to import types from their full name. Like shown in the script examples above, it accepts a string, and returns a type, best assigned to a `const`.

Typically, first party scripts avoid using parenthesis for this function `ManagedClass "Type.FullName"`.

### Logging Events

The `LuauState` type offers four events: `OnLogAny` (to accept all log messages), or `OnLogPrint`, `OnLogWarning`, and `OnLogError` to intercept specific messages.

Log messages are still put into `stdout` like Luau implements by default, but for C# and embedding into engines like Godot, it can be useful to explicitly handle these messages yourself.

### `warn()`

As mentioned above, `OnLogWarning` is an event. An accompanying `warn` function exists, which works like `print`.

### Improved `tostring`

`tostring` has been overhauled such that it now boasts the following features on top of Luau's existing benefits:
* Functions are printed by name and provider: 
	* `C# Method :: NameHere @ 0xDEADBEEF69420666`
	* `Lua Function :: NameHere @ 0xDEADBEEF69420666` 
	* `Lua Function :: <anonymous function> @ 0xDEADBEEF69420666`
* Userdatas call C#'s `ToString` method, but if it's not a C# userdata, it is `userdata @ 0xDEADBEEF69420666`
* Light Userdatas output their memory address: `0xDEADBEEF69420666`
* Buffers include their length and address: `byte[12345] @ 0xDEADBEEF69420666`
* Tables include their address: `table @ 0xDEADBEEF69420666`
* Threads include a name, if they belong to a script: `LuauState :: Name Here`
* Coroutines include their address: `coroutine @ 0xDEADBEEF69420666`

### `tointeger`

`tointeger` accepts a `number`, `string`, or other `integer` and functions exactly like `tonumber`, except it converts to a 64 bit signed integer value.

### `isNumberSafe`

`isNumberSafe` accepts an `integer` and returns `true` if the value can be accurately represented as an `number`, which by extension checks if the absolute value is less than or equal to `2^53` (beyond this point, `double` is unable to accurately represent all integer values).

### `packargs`

`packargs` is an alternative to `table.pack` which does the same thing, but instead of adding an `n` key, this implements the `__len` metamethod so that `#tbl` *always* returns the number of varargs.

### No `getfenv()`/`setfenv()`

These functions are deprecated, and using them compromises the library optimizations that Luau provides. They can be re-enabled if you *really* need them, but this is strongly recommended against.

### Custom Require Behavior

`require()` does not use Luau's built in system. Instead it operates on a custom system driven by a class called `LuauRequireBehavior`.

This class is responsible for intercepting *all* calls to `require()`, including the caching of results and the loading of programs. Thus, you have full control over precisely how `require` works every step of the way. Note that one rule is imposed, which is that `require()` must return one value.

This allows full, safe control over exactly the files that your API users are loading.
