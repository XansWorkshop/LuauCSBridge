# Luau API

The API includes a few built-in types and methods. This applies to Luau scripts, not to C#. 

**Looking for a tutorial or examples?** See: [Getting Started](GETTING_STARTED.MD).

## Type: `Type`

### Property: `string Name`

The name of this type, as provided by C#.

### Function: `boolean Type:IsA(other: Type)`

Functions like C# `Type.IsAssignableTo(Type other)` in that it returns true if the type is equal to, a child type of, or an implementor of, the given `other` type.

### Function: `boolean Type:IsEnum()`

Returns `true` if this type is an Enum, which means the Enum methods (see sections below) can be used on it.

### Function: `Type Type:Extend(name: string, apiDeclaration: function)`

Create a runtime child class of the current type (when supported) with the provided custom `name`. This is somewhat complex, but does not actually generate a new CLR type each time it is called. Using your custom type has the same cost (roughly) as using a C# type during runtime, but creating it has an associated cost. In general, you should create a type and store it globally.

**Note:** A current system limitation *prevents* extending classes that are themselves extensions (i.e. you cannot chain `:Extend()` calls to create a custom type hierarchy). This will be lifted soon.

The API Declaration function receives one argument, a table, which should have methods set on it that correspond to the methods of the base type.

```cs
[LuauExtensionType]
public class SomeCSharpType {
	public virtual int MyMethod(string text) {
		return text.Length; // For example
	}
}
```

```luau
const MyType = SomeCSharpType:Extend("MyType", function (api)

	-- This will override MyMethod. Because it is virtual in the C# declaration, 
	-- this is optional, and the base behavior will be used if this is not defined.
	-- In contrast, abstract methods MUST be defined and this will error if they are not.
	function api:MyMethod(text)
		-- If you need to run the base method, use "self.base":
		return self.base:MyMethod(text)
	end

	-- Returns a constructor function:
	-- This function runs after the constructor of your custom type.
	-- You can also return nil, if this suffix behavior is not useful to you.
	return function(this)
		-- Can set properties or call methods on "this".
	end
end)
```

### Function: `Type Type:MakeGenericType(...(Type | string))`

When provided with either a constructed generic type, or a generic type definition, this can be used to create a constructed generic type using the new parameters.

The parameters can either be other `Type`s, or for built-in system types, their primitive name. This method is used internally to map type names:

```cs
// These are the allowed "primitive names".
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

### Metamethod: `Type:__call`

Serves as the constructor for the `Type`:

```luau
local instance = SomeType("ctor", "args", "here", 123)
```

### Metamethod: `Type:__iter`

**Supported on Enum types only.** On enums, iterating the type itself will return three values per iteration:

```luau
for ordinal, name, value in EnumType do
	-- ordinal is the order that the value was defined in the C# type, and is zero-based.
	-- name is the name of the value in C#
	-- value is the literal `Enum` instance.
