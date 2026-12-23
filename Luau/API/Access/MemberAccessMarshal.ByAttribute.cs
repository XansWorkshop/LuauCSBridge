using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

using Luau.API.Attributes;

namespace Luau.API.Access {

	public abstract partial class MemberAccessMarshal {

		/// <summary>
		/// An implementation of <see cref="MemberAccessMarshal"/> which uses <see cref="ExposeToLuauAttribute"/> to automatically determine access.
		/// This is the suggested implementation as it is the most convenient and most generally appliable. Typically, you should only ever use a custom
		/// implementation of <see cref="MemberAccessMarshal"/> if you need extraordinary handling of certain classes.
		/// </summary>
		public class ByAttribute : MemberAccessMarshal {

			/// <summary>
			/// If <see langword="true"/>, getters/setters will be disallowed if they are not <see langword="public"/>.
			/// Notably, this even includes <see langword="protected"/> members, which will not be accessible unless
			/// explicitly set to enabled.
			/// </summary>
			public bool RestrictPropertyByVisibility { get; init; }

			private readonly FrozenSet<Assembly> _assemblies;
			private readonly FrozenDictionary<string, Type> _typesByFullName;

			private readonly RejectionReason _addend = 0;

			private readonly Dictionary<Type, Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>> _cachedMembers = [];
			private readonly Dictionary<Type, MethodBase> _cachedConstructors = [];
			private readonly Dictionary<Type, (PropertyInfo, Type)> _cachedIndexers = [];

			/// <summary>
			/// Create a new marshal which accesses the given <paramref name="assemblies"/> by attribute.
			/// </summary>
			/// <param name="assemblies"></param>
			public ByAttribute(IEnumerable<Assembly> assemblies) {
				_assemblies = assemblies.Where(static asm => asm != null).ToFrozenSet();
				if (_assemblies.Count == 0) throw new ArgumentException("There must be at least one assembly. Null assemblies are not considered.");

				_typesByFullName = _assemblies
										.SelectMany(asm => asm.GetTypes())
										.Where(type => type.GetCustomAttribute<ExposeToLuauAttribute>(false) != null)
										.ToFrozenDictionary(
											key => key.FullName!,
											value => value
										);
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
				// I don't want it inherited on types. n.b. explicit boolean overrides inheritance.
			}

			/// <inheritdoc/>
			public override Type? GetTypeByName(string name) {
				if (_typesByFullName.TryGetValue(name, out Type? result)) return result;

				/*
				foreach (Assembly asm in _assemblies) {
					Type? resolved = asm.GetType(name, false);
					if (resolved != null && resolved.GetCustomAttribute<ExposeToLuauAttribute>(false) != null) {
						_cachedTypesByName[name] = resolved;
						return resolved;
					}
				}
				*/
				return null;
			}

			/// <inheritdoc/>
			public override ImmutableArray<Type> GetExposedTypes() => _typesByFullName.Values;

			/// <inheritdoc/>
			public override IEnumerable<(MemberInfo, string?)> ExportMembersForTypeDump(Type type, out PropertyInfo? indexer) {
				List<(MemberInfo, string?)> result = [];
				indexer = null;
				foreach (MemberInfo member in type.GetMembers()) {
					if (member is Type) continue;
					if (member is ConstructorInfo) continue;

					ExposeToLuauAttribute? attr = member.GetCustomAttribute<ExposeToLuauAttribute>();
					if (attr != null || (type.IsEnum && member.Name != "value__" && member is FieldInfo)) {
						if (member is PropertyInfo property && property.GetIndexParameters().Length > 0) {
							indexer = property;
							continue;
						}
						result.Add((member, attr?.NameOverride));
					}
				}
				return result;
			}

			/// <inheritdoc/>
			public override bool TryCustomConvertLuauValue<T>(LuauState state, int index, out T? value) where T : default {
				value = default;
				return false;
			}

			/// <inheritdoc/>
			public override bool TryCustomConvertLuauValue(LuauState state, Type type, int index, out object? value) {
				value = default;
				return false;
			}

