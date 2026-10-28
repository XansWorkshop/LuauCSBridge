using System;
using System.Collections.Generic;
using System.Runtime.Intrinsics;
using System.Text;

using Luau.API.Types;

namespace Luau.Native {
	/// <summary>
	/// Represents the valid data types in Lua.
	/// </summary>
	public enum LuauType {
		/// <summary>
		/// Used akin to <see langword="void"/> in that it means "undefined nothing". This type will be returned when querying values beyond
		/// the bounds of the stack, for instance.
		/// </summary>
		None = -1,

		/// <summary>
		/// Represents no value, like <see langword="null"/> in a crude sense, with the exception that this also applies to value types.
		/// </summary>
		Nil = 0,

		/// <summary>
		/// Represents a <see cref="bool"/> value.
		/// </summary>
		Boolean = 1,

		/// <summary>
		/// A safe representation of <see cref="void"/>* in Lua, effectively stored as an <see cref="Integer"/>. It may have additional
		/// data associated with it, which is held by the global state itself (such as its name or metatable).
		/// </summary>
		LightUserdata = 2,

		/// <summary>
		/// A numeric value corresponding to <see cref="double"/>.
		/// </summary>
		Number = 3,

		/// <summary>
		/// A numeric value corresponding to <see cref="long"/>.
		/// </summary>
		Integer = 4,

		/// <summary>
		/// A four-component numeric value, like <see cref="System.Numerics.Vector4"/>.
		/// </summary>
		// Xan: In stock Luau, it's 3. You edited luaconf.h to make it 4.
		Vector = 5,

		/// <summary>
		/// A segment of text data, terminated by a null character 0x00.
		/// </summary>
		String = 6,

		/// <summary>
		/// A table is an arbitrary storage structure which functions like a dictionary and/or array.
		/// </summary>
		Table = 7,

		/// <summary>
		/// A Lua <see langword="function"/>, which is like a <see langword="delegate"/>. This can be represented in C# via <see cref="LuauFunctionHandle"/>.
		/// </summary>
		Function = 8,

		/// <summary>
		/// A complex structure of data akin to an <see cref="object"/>. It might have a metatable, which allows it to overload
		/// certain operators. It is managed by the Lua GC.
		/// </summary>
		Userdata = 9,

		/// <summary>
		/// A complete thread or coroutine.
		/// </summary>
		Thread = 10,

		/// <summary>
		/// A byte buffer for arbitrary data.
		/// </summary>
		Buffer = 11,

		/// <summary>
		/// A data structure which represents the internal prototype of a function.
		/// You will never see this value type exposed to you.
		/// </summary>
		Proto = 12,

		/// <summary>
		/// A value acquired from the parent (or, "above") scope, part of a closure for a function.
		/// You will never see this value type exposed to you.
		/// </summary>
		UpVal = 13,

		/// <summary>
		/// Used internally by tables to know that a value has been set to <c>nil</c>, allowing GC to remove the strong reference to the key.
		/// You will never see this value type exposed to you.
		/// </summary>
		DeadKey = 14,
	}
}
