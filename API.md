# Luau API

The API includes a few built-in types and methods.

## Type: `Type`

### Property: `string Name`

The name of this type, as provided by C#.

### Function: `boolean Type:IsA(other: Type)`

Functions like C# `Type.IsAssignableTo(Type other)` in that it returns true if the type is equal to, a child type of, or an implementor of, the given `other` type.

### Function: `boolean Type:IsEnum()`

Returns `true` if this type is an Enum, which means the Enum methods can be used on it.

### Function: `Type MakeGenericType(...(Type | string))`

When provided with either a constructed generic type, or a generic type definition, this can be used to create a constructed generic type using the new parameters.

The parameters can either be other `Type`s, or for built-in system types, their primitive name. This method is used internally to map type names:

```cs
private static Type? GetBuiltInType(string? name) {
	return name switch {
		"boolean" => typeof(bool),
		"sbyte" => typeof(sbyte),
		"byte" => typeof(byte),
		"short" => typeof(short),
		"ushort" => typeof(ushort),
		"int" => typeof(int),
		"uint" => typeof(uint),
		"long" or "integer" => typeof(long),
		"ulong" => typeof(ulong),
		"ssize_t" or "nint" => typeof(nint),
		"size_t" or "nuint" => typeof(nuint),
		"float" => typeof(float),
		"double" or "number" => typeof(double),
		"string" => typeof(string),
		"vector" => typeof(System.Numerics.Vector4),
		"table" => typeof(StrongTableReference),
		"function" => typeof(StrongFunctionReference),
		"delegate" => typeof(Delegate),
		"userdata" => typeof(StrongUserdataReference),
		"object" => typeof(object),
		"buffer" => typeof(byte[]),
		"thread" or "coroutine" => typeof(LuauState),
		_ => null
	};
}
```

### Metamethod: `__call`

Serves as the constructor for the `Type`:

```luau
local instance = SomeType("ctor", "args", "here", 123)
```

### Metamethod: `__iter`

**Supported on Enum types only.** On enums, iterating the type itself will return three values:

```luau
for ordinal, name, value in EnumType do
	-- ordinal is the order that the value was defined in the C# type.
	-- name is the name of the value in C#
	-- value is the literal `Enum` instance.
end
```

## Type: `Instance`

`Instance` represents an instance of a C# class or struct, and is represented by `userdata`.

### Function: `boolean Instance:IsA(other: Type)`

Functions like C# `is` in that it returns true if the instance's type is equal to, a child type of, or an implementor of, the given `other` type.

### Function: `boolean Instance:IsEnum()`

Returns `true` if this instance is an Enum, which means the Enum methods can be used on it.

### Function: `Instance Instance:CastTo(type: Type, [checkedArithmetic: boolean? = false])`

Attempts to perform a cast from this instance into the provided `Type`, using C#-defined cast operators if the types are not directly compatible. By default, this will use both `implicit operator` and `explicit operator`, but if `checkedArithmetic` is set to `true`, this will try to find an `explicit operator checked` when possible before falling back to `implicit operator`s.

Raises an error if no conversion is available, or if the conversion is ambiguous given the destination type. If the cast is `checked`, this may raise other errors depending on what the C# type implements.

### Function: `(boolean, Instance?) TryCastTo(type: Type, [checkedArithmetic: boolean? = false])`

The same as `CastTo` directly above, but this will not error in the event of failure. Instead, this returns a boolean indicating `success`, and if `true`, the second return value `Instance` will be the casted type. Otherwise, it will be `nil`.

### Function: `Type GetType()`

Returns the `Type` of this `Instance`.

### Function: `table ToTable()`

If this `Instance` is a C# `IEnumerable`, this will extract its values and pack them into an array-like `table`. This table has its `__len` metamethod implemented, so any trailing `nil` values will be included; the length of the resulting table is **guaranteed** to be equal to the length of the enumerable.

### Metamethods

All metamethods are implemented, except for `__len`, but not all are supported. Arithmetic operators are handled based on available C# operator overloads.

`__eq` will try to use an operator overload, but will fall back to `IEquatable` implementations (if any are found), and ultimately down to `object.Equals(object?, object?)`. It always works.

`__lt` and `__le` will try to use an operator overload, but will fall back to `IComparable<T>` implementations (if any are found).

`__iter` is only available on `IEnumerable` types (the same ones that can have `:ToTable()` used on them), and will use that `IEnumerator` to go over the objects

`__call` is defined but cannot be used, as it is for constructors, so it only works on the type itself, not on an instance.

## Type: `EventHandle`

Returned when accessing an `event` from a C# type.

### Function: `EventConnection Connect(callback: (...) -> ())`

Associates the provided Luau function to the C# event such that when it is fired, the callback is called. Ideally it should match the signature (arguments) of the C# event, but it does not have to.

## Type: `EventConnection`

Returned when calling `:Connect()` on an `EventHandle`. Represents a subscription to an event.

### Property: `boolean IsConnected`

If `true`, this represents a live event connection. If `false`, this object is garbage and represents no event.

### Function: `void Disconnect()`

Disconnects this event handler, preventing it from being invoked when the event is fired. If this is called on an already-disconnected event, an error is raised.

## Type: `CustomEvent`

Used for custom `EventHandle` implementations.

### Constructor: `(CustomEvent, ((...) -> ())?) CustomEvent([boolean isPrivate = false])`

Create a new `CustomEvent`. If `isPrivate` is true, this constructor returns a second value, which is a function that accepts any number of arguments. This returned function is how you fire a private event. See `Fire` below for more information.

If `isPrivate` is left to its default value of `false`, the `Fire` method works normally, but anyone can call it. The intent is that if this is not desirable, you keep the function for yourself so that you can safely pass your `CustomEvent` to other scripts and functions.

### Property: `boolean CanUseFireMethod`

If `true`, the `Fire` method is usable by anyone. Otherwise, it will raise an error when used.

### Function: `void Fire(...any)`

Fire the event on this instance with the provided arguments.

This will raise an error and fail if this `CustomEvent` was constructed with its `isPrivate` parameter set to `true`.

### Event: `Event(...)`

This event has any number of arguments. It is fired by the `Fire` method, or the private function when in private mode.