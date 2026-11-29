using System;
using System.Collections.Generic;
using System.Runtime.Intrinsics;
using System.Text;

using Luau.API;
using Luau.API.Types;

namespace Luau.Native {

	/// <summary>
	/// Represents the types of values that can be stored in Luau.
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
		Boolean,

		/// <summary>
		/// A safe representation of <see cref="void"/>* in Lua, effectively stored as an <see cref="Integer"/>. It may have additional
		/// data associated with it, which is held by the global state itself (such as its name or metatable).
		/// </summary>
		LightUserdata,

		/// <summary>
		/// A numeric value corresponding to <see cref="double"/>.
		/// </summary>
		Number,

		/// <summary>
		/// A numeric value corresponding to <see cref="long"/>.
		/// </summary>
		Integer,

		/// <summary>
		/// A four-component numeric value, like <see cref="System.Numerics.Vector4"/>.
		/// </summary>
		// Xan: In stock Luau, it's a Vector33. You edited luaconf.h to make it Vector4.
		Vector,
		// Vector goes here because it's using single precision. In Luau, it goes after Object in double precision mode for some reason.

		/// <summary>
		/// A segment of text data, terminated by a null character 0x00.
		/// </summary>
		String,

		/// <summary>
		/// A table is an arbitrary storage structure which functions like a dictionary and/or array.
		/// </summary>
		Table,

		/// <summary>
		/// A Lua <see langword="function"/>, which is like a <see langword="delegate"/>. This can be represented in C# via <see cref="StrongFunctionReference"/>.
		/// </summary>
		Function,

		/// <summary>
		/// A complex structure of data akin to an <see cref="object"/>. It might have a metatable, which allows it to overload
		/// certain operators. It is managed by the Lua GC.
		/// </summary>
		Userdata,

		/// <summary>
		/// A complete thread or coroutine.
		/// </summary>
		Thread,

		/// <summary>
		/// A byte buffer for arbitrary data.
		/// </summary>
		Buffer,

		/// <summary>
		/// A Luau class as declared in C++.
		/// </summary>
		/// <remarks>
		/// <strong>This is not used by this library.</strong> This only applies to C++ type declarations done at compile time of Luau itself.
		/// This library is dynamically bound and loads types on the fly, so it uses traditional table/userdata objects.
		/// </remarks>
		Class,

		/// <summary>
		/// An instance of a specific <see cref="Class"/> as declared in C++.
		/// </summary>
		/// <remarks>
		/// <strong>This is not used by this library.</strong> This only applies to C++ type declarations done at compile time of Luau itself.
		/// This library is dynamically bound and loads types on the fly, so it uses traditional table/userdata objects.
		/// </remarks>
		Object,

		/// <summary>
		/// Used internally by tables to know that a value has been set to <c>nil</c>, allowing GC to remove the strong reference to the key.
		/// </summary>
		/// <remarks>
		/// This type will never be returned by <see cref="LuauState.TypeOf(int)"/>
		/// </remarks>
		DeadKey,


		/// <summary>
		/// A data structure which represents the internal prototype of a function.
		/// </summary>
		/// <remarks>
		/// This type will never be returned by <see cref="LuauState.TypeOf(int)"/>
		/// </remarks>
		Proto,

		/// <summary>
		/// A value acquired from the parent (or, "above") scope, part of a closure for a function.
		/// </summary>
		/// <remarks>
		/// This type will never be returned by <see cref="LuauState.TypeOf(int)"/>
		/// </remarks>
		UpVal,

		/// <summary>
		/// Values in the range <c>[<see cref="None"/>, <see cref="Max"/>)</c> are valid <see cref="LuauType"/> enums.
		/// </summary>
		Max,

		/// <summary>
		/// Values in the range of <c>[<see cref="None"/>, <see cref="MaxExposed"/>)</c> are valid to be returned by
		/// <see cref="LuauState.TypeOf(int)"/>.
		/// </summary>
		MaxExposed = DeadKey,
	}
}
