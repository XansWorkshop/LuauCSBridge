using System;
using System.Collections;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.API.Types;
using Luau.Implementation.Attributes;
using Luau.Implementation.Metatable;

namespace Luau.API.Access {

	/// <summary>
	/// The system responsible for determining which members are and are not accessible from Luau, and under what names they
	/// are accessible under. This is used when a new type is encountered for the first time and its member lookup needs to be
	/// constructed.
	/// <para/>
	/// It is possible for multiple of these to be chained together. All of them are iterated through, with earlier registrations
	/// having an earlier opportunity to handle a type.
	/// </summary>
	public abstract class MemberAccessMarshal {

		/// <summary>
		/// This <see cref="MemberAccessMarshal"/> is always implemented no matter what, and it is always first. It is what exposes the built
		/// in types (like <see cref="EventHandle"/>) to the system.
		/// </summary>
		public static readonly MemberAccessMarshal INTERNAL_MARSHAL = new ByAttribute([typeof(MemberAccessMarshal).Assembly], true);

		/// <summary>
		/// An optional method which allows declaring additional universal members, which are the methods like <c>IsA</c>
		/// and <c>CastTo</c> that are available on all C# objects.
		/// <para/>
		/// This method accepts the <see cref="LuauState"/> running, and the key index (or, the name of the member).
		/// When an acceptable key is found, this should push zero or more values onto the Luau stack and then return the number
		/// of values that got pushed.
		/// <para/>
		/// If the key is not usable, this should return <c>-1</c> to indicate it was not applicable. It is possible to check if the
		/// value on the stack is static by using <see cref="LuauState.TryToObject{T}"/>. If the returned object is a <see cref="Type"/>,
		/// it's static.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> that is currently running.</param>
		/// <param name="key">The name of the member to get.</param>
		/// <returns></returns>
		protected internal virtual int OnGettingUniversalMembers(LuauState state, string key) => -1;

		/// <summary>
		/// Can be used to determine if the provided <paramref name="type"/> provides any members at all. This filters out
		/// which types will invoke other methods in this marshal. If this returns false, the type is considered locked, and
		/// no metamethods work on it.
		/// </summary>
		/// <param name="type">The type being checked.</param>
		public abstract bool IsTypeAllowed(Type type);

		/// <summary>
		/// Provided with a <see cref="Type.FullName"/>, this is responsible for returning that <see cref="Type"/> from the <see cref="Assembly"/> instance(s)
		/// this <see cref="MemberAccessMarshal"/> covers. If no type is applicable, this returns <see langword="null"/>
		/// <para/>
		/// This method is used by the custom <c>require()</c> implementation when searching by namespace. The name may be any string value as it
		/// is unfiltered by the time this method is called.
		/// </summary>
		/// <param name="name">The string argument provided to <c>require</c>.</param>
		/// <returns></returns>
		public abstract Type? GetTypeByName(string name);

		/// <summary>
		/// Invoked as part of Luau's <c>__call</c> metamethod. In Luau, custom classes are represented as tables (think
		/// dictionaries). The <c>__call</c> metamethod is invoked when you try to invoke the table as if it were a function:
		/// <c>myTable()</c>. In the Luau-C# Bridge, this is used for constructors, to mimic the C syntax of stack construction:
		/// <c>MyType instance = MyType()</c>, and thus, this is used by the system to get ahold of the constructor to invoke.
		/// </summary>
		/// <param name="declaringType">The type that is being called.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract ConstructorInfo? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason);

#if ENABLE_LIMITING_ITERATORS

