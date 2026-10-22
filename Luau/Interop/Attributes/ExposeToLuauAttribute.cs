using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Attributes {

	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a type is exposed!</strong>
	/// This attribute does expose types, yes, but it is possible for types to be manually registered as well. Use <see cref="LuauTypeToIDBinding"/>.
	/// </admonition>
	/// <para/>
	/// Denotes a class or struct as one which can be sent to and received from Lua. Note that its members must be decorated with
	/// <see cref="LuauMethodAttribute"/>, <see cref="LuauPropertyAttribute"/>, and <see cref="LuauConstructorAttribute"/> in order to use them.
	/// <para/>
	/// A type with no exposed members can still be used, however, as an opaque "token" of sorts.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
	public sealed class ExposeToLuauAttribute : Attribute { }
}
