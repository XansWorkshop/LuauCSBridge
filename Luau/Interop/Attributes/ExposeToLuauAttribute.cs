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
	/// <strong>Notes for enums:</strong> Enums decorated with this attribute will expose every named value within them. The enum <strong>must</strong>
	/// be decorated with <see cref="FlagsAttribute"/> to permit the flag comparison and bitwise methods, otherwise they won't be added to the type.
	/// </summary>
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Enum, AllowMultiple = false, Inherited = false)]
	public sealed class ExposeToLuauAttribute : Attribute { 
	
		/// <summary>
		/// If the decorated type is <see cref="IEnumerable{T}"/>, this should be set to the type of that enumerable. This instructs the
		/// type adapter to expose the <see cref="IEnumerable{T}.GetEnumerator"/> method through Luau's <c>__iter</c> metamethod.
		/// <para/>
		/// <strong>This does not need to be used if the type has only one Luau-supported <see cref="IEnumerable{T}"/> implementation.</strong>
		/// Implementations where the generic type is not explicitly compatible will be ignored; if only one compatible implementation remains,
		/// it will be used. If multiple are available, this must be used to select which one should be exposed.
		/// </summary>
		public Type? EnumerableType { get; init; }
	
	}
}