		/// <summary>
		/// Invoked as part of Luau's <c>__iter</c> metamethod. The <c>__iter</c> metamethod is effectively Lua's 
		/// version of implementing <see cref="IEnumerable{T}"/>. Unlike other methods of this type, due to the 
		/// relatively limited nature of enumerator conversion, this simply returns a <see langword="bool"/>
		/// indicating if the <paramref name="declaringType"/>'s <see cref="IEnumerable"/> implementation is
		/// exposed to Luau.
		/// <para/>
		/// <strong>It is strongly advised that the implementation of this method simply return <see langword="true"/>, 
		/// as enumeration is rarely a security concern or restricted API member.</strong> If the type that the enumerator
		/// returns is restricted, then iterating over it just ends up being useless anyway, so it makes little sense to
		/// worry about this.
		/// </summary>
		/// <param name="declaringType">The type that is being iterated.</param>
		/// <returns></returns>
		public abstract bool OnCheckingIteratorCompatibility(Type declaringType);

#endif

#if ENABLE_LIMITING_OPERATORS


		/// <summary>
		/// Called when any of Luau's supported operator metamethods (<c>__eq</c>, <c>__lt</c>, <c>__le</c>, <c>__add</c>, <c>__sub</c>,
		/// <c>__mul</c>, <c>__div</c>, <c>__mod</c>, and <c>__unm</c>) are searching for a suitable C# <see langword="operator"/> to 
		/// mirror. Also used when searching for a cast <see langword="operator"/> method to mirror in the built-in <c>(Try)CastTo</c>
		/// method.
		/// <para/>
		/// <strong>Danger:</strong> Equality should generally not be restricted. It is always implemented no matter what; if no operator
		/// is found, <see cref="object.Equals(object?, object?)"/> is used in its place, which may invoke <see cref="IEquatable{T}"/>
		/// implementations due to how they are usually implemented. In fact, <strong>it is strongly advised that the implementation
		/// of this method simply return <see langword="true"/>, as operators are rarely a security concern or restricted API member.</strong>
		/// <para/>
		/// <strong>Additional Note:</strong> This does not cover Luau's <c>__concat</c> and <c>__pow</c> operators because you must explicitly
		/// implement those with <see cref="IConcatMetamethod"/> and <see cref="IPowMetamethod"/>. If you want to deny access to these operations,
		/// perhaps consider <em>not</em> implementing the interfaces designed for the express and singular purpose of allowing them to be used :|
		/// </summary>
		/// <param name="operator">The static operator method. It is guaranteed to be a valid operator.</param>
		/// <param name="kind">The type of operator that this method is.</param>
		/// <returns></returns>
		public abstract bool OnCheckingOperatorCompatibility(MethodInfo @operator, Operator kind);

#error Incomplete Implementation: IEquatable<T> and IComparable<T> implementations are used as a fallback, but are not yet filtered in OperatorExposer

#endif

		/// <summary>
		/// Invoked as part of Luau's <c>__index</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__index</c> metamethod is invoked when reading a key from a table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. Note that because there
		/// is no proper class structure in Lua, there is no way to know if this is for a method call, or to read the literal value,
		/// and as such it is up to the implementor to determine which <see cref="MemberInfo"/> to return based solely on the given
		/// <paramref name="name"/> as requested by Luau.
		/// <para/>
		/// This may return a <see cref="MethodInfo"/> (which will be called with no arguments), a <see cref="PropertyInfo"/> 
		/// (which will have its getter invoked with no arguments), or a <see cref="FieldInfo"/> (which will have its value read).
		/// It can also return an <see cref="EventInfo"/>, which will automatically be wrapped into a <see cref="EventHandle"/>.
		/// <para/>
		/// <strong>Enum Type Warning:</strong> Enums <strong>do not call this method</strong> and always expose every field.
		/// </summary>
		/// <param name="declaringType">The type that is being indexed.</param>
		/// <param name="name">The name of the member being indexed.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberGet(Type declaringType, string name, out RejectionReason rejectionReason);

