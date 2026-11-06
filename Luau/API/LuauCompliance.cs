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

		/// <summary>
		/// A reference to the new-object callback. See <see cref="SetNewObjectCallback(Action{object})"/>.
		/// </summary>
		internal static Action<object>? NewObjectCallback { get; private set; }
		
		/// <summary>
		/// A reference to the destructor invocation callback. See <see cref="SetDestructorCallback(Action{object})"/>
		/// </summary>
		internal static Action<object>? DestructorInvokedCallback { get; private set; }

		/// <summary>
		/// Designed primarily for <em>The Conservatory</em>. When set, this callback is invoked upon the creation of a new
		/// <see cref="LuauState"/> or <see cref="LuauScript"/>.
		/// <para/>
		/// In <em>The Conservatory</em>, this system is used to inform its GC tracker of a new object. This works in tandem with 
		/// <see cref="SetDestructorCallback"/>; if one of these two object types are garbage collected, it is considered to
		/// be a fatal mistake on the part of the programmer, and thus it will crash the game immediately.
		/// </summary>
		/// <param name="newStateCallback">A callback that is invoked when a new <see cref="LuauState"/> is created.</param>
		public static void SetNewObjectCallback(Action<object> newStateCallback) {
			if (NewObjectCallback != null) throw new InvalidOperationException("The new object callback has already been set.");
			NewObjectCallback = newStateCallback;
		}

		/// <summary>
		/// Designed primarily for <em>The Conservatory</em>. When set, this callback is invoked in the destructor (finalizer)
		/// of <see cref="LuauState"/> and <see cref="LuauScript"/>.
		/// <para/>
		/// In <em>The Conservatory</em>, this system is used to inform its GC tracker of a collection. This works in tandem with 
		/// <see cref="SetNewObjectCallback"/>; if one of these two object types are garbage collected, it is considered to
		/// be a fatal mistake on the part of the programmer, and thus it will crash the game immediately.
		/// </summary>
		/// <param name="dtorInvokedCallback">A callback that is invoked when a <see cref="LuauState"/>'s destructor runs.</param>
		public static void SetDestructorCallback(Action<object> dtorInvokedCallback) {
			if (DestructorInvokedCallback != null) throw new InvalidOperationException("The destructor invocation callback has already been set.");
			DestructorInvokedCallback = dtorInvokedCallback;
		}


		#region Helpers

		/// <summary>
		/// This ensures that a method is valid for use in Luau. Raises <see cref="NotSupportedException"/> if it is not.
		/// </summary>
		/// <param name="method">The method whose signature will be validated for compatibility.</param>
		/// <param name="allowValueTuple">If true, <see cref="ValueTuple"/> is allowed, otherwise, its use is prohibited entirely. Used by properties.</param>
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
				if (!IsLuauCompatibleType(parameter.ParameterType, allowValueTuple)) {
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
				if (method.DeclaringType.IsGenericType && !method.DeclaringType.IsConstructedGenericType && method.GetGenericArguments().Any(static type => type.IsGenericTypeParameter)) {
					return false;
				}
			}
			return true;
		}

		/// <summary>
		/// Determines if the provided <see cref="Type"/> can be sent into or returned by Luau.
		/// </summary>
		/// <param name="type">The type to validate.</param>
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
			} else if (type == typeof(LuauFunctionHandle) || type == typeof(LuauTableHandle)) {
				return true;
			} else if (type == typeof(Vector4) || type == typeof(Vector3) || type == typeof(Vector2)) {
				return true;
			}
			if (type.IsGenericParameter) return false;
			if (type.IsPointer) return false;
			if (type.IsInterface) return false;
			if (type.IsAbstract) return false;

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
			} else if (type == typeof(LuauFunctionHandle) || type == typeof(LuauTableHandle)) {
				return true;
			} else if (type == typeof(Vector4) || type == typeof(Vector3) || type == typeof(Vector2)) {
				return true;
			}
			if (type.IsGenericParameter) return false;
			if (type.IsPointer) return false;
			if (type.IsInterface) return false;
			if (type.IsAbstract) return false;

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