			/// <inheritdoc/>
			public override MethodBase? OnTypeConstructed(Type declaringType, out RejectionReason rejectionReason) {
				if (_cachedConstructors.TryGetValue(declaringType, out MethodBase? result)) {
					rejectionReason = RejectionReason.None;
					return result;
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(false);
				if (expose == null) {
					rejectionReason = RejectionReason.NotCreatable | _addend;
					return null;
				}
				MemberInfo[] mbrs = declaringType.GetMembers(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				for (int i = 0; i < mbrs.Length; i++) {
					MemberInfo mbr = mbrs[i];
					if (mbr is ConstructorInfo ctor) {
						if (ctor.GetCustomAttribute<ExposeToLuauAttribute>(false) != null) {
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

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(false);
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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(mbr is MethodInfo or PropertyInfo);
						if (mbrExpose == null) continue;
						if ((mbrExpose.NameOverride ?? mbr.Name) != name) continue;
						if (mbr is MethodInfo method) {
							if (method.GetBaseDefinition() != method && method.GetCustomAttribute<HideOverrideFromLuauAttribute>() != null) {
								rejectionReason = RejectionReason.AccessDenied | _addend;
								return null;
							}
							if (method.IsStatic) {
								const ExposeToLuauAttribute.Handling MTD_IS_CTOR = ExposeToLuauAttribute.Handling.SupplementalConstructor;
								const ExposeToLuauAttribute.Handling SHOW_CTOR = ExposeToLuauAttribute.Handling.ShowMethodConstructor;
								if (mbrExpose.SpecialHandling.HasFlag(MTD_IS_CTOR) && !mbrExpose.SpecialHandling.HasFlag(SHOW_CTOR)) {
									continue;
								}
							}
							collection[name] = (mbr, true, true, RejectionReason.None);
						} else if (mbr is PropertyInfo property) {
							bool canGet = mbrExpose.ComputeAllowPropertyGetter(this, property);
							bool canSet = mbrExpose.ComputeAllowPropertySetter(this, property);
							if (property.GetCustomAttribute<HideOverrideFromLuauAttribute>() is HideOverrideFromLuauAttribute hideAttr) {
								canGet &= hideAttr.RetainGetter;
								canSet &= hideAttr.RetainSetter;
							}
							if (!canGet) {
								rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
								collection[name] = (property, canGet, canSet, rejectionReason);
								return null;
							}
							collection[name] = (mbr, canGet, canSet, RejectionReason.None);
						}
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
							collection[name] = (property, true, false, RejectionReason.None);
							rejectionReason = RejectionReason.None;
							return property;
						}
					}
				}

				ExposeToLuauAttribute? expose = declaringType.GetCustomAttribute<ExposeToLuauAttribute>(false);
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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(mbr is MethodInfo or PropertyInfo);
						if (mbrExpose == null) continue;
						if ((mbrExpose.NameOverride ?? mbr.Name) != name) continue;

						if (mbr is PropertyInfo property) {
							bool canGet = mbrExpose.ComputeAllowPropertyGetter(this, property);
							bool canSet = mbrExpose.ComputeAllowPropertySetter(this, property);
							if (property.GetCustomAttribute<HideOverrideFromLuauAttribute>() is HideOverrideFromLuauAttribute hideAttr) {
								canGet &= hideAttr.RetainGetter;
								canSet &= hideAttr.RetainSetter;
							}
							if (!canSet) {
								rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
								collection[name] = (property, canGet, canSet, rejectionReason);
								return null;
							}
							collection[name] = (mbr, canGet, canSet, RejectionReason.None);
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

			/// <inheritdoc/>
			public override PropertyInfo? OnIntegerGet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason) {
				if (_cachedIndexers.TryGetValue(declaringType, out (PropertyInfo prop, Type intType) indexer)) {
					rejectionReason = RejectionReason.None | _addend;
					indexType = indexer.intType;
					return indexer.prop;
				}

				PropertyInfo[] props = declaringType.GetProperties(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				rejectionReason = RejectionReason.NoSuchMember | _addend;
				foreach (PropertyInfo property in props) {
					if (property.GetCustomAttribute<ExposeToLuauAttribute>(true) == null) continue;
					
					if (IsLuauCompatibleIntegerIndexer(property, out indexType)) {
						HideOverrideFromLuauAttribute? hideAttr = property.GetCustomAttribute<HideOverrideFromLuauAttribute>(false);
						if (property.GetMethod == null || (hideAttr != null && !hideAttr.RetainGetter)) {
							rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
							indexType = null;
							return null;
						}
						_cachedIndexers[declaringType] = (property, indexType);
						return property;
					}
				}
				indexType = null;
				return null;
			}

			/// <inheritdoc/>
			public override PropertyInfo? OnIntegerSet(Type declaringType, out Type? indexType, out RejectionReason rejectionReason) {
				if (_cachedIndexers.TryGetValue(declaringType, out (PropertyInfo prop, Type intType) indexer)) {
					rejectionReason = RejectionReason.None | _addend;
					indexType = indexer.intType;
					return indexer.prop;
				}

				PropertyInfo[] props = declaringType.GetProperties(BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
				rejectionReason = RejectionReason.NoSuchMember | _addend;
				foreach (PropertyInfo property in props) {
					if (property.GetCustomAttribute<ExposeToLuauAttribute>(true) == null) continue;

					if (IsLuauCompatibleIntegerIndexer(property, out indexType)) {
						HideOverrideFromLuauAttribute? hideAttr = property.GetCustomAttribute<HideOverrideFromLuauAttribute>(false);
						if (property.SetMethod == null || (hideAttr != null && !hideAttr.RetainSetter)) {
							rejectionReason = RejectionReason.ReadOrWriteOnly | _addend;
							indexType = null;
							return null;
						}
						_cachedIndexers[declaringType] = (property, indexType);
						return property;
					}
				}
				indexType = null;
				return null;
			}

			/// <summary>
			/// Returns <see langword="true"/> if the provided <paramref name="property"/> is the C# <c>Item</c> property
			/// (as generated by <c>type this[int index]</c>), and has only one <c>index</c> parameter which must be an integer type.
			/// </summary>
			/// <param name="property"></param>
			/// <param name="type"></param>
			/// <returns></returns>
			protected static bool IsLuauCompatibleIntegerIndexer(PropertyInfo property, [NotNullWhen(true)] out Type? type) {
				// n.b. indexers do not get SpecialName, so don't check for it!
				type = null;
				if (property.Name != "Item") return false;
				if (property.GetMethod != null) {
					ParameterInfo[] parameters = property.GetMethod.GetParameters();
					if (parameters.Length != 1) return false;
					type = parameters[0].ParameterType;
					TypeCode code = Type.GetTypeCode(type);
					if (code >= TypeCode.SByte && code <= TypeCode.UInt64) return true;
				} else if (property.SetMethod != null) {
					ParameterInfo[] parameters = property.SetMethod.GetParameters();
					if (parameters.Length != 2) return false;
					type = parameters[0].ParameterType;
					TypeCode code = Type.GetTypeCode(type);
					if (code >= TypeCode.SByte && code <= TypeCode.UInt64) return true;
				}
				type = null;
				return false;
			}

			/// <inheritdoc/>
			public override IEnumerable<ConstructorInfo> GetExtendableTypes() {
				foreach (Assembly asm in _assemblies) {
					foreach (Type type in asm.GetTypes()) {
						if (type.GetCustomAttribute<LuauExtensionTypeAttribute>() != null) {
							MethodBase? ctorOrInit = OnTypeConstructed(type, out RejectionReason reason);
							if (reason == RejectionReason.None && ctorOrInit is ConstructorInfo ctor) {
								yield return ctor;
							}
						}
					}
				}
			}

			/// <inheritdoc/>
			public override IEnumerable<(MethodInfo method, string name)> GetAcceptableVirtualMethods(Type type) {
				return type.GetMethods()
					.Where(static method => method.IsVirtual && method.GetCustomAttribute<ExposeToLuauAttribute>() != null)
					.Select(static delegate (MethodInfo method) {
						ExposeToLuauAttribute? attr = method.GetCustomAttribute<ExposeToLuauAttribute>();
						if (attr != null) {
							return (method, attr.NameOverride ?? method.Name);
						} else {
							return (method, method.Name);
						}
					});
			}
		}
	}
}
