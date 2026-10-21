using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Attributes {

	/// <summary>
	/// Denotes a class or struct as one which can be sent to and received from Lua. Note that its members must be decorated with
	/// <see cref="LuaMethodAttribute"/>, <see cref="LuaPropertyAttribute"/>, and <see cref="LuaConstructorAttribute"/> in order to use them.
	/// <para/>
	/// A type with no exposed members can still be used, however, as an opaque "token" of sorts.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
	public sealed class ExposeToLuaAttribute : Attribute { }
}
