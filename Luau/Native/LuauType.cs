using System;
using System.Collections.Generic;
using System.Runtime.Intrinsics;
using System.Text;

namespace Luau.Native {
	/// <summary>
	/// Represents the valid data types in Lua.
	/// </summary>
	public enum LuauType {
		/// <summary>
		/// Indicates true nothingness, a bit like <see cref="void"/>. Not to be confused with <see cref="Nil"/>, which is analogous to <see langword="null"/>.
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
		/// <admonition type="tip2">
		/// <strong>Possibly confusing name!</strong>
		/// <see cref="LightUserdata"/> is quite different from <see cref="Userdata"/>!
		/// </admonition>
		/// <see cref="LightUserdata"/> is a safe representation of <see cref="void"/>* in Lua. It cannot be used as such in a script,
		/// the Lua script just sees an object, but behind the scenes, this value is passed around like a number and is not
		/// managed by the Lua GC.
		/// </summary>
		LightUserdata = 2,

		/// <summary>
		/// A numeric value corresponding to <see cref="double"/>.
		/// </summary>
		Number = 3,

		/// <summary>
		/// A numeric integer corresponding to <see cref="long"/>.
		/// </summary>
		Integer = 4,

		/// <summary>
		/// A four-component numeric value, like <see cref="Vector128"/>.
		/// </summary>
		// Xan: In stock Luau, it's 3. You edited luaconf.h to make it 4.
		Vector = 5,

		/// <summary>
		/// A <see cref="string"/>.
		/// </summary>
		String = 6,

		/// <summary>
		/// Best compared to a <see cref="Dictionary{TKey, TValue}"/>
		/// </summary>
		Table = 7,

		/// <summary>
		/// A Lua <see langword="function"/>, which is like a <see langword="delegate"/>.
		/// </summary>
		Function = 8,

		/// <summary>
		/// A complex buffer of data akin to an <see cref="object"/>. It might have a metatable, which allows it to overload
		/// certain operators. It is managed by the Lua GC.
		/// </summary>
		Userdata = 9,

		/// <summary>
		/// A complete thread or coroutine.
		/// </summary>
		Thread = 10,

		/// <summary>
		/// A byte buffer of data.
		/// </summary>
		Buffer = 11,

		// ?
		Proto = 12,

		/// <summary>
		/// A value acquired from the parent (or, "above") scope, part of a closure for a function.
		/// </summary>
		UpVal = 13,

		// ?
		DeadKey = 14,
	}
}