end
```

***

## Type: `Object`

`Object` represents an instance of a C# class or struct, and is represented by `userdata`.

### Function: `boolean Object:IsA(other: Type)`

Functions like C# `is` in that it returns true if the instance's type is equal to, a child type of, or an implementor of, the given `other` type.

### Function: `boolean Object:IsEnum()`

Returns `true` if this instance is an Enum, which means the Enum methods can be used on it.

### Function: `Object Object:CastTo(type: Type, [checkedArithmetic: boolean? = false])`

Attempts to perform a cast from this instance into the provided `Type`, using C#-defined cast operators if the types are not directly compatible. By default, this will use both `implicit operator` and `explicit operator`, but if `checkedArithmetic` is set to `true`, this will try to find an `explicit operator checked` when possible before falling back to `implicit operator`s.

Raises an error if no conversion is available, or if the conversion is ambiguous given the destination type. If the cast is `checked`, this may raise other errors depending on what the C# type implements.

### Function: `(boolean, Object?) Object:TryCastTo(type: Type, [checkedArithmetic: boolean? = false])`

The same as `CastTo` directly above, but this will not error in the event of failure. Instead, this returns a boolean indicating `success`, and if `true`, the second return value `Object` will be the casted type. Otherwise, it will be `nil`.

### Function: `Type Object:GetType()`

Returns the `Type` of this `Object`.

### Function: `table Object:ToTable()`

If this `Object` is a C# `IEnumerable`, this will extract its values and pack them into an array-like `table`. This table has its `__len` metamethod implemented, so any trailing `nil` values will be included; the length of the resulting table is **guaranteed** to be equal to the length of the enumerable.

### Metamethods

All metamethods are implemented, except for `__len`, but not all are supported. Arithmetic operators are handled based on available C# operator overloads.

`Object:__eq` will try to use an operator overload, but will fall back to `IEquatable` implementations (if any are found), and ultimately down to `object.Equals(object?, object?)`. It always works.

`Object:__lt` and `Object:__le` will try to use an operator overload, but will fall back to `IComparable<T>` implementations (if any are found).

`Object:__iter` is only available on `IEnumerable` types (the same ones that can have `:ToTable()` used on them), and will use that `IEnumerator` to go over the objects

`Object:__call` is defined but cannot be used, as it is for constructors, so it only works on the type itself, not on an instance.

***

## Type: `Enum` (extends `Instance`)

Enums are basically "named numbers" with an associated type. They can exist in two forms: integral, or flags. Flags can be combined together to form new combinations of values, integrals always represent a single value.

### Property: `string? Name`

The name of this value. If this is a combination of flags, the name is `nil`. Using `tostring` on an Enum returns this, but on flags it will return a specially formatted string which includes all flag values.

### Property: `integer Value`

The raw value of this enum as a 64 bit signed integer.

### Function: `Enum Enum:Combine(...Enum)`

The same as a logical OR `|` operator. Implemented as `this | value1 | value2 | ... | valueN`. Combines all the flag(s) of the enum this is called on with the flags provided as arguments.

Only functions if the enum is a Flags type enum.

### Function: `Enum Enum:Mask(...Enum)`

The same as a logical AND `&` operator. Implemented as `this & (value1 | value2 | ... | valueN)`. Returns only the flag(s) of the enum this is called on, which are also among those that were provided as arguments. If a flag is only on this enum, or only in the arguments, but not in both, then it is not included in the result.

Only functions if the enum is a Flags type enum.

### Function: `Enum Enum:Without(...Enum)`

The same as a logical AND NOT operator. Implemented as `this & ~(value1 | value2 | ... | valueN)`. Returns only the flag(s) of the enum this is called on, which are **not** among those that were provided as arguments. Any flags which are not in the arguments but are in the original value are allowed to stay and be part of the return value.

Only functions if the enum is a Flags type enum.

### Function: `boolean Enum:HasAnyOf(...Enum)`

The same as a nonzero check. Implemented as `(this & (value1 | value2 | ... | valueN)) != 0`. Returns `true` if the enum this is called on has *any* of the *individual* flags that can be found among the arguments. It does not matter how many match, just that at least one does.

Only functions if the enum is a Flags type enum.

### Function: `boolean Enum:HasAllOf(...Enum)`

The same as an equality check. Implemented as `(this & (value1 | value2 | ... | valueN)) == (value1 | value2 | ... | valueN)`. Returns `true` if the enum this is called on has *all* of the individual flags that can be found among the arguments.

Only functions if the enum is a Flags type enum.

### Function: `boolean Enum:HasNoneOf(...Enum)`

The same as a zero check. Implemented as `(this & (value1 | value2 | ... | valueN)) == 0`. Returns `true` if the enum this is called on has *none* of the individual flags that can be found among the arguments.

Only functions if the enum is a Flags type enum.

***

## Type: `EventHandle` (extends `Object`)

Returned when accessing an `event` from a C# type.

### Function: `EventConnection EventHandle:Connect(callback: (...) -> ())`

Associates the provided Luau function to the C# event such that when it is fired, the callback is called. Ideally it should match the signature (arguments) of the C# event, but it does not have to.

***

## Type: `EventConnection` (extends `Object`)

Returned when calling `:Connect()` on an `EventHandle`. Represents a subscription to an event.

### Property: `boolean IsConnected`

If `true`, this represents a live event connection. If `false`, this object is garbage because it was disconnected.

### Function: `void EventConnection:Disconnect()`

Disconnects this event handler, preventing it from being invoked when the event is fired. If this is called on an already-disconnected event, an error is raised.

***

## Type: `CustomEvent` (extends `Object`)

Used for custom `EventHandle` implementations.

### Constructor: `(CustomEvent, function?) CustomEvent([boolean isPrivate = false])`

Create a new `CustomEvent`. If `isPrivate` is true, this constructor returns a second value, which is a function that accepts any number of arguments exactly like `:Fire(...)`. This returned function is how you fire a private event. See `Fire` below for more information.

The intent of the `isPrivate` parameter is to allow your `CustomEvent` to be passed to other scripts without allowing them to fire it. Alternatively, you can just pass `CustomEvent.Event` itself to other scripts, which is probably what you want.

### Property: `boolean CanUseFireMethod`

If `true`, the `Fire` method is usable by anyone. Otherwise, it will raise an error when used.

### Function: `void CustomEvent:Fire(...any)`

Fire the event on this instance with the provided arguments.

This will raise an error and fail if this `CustomEvent` was constructed with its `isPrivate` parameter set to `true`.

### Event: `CustomEvent.Event(...)`

This event has any number of arguments. It is fired by the `Fire` method, or the private function when in private mode.