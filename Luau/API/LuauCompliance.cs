#if false
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.Intrinsics;
using System.Text;

using Luau.API.Types;
using Luau.Interop.Wrapper;

namespace Luau.API {

	/// <summary>
	/// The compliance API is required to ensure that Luau gets used properly in <em>The Conservatory</em>, the game this library was made for.
	/// You can use this too, if you really want to, but most programmers aren't so stingy about such perfection.
	/// <para/>
	/// This class also offers the methods used to check type and method compatibility.
	/// </summary>
	public static class LuauCompliance {

		#region Helpers

		/// <summary>
		/// This ensures that a method is valid for use in Luau. Raises <see cref="NotSupportedException"/> if it is not.
		/// </summary>
		/// <param name="method">The method whose signature will be validated for compatibility.</param>
		/// <param name="allowValueTuple">If true, <see cref="ValueTuple"/> is allowed as a return type, otherwise, its use is prohibited entirely. Used by properties.</param>
		public static void AssertValidMethod(MethodBase method, bool allowValueTuple) {
			Type? returnType = null;
			if (method is MethodInfo methodInfo) {
				returnType = methodInfo.ReturnType;
			} else if (method is ConstructorInfo constructor) {
				returnType = constructor.DeclaringType!;
			}
			if (returnType == null) {
				throw new InvalidOperationException("Return type or constructor class type is null?");
			}
			if (returnType != typeof(void) && !IsLuauCompatibleType(returnType, allowValueTuple)) throw new NotSupportedException($"The return type '{returnType}' is not able to be represented in Luau, or it has been restricted and you are not allowed to use it as a parameter type in the first place.");
			ParameterInfo[] parameters = method.GetParameters();
			for (int i = 0; i < parameters.Length; i++) {
				ParameterInfo parameter = parameters[i];
				if (!IsLuauCompatibleType(parameter.ParameterType, false)) {
					// ^ n.b. tuples are never allowed in parameters.
					throw new NotSupportedException($"Parameter '{parameter.Name}' (index {i}, type {parameter.ParameterType}) is not a type that is able to be represented in Luau, or it has been restricted and you are not allowed to use it as a parameter type in the first place.");
				}
			}
			if (method.IsGenericMethod && !method.IsConstructedGenericMethod && method.GetGenericArguments().Any(static type => type.IsGenericMethodParameter)) {
				throw new NotSupportedException("Generic methods must be constructed (have their types defined). It is not possible to bind to an open generic.");
			}
			if (method.DeclaringType != null) {
				if (method.DeclaringType.IsGenericType && !method.DeclaringType.IsConstructedGenericType && method.GetGenericArguments().Any(static type => type.IsGenericTypeParameter)) {
					throw new NotSupportedException("Methods using generic parameters from their declaring type must be acquired from a constructed generic type. It is not possible to bind to an open generic.");
				}
			}
		}

