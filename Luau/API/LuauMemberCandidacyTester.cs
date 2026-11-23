#if false
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.Implementation.Attributes;
using Luau.Implementation.Wrapper;

namespace Luau.API {

	/// <summary>
	/// A class which contains several predicates designed to filter types in the Lua type binding.
	/// <para/>
	/// For convenience, it is recommended that you use the <see cref="Builder"/>, rather than deriving this type.
	/// </summary>
	[Obsolete("The candidacy tester is no longer the desired technique.")]
	public abstract class LuauMemberCandidacyTester {

		/// <summary>
		/// Determines if an assembly contains types that should be queried with <see cref="ShouldUseType(Type)"/>.
		/// <para/>
		/// Only one tester has to return <see langword="true"/> for it to be considered, but this also selects which testers will handle the types.
		/// </summary>
		/// <param name="assembly"></param>
		/// <returns></returns>
		[Obsolete("Assembly filtering is no longer used.")]
		public virtual bool ShouldParseTypesInAssembly(Assembly assembly) => true;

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


		private sealed class Constructed : LuauMemberCandidacyTester {

			//private readonly FrozenSet<Assembly> _assemblies;

			private readonly FrozenSet<Type> _types;

			private readonly FrozenSet<ConstructorInfo> _constructors;

			private readonly FrozenSet<MethodInfo> _methods;

			private readonly FrozenDictionary<PropertyInfo, (bool, bool)> _properties;

			internal Constructed(Builder builder) {
				//_assemblies = builder.assemblies.ToFrozenSet();
				_types = builder.types.ToFrozenSet();
				_constructors = builder.typesWithConstructors.Values.ToFrozenSet();
				_methods = builder.methods.ToFrozenSet();
				_properties = builder.properties.ToFrozenDictionary();
			}

			public override bool ShouldUseType(Type type) => _types.Contains(type);

			public override bool ShouldUseConstructor(ConstructorInfo ctor) => _constructors.Contains(ctor);

			public override bool ShouldUseMethod(MethodInfo method) => _methods.Contains(method);

			public override void ShouldUseProperty(PropertyInfo property, out bool shouldUseGetter, out bool shouldUseSetter) {
				shouldUseGetter = false;
				shouldUseSetter = false;
				if (_properties.TryGetValue(property, out (bool get, bool set) binding)) {
					shouldUseGetter = binding.get;
					shouldUseSetter = binding.set;
				}
			}
		}

		/// <summary>
		/// A builder which can be used to add specific members via reflection.
		/// </summary>
		public sealed class Builder {

			//internal readonly HashSet<Assembly> assemblies = [];

			internal readonly HashSet<Type> types = [];

			internal readonly Dictionary<Type, ConstructorInfo> typesWithConstructors = [];

			internal readonly Dictionary<Type, HashSet<string>> usedMethodNames = [];

			internal readonly Dictionary<Type, HashSet<string>> usedPropertyNames = [];

			internal readonly HashSet<MethodInfo> methods = [];

			internal readonly Dictionary<PropertyInfo, (bool, bool)> properties = [];

			/// <summary>
			/// Turn the settings of this <see cref="Builder"/> into a proper <see cref="LuauMemberCandidacyTester"/>.
			/// </summary>
			/// <returns></returns>
			public LuauMemberCandidacyTester Build() => new Constructed(this);

			/// <summary>
			/// Register the provided <paramref name="method"/> for use. This method must be unique within its type (overloads are not supported).
			/// <para/>
			/// <strong>Note:</strong> While supported, you should generally avoid using generic methods (where the method has its own generic 
			/// parameters; generic parameters from the declaring type don't count). Generic methods require using reflection to create them 
			/// dynamically given the arguments passed by Luau, which imposes a performance penalty.
			/// </summary>
			/// <param name="method"></param>
			public Builder AddMethod(MethodInfo method) {
				ArgumentNullException.ThrowIfNull(method);
				Type? declaringType = method.DeclaringType;
				if (declaringType == null) throw new NotSupportedException("The method must have a declaring type.");
				if (method.IsSpecialName && (method.Name.StartsWith("get_") || method.Name.StartsWith("set_") || method.Name.StartsWith("add_") || method.Name.StartsWith("remove_") || method.Name.StartsWith("raise_"))) {
					throw new NotSupportedException("You cannot directly add property/event accessors.");
				}
				if (declaringType.IsConstructedGenericType) throw new NotSupportedException("Methods must be acquired from the parent type's generic definition. The declaring type is a constructed generic type, with its type arguments set to something.");
				
				methods.Add(method);
				types.Add(method.DeclaringType!);
				return this;
			}

