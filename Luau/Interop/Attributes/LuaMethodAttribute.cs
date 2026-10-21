using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Attributes {

	/// <summary>
	/// Exposes the decorated method as a Lua method. Its parameter types must be supported (i.e. themselves must be Lua types, or a compatible Variant type, or a supported delegate type).
	/// <para/>
	/// Note that overloads are not supported, but optional parameters are. That is, only one method with a specific name can have this attribute, irrespective of its parameters or return type.
	/// This attribute is inherited.
	/// </summary>
	[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
	public sealed class LuaMethodAttribute : Attribute { }
}
