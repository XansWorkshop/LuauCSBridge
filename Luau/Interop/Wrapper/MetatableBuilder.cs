using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;

using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Interop.Wrapper;

namespace Luau.Interop {

	/// <summary>
	/// A helper class which can be used to assemble a metatable for a specific type.
	/// </summary>
	public static class MetatableBuilder {

		private static WrappedMembersCache[] LOOKUP = [];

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
					if (!isValidBinaryMethod) return false;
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

		/// <summary>
		/// Preps the internal cache of all exposed members and populates it. To be called only by <see cref="MethodCallAdapter.InitializeAdapters"/>
		/// </summary>
		/// <param name="owner"></param>
		/// <exception cref="InvalidOperationException"></exception>
		/// <exception cref="NotSupportedException"></exception>
		internal static void PrepareMembers() {
			int tagCount = LuauTypeToIDBinding.GetTagCount();
			LOOKUP = new WrappedMembersCache[tagCount];
			LOOKUP[0] = new WrappedMembersCache { Constructor = null, Methods = [] };

			for (int typeTag = 1; typeTag < tagCount; typeTag++) {
				Type owner = LuauTypeToIDBinding.GetTypeByTag(typeTag);
				List<WrappedMembersCache.MethodBinding> methods = [];
				ConstructorInfo? storedConstructor = null;
				foreach (MemberInfo member in owner.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)) {
					if (member is MethodInfo method) {
						LuaMethodAttribute? attribute = method.GetCustomAttribute<LuaMethodAttribute>();
						if (attribute != null) {
							MethodCallAdapter.ValidateDecoratedMethod(method);
							if (method.Name.StartsWith("__")) {
								throw new InvalidOperationException("The double-underscore prefix is reserved for metamethods.");
							} else if (method.Name == "new") {
								throw new InvalidOperationException("The name \"new\" is reserved for constructors.");
							}

							MethodCallAdapter.MakeLuaCallable(method, false);
							if (TryRemapToMetamethod(method, out string? metamethod)) {
								methods.Add(new WrappedMembersCache.MethodBinding {
									Method = method,
									Name = metamethod
								});
							} else {
								methods.Add(new WrappedMembersCache.MethodBinding {
									Method = method,
									Name = method.Name
								});
							}
						}
					} else if (member is ConstructorInfo ctor) {
						LuaConstructorAttribute? attribute = ctor.GetCustomAttribute<LuaConstructorAttribute>();
						if (attribute != null) {
							if (storedConstructor != null) {
								throw new NotSupportedException("Only one constructor can be exposed. Parameters can be made optional, but overloads are not supported.");
							}
							storedConstructor = ctor;
						}

					} else if (member is PropertyInfo property) {
						LuaPropertyAttribute? attribute = property.GetCustomAttribute<LuaPropertyAttribute>();
						if (attribute != null) {
							if (attribute.AllowGet && property.GetMethod != null) {
								MethodCallAdapter.ValidateDecoratedMethod(property.GetMethod);

								MethodCallAdapter.MakeLuaCallable(property.GetMethod, true);
								methods.Add(new WrappedMembersCache.MethodBinding {
									Method = property.GetMethod,
									Name = "Get" + property.Name
								});
							}
							if (attribute.AllowSet && property.SetMethod != null) {
								MethodCallAdapter.ValidateDecoratedMethod(property.SetMethod);

								MethodCallAdapter.MakeLuaCallable(property.SetMethod, true);
								methods.Add(new WrappedMembersCache.MethodBinding {
									Method = property.SetMethod,
									Name = "Set" + property.Name
								});
							}
						}
					}
				}

				LOOKUP[typeTag] = new WrappedMembersCache {
					Methods = methods.ToImmutableArray(),
					Constructor = storedConstructor
				};
			}
		}

		/// <summary>
		/// Wraps the entire type and all of its (decorated) members (see <see cref="ExposeToLuaAttribute"/>, <see cref="LuaConstructorAttribute"/>, 
		/// <see cref="LuaMethodAttribute"/>, and <see cref="LuaPropertyAttribute"/>) into a table/metatable pair.
		/// <para/>
		/// <strong>Stack effects:</strong> The completed table is on the top of the stack when this method completes execution.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to push to.</param>
		/// <param name="owner">The type that we are representing.</param>
		/// <exception cref="NotSupportedException"></exception>
		internal static void CreateMetatable(LuauState state, int typeTag) {
			Type owner = LuauTypeToIDBinding.GetTypeByTag(typeTag);
			WrappedMembersCache cache = LOOKUP[typeTag];

			// Both:
			state.NewTable();
			int self = state.GetTop();

			state.Dup();
			state.RawSetField(self, "__index");

			state.PushString(owner.Name);
			state.RawSetField(self, "__type");

			state.PushBoolean(false);
			state.RawSetField(self, "__metatable");

			foreach (WrappedMembersCache.MethodBinding methodBinding in cache.Methods) {
				state.PushCSFunction(methodBinding.Method);
				state.RawSetField(self, methodBinding.Name);
			}
			if (cache.Constructor != null) {
				state.PushCSFunction(cache.Constructor);
				state.RawSetField(self, "new");
			}

			state.Dup();
			state.SetMetatable(self);
			state.SetReadOnly(self, true);
			// NO POP!
			// We want the metatable on the stack.
		}


		/// <summary>
		/// Stores cached references to all known members that can be wrapped in a metatable.
		/// </summary>
		private sealed class WrappedMembersCache {

			/// <summary>
			/// The methods that this type has which are exposed to Luau.
			/// </summary>
			public required ImmutableArray<MethodBinding> Methods { get; init; }

			/// <summary>
			/// The constructor of this method as exposed to Luau via .new()
			/// </summary>
			public required ConstructorInfo? Constructor { get; init; }

			/// <summary>
			/// Used to store method bindings because they may have a name that differs from the <see cref="MemberInfo.Name"/>.
			/// </summary>
			public readonly struct MethodBinding {

				/// <summary>
				/// The method that is bound.
				/// </summary>
				public required readonly MethodInfo Method { get; init; }

				/// <summary>
				/// The name to store in Luau. This may be a metamethod name.
				/// </summary>
				public required readonly string Name { get; init; }

			}

		}
	}
}
