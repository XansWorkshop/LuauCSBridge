# Luau-C# Bridge

This is an experimental platform designed for [Godot: Conservatory Edition](https://github.com/XansWorkshop/conservatory-godot) which implements a Luau layer into C#. It is intended for the game's mod loader.

## Requirements

* This operates on a [custom fork of Luau](https://github.com/XansWorkshop/luau), which has a slightly updated API.
* This expects to be running under Godot. However, Godot interop can be disabled for a more general runtime.

# Features

The Luau-C# Bridge offers several key features that set it head and shoulders above other implementations of its type.

## Easy, Safe, Controllable API Exposure

API Exposure is done through a class `MemberAccessMarshal`. This type is responsible for correlating member names into their concrete references, which in turn allows Luau to use them. This system is cached for performance on the Luau end, so the C# layer only needs to be crossed once to load a method into the system. Once that's done, the reference is stored within Luau's registry.

A default implementation of this exists for convenience (`MemberAccessMarshal.ByAttribute`) wherein types and members are decorated with the `[ExposeToLuau]` attribute. This is the recommended method.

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
* `LuauIterator` is an `IEnumerator`-like implementation which uses `MoveNext()`, but instead of having a `Current` property, it has a `PushValues` method which allows pushing the last result onto the Luau stack.
* `LuauEnumerator` is the same thing, but is a proper C# enumerator. Its `Current` property is `ReadOnlySpan<object>` storing the value(s) returned by the Luau iterator on its last call.

## Automatic Method Adapters

### Supported Method Types (Adapters)

The bridge automatically converts values on the Luau stack to their equivalent C# type, and converts C# references/values to their equivalent Luau type when going the other way (see [Supported C# Types](#supported-c-types) below for the conversions and supported arguments).

With this feature, the bridge is also able to dynamically generate **adapter methods**. These are `DynamicMethod`-based methods that are compiled on the fly specifically for a desired C# method, and which allow sending that method into Luau as a `function` that can be called in Luau. The adapter system supports:
* `MethodInfo` (both static and instance methods)
* `ConstructorInfo` (which is pushed as a method that calls the constructor)
* `Delegate` (including closures, where variables are captured)
* `MulticastDelegate` (including closures, where variables are captured)

## Property and Field Adapters

The system can also expose both static and instance properties and fields. Both can be made read-only or write-only by choosing when to return them in the `MemberAccessMarshal`.

For performance, `const` fields and `static readonly` fields have their values cached in Luau when read, so that future reads pull the value directly from the registry rather than requiring conversion. As a consequence, changing the latter via reflection will not be recognized by Luau, and in Luau it will continue to read the original value. For similar reasons, attempting to mutate a `static readonly` field will raise an error even if the marshal returns it when a member setter is requested.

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
* `Vector2`, `Vector3`, `Vector4`, `Vector128<float>`, `Quaternion`, and `Plane` (for Luau's `vector` type).
	* n.b. the Godot counterparts to these are **not** supported; these are the `System.Numerics` variations. In *Godot: Conservatory Edition*, the C# native types are used instead of `Godot.VectorN`. 
	* For quick conversion in Godot environments, you can use `Unsafe.As<Godot.VectorN, System.Numerics.VectorN>(...)` since the structure is the same.
* `StrongFunctionReference` (pushes the represented `function` onto the stack).
* `StrongTableReference` (pushes the represented `table` onto the stack).
* `StrongUserdataReference` (pushes the represented `userdata` (or light userdata) onto the stack).
* `LuauState` (this represents `thread` values in Lua, so you can push a custom `LuauState` to serve as a coroutine, for example).
* `Delegate` instances, granted they are compatible with `StrongFunctionReference` (no `ref`/`in`/`out` parameters, no `ref struct` parameters, no more than 16 parameters, all types must be supported).
	* Closures (non-`static` delegates) are supported, as well as `MulticastDelegate` instances.
* `KeyValuePair<TKey, TValue>` is supported primarily for the return values below, and cannot be created in Luau.

**Note:** If a C# type is not marked as explicitly allowed by one or more `MemberAccessMarshal`s, attempting to use any members of that type will raise an error. As such, this does mean it is possible to pass any object into Luau, but the object will be unusable and completely opaque unless allowed by a marshal. This means it is safe to pass "token objects" or other opaque structs into Luau for use.

## Parameter Conversion

The system **does not** support overloading methods. However, it **does** support methods with default parameters. When a parameter value is passed as `nil` or is simply omitted from the function call, parameters will be substituted for their default value when calling the equivalent C# method.

If no default value is defined for a parameter in C#, `nil` is considered an error case, **even for (nullable) reference types**. To bypass this, you can place the `[AllowNil]` attribute on applicable parameters. This attribute can also be placed on properties and fields to allow them to be set to `nil`. In all cases, a `nil` value is thus interpreted as `default(T)` for the parameter, property, or field type.

**Generic method parameters are not supported unless a constructed generic method is pushed to the Luau stack.** There is interest in making "erased generic" methods work, wherein the type parameter `T` is assumed to be its constraint (i.e. if I have `where T : Enum` then it just assumes `T = Enum`. This is the same technique Java uses).

### Luau-Specific Types

C# methods can also accept some special parameters. `StrongFunctionReference`, `StrongTableReference`, and `StrongUserdataReference` can be used to accept callbacks, tables, and userdatas (though `object` is recommended here) from Luau. `LuauState` can be used to accept coroutines as an argument.

### VarArgs

A C# method can have its final parameter set to `params T?[] whateverNameHere` to accept varargs, optionally restricting the type if `T` is not `object`, from Luau. In this case, all remaining method arguments that are available from the Luau stack are included in this array. If the type of a passed parameter is not matched, it will raise an error in Luau just as if an invalid type had been passed.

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

Methods can also return any `Array` or `ImmutableArray<T>`. In these cases, the return value will be interpreted into an array-like `table`. Nested and recursive arrays are also supported by this system, and cyclic references are handled appropriately.

In cases where it is unclear what the return value should be, the system offers the `[ReturnAsTable]` attribute, which instructs the system that if the method's return type is an instance of `IEnumerable`, it should turn it into a table, rather than returning the object reference or value.

## Event Adapters

The system also supports the exposure of `EventInfo`, through an intermediary type called `EventHandle`, allowing events to be subscribed to and unsubscribed from in Luau. The event API is based heavily upon Roblox's implementation of `RBXScriptSignal`, with an almost exact mimic of the API.

```luau
-- Subscribe to the event
local connection = myInstance.SomeEvent:Connect(function (arg1, arg2, ...)

end)

connection:Disconnect() -- Unsubscribe from the event
```

In addition, an analogue to Roblox's `BindableEvent` Instance exists, called `CustomEvent`. It has some differences to Roblox's implementation:
1. `CustomEvent` does not destroy metatable information when passing a table over an event.
2. `CustomEvent` can be "privately constructed", which disables its `Fire` method. Instead, in such a case, its constructor returns a second value which is a private `fire` function.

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

Types that implement `IEnumerable` automatically implement Luau's `__iter` metamethod, allowing iteration of the C# to be performed from within Luau.

```luau
for ordinal, value in someInstance do
	-- `ordinal` is the iteration number, and is zero-based (starts at 0, not 1).
	-- `value` is the same as `Current` in the `IEnumerable`.
end
```

## Cast and Operator Support

Any supported arithmetic operators between two Luau-supported types are exposed in their equivalent metamethods. Unlike the limitations in methods, **overloading *is* supported by operators** so matching the best suited operator between two types is possible.

As a note, Luau only implements *some* operators, vitally:
* Lua does not have `!=` overloading, and will instead process `a != b` as `!(a == b)` (via `__eq`), using `operator ==` in all cases. `operator !=` is never used by Luau.
* Luau does not have `>` or `>=` overloading, and will instead process...
  * `a > b` as `b < a` (via `__lt`)
  * `a >= b` and `b <= a` (via `__le`)...
  	* ... unless `<=` is not available, in which case `!(b > a)` is used instead.
	* For proper function of custom numeric types compliant with IEEE 754, `<=` should be implemented so that the `NaN != NaN` contract is maintained.

For `^` and `..` in Luau (pow and concat), `IPowMetamethod` and `IConcatMetamethod` interfaces are available in C# and must be implemented.

Additionally, the supplemental API allows casting. Applicable cast operators are used to achieve this. Note that at this time, **implicit casts into arithmetic operators are not supported.** To use an operator between two types, there must be an explicit or inherited match of the types. Casting is exposed through the `:CastTo()` and `:TryCastTo()` methods.

## Supplemental / Built-In API

> [!NOTE]
> For more information on the built-in API, see the [API.md](API.md) page.

The system offers several custom API members, and improvements over base Luau.

### Loading C# Types

C# types are exposed through a table hierarchy exposed globally. Traditionally, `global` is used as a default namespace so that types that have no C# namespace are available under `global` in Luau.

They are "imported" by referencing them. It is strongly recommended to store the reference in a `const` variable, like so:

```luau
const CustomEvent = global.Luau.API.Types.CustomEvent
```

### Logging Events

In C#, the `LuauState` type offers four events: `OnLogAny` (to accept all log messages), or `OnLogPrint`, `OnLogWarning`, and `OnLogError` to intercept specific messages.

Log messages are still put into `stdout` like Luau implements by default, but for C# and embedding into engines like Godot, it can be useful to explicitly handle these messages yourself.

### `warn()`

As mentioned above, `OnLogWarning` is an event. An accompanying `warn` function exists, which works exactly like `print`.

### Improved `tostring`

`tostring` has been overhauled such that it now boasts the following features on top of Luau's existing benefits:
* Functions are printed by name and provider: 
	* `C# Method :: NameHere @ 0xDEADBEEF69420666`
	* `Lua Function :: NameHere @ 0xDEADBEEF69420666` 
	* `Lua Function :: <anonymous function> @ 0xDEADBEEF69420666`
* Userdatas include their address: `userdata @ 0xDEADBEEF69420666`
	* If `__tostring` is available, it will be used.
* Light Userdatas output their memory address with full formatting: `0xDEADBEEF69420666`
* Buffers include their length and address: `byte[12345] @ 0xDEADBEEF69420666`
* Tables include their address: `table @ 0xDEADBEEF69420666`
	* If `__tostring` is available, it will be used.
* Threads include a name, if they belong to a `LuauScript` instance in C#: `LuauState :: Name Here`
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
