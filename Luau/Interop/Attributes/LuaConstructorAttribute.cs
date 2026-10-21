using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Attributes {

	/// <summary>
	/// Exposes the decorated constructor as a Lua constructor, which adds it as a static function called <c>.new()</c>.
	/// Its parameter types must be supported (i.e. themselves must be Lua types, or a compatible Variant type, or a supported delegate type).
	/// <para/>
	/// Note that overloads are not supported; you cannot use this attribute more than once in a type. If used on a derived type, the most derived
	/// constructor is what gets selected for use.
	/// </summary>
	[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
	public sealed class LuaConstructorAttribute : Attribute { }
}