		/// <summary>
		/// Invoked as part of Luau's <c>__newindex</c> metamethod. In Lua(u), custom classes are represented as tables (think
		/// dictionaries). The <c>__newindex</c> metamethod is invoked when writing a key to the table. It is responsible for
		/// returning the value stored under the provided key.
		/// <para/>
		/// In the case of C#, this should return the member with the provided <paramref name="name"/>. As part of Lua's semantics,
		/// assignments cannot be method calls, so this should ideally return a <see cref="PropertyInfo"/> or a <see cref="FieldInfo"/>.
		/// <para/>
		/// This may return a <see cref="PropertyInfo"/> (which will have its setter invoked with one argument), or a <see cref="FieldInfo"/> 
		/// (which will have its value written to).
		/// </summary>
		/// <param name="declaringType">The type that is being written to.</param>
		/// <param name="name">The name of the member being assigned to.</param>
		/// <param name="rejectionReason">If this method returns <see langword="null"/>, this is why.</param>
		/// <returns></returns>
		public abstract MemberInfo? OnMemberSet(Type declaringType, string name, out RejectionReason rejectionReason);

#if false
		/// <summary>
		/// An instance made from a <see cref="Builder"/>
		/// </summary>
		private sealed class Constructed : MemberAccessMarshal {

#error Need better handling: Inherited members are not handled.

			private readonly FrozenDictionary<string, Type> _supportedTypesByFullName;

			private readonly FrozenDictionary<Type, FrozenDictionary<string, (MemberInfo mbr, bool propGet, bool propSet)>> _membersByType;

			private readonly FrozenDictionary<Type, ConstructorInfo> _typesWithConstructors;

			private readonly FrozenSet<Type> _typesWithIterators;

			internal Constructed(Builder builder) {
				_supportedTypesByFullName = builder.supportedTypesByFullName.ToFrozenDictionary();
				Dictionary<Type, FrozenDictionary<string, (MemberInfo mbr, bool propGet, bool propSet)>> membersByTypeEarly = [];
				foreach (KeyValuePair<Type, Dictionary<string, (MemberInfo mbr, bool propGet, bool propSet)>> inner in builder.membersByType) {
					membersByTypeEarly[inner.Key] = inner.Value.ToFrozenDictionary();
				}
				_membersByType = membersByTypeEarly.ToFrozenDictionary();
				_typesWithConstructors = builder.typesWithConstructors.ToFrozenDictionary();
				_typesWithIterators = builder.typesWithIterators.ToFrozenSet();
			}

			public override bool TypeProvidesAnyMembers(Type type) => _membersByType.ContainsKey(type);

			public override Type? GetTypeByName(string name) {
				_ = _supportedTypesByFullName.TryGetValue(name, out Type? result);
				return result;
			}

			public override ConstructorInfo? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason) {
				if (_typesWithConstructors.TryGetValue(declaringType, out ConstructorInfo? result)) {
					rejectionReason = RejectionReason.None;
					return result;
				} else {
					rejectionReason = RejectionReason.NotCreatable;
					return null;
				}
			}

			public override bool OnCheckingIteratorCompatibility(Type declaringType) {
				return _typesWithIterators.Contains(declaringType);
			}

			public override MemberInfo? OnMemberGet(Type declaringType, string name, out RejectionReason rejectionReason) {
				if (_membersByType.TryGetValue(declaringType, out FrozenDictionary<string, (MemberInfo, bool, bool)>? lookup)) {
					if (lookup.TryGetValue(name, out (MemberInfo member, bool propGet, bool propSet) result)) {
						if (result.member is PropertyInfo) {
							if (result.propGet) {
								rejectionReason = RejectionReason.None;
								return result.member;
							}
							rejectionReason = RejectionReason.ReadOrWriteOnly;
							return null;
						} else {
							rejectionReason = RejectionReason.None;
							return result.member;
						}
					}
				}
				rejectionReason = RejectionReason.NoSuchMember;
				return null;
			}

