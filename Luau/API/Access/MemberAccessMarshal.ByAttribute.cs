using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using Luau.API.Attributes;

namespace Luau.API.Access {

	public abstract partial class MemberAccessMarshal {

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
		/// An implementation of <see cref="MemberAccessMarshal"/> which uses <see cref="ExposeToLuauAttribute"/> to automatically determine access.
		/// This is the suggested implementation as it is the most convenient and most generally appliable. Typically, you should only ever use a custom
		/// implementation of <see cref="MemberAccessMarshal"/> if you need extraordinary handling of certain classes.
		/// </summary>
		public sealed class ByAttribute : MemberAccessMarshal {

			private readonly FrozenSet<Assembly> _assemblies;

			private readonly RejectionReason _addend = 0;

			private readonly Dictionary<Type, Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>> _cachedMembers = [];
			private readonly Dictionary<string, Type> _cachedTypesByName = [];
			private readonly Dictionary<Type, MethodBase> _cachedConstructors = [];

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
				if (_addend != 0) {
					// This is the internal copy. There is one special case I want to handle:
					if (type.IsConstructedGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) return true;
				}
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
			public override MethodBase? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason) {
				if (_cachedConstructors.TryGetValue(declaringType, out MethodBase? result)) {
					rejectionReason = RejectionReason.None;
					return result;
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(true);
				if (expose == null) {
					rejectionReason = RejectionReason.NotCreatable | _addend;
					return null;
				}
				MemberInfo[] mbrs = declaringType.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < mbrs.Length; i++) {
					MemberInfo mbr = mbrs[i];
					if (mbr is ConstructorInfo ctor) {
						if (ctor.GetCustomAttribute<ExposeToLuauAttribute>(true) != null) {
							_cachedConstructors[declaringType] = ctor;
							rejectionReason = RejectionReason.None;
							return ctor;
						}
					} else if (mbr is MethodInfo mtd) {
						if (mtd.IsStatic) {
							ExposeToLuauAttribute? mtdAttr = mtd.GetCustomAttribute<ExposeToLuauAttribute>(false);
							if (mtdAttr != null && mtdAttr.SpecialHandling.HasFlag(ExposeToLuauAttribute.Handling.SupplementalConstructor)) {
								_cachedConstructors[declaringType] = mtd;
								rejectionReason = RejectionReason.None;
								return mtd;
							}
						}
					}
				}
				rejectionReason = RejectionReason.NotCreatable | _addend;
				return null;
			}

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

				if (_addend != 0) {
					// This is the internal copy. There is one special case I want to handle:
					if (declaringType.IsConstructedGenericType && declaringType.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) {
						if (name == "Key" || name == "Value") {
							PropertyInfo property = declaringType.GetProperty(name)!;
							collection[name] = (property, true, true, RejectionReason.None);
							rejectionReason = RejectionReason.None;
							return property;
						}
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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy)) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(true);
						if (mbrExpose == null) continue;
						if ((mbrExpose.NameOverride ?? mbr.Name) != name) continue;
						if (mbr is MethodInfo method) {
							if (method.IsStatic) {
								const ExposeToLuauAttribute.Handling MTD_IS_CTOR = ExposeToLuauAttribute.Handling.SupplementalConstructor;
								const ExposeToLuauAttribute.Handling SHOW_CTOR = ExposeToLuauAttribute.Handling.ShowMethodConstructor;
								if (mbrExpose.SpecialHandling.HasFlag(MTD_IS_CTOR) && !mbrExpose.SpecialHandling.HasFlag(SHOW_CTOR)) {
									continue;
								}
							}
						} else if (mbr is PropertyInfo property) {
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

				if (_addend != 0) {
					// This is the internal copy. There is one special case I want to handle:
					if (declaringType.IsConstructedGenericType && declaringType.GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) {
						if (name == "Key" || name == "Value") {
							PropertyInfo property = declaringType.GetProperty(name)!;
							collection[name] = (property, true, true, RejectionReason.None);
							rejectionReason = RejectionReason.None;
							return property;
						}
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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy)) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(true);
						if (mbrExpose == null) continue;
						if ((mbrExpose.NameOverride ?? mbr.Name) != name) continue;

						if (mbr is PropertyInfo property) {
							bool canSet = mbrExpose.ComputeAllowPropertySetter(property);
							if (!canSet) {
								rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
								collection[name] = (property, mbrExpose.AllowPropertyGetter, canSet, rejectionReason);
								return null;
							}
							collection[name] = (mbr, mbrExpose.AllowPropertyGetter, true, RejectionReason.None);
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
