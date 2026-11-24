using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Runtime.CompilerServices;

using Luau.Implementation.Wrapper;
using System.Collections;
using Luau.API;
using Luau.API.Access;

namespace Luau.Implementation.Attributes {

	/// <summary>
	/// <admonition type="danger">
	/// <strong>Do NOT use this attribute to determine if a type is exposed!</strong>
	/// This attribute does expose types, yes, but it is possible for types to be manually registered as well. Use <see cref="LuauState.MemberAccessMarshals"/>.
	/// </admonition>
	/// <para/>
	/// Denotes a class or struct as one which can be sent to and received from Lua, in tandem with an instance of <see cref="MemberAccessMarshal.ByAttribute"/>
	/// which is what implements these attributes in the first place.
	/// <para/>
	/// <strong>Notes for enums:</strong> Enums decorated with this attribute will expose every named value within them. The enum <strong>must</strong>
	/// be decorated with <see cref="FlagsAttribute"/> to permit the flag comparison and bitwise methods, otherwise they won't be added to the type!
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum | AttributeTargets.Interface | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Event | AttributeTargets.Constructor, AllowMultiple = false, Inherited = false)]
	public sealed class ExposeToLuauAttribute : Attribute {

		/// <summary>
		/// <strong>Used when this attribute is on a <see langword="class"/> or <see langword="struct"/>.</strong> Ignored otherwise.
		/// <para/>
		/// If the decorated type implements the non-generic <see cref="IEnumerable"/> interface, this informs Luau that it is allowed
		/// to access it using the <c>__iter</c> metamethod.
		/// </summary>
		public bool ExposeIterator { get; init; }


		/// <summary>
		/// <strong>Used when this attribute is on a <see cref="PropertyInfo"/>.</strong> Ignored otherwise.
		/// <para/>
		/// If <see langword="true"/>, the getter can be used by Luau.
		/// </summary>
		/// <value>
		/// Default: <see langword="true"/>
		/// </value>
		public bool AllowPropertyGetter { get; init; } = true;

		/// <summary>
		/// <strong>Used when this attribute is on a <see cref="PropertyInfo"/>.</strong> Ignored otherwise.
		/// <para/>
		/// If this is positive, the setter can be used by Luau. If this is zero, it cannot.
		/// If this is negative, <see cref="UsesInitNotSet(PropertyInfo)"/> is used (allows <see langword="set"/>
		/// to be used by Luau, but not <see langword="init"/>).
		/// <para/>
		/// <strong>Note that once allowed, <see langword="init"/> will behave like <see langword="set"/> in that 
		/// it can be used <em>at any time!</em> There is no way to have an initializer block in Luau.</strong>
		/// </summary>
		/// <value>
		/// Default: <c>-1</c> (<see langword="true"/> for <see langword="set"/>, <see langword="false"/> for <see langword="init"/>)
		/// </value>
		public int AllowPropertySetter { get; init; } = -1;

		/// <summary>
		/// Returns the appropriate <see cref="bool"/> value given <see cref="AllowPropertySetter"/> and the given <paramref name="property"/>.
		/// </summary>
		/// <param name="property"></param>
		/// <returns></returns>
		public bool ComputeAllowPropertySetter(PropertyInfo property) {
			if (AllowPropertySetter > 0) return true;
			if (AllowPropertySetter == 0) return false;
			return !UsesInitNotSet(property);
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
