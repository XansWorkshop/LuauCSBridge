using System;
using System.Collections.Frozen;
using System.Collections.Generic;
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

			private readonly RejectionReason _addend = 0;

			private readonly Dictionary<Type, Dictionary<string, (MemberInfo? member, bool allowGet, bool allowSet, RejectionReason rejectionReason)>> _cachedMembers = [];
			private readonly Dictionary<string, Type> _cachedTypesByName = [];
			private readonly Dictionary<Type, MethodBase> _cachedConstructors = [];
			private readonly Dictionary<Type, (PropertyInfo, Type)> _cachedIndexers = [];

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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)) {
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
							collection[name] = (mbr, true, true, RejectionReason.None);
						} else if (mbr is PropertyInfo property) {
							bool canGet = mbrExpose.ComputeAllowPropertyGetter(this, property);
							bool canSet = mbrExpose.ComputeAllowPropertySetter(this, property);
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
				foreach (MemberInfo mbr in declaringType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)) {
					if (mbr is MethodInfo or PropertyInfo or EventInfo or FieldInfo) {
						ExposeToLuauAttribute? mbrExpose = mbr.GetCustomAttribute<ExposeToLuauAttribute>(true);
						if (mbrExpose == null) continue;
						if ((mbrExpose.NameOverride ?? mbr.Name) != name) continue;

						if (mbr is PropertyInfo property) {
							bool canGet = mbrExpose.ComputeAllowPropertyGetter(this, property);
							bool canSet = mbrExpose.ComputeAllowPropertySetter(this, property);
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

			/*
			/// <inheritdoc/>
			public override bool CanMethodBeCalled(Type? argumentType, MethodBase method) {
				ExposeToLuauAttribute? attr = method.GetCustomAttribute<ExposeToLuauAttribute>();
				if (attr != null) {
					return true;
				} else if (method.DeclaringType != null) {
					bool isPropGetter = method.Name.StartsWith("get_", StringComparison.Ordinal);
					bool isProp = isPropGetter || method.Name.StartsWith("set_", StringComparison.Ordinal);

					bool isEventAdder = method.Name.StartsWith("add_", StringComparison.Ordinal);
					bool isEvent = isEventAdder || method.Name.StartsWith("remove_", StringComparison.Ordinal);

					if (isProp) {
						PropertyInfo? prop = method.DeclaringType.GetProperty(method.Name[4..], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
						if (prop != null) {
							attr = prop.GetCustomAttribute<ExposeToLuauAttribute>();
							if (attr != null) {
								// Special case: Can we get/set?
								bool canGet = attr.ComputeAllowPropertyGetter(this, prop);
								bool canSet = attr.ComputeAllowPropertySetter(this, prop);
								if ((isPropGetter && !canGet) || (!isPropGetter && !canSet)) {
									return false;
								}
							} else {
								// No attribute? No access.
								return false;
							}
						}
					} else if (isEvent) {
						EventInfo? evt = method.DeclaringType.GetEvent(method.Name[(isEventAdder ? 4 : 7)..], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);
						if (evt != null) {
							// Simpler than properties.
							return evt.GetCustomAttribute<ExposeToLuauAttribute>() != null;
						}
					}

					// At this point, it's not a property or event, just an undecorated method, which is a failure condition.
				}
				return false;
			}
			*/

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
					if (property.GetCustomAttribute<ExposeToLuauAttribute>() == null) continue;
					if (IsLuauCompatibleIntegerIndexer(property, out indexType)) {
						if (property.GetMethod == null) {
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
					if (property.GetCustomAttribute<ExposeToLuauAttribute>() == null) continue;
					if (IsLuauCompatibleIntegerIndexer(property, out indexType)) {
						if (property.GetMethod == null) {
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

		}
	}
}