			public override MemberInfo? OnMemberSet(Type declaringType, string name, out RejectionReason rejectionReason) {
				if (_membersByType.TryGetValue(declaringType, out FrozenDictionary<string, (MemberInfo, bool, bool)>? lookup)) {
					if (lookup.TryGetValue(name, out (MemberInfo member, bool propGet, bool propSet) result)) {
						if (result.member is PropertyInfo) {
							if (result.propSet) {
								rejectionReason = RejectionReason.None;
								return result.member;
							}
							rejectionReason = RejectionReason.ReadOrWriteOnly;
							return null;
						} else if (result.member is FieldInfo) {
							rejectionReason = RejectionReason.None;
							return result.member;
						} else {
							rejectionReason = RejectionReason.MemberNotVariable;
							return null;
						}
					}
				}
				rejectionReason = RejectionReason.NoSuchMember;
				return null;
			}
		}

		/// <summary>
		/// A helper class which allows procdurally "building" a <see cref="MemberAccessMarshal"/>.
		/// </summary>
		public sealed class Builder {

			internal readonly Dictionary<string, Type> supportedTypesByFullName = [];

			internal readonly Dictionary<Type, Dictionary<string, (MemberInfo mbr, bool propGet, bool propSet)>> membersByType = [];

			internal readonly Dictionary<Type, ConstructorInfo> typesWithConstructors = [];

			internal readonly HashSet<Type> typesWithIterators = [];

			/// <summary>
			/// Registers the declaring type of the provided <paramref name="member"/> and then returns its generic declaration, if it has one.
			/// </summary>
			/// <param name="member">The member to register.</param>
			/// <param name="nameOverride">If not <see langword="null"/>, this overrides the name that is assigned to the method and is what is accessed by Luau.</param>
			/// <param name="allowPropertyGet">Applies only to <see cref="PropertyInfo"/>, and is used to control if the <see langword="get"/> method is available to Luau.</param>
			/// <param name="allowPropertySet">Applies only to <see cref="PropertyInfo"/>, and is used to control if the <see langword="set"/>/<see langword="init"/> method is available to Luau.</param>
			/// <returns></returns>
			/// <exception cref="NotSupportedException"></exception>
			private (Type declaring, Type nongeneric) AddMember(MemberInfo member, string? nameOverride, bool allowPropertyGet, bool allowPropertySet) {
				ArgumentNullException.ThrowIfNull(member);

				if (member.DeclaringType == null) throw new NotSupportedException("The provided member must have a declaring type.");
				Type declaringType = member.DeclaringType;
				Type declaringTypeNongeneric = declaringType;
				if (declaringTypeNongeneric.IsConstructedGenericType) declaringTypeNongeneric = declaringTypeNongeneric.GetGenericTypeDefinition();

				string? fullName = declaringTypeNongeneric.FullName;
				if (fullName == null) throw new NotSupportedException("The member's declaring type does not have a FullName.");

				supportedTypesByFullName.TryAdd(fullName, declaringTypeNongeneric);
				if (!membersByType.TryGetValue(declaringType, out Dictionary<string, (MemberInfo mbr, bool propGet, bool propSet)>? storage)) {
					storage = [];
					membersByType[declaringType] = storage;
				}

				storage.Add(nameOverride ?? member.Name, (member, allowPropertyGet, allowPropertySet));

				return (declaringType, declaringTypeNongeneric);
			}

			/// <summary>
			/// This assigns the constructor used by the type that declared the constructor. Note that a type can only 
			/// have one constructor assigned to it, as method overloads are not supported.
			/// <para/>
			/// If the declaring type is a generic instance, it will be turned into its type definition instead (with no specific
			/// arguments).
			/// </summary>
			/// <param name="constructor">The <see cref="ConstructorInfo"/> which will be called by Luau.</param>
			public void AddConstructor(ConstructorInfo constructor) {
				ArgumentNullException.ThrowIfNull(constructor);
				if (constructor.DeclaringType == null) throw new NotSupportedException("The provided constructor must have a declaring type.");
				Type declaringType = constructor.DeclaringType;
				Type declaringTypeNongeneric = declaringType;
				if (declaringTypeNongeneric.IsConstructedGenericType) declaringTypeNongeneric = declaringTypeNongeneric.GetGenericTypeDefinition();

				string? fullName = declaringTypeNongeneric.FullName;
				if (fullName == null) throw new NotSupportedException("The constructor's declaring type does not have a FullName.");

				// Use TryAdd on the supported types list since it's fine to possibly have duplicates that are just ignored
				supportedTypesByFullName.TryAdd(fullName, declaringTypeNongeneric);

				// But in the constructor registry it should fail immediately if the constructor already exists, since only one at a time is supported in the first place.
				typesWithConstructors.Add(declaringTypeNongeneric, constructor);
			}

