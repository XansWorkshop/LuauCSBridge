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
	/// Exposes the decorated method as a Lua method. Its parameter types must be supported (i.e. themselves must be Lua types, or a compatible Variant type, or a supported delegate type).
	/// <para/>
	/// Note that overloads are not supported, but optional parameters are. That is, only one method with a specific name can have this attribute, irrespective of its parameters or return type.
	/// This attribute is inherited.
	/// </summary>
	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
	[Obsolete("Use the shared attribute", true)]
	public sealed class LuauMethodAttribute : Attribute { }
}
