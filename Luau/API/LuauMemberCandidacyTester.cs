using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.Interop.Attributes;
using Luau.Interop.Wrapper;

namespace Luau.API {

	/// <summary>
	/// A class which contains several predicates designed to filter types in the Lua type binding.
	/// </summary>
	public abstract class LuauMemberCandidacyTester {

		/// <summary>
		/// Determines if an assembly contains types that should be queried with <see cref="ShouldUseType(Type)"/>.
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered, but this also selects which testers will handle the types.
		/// </summary>
		/// <param name="assembly"></param>
		/// <returns></returns>
		public abstract bool ShouldParseTypesInAssembly(Assembly assembly);

		/// <summary>
		/// Determines if a type is allowed to be probed. If this returns <see langword="false"/>, the type is ignored entirely and no members are checked.
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered, but only those which return <see langword="true"/> will be used to filter members.
		/// </summary>
		/// <param name="type"></param>
		/// <returns></returns>
		public abstract bool ShouldUseType(Type type);

		/// <summary>
		/// Called for every constructor in a type until this method returns <see langword="true"/>, or until all constructors are exhausted. This is used to select the constructor that
		/// gets exposed to Luau, if any. Only one can be exposed due to Lua not having method overloads (and me not wanting to implement them due to code
		/// complexity concerns).
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered.
		/// </summary>
		/// <param name="ctor">The constructor to check.</param>
		/// <returns></returns>
		public abstract bool ShouldUseConstructor(ConstructorInfo ctor);

		/// <summary>
		/// Called for every method in a type to collect the methods that should be translated into Luau methods. Methods which satisfy this predicate must be usable in Luau
		/// (that is, its parameters and return types are all supported types).
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered.
		/// </summary>
		/// <param name="method">The method to check.</param>
		/// <returns></returns>
		public abstract bool ShouldUseMethod(MethodInfo method);

		/// <summary>
		/// Called for every property in a type to determine if it should be exposed to Luau. This can further filter whether the getter and/or setter are allowed to be used.
		/// If both are <see langword="false"/> (or missing), the property is skipped. The return value is ignored in scenarios where the getter and/or setter do not exist.
		/// <para/>
		/// <strong>Indexers are not supported due to overhead with <c>__index</c> and <c>__newindex</c> metamethods, and for lack of overload support.</strong>
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered.
		/// </summary>
		/// <param name="property">The property to check.</param>
		/// <param name="shouldUseGetter">True if the property's getter should be exposed (granted it exists).</param>
		/// <param name="shouldUseSetter">True if the property's setter should be exposed (granted it exists).</param>
		public abstract void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter);

	}
}