			/// <summary>
			/// Register the provided <paramref name="property"/> for use.
			/// </summary>
			/// <param name="property">The property to add to the list of those to make an adapter for.</param>
			/// <param name="allowGet">A boolean indicating if the <see langword="get"/> accessor of the property should be usable, if it exists.</param>
			/// <param name="allowSet">A nullable boolean indicating how to support the <see langword="set"/> accessor. If <see langword="null"/>, automatic
			/// handling is performed such that <see langword="init"/> accessors can <em>not</em> be used (since there's no way to ensure this contract in Luau)
			/// but <see langword="set"/> accessors <em>can</em> be used. Otherwise, an explicit <see langword="true"/> or <see langword="false"/> will deny
			/// or allow its use respectively (note that <see langword="init"/> is just <see langword="set"/> with the compile-time assertion of being only
			/// in an initializer block, so it behaves like <see langword="set"/> from Luau's perspective).</param>
			/// <exception cref="ArgumentNullException">The <paramref name="property"/> is null.</exception>
			public Builder AddProperty(PropertyInfo property, bool allowGet = true, bool? allowSet = null) {
				ArgumentNullException.ThrowIfNull(property);
				allowSet ??= !LuauPropertyAttribute.UsesInitNotSet(property);
				properties[property] = (allowGet && property.GetMethod != null, allowSet.Value && property.SetMethod != null);
				types.Add(property.DeclaringType!);
				return this;
			}

			/// <summary>
			/// Register the provided constructor for this type. Only one constructor can be set per type.
			/// </summary>
			/// <param name="constructor">The reflected constructor to find.</param>
			/// <exception cref="ArgumentNullException">The <paramref name="constructor"/> is null.</exception>
			public Builder AddConstructor(ConstructorInfo constructor) {
				ArgumentNullException.ThrowIfNull(constructor);
				if (!typesWithConstructors.TryAdd(constructor.DeclaringType!, constructor)) {
					throw new NotSupportedException("Only one constructor can be exposed.");
				}
				types.Add(constructor.DeclaringType!);
				//assemblies.Add(constructor.DeclaringType!.Assembly);
				return this;
			}

			/// <summary>
			///	Locates a constructor on the provided <paramref name="type"/> by searching for one which has the same arguments
			///	as declared by the <paramref name="signature"/>.
			/// </summary>
			/// <param name="type">The type which declares the constructor.</param>
			/// <param name="signature">The parameter types of the constructor, or an empty array/null if it is parameterless (though consider using <see cref="AddParameterlessConstructor(Type, bool)"/>).</param>
			/// <param name="allowNonPublic">If <see langword="true"/>, internal/protected/private constructors will be considered.</param>
			/// <exception cref="ArgumentNullException">The <paramref name="type"/> is null.</exception>
			/// <exception cref="MissingMemberException">The constructor was not able to be found.</exception>
			public Builder AddConstructor(Type type, Type[]? signature, bool allowNonPublic = false) {
				ConstructorInfo? ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | (allowNonPublic ? BindingFlags.NonPublic : 0), signature ?? []);
				if (ctor == null) throw new MissingMemberException($"Unable to find a constructor for type {type} using arguments {string.Join(',', signature)}");
				return AddConstructor(ctor);
			}

			/// <summary>
			/// Adds the parameterless constructor of this type.
			/// </summary>
			/// <param name="type"></param>
			/// <param name="allowNonPublic"></param>
			/// <exception cref="ArgumentNullException">The <paramref name="type"/> is null.</exception>
			/// <exception cref="MissingMemberException">The constructor was not able to be found.</exception>
			public Builder AddParameterlessConstructor(Type type, bool allowNonPublic = false) {
				ConstructorInfo? ctor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | (allowNonPublic ? BindingFlags.NonPublic : 0), []);
				if (ctor == null) throw new MissingMemberException($"Unable to find a parameterless constructor for type {type}");
				return AddConstructor(ctor);
			}

		}
	}
}
#endif