		/// <summary>
		/// This ensures that a method is valid for use in Luau, by ensuring every parameter is a compatible type. 
		/// Unlike <see cref="AssertValidMethod(MethodBase, bool)"/>, this returns a boolean indicating validity.
		/// </summary>
		/// <param name="method">The method whose signature will be validated for compatibility.</param>
		/// <param name="allowValueTuple">If true, <see cref="ValueTuple"/> is allowed, otherwise, its use is prohibited entirely. Used by properties.</param>
		public static bool IsValidMethod(MethodBase method, bool allowValueTuple) {
			Type? returnType = null;
			if (method is MethodInfo methodInfo) {
				returnType = methodInfo.ReturnType;
			} else if (method is ConstructorInfo constructor) {
				returnType = constructor.DeclaringType!;
			}
			if (returnType == null) {
				return false;
			}
			if (returnType != typeof(void) && !IsLuauCompatibleType(returnType, allowValueTuple)) return false;
			ParameterInfo[] parameters = method.GetParameters();
			for (int i = 0; i < parameters.Length; i++) {
				ParameterInfo parameter = parameters[i];
				if (!IsLuauCompatibleType(parameter.ParameterType, allowValueTuple)) {
					return false;
				}
			}
			if (method.IsGenericMethod && !method.IsConstructedGenericMethod && method.GetGenericArguments().Any(static type => type.IsGenericMethodParameter)) {
				return false;
			}
			if (method.DeclaringType != null) {
				if (method.DeclaringType.IsGenericType && !method.DeclaringType.IsConstructedGenericType && method.IsGenericMethod && method.GetGenericArguments().Any(static type => type.IsGenericTypeParameter)) {
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Determines if the provided <see cref="Type"/> can be sent into or returned by Luau.
		/// </summary>
		/// <param name="type">The type to validate.</param>
		/// <param name="allowValueTuple">If true, <see cref="ValueTuple"/> is allowed as a return type. False for properties since multi-value properties make no sense in Lua.</param>
		/// <returns></returns>
		public static bool IsLuauCompatibleType(Type type, bool allowValueTuple) {
			// Disallow "ref SomeType" parameters, and disallow ref structs.
			if (type.IsByRef || type.IsByRefLike || type.IsPointer) return false;

			if (type.IsAssignableTo(typeof(Delegate))) {
				// Can't do this, we need an instance of a delegate.
				// Basically this is asking "is every method that does or could exist that conforms with this delegate compatible".
				// You can see why this is not really applicable.
				return false;

			} else if (type.IsConstructedGenericType) {
				Type genericDef = type.GetGenericTypeDefinition();
				if (genericDef == typeof(Nullable<>)) {
					return IsLuauCompatibleType(type.GetGenericArguments()[0], allowValueTuple);
				} else if (genericDef == typeof(ValueTuple<>)
					|| genericDef == typeof(ValueTuple<,>)
					|| genericDef == typeof(ValueTuple<,,>)
					|| genericDef == typeof(ValueTuple<,,,>)
					|| genericDef == typeof(ValueTuple<,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,,>)) {
					if (!allowValueTuple) {
						return false;
					}
					foreach (Type genericArgument in type.GetGenericArguments()) {
						if (!IsLuauCompatibleType(genericArgument, allowValueTuple)) return false;
					}
					return true;
				} else if (type == typeof(Vector128<float>)) {
					return true;
				}
			} else if (type.IsGenericTypeDefinition) {
				return false;
			} else if (type == typeof(StrongFunctionReference) || type == typeof(StrongTableReference)) {
				return true;
			} else if (type == typeof(Vector4) || type == typeof(Vector3) || type == typeof(Vector2)) {
				return true;
			}
			if (type.IsGenericParameter) return false;
			if (type.IsPointer) return false;
			//if (type.IsInterface) return false;
			//if (type.IsAbstract) return false;

			if (type == typeof(string)) return true;
#if ENABLE_GODOT_STRINGNAME
			if (type == typeof(Godot.StringName)) return true;
#endif
			if (type.IsPrimitive) return true;
			return LuauTypeToIDBinding.HasTypeID(type);
		}

		/// <summary>
		/// Identical to <see cref="IsLuauCompatibleType(Type, bool)"/> but this does <em>not</em> check the Type/ID binding.
		/// </summary>
		/// <param name="type">The type to validate.</param>
		/// <param name="allowValueTuple">If true, <see cref="ValueTuple"/> is allowed as a return type. False for properties since multi-value properties make no sense in Lua.</param>
		/// <returns></returns>
		internal static bool IsLuauCompatibleTypeRaw(Type type, bool allowValueTuple) {
			// Disallow "ref SomeType" parameters, and disallow ref structs.
			if (type.IsByRef || type.IsByRefLike || type.IsPointer) return false;

			if (type.IsAssignableTo(typeof(Delegate))) {
				// Can't do this, we need an instance of a delegate.
				// Basically this is asking "is every method that does or could exist that conforms with this delegate compatible".
				// You can see why this is not really applicable.
				return false;

			} else if (type.IsConstructedGenericType) {
				Type genericDef = type.GetGenericTypeDefinition();
				if (genericDef == typeof(Nullable<>)) {
					return IsLuauCompatibleTypeRaw(type.GetGenericArguments()[0], allowValueTuple);
				} else if (genericDef == typeof(ValueTuple<>)
					|| genericDef == typeof(ValueTuple<,>)
					|| genericDef == typeof(ValueTuple<,,>)
					|| genericDef == typeof(ValueTuple<,,,>)
					|| genericDef == typeof(ValueTuple<,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,,>)) {
					if (!allowValueTuple) {
						return false;
					}
					foreach (Type genericArgument in type.GetGenericArguments()) {
						if (!IsLuauCompatibleTypeRaw(genericArgument, allowValueTuple)) return false;
					}
					return true;
				} else if (type == typeof(Vector128<float>)) {
					return true;
				}
			} else if (type.IsGenericTypeDefinition) {
				return false;
			} else if (type == typeof(StrongFunctionReference) || type == typeof(StrongTableReference)) {
				return true;
			} else if (type == typeof(Vector4) || type == typeof(Vector3) || type == typeof(Vector2)) {
				return true;
			}
			if (type.IsGenericParameter) return false;
			if (type.IsPointer) return false;
			//if (type.IsInterface) return false;
			//if (type.IsAbstract) return false;

			if (type == typeof(string)) return true;
#if ENABLE_GODOT_STRINGNAME
			if (type == typeof(Godot.StringName)) return true;
#endif
			if (type.IsPrimitive) return true;
			return true;
		}

#endregion

	}
}
#endif