#if false
using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Xml.Linq;


using Luau.API;
using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Native;

namespace Luau.Interop.Wrapper {
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
	using PLuaState = size_t;
#else
	using unsafe PLuaState = void*;
#endif
	/// <summary>
	/// A helper class which can be used to assemble a metatable for a specific type.
	/// </summary>
	public static unsafe partial class MetatableBuilder {

		internal static WrappedMembersCache[] _lookup = [];

		/// <summary>
		/// This set contains the name of every C# operator method that is supported by Luau.
		/// Note that for comparisons, only one direction is supported (i.e. <c>==</c> is <c>__eq</c>, but <c>!=</c> has no analogue).
		/// </summary>
		public static readonly FrozenSet<string> SUPPORTED_OPERATORS = [
			"op_Equality",
			"op_LessThan",
			"op_LessThanOrEqual",
			"op_Addition",
			"op_Subtraction",
			"op_Multiply",
			"op_Division",
			"op_UnaryNegation",
			"op_Modulus"
		];

		/// <summary>
		/// This set contains the name of every LuauCSBridge "Synthetic Method", which collectively represent a number of required methods
		/// that are added to every exposed type. These methods have no C# counterpart and are implemented as C functions.
		/// </summary>
		public static readonly FrozenSet<string> SYNTHETIC_METHODS = [
			"GetLuauClass",
			"IsA",
			"As"
		];

		/// <summary>
		/// Attempts to remap a C# method into a metamethod name, used for operator overloads.
		/// </summary>
		/// <param name="method"></param>
		/// <param name="metamethodName"></param>
		/// <returns></returns>
		private static bool TryRemapToMetamethod(MethodInfo method, [NotNullWhen(true)] out string? metamethodName) {
			ParameterInfo[] parameters = method.GetParameters();
			bool isValidBinaryMethod = parameters.Length == 2 && parameters[0].ParameterType == method.DeclaringType && parameters[1].ParameterType == method.DeclaringType;
			bool isValidUnaryMethod = parameters.Length == 1 && parameters[0].ParameterType == method.DeclaringType;
			metamethodName = null;
			switch (method.Name) {
				case "op_Equality":
					if (!isValidBinaryMethod) return false;
					if (method.ReturnType != typeof(bool)) return false;
					metamethodName = "__eq";
					return true;
				case "op_Inequality":
					throw new NotSupportedException("Luau uses the inversion of == to test !=. Do not decorate this operator.");
				case "op_GreaterThan":
					throw new NotSupportedException("Luau uses the inversion of <= to test >. Do not decorate this operator.");
				case "op_GreaterThanOrEqual":
					throw new NotSupportedException("Luau uses the inversion of <= to test >. Do not decorate this operator.");
				case "op_LessThan":
					if (!isValidBinaryMethod) return false;
					if (method.ReturnType != typeof(bool)) return false;
					metamethodName = "__lt";
					return true;
				case "op_LessThanOrEqual":
					if (!isValidBinaryMethod) return false;
					if (method.ReturnType != typeof(bool)) return false;
					metamethodName = "__le";
					return true;
				case "op_Addition":
					if (!isValidBinaryMethod) return false;
					metamethodName = "__add";
					return true;
				case "op_Subtraction":
					if (!isValidBinaryMethod) return false;
					metamethodName = "__sub";
					return true;
				case "op_Division":
					if (!isValidBinaryMethod) return false;
					metamethodName = "__div";
					return true;
				case "op_Multiply":
					if (!isValidBinaryMethod) return false;
					metamethodName = "__mul";
					return true;
				case "op_UnaryNegation":
					if (!isValidUnaryMethod) return false;
					metamethodName = "__unm";
					return true;
				case "op_Modulus":
					if (!isValidBinaryMethod) return false;
					metamethodName = "__mod";
					return true;
				case "ToString":
					if (method.GetParameters().Length != 0 || method.IsStatic || method.ReturnType != typeof(string)) return false;
					metamethodName = "__tostring";
					return true;
				default:
					return false;
			}
		}

#pragma warning disable IDE0060
		/// <summary>
		/// Assembles and appends all synthetic methods.
		/// </summary>
		/// <param name="owner">The type that is receiving the methods.</param>
		/// <param name="methods">The list of methods.</param>
		/// <param name="casts">The explicit or implicit casts that are exposed. These are all factored into As().</param>
		internal static void AppendSyntheticMembers(Type owner, List<MethodBinding> methods, List<MethodInfo> casts) {
			methods.Add(new MethodBinding {
				Name = "GetLuauClass",
				IsPropertyAccessor = false,
				Method = null,
				CFunction = SyntheticMethods.LuauGetType
			});
			methods.Add(new MethodBinding {
				Name = "IsA",
				IsPropertyAccessor = false,
				Method = null,
				CFunction = SyntheticMethods.LuauIsA
			});
			methods.Add(new MethodBinding {
				Name = "As",
				IsPropertyAccessor = false,
				Method = null,
				CFunction = SyntheticMethods.LuauAs
			});
		}
#pragma warning restore IDE0060