			/// <summary>
			/// Registers the provided <paramref name="type"/> as enumerable. The type must implement <see cref="IEnumerable"/>. Its <strong>non-generic</strong>
			/// implementation (that is, <see cref="IEnumerable.GetEnumerator"/>, <strong>not</strong> <see cref="IEnumerable{T}.GetEnumerator"/>) is what gets used
			/// by Luau, so point the non-generic implementation to the one that should be exposed.
			/// </summary>
			/// <param name="type">The type to expose an enumerator for.</param>
			public void ExposeEnumerator(Type type) {
				ArgumentNullException.ThrowIfNull(type);
				if (!type.IsAssignableTo(typeof(IEnumerable))) throw new ArgumentException("The provided type is not IEnumerable", nameof(type));
				typesWithIterators.Add(type);
			}

			/// <summary>
			/// Registers the provided method to be exposed by the system. The method cannot be a property or event accessor. This method can be called from Luau.
			/// <para/>
			/// If the declaring type is a generic instance, it will be turned into its type definition instead (with no specific arguments).
			/// </summary>
			/// <param name="method">The method to register into the system.</param>
			/// <param name="nameOverride">If not <see langword="null"/>, this overrides the name that is assigned to the method and is what is accessed by Luau.</param>
			public void AddMethod(MethodInfo method, string? nameOverride = null) => AddMember(method, nameOverride, true, true);

			/// <summary>
			/// Registers the provided <see cref="EventInfo"/> as an exposed event, which allows it to be accessed from Luau. It cannot be fired in Luau, only subscribed to,
			/// see <see cref="EventHandle"/>.
			/// </summary>
			/// <param name="event">The event to register into the system.</param>
			/// <param name="nameOverride">If not <see langword="null"/>, this overrides the name that is assigned to the method and is what is accessed by Luau.</param>
			public void AddEvent(EventInfo @event, string? nameOverride) => AddMember(@event, nameOverride, true, true);

			/// <summary>
			/// Register the provided <paramref name="field"/> into the system.
			/// </summary>
			/// <param name="field">The field to allow.</param>
			/// <param name="nameOverride">If not <see langword="null"/>, this overrides the name that is assigned to the method and is what is accessed by Luau.</param>
			public void AddField(FieldInfo field, string? nameOverride) => AddMember(field, nameOverride, true, true);

			/// <summary>
			/// Register the getter and/or setter for the provided <paramref name="property"/> into the system.
			/// </summary>
			/// <param name="property">The property to allow.</param>
			/// <param name="nameOverride">If not <see langword="null"/>, this overrides the name that is assigned to the method and is what is accessed by Luau.</param>
			/// <param name="allowGet">If <see langword="true"/>, the <see langword="get"/> method is allowed to be used in Luau.</param>
			/// <param name="allowSet">If <see langword="true"/>, the <see langword="set"/> method is allowed to be used in Luau. If <see langword="null"/>, the value is chosen for you, such that <see langword="init"/> is considered to be <see langword="false"/>, but <see langword="set"/> is considered to be <see langword="true"/>.</param>
			public void AddProperty(PropertyInfo property, string? nameOverride, bool allowGet = true, bool? allowSet = null) {
				ArgumentNullException.ThrowIfNull(property);

				bool usesInit = ExposeToLuauAttribute.UsesInitNotSet(property);
				allowSet ??= !usesInit;
				AddMember(property, nameOverride, allowGet, allowSet.Value);
			}

		}
#endif

