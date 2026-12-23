type ValidGenericCSTypeNames = "boolean" | "sbyte" | "byte" | "short" | "ushort" | "int" | "uint" | "long" | "integer" | "ulong" | "ssize_t" | "nint" | "size_t" | "nuint" | "float" | "double" | "number" | "string" | "vector" | "table" | "function" | "delegate" | "userdata" | "object" | "buffer" | "thread" | "coroutine"
type _AmbiguousFunction = (...any) -> (...any)
type _APIFunction = (api: {[string]: _AmbiguousFunction}) -> _AmbiguousFunction?

-- TODO: When Luau updates and includes integer as it should, remove this. Integer is a built-in type and Luau-LSP doesn't recognize it yet.
type integer = number

type _TypeMetatable = {
	__index: (self: Type, key: string) -> any,
	__newindex: (self: Type, key: string, value: any) -> (),
	__call: (self: Type, ...any) -> Instance,
	__tostring: (self: Type) -> string
}
type _Type = {
	IsA: (self: Instance, type: Type) -> boolean,
	IsEnum: (self: Instance) -> boolean,
	MakeGenericType: (self: Instance, ...(Type & ValidGenericCSTypeNames)) -> Type,
	Extend: (self: Instance, extender: _APIFunction) -> Type
}
export type Type = setmetatable<_Type, _TypeMetatable>

type _InstanceMetatable = {
	__index: (self: Type, key: string) -> any,
	__newindex: (self: Type, key: string, value: any) -> (),
	__call: (...any) -> Instance,
	__eq: (self: Instance, other: Instance) -> boolean,
	__lt: (self: Instance, other: Instance) -> boolean,
	__le: (self: Instance, other: Instance) -> boolean,
	__add: (self: Instance, other: any) -> any,
	__sub: (self: Instance, other: any) -> any,
	__mul: (self: Instance, other: any) -> any,
	__div: (self: Instance, other: any) -> any,
	__mod: (self: Instance, other: any) -> any,
	__unm: (self: Instance) -> any,
	__pow: (self: Instance, other: any) -> any,
	__concat: (self: Instance, other: any) -> any,
	__tostring: (Instance) -> string
}
type _Instance = {
	TryCastTo: <TTo>(self: Instance, type: Type, checkedArithmetic: boolean?) -> (boolean, (Instance & TTo)?),
	CastTo: <TTo>(self: Instance, type: Type, checkedArithmetic: boolean?) -> (Instance & TTo),
	GetType: (self: Instance) -> Type,
	ToTable: <TTo>(self: Instance) -> {TTo}
}
export type Instance = Type & setmetatable<_Instance, _InstanceMetatable>

type _TypeEnumMetatable = {
	__index: (self: TypeEnum, key: string) -> Enum,
	__tostring: (self: TypeEnum) -> string
}
type _TypeEnum = {
	IsA: (self: TypeEnum, type: Type) -> boolean,
	Name: string
}
export type TypeEnum = setmetatable<_TypeEnum, _TypeEnumMetatable>

export type Enum = Instance & {
	Name: string,
	Combine: (self: Enum, ...Enum) -> Enum,
	Remove: (self: Enum, ...Enum) -> Enum,
	Mask: (self: Enum, ...Enum) -> Enum,
	HasAnyOf: (self: Enum, ...Enum) -> boolean,
	HasAllOf: (self: Enum, ...Enum) -> boolean,
	HasNoneOf: (self: Enum, ...Enum) -> boolean,
}

export type LuauScript = Instance & {
	Name: string,
	IsLive: boolean,
	Path: string?,
	GetExecutingScript: (self: Type) -> LuauScript
}

export type IteratorImpl<TPublic, TPrivate> = (private: TPrivate, public: TPublic) -> (...any)
export type Iterator<TPublic, TPrivate> = (...any) -> (IteratorImpl<TPublic, TPrivate>, TPrivate, TPublic)

-- Syntax for Luau-LSP. This isn't valid Luau.

--- When called with a string value of a C# type's full name, that type will be resolved and returned, if it is available to the script.
---
--- **Example:** `const EventHandle = ManagedType "Luau.API.Types.EventHandle"`
declare function ManagedType(fullname: string): Type

--- Operates similarly to `require()`, but this variation instead returns a `function` which, when called, will require the provided `module`
--- and cache it so that subsequent calls return the cached value. This allows cyclic requires to operate.
declare function deferredRequire<TModule>(module: string): () -> TModule

--- A reference to Lua's original `tostring` method. 
---
--- There is rarely a reason to use this. It exists as a contingency rather than for general use.
declare function tostringbase(value: any): string

--- An upgraded version of Lua's `tostring` which handles functions, tables, and userdata values significantly better, such as by printing the function's name,
--- or the userdata's type when no `__tostring` metamethod is available.
declare function tostring(value: any): string

--- A function which converts a number or string into an integer. Like `tonumber`, the provided string can be an integer, or can begin with `0x` or `0X` to provide a hex value.
declare function tointeger(value: (integer | string | number)): integer

-- A hack function that allows iterating over varargs. Highly unsafe, intentionally dangerous.
--declare function args(...: any): ((private: integer, public: number) -> (number, integer), integer, number)

--- A helper function which packs varargs into a table. Unlike `{...}`, this also assigns a metatable with `__len`
--- to the resulting table, so that `#result` returns the total number of varargs, including trailing `nil` values.
declare function packargs(...: any): {any}

--- Provided with an `integer` value, this returns `true` if the `integer` can be represented as a `number` without precision loss.
---
--- `number` can accurately represent integers up to `2^53` (9,007,199,254,740,992). Beyond this point, precision loss will occur,
--- starting with odd numbers being impossible to store. It only gets worse the higher you go.
declare function isNumberSafe(value: integer): boolean

--- Represents a running script. This will be null if the running program is not part of a `LuauScript` in C#.
declare script: LuauScript?

--- The same as `bit32`, but for 64 bit values (`integer`).
type numeral = integer | number
declare bit64: {
	arshift: (x: numeral, disp: numeral) -> numeral,
	band: (...numeral) -> numeral,
	bnot: (x: numeral) -> numeral,
	bor: (...numeral) -> numeral,
	btest: (...numeral) -> boolean,
	bxor: (...numeral) -> numeral,
	byteswap: (x: numeral) -> numeral,
	countlz: (n: numeral) -> number,
	countrz: (n: numeral) -> number,
	extract: (n: numeral, field: numeral | number, width: numeral) -> numeral,
	replace: (n: numeral, v: numeral, field: numeral | number, width: numeral) -> numeral,
	lrotate: (x: numeral, disp: numeral) -> numeral,
	lshift: (x: numeral, disp: numeral) -> numeral,
	rrotate: (x: numeral, disp: numeral) -> numeral,
	rshift: (x: numeral, disp: numeral) -> numeral
}

declare extern type SubTestType with 
	thing: number
end

declare global: global
type global = {
	test: number,
	inner: {
		get: <T>(self: typeof(global), value: T) -> ()
	},
	testy: typeof(global.inner)
}