		/// <summary>
		/// The initial collection of every exposed member, using the provided <see cref="LuauMemberCandidacyTester"/>s.
		/// </summary>
		/// <param name="testers"></param>
		/// <exception cref="InvalidOperationException"></exception>
		/// <exception cref="NotSupportedException"></exception>
		internal static void CollectAllMembers(IEnumerable<LuauMemberCandidacyTester> testers) {
			int tagCount = LuauTypeToIDBinding.GetTagCount();
			_lookup = new WrappedMembersCache[tagCount];
			_lookup[0] = new WrappedMembersCache { Type = typeof(void), Constructor = null, Properties = [], Methods = [] };
			_lookup[1] = new WrappedMembersCache {
				Type = typeof(object),
				Constructor = typeof(object).GetConstructor([]),
				Properties = [],
				Methods = [
					/*
					new MethodBinding {
						IsPropertyAccessor = false,
						Method = typeof(object).GetMethod(nameof(ToString))!,
						Name = "__tostring",
						CFunction = null
					}
					*/
					// ^ ToString is always added.
				]
			};

			List<LuauMemberCandidacyTester> allTesters = testers.Distinct().ToList();
			List<LuauMemberCandidacyTester> testersToUse = [];
			List<MethodInfo> casts = [];
			for (int typeTag = 2; typeTag < tagCount; typeTag++) {
				// Start at 2. 0 is void, 1 is object
				Type owner = LuauTypeToIDBinding.GetTypeByTag(typeTag);
				testersToUse.Clear();
				testersToUse.AddRange(allTesters); // This is faster than making a new list.
				for (int i = testersToUse.Count - 1; i >= 0; i--) {
					if (!testersToUse[i].ShouldUseType(owner)) {
						testersToUse.RemoveAt(i);
					}
				}
				if (testersToUse.Count == 0) continue;

				if (!owner.IsEnum) {
					List<MethodBinding> methods = [];
					List<PropertyBinding> properties = [];

					// n.b. traditionally in C#, hiding is by signature too.
					// However, this is not applicable to Lua, which does not support overloading.
					// So using just the name to figure out if a member is already present is the best choice.
					HashSet<string> usedMethodNames = [];
					HashSet<string> usedPropertyNames = [];

					ConstructorInfo? storedConstructor = null;

					MemberInfo[] members = owner.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.FlattenHierarchy);

					// First find all properties and events, we want to exclude their getters/setters
					HashSet<MethodInfo> excludedGetterSetterAdderRemover = [];
					foreach (MemberInfo member in members.Where(mbr => mbr is PropertyInfo or EventInfo)) {
						if (member is PropertyInfo property) {
							if (property.GetMethod != null) {
								excludedGetterSetterAdderRemover.Add(property.GetMethod);
							}
							if (property.SetMethod != null) {
								excludedGetterSetterAdderRemover.Add(property.SetMethod);
							}
						} else if (member is EventInfo @event) {
							if (@event.AddMethod != null) {
								excludedGetterSetterAdderRemover.Add(@event.AddMethod);
							}
							if (@event.RemoveMethod != null) {
								excludedGetterSetterAdderRemover.Add(@event.RemoveMethod);
							}
							if (@event.RaiseMethod != null) {
								excludedGetterSetterAdderRemover.Add(@event.RaiseMethod);
							}
						}
					}


					foreach (MemberInfo member in members) {
						if (member is MethodInfo method) {
							if (!usedMethodNames.Add(member.Name)) continue;
							if (excludedGetterSetterAdderRemover.Contains(method)) continue;
							if (!LuauCompliance.IsValidMethod(method, true)) continue;

							if (testersToUse.Any(tester => tester.ShouldUseMethod(method))) {
								LuauCompliance.AssertValidMethod(method, true);
								if (method.Name.StartsWith("__")) {
									throw new InvalidOperationException("The double-underscore prefix is reserved for metamethods.");
#if !CONSTRUCTORS_USE_CALL
								} else if (method.Name == "new") {
									throw new InvalidOperationException("The name \"new\" is reserved for constructors.");
#endif
								} else if (SYNTHETIC_METHODS.Contains(method.Name)) {
									throw new InvalidOperationException($"Method name {method.Name} is a reserved synthetic method name.");
								}

								if (method.Name == "op_Implicit" || method.Name == "op_Explicit") {
									if (LuauTypeToIDBinding.HasTypeID(method.ReturnType)) {
										casts.Add(method);
										continue;
									}
								}

								if (TryRemapToMetamethod(method, out string? metamethod)) {
									if (metamethod == "__tostring") {
										continue; // We always add tostring now.
									}
									methods.Add(new MethodBinding {
										IsPropertyAccessor = false,
										Method = method,
										Name = metamethod,
										CFunction = null
									});
								} else {
									methods.Add(new MethodBinding {
										IsPropertyAccessor = false,
										Method = method,
										Name = method.Name,
										CFunction = null
									});
								}
							}
						} else if (member is ConstructorInfo ctor) {
							// Godot handles this after.
							if (!LuauCompliance.IsValidMethod(ctor, true)) continue;
							if (testersToUse.Any(tester => tester.ShouldUseConstructor(ctor))) {
								if (storedConstructor != null) {
									throw new NotSupportedException("Only one constructor can be exposed. Parameters can be made optional, but overloads are not supported.");
								}
								LuauCompliance.AssertValidMethod(ctor, false);
								storedConstructor = ctor;
							}

						} else if (member is PropertyInfo property) {
							if (!usedPropertyNames.Add(member.Name)) continue;

							bool canGet = false;
							bool canSet = false;
							if (property.GetMethod != null && !LuauCompliance.IsValidMethod(property.GetMethod, true)) continue;
							if (property.SetMethod != null && !LuauCompliance.IsValidMethod(property.SetMethod, true)) continue;
							foreach (LuauMemberCandidacyTester tester in testersToUse) {
								tester.ShouldUseProperty(property, out bool shouldUseGetter, out bool shouldUseSetter);
								canGet |= shouldUseGetter;
								canSet |= shouldUseSetter;
								if (canGet && canSet) break;
							}
							canGet &= property.GetMethod != null;
							canSet &= property.SetMethod != null;

							if (canGet || canSet) {
								if (canGet) {
									LuauCompliance.AssertValidMethod(property.GetMethod!, false);
									methods.Add(new MethodBinding {
										IsPropertyAccessor = true,
										Method = property.GetMethod!,
										Name = "Get" + property.Name,
										CFunction = null
									});
								}
								if (canSet) {
									LuauCompliance.AssertValidMethod(property.SetMethod!, false);
									methods.Add(new MethodBinding {
										IsPropertyAccessor = true,
										Method = property.SetMethod!,
										Name = "Set" + property.Name,
										CFunction = null
									});
								}

								properties.Add(new PropertyBinding {
									Name = property.Name,
									Type = property.PropertyType,
									Getter = canGet ? property.GetMethod : null,
									Setter = canSet ? property.SetMethod : null
								});
							}
						}
					}

					AppendSyntheticMembers(owner, methods, []);

					WrappedMembersCache cache = _lookup[typeTag] = new WrappedMembersCache {
						Type = owner,
						Methods = methods.ToImmutableArray(),
						Properties = properties.ToImmutableArray(),
						Constructor = storedConstructor
					};
				} else {
					List<MethodBinding> methods = [];
					AppendSyntheticMembers(owner, methods, []);

					WrappedMembersCache cache = _lookup[typeTag] = new WrappedMembersCache {
						Type = owner,
						Methods = methods.ToImmutableArray(),
						Properties = [],
						Constructor = null
					};
				}
			}
		}