		/// <summary>
		/// A helper class which implements the built-in attributes (like <see cref="ExposeToLuauAttribute"/>) for one or more assemblies.
		/// </summary>
		public sealed class ByAttribute : MemberAccessMarshal {

			private readonly FrozenSet<Assembly> _assemblies;

			private readonly RejectionReason _addend = 0;

			private readonly Dictionary<Type, Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>> _cachedMembers = [];
			private readonly Dictionary<string, Type> _cachedTypesByName = [];
			private readonly Dictionary<Type, ConstructorInfo> _cachedConstructors = [];

			/// <summary>
			/// Create a new marshal which accesses the given <paramref name="assemblies"/> by attribute.
			/// </summary>
			/// <param name="assemblies"></param>
			public ByAttribute(IEnumerable<Assembly> assemblies) {
				_assemblies = assemblies.Where(static asm => asm != null).ToFrozenSet();
				if (_assemblies.Count == 0) throw new ArgumentException("There must be at least one assembly. Null assemblies are not considered.");
			}

			internal ByAttribute(IEnumerable<Assembly> assemblies, bool hardlockAccess) : this(assemblies) {
				if (hardlockAccess) _addend = RejectionReason.FlagIsFinal;
			}

			/// <inheritdoc/>
			public override bool IsTypeAllowed(Type type) {
				return _assemblies.Contains(type.Assembly) && type.GetCustomAttribute<ExposeToLuauAttribute>(false) != null;
				// I don't want it inherited on types.
			}

			/// <inheritdoc/>
			public override Type? GetTypeByName(string name) {
				if (_cachedTypesByName.TryGetValue(name, out Type? result)) return result;

				foreach (Assembly asm in _assemblies) {
					Type? resolved = asm.GetType(name, false);
					if (resolved != null && resolved.GetCustomAttribute<ExposeToLuauAttribute>(true) != null) {
						_cachedTypesByName[name] = resolved;
						return resolved;
					}
				}
				return null;
			}

			/// <inheritdoc/>
			public override ConstructorInfo? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason) {
				if (_cachedConstructors.TryGetValue(declaringType, out ConstructorInfo? result)) {
					rejectionReason = RejectionReason.None;
					return result;
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(true);
				if (expose == null) {
					rejectionReason = RejectionReason.NotCreatable | _addend;
					return null;
				}
				ConstructorInfo[] ctors = declaringType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < ctors.Length; i++) {
					ConstructorInfo ctor = ctors[i];
					if (ctor.GetCustomAttribute<ExposeToLuauAttribute>(true) != null) {
						_cachedConstructors[declaringType] = ctor;
						rejectionReason = RejectionReason.None;
						return ctor;
					}
				}
				rejectionReason = RejectionReason.NotCreatable | _addend;
				return null;
			}

#if ALLOW_LIMITING_ITERATORS
			/// <inheritdoc/>
			public override bool OnCheckingIteratorCompatibility(Type declaringType) {
				// Should not be too expensive? TODO: TEST!
				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(true);
				if (expose == null) return false;
				return expose.ExposeIterator;
			}
#endif

