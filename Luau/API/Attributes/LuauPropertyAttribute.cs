using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

using Godot;

using Luau.Implementation.Wrapper;

namespace Luau.Implementation.Attributes {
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
	/// <param name="AllowSet">If this is positive, the setter can be used by Lua. If this is zero, it cannot.
	/// If this is negative, <see cref="UsesInitNotSet(PropertyInfo)"/> is used (allows <see langword="set"/>
	/// to be used by Luau, but not <see langword="init"/>).<para/><strong>Note that once allowed, <see langword="init"/>
	/// will behave like <see langword="set"/> in that it can be used <em>at any time!</em> There is no way to have an initializer block in Luau.</strong></param>
	[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
	[Obsolete("Use the shared attribute", true)]
	public sealed class LuauPropertyAttribute(bool AllowGet = true, int AllowSet = -1) : Attribute {

		/// <summary>
		/// If <see langword="true"/>, the getter can be used by Lua.
		/// </summary>
		public bool AllowGet { get; } = AllowGet;

		/// <summary>
		/// If this is positive, the setter can be used by Lua. If this is zero, it cannot.
		/// If this is negative, <see cref="UsesInitNotSet(PropertyInfo)"/> is used (allows <see langword="set"/>
		/// to be used by Luau, but not <see langword="init"/>).
		/// <para/>
		/// <strong>Note that once allowed, <see langword="init"/> will behave like <see langword="set"/> in that 
		/// it can be used <em>at any time!</em> There is no way to have an initializer block in Luau.</strong>
		/// </summary>
		public int AllowSet { get; } = AllowSet;

		/// <summary>
		/// The standard implementation of code which reads the property and this attribute to determine what can be used.
		/// </summary>
		/// <param name="property">The property this is applied to.</param>
		/// <returns></returns>
		public (bool canUseGetter, bool canUseSetter) AutoResolve(PropertyInfo property) {
			return (
				property.GetMethod != null && AllowGet,
				property.SetMethod != null && (AllowSet < 0 ? !UsesInitNotSet(property) : AllowSet > 0)
			);
		}

		/// <summary>
		/// Determines if the provided <see cref="PropertyInfo"/> uses a <see langword="set"/> or <see langword="init"/>
		/// </summary>
		/// <param name="property"></param>
		/// <returns></returns>
		public static bool UsesInitNotSet(PropertyInfo property) {
			MethodInfo? setter = property.SetMethod;
			if (setter == null) return false;
			return setter.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));
		}
	}
}