		/// <summary>
		/// Creates the metatable used for the provided <paramref name="typeTag"/>. Used only for initialization, and should not be called
		/// outside of <see cref="LuauState.InitializeCSharpInterop"/>.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="owner"></param>
		/// <param name="typeTag"></param>
		/// <param name="members"></param>
		internal static void CreateMetatable(LuauState state, Type owner, int typeTag, List<(string, MethodCallAdapter.AdaptedMethod)> members) {
			WrappedMembersCache cache = _lookup[typeTag];
			// List<(string, MethodCallAdapter.AdaptedMethod)> members = MethodCallAdapter.GetAllMembers(owner, cache);

			state.EnterLock(); // Need this for parallelism.
			try {
				// Class declaration: An empty table which has its metatable set. Used to protect against using rawget()
				state.NewTable();
				int classDecl = state.GetTop();

				// Primary metatable: The core metatable for the class. __index/__newindex are functions here.
				state.NewDictionary(16);
				int metatable = state.GetTop();

				// Set up base table, used by instances:
				state.PushString(owner.Name);
				state.RawSetField(metatable, "__type");

				state.PushBoolean(false);
				state.RawSetField(metatable, "__metatable");

				// Part of my fork of Luau. This basically makes __metatable properly invisible (like, it returns nil, not false as above).
				// Setting the metatable will also show a different error.
				state.PushBoolean(true);
				state.RawSetField(metatable, "__xan_metatable_hidden");

				// Custom stuff:
				state.PushInteger(typeTag);
				state.RawSetField(metatable, "__typetag");

				bool gotCtor = false;

				foreach ((string name, MethodCallAdapter.AdaptedMethod function) in members) {
					if (name == "__call") gotCtor = true;
					state.PushCFunction(function.Adapter, function.Adapter.Method.Name, 0);
					state.RawSetField(metatable, name);
				}

				if (!gotCtor) {
					string errMsg;
					if (owner.IsInterface) {
						errMsg = $"{owner.Name} is an interface, which cannot be created directly.";
					} else if (owner.IsAbstract) {
						if (owner.IsSealed) {
							errMsg = $"{owner.Name} is a static class. It provides functions. You cannot create an instance of it.";
						} else {
							errMsg = $"{owner.Name} is an abstract class, which cannot be created directly.";
						}
					} else {
						errMsg = $"{owner.Name} cannot be created from Luau.";
					}
					state.PushString(errMsg);
					state.PushCFunctionPtr(&LuauErrorFromUpvalue, "__call", 1);
					state.RawSetField(metatable, "__call");
				}

				// state.Dup(); // From when classDecl was its own metatable.
				//state.SetReadOnly(metatable, true);
				state.SetMetatable(classDecl);
				// ^ Pops the metatable off of the stack, now the class declaration table is on the top.
				state.SetTableReadOnly(classDecl, true);
				// NO POP!
				// We want the class table on the stack.
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// A utility which raises an error based on the string stored in the first upvalue.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int LuauErrorFromUpvalue(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				return state.Error(state.ToString(LuauState.UpvalueIndex(1)) ?? "An error has occurred but no message was provided.");
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Stores cached references to all known members that can be wrapped in a metatable.
		/// </summary>
		public sealed class WrappedMembersCache {

			/// <summary>
			/// The type that this represents.
			/// </summary>
			public required Type Type { get; init; }

			/// <summary>
			/// The methods that this type has which are exposed to Luau.
			/// </summary>
			public required ImmutableArray<MethodBinding> Methods { get; init; }

			/// <summary>
			/// The properties that this type has which are exposed to Luau.
			/// </summary>
			public required ImmutableArray<PropertyBinding> Properties { get; init; }

			/// <summary>
			/// The constructor of this method as exposed to Luau via .new()
			/// </summary>
			public required ConstructorInfo? Constructor { get; init; }

		}

		/// <summary>
		/// Used to store method bindings because they may have a name that differs from the <see cref="MemberInfo.Name"/>.
		/// </summary>
		public readonly struct MethodBinding {

			/// <summary>
			/// If <see langword="true"/>, this is a property accessor, and should not be exposed
			/// as a function on the metatable because it will be instead added via indexer.
			/// </summary>
			public required readonly bool IsPropertyAccessor { get; init; }

			/// <summary>
			/// The name to store in Luau. This may be a metamethod name.
			/// </summary>
			public required readonly string Name { get; init; }

			/// <summary>
			/// The method that is bound. In 99.9% of cases this won't be null.
			/// </summary>
			public required readonly MethodInfo? Method { get; init; }

			/// <summary>
			/// Used in a microscopic number of scenarios, this represents an unmanaged C++ method directly placed into
			/// this binding. This is used for certain synthetic methods that this system requires are available on every
			/// C# type.
			/// </summary>
			public required readonly LuauCFunction? CFunction { get; init; }

		}

		/// <summary>
		/// Used to store property bindings to conveniently provide context as to whether the getter and/or setter are available.
		/// </summary>
		public readonly struct PropertyBinding {

			/// <summary>
			/// The name of the property
			/// </summary>
			public required readonly string Name { get; init; }

			/// <summary>
			/// The type of this propertty.
			/// </summary>
			public required readonly Type Type { get; init; }

			/// <summary>
			/// Determines if both the getter and the setter are null.
			/// </summary>
			public readonly bool IsNull => Getter == null && Setter == null;

			/// <summary>
			/// Determines if this property is static, for convenience.
			/// </summary>
			public readonly bool IsStatic => Getter?.IsStatic ?? Setter?.IsStatic ?? false;

			/// <summary>
			/// The getter of this property, if it should be used. Set to <see langword="null"/> if the getter is unavailable or should not be exposed.
			/// </summary>
			public required readonly MethodInfo? Getter { get; init; }

			/// <summary>
			/// The setter of this property, if it should be used. Set to <see langword="null"/> if the setter is unavailable or should not be exposed.
			/// </summary>
			public required readonly MethodInfo? Setter { get; init; }

		}

	}
}
#endif