			/// <inheritdoc/>
			public override MemberInfo? OnMemberGet(Type declaringType, string name, out RejectionReason rejectionReason) {
				if (!_cachedMembers.TryGetValue(declaringType, out Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>? collection)) {
					collection = [];
					_cachedMembers[declaringType] = collection;
				} else if (collection.TryGetValue(name, out (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason) binding)) {
					if (binding.member is PropertyInfo property) {
						if (binding.allowGet) {
							rejectionReason = RejectionReason.None;
							return property;
						} else {
							rejectionReason = binding.rejectionReason | _addend;
							return null;
						}
					} else if (binding.member is not null) {
						rejectionReason = RejectionReason.None;
						return binding.member;
					}
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(true);
				if (expose == null) {
					// Explicitly store null since this is expensive.
					rejectionReason = RejectionReason.NoSuchMember | _addend;
					// PREVENT A POSSIBLE DOS:
					// Malicious Luau scripts might purposely index a bunch of random shit to try to flood the cache.
					// Do not allow that:
					// NO: collection[name] = (null, false, false, rejectionReason);
					// (This is a failure path anyway, and expensive code before an error is fine)
					return null;
				}
				foreach (MemberInfo mbr in declaringType.GetMembers()) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(true);
						if (mbrExpose == null) continue;
						if (mbr.Name != name) continue;

						if (mbr is PropertyInfo property) {
							if (!mbrExpose.AllowPropertyGetter) {
								rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
								collection[name] = (property, mbrExpose.AllowPropertyGetter, mbrExpose.ComputeAllowPropertySetter(property), rejectionReason);
								return null;
							}
						}
						collection[name] = (mbr, true, true, RejectionReason.None);
						rejectionReason = RejectionReason.None;
						return mbr;
					}
				}
				// Explicitly store null since this is expensive.
				rejectionReason = RejectionReason.NoSuchMember | _addend;
				// PREVENT A POSSIBLE DOS:
				// Malicious Luau scripts might purposely index a bunch of random shit to try to flood the cache.
				// Do not allow that:
				// NO: collection[name] = (null, false, false, rejectionReason);
				// (This is a failure path anyway, and expensive code before an error is fine)
				return null;
			}

			/// <inheritdoc/>
			public override MemberInfo? OnMemberSet(Type declaringType, string name, out RejectionReason rejectionReason) {
				if (!_cachedMembers.TryGetValue(declaringType, out Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>? collection)) {
					collection = [];
					_cachedMembers[declaringType] = collection;
				} else if (collection.TryGetValue(name, out (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason) binding)) {
					if (binding.member is PropertyInfo property) {
						if (binding.allowSet) {
							rejectionReason = RejectionReason.None;
							return property;
						} else {
							rejectionReason = binding.rejectionReason | _addend;
							return null;
						}
					} else if (binding.member is FieldInfo) {
						rejectionReason = RejectionReason.None;
						return binding.member;
					} else {
						// methods and events can't be set.
						rejectionReason = RejectionReason.MemberNotVariable | _addend;
						return null;
					}
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(true);
				if (expose == null) {
					// Explicitly store null since this is expensive.
					rejectionReason = RejectionReason.NoSuchMember | _addend;
					// PREVENT A POSSIBLE DOS:
					// Malicious Luau scripts might purposely index a bunch of random shit to try to flood the cache.
					// Do not allow that:
					// NO: collection[name] = (null, false, false, rejectionReason);
					// (This is a failure path anyway, and expensive code before an error is fine)
					return null;
				}
				foreach (MemberInfo mbr in declaringType.GetMembers()) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(true);
						if (mbrExpose == null) continue;
						if (mbr.Name != name) continue;

						if (mbr is PropertyInfo property) {
							bool canSet = mbrExpose.ComputeAllowPropertySetter(property);
							if (!canSet) {
								rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
								collection[name] = (property, mbrExpose.AllowPropertyGetter, canSet, rejectionReason);
								return null;
							}
							collection[name] = (mbr, true, true, RejectionReason.None);
							rejectionReason = RejectionReason.None;
							return mbr;
						} else if (mbr is FieldInfo) {
							collection[name] = (mbr, true, true, RejectionReason.None);
							rejectionReason = RejectionReason.None;
							return mbr;
						} else {
							rejectionReason = RejectionReason.MemberNotVariable | _addend;
							collection[name] = (null, true, true, rejectionReason);
							return mbr;
						}
					}
				}
				// Explicitly store null since this is expensive.
				rejectionReason = RejectionReason.NoSuchMember | _addend;
				// PREVENT A POSSIBLE DOS:
				// Malicious Luau scripts might purposely index a bunch of random shit to try to flood the cache.
				// Do not allow that:
				// NO: collection[name] = (null, false, false, rejectionReason);
				// (This is a failure path anyway, and expensive code before an error is fine)
				return null;
			}
		}
	}
}
