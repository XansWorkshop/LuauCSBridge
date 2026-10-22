using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Attributes {
	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a property is exposed!</strong>
	/// This attribute does expose properties, yes, but it is possible for properties to be manually registered as well. Use <see cref="LuauTypeToIDBinding"/>.
	/// </admonition>
	/// <para/>
	/// Exposes the decorated property as a set of lua methods for either get and/or set. Its parameter types must be supported 
	/// (i.e. themselves must be Lua types, or a compatible Variant type, or a supported delegate type).
	/// </summary>
	/// <param name="AllowGet">If <see langword="true"/>, the getter can be used by Lua.</param>
	/// <param name="AllowSet">If <see langword="true"/>, the setter can be used by Lua.</param>
	[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
	public sealed class LuauPropertyAttribute(bool AllowGet = true, bool AllowSet = true) : Attribute {

		/// <summary>
		/// If <see langword="true"/>, the getter can be used by Lua.
		/// </summary>
		public bool AllowGet { get; } = AllowGet;

		/// <summary>
		/// If <see langword="true"/>, the setter can be used by Lua.
		/// </summary>
		public bool AllowSet { get; } = AllowSet;

	}
}
