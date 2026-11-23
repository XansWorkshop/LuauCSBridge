using System;
using System.Collections.Generic;
using System.Text;

using Luau.Implementation.Wrapper;

namespace Luau.Implementation.Attributes {

	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a method is exposed!</strong>
	/// This attribute does expose methods, yes, but it is possible for methods to be manually registered as well. Use <see cref="LuauTypeToIDBinding"/>.
	/// </admonition>
	/// <para/>
	/// Exposes the decorated constructor as a Lua constructor, which adds it as a static function called <c>.new()</c>.
	/// Its parameter types must be supported (i.e. themselves must be Lua types, or a compatible Variant type, or a supported delegate type).
	/// <para/>
	/// Note that overloads are not supported; you cannot use this attribute more than once in a type. If used on a derived type, the most derived
	/// constructor is what gets selected for use.
	/// </summary>
	[AttributeUsage(AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
	[Obsolete("Use the shared attribute", true)]
	public sealed class LuauConstructorAttribute : Attribute { }
}
