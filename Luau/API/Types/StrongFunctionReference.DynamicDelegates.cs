using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Luau.API.Access;

namespace Luau.API.Types {
	partial class StrongFunctionReference {

		private static ImmutableArray<MethodInfo> CALL_METHODS;
		private static ImmutableArray<MethodInfo> CALL_RETURNING_METHODS;

		/// <summary>
		/// Creates an instance of <typeparamref name="TDelegate"/> which calls this <see cref="StrongFunctionReference"/> with its parameters.
		/// <para/>
		/// <strong>Note:</strong> Luau does not support <see langword="ref"/>/<see langword="in"/>/<see langword="out"/> parameters, nor does it
		/// support <see langword="ref struct"/> types. Attempting to provide a delegate which allows or uses these types will raise 
		/// <see cref="NotSupportedException"/>. In addition, having more than 16 parameters will also raise <see cref="NotSupportedException"/>.
		/// </summary>
		/// <typeparam name="TDelegate"></typeparam>
		/// <returns></returns>
		public TDelegate CreateDelegate<TDelegate>() where TDelegate : Delegate {
			return (TDelegate)CreateDelegate(typeof(TDelegate));
		}

		/// <inheritdoc cref="CreateDelegate{TDelegate}()"/>
		public Delegate CreateDelegate(Type delegateType) {
			ParameterInfo[] parameters = delegateType.GetDelegateParameters(out ParameterInfo returnParameter);
			if (parameters.Length > 16) throw new NotSupportedException("Due to implementation limitations, it is not possible to have more than 16 arguments.");

			Type[] parameterTypes = new Type[parameters.Length];
			Type returnType = returnParameter.ParameterType;
			for (int i = 0; i < parameters.Length; i++) {
				ParameterInfo param = parameters[i];
				Type type = param.ParameterType;
				if (type.IsByRef) throw new NotSupportedException($"Parameter '{param.Name}' is a ref, in, or out parameter. This is not supported by Luau.");
				if (type.IsByRefLike) throw new NotSupportedException($"Parameter '{param.Name}' is a ref struct. This is not supported by Luau.");
				parameterTypes[i] = type;
			}

			// Optimization: If it's an Action/Func we want, just get it directly, no need to construct a new instance because we have the same type.
			if (DelegateAccessor.IsActionType(delegateType) || DelegateAccessor.IsFuncType(delegateType)) {
				return GetInvocationDelegate(parameterTypes, returnType);
			} else {
				return DelegateAccessor.ConstructDelegate(delegateType, this, GetInvocationDelegatePointer(parameterTypes, returnType));
			}
		}

		private ssize_t GetInvocationDelegatePointer(Type[] parameterTypes, Type returnType) => GetInvocationDelegate(parameterTypes, returnType).Method.MethodHandle.GetFunctionPointer();

		private Delegate GetInvocationDelegate(Type[] parameterTypes, Type returnType) {
			MethodInfo method = GetInvocationMethod(parameterTypes, returnType);
			if (returnType == typeof(void)) {
				return method.MakeGenericMethod(parameterTypes).CreateDelegate(DelegateAccessor.GetActionType(parameterTypes), this);
			} else {
				return method.MakeGenericMethod(parameterTypes.Append(returnType).ToArray()).CreateDelegate(DelegateAccessor.GetFuncType(returnType, parameterTypes), this);
			}
		}

		private static MethodInfo GetInvocationMethod(Type[] parameterTypes, Type returnType) {
			if (CALL_METHODS.IsDefault) {
				static Type[] MakeGenericMethodParameterArray(int length) {
					if (length == 0) return [];
					Type[] result = new Type[length];
					for (int i = 0; i < length; i++) {
						result[i] = Type.MakeGenericMethodParameter(i);
					}
					return result;
				}

				MethodInfo[] callMethods = new MethodInfo[17];
				MethodInfo[] callReturningMethods = new MethodInfo[17];
				for (int i = 0; i < callMethods.Length; i++) {
					callMethods[i] = typeof(StrongFunctionReference).GetMethod(nameof(Call), i, MakeGenericMethodParameterArray(i))!;
					callReturningMethods[i] = typeof(StrongFunctionReference).GetMethod(nameof(CallReturning), i + 1, MakeGenericMethodParameterArray(i + 1))!;
				}
				CALL_METHODS = callMethods.ToImmutableArray();
				CALL_RETURNING_METHODS = callReturningMethods.ToImmutableArray();
			}

			if (returnType == typeof(void)) {
				return CALL_METHODS[parameterTypes.Length];
			} else {
				return CALL_RETURNING_METHODS[parameterTypes.Length];
			}
		}

#if false
		/// <summary>
		/// Compiles a <typeparamref name="TDelegate"/> delegate that invokes the provided <see cref="StrongFunctionReference"/>.
		/// <para/>
		/// <strong>REQUIRED:</strong> The delegate's first argument <strong>must</strong> be a <see cref="StrongFunctionReference"/>, due to limitations
		/// in the .NET runtime.
		/// </summary>
		/// <typeparam name="TDelegate"></typeparam>
		/// <returns></returns>
		public static TDelegate CreateCustomDelegate<TDelegate>() where TDelegate : Delegate {
			// "Due to limitations in the .NET runtime":
			// The short version is "I need a closure in a DynamicMethod".
			return (TDelegate)StrongFunctionReferenceDynCache.GetOrCreateDynamicMethod(typeof(TDelegate));
		}
#endif
	}

#if false
	file static class StrongFunctionReferenceDynCache {

		private static readonly Dictionary<Signature, Delegate> COMPILED_DELEGATES = [];

		private static readonly Lock ACCESS = new Lock();

		public static Delegate GetOrCreateDynamicMethod(Type delegateType) {

			if (!delegateType.IsDelegate) throw new ArgumentException("The provided type is not a delegate type.");
			lock (ACCESS) {
				ParameterInfo[] parameters = delegateType.GetDelegateParameters(out ParameterInfo returnParameter);
				Type[] parameterTypes = new Type[parameters.Length];

				Type returnType = returnParameter.ParameterType;
				if (returnType.IsByRef || returnType.IsByRefLike) throw new NotSupportedException($"The return parameter of the method cannot be a ref, nor can it be a ref struct.");

				if (parameters.Length == 0 || parameters[1].ParameterType != typeof(StrongFunctionReference)) {
					throw new ArgumentException($"For compatibility reasons, the first argument of a Luau function delegate must be of type {nameof(StrongFunctionReference)}.");
				}

				for (int i = 0; i < parameters.Length; i++) {
					Type type = parameters[i].ParameterType;
					if (type.IsByRef) throw new NotSupportedException($"Parameter '{parameters[i].Name}' is a ref/in/out parameter, which is not compatible with Lua.");
					if (type.IsByRefLike) throw new NotSupportedException($"Parameter '{parameters[i].Name}' is a ref struct, which is not compatible with Lua.");
					parameterTypes[i] = type;
				}

				Signature signature = new Signature(returnType, parameterTypes);
				if (!COMPILED_DELEGATES.TryGetValue(signature, out Delegate? existing)) {
					DynamicMethod dynamicMethod = new DynamicMethod($"<{nameof(StrongFunctionReference)}>_Wrapper::{delegateType.FullName}", returnType, parameterTypes, true);
					ILGenerator il = dynamicMethod.GetILGenerator();

					MethodInfo? targetMethod;
					Type[] genericSearchTypes = new Type[parameterTypes.Length - (returnType == typeof(void) ? 1 : 0)];
					for (int i = 0; i < genericSearchTypes.Length; i++) {
						genericSearchTypes[i] = Type.MakeGenericMethodParameter(i);
					}
					if (returnType != typeof(void)) {
						targetMethod = typeof(StrongFunctionReference).GetMethod("Call", parameterTypes.Length - 1, BindingFlags.Public | BindingFlags.Instance, genericSearchTypes);
					} else {
						targetMethod = typeof(StrongFunctionReference).GetMethod("CallReturning", parameterTypes.Length, BindingFlags.Public | BindingFlags.Instance, genericSearchTypes);
					}
					if (targetMethod == null) {
						throw new InvalidOperationException("Failed to find method overload...");
					}

					for (int i = 0; i < parameters.Length; i++) {
						il.Emit(OpCodes.Ldarg, i);
					}
					IEnumerable<Type> genericParams = parameterTypes.Skip(1); // First is StrongFunctionReference
					if (returnType != typeof(void)) {
						genericParams = genericParams.Append(returnType);
					}
					il.Emit(OpCodes.Call, targetMethod.MakeGenericMethod(genericParams.ToArray()));
					il.Emit(OpCodes.Ret);

					COMPILED_DELEGATES[signature] = existing = dynamicMethod.CreateDelegate(delegateType);
				}
				return existing;
			}
		}

		public readonly struct Signature : IEquatable<Signature> {

			public readonly Type returnType;

			public readonly Type[] parameterTypes;

			private readonly int _hashCode;

			public Signature(Type returnType, Type[] parameterTypes) {
				this.returnType = returnType;
				this.parameterTypes = parameterTypes;
				_hashCode = returnType.GetHashCode();
				for (int i = 0; i < parameterTypes.Length; i++) {
					_hashCode = HashCode.Combine(_hashCode, parameterTypes[i]);
				}
			}

			public override int GetHashCode() => _hashCode;

			public override bool Equals([NotNullWhen(true)] object? obj) => obj is Signature other && Equals(other);

			public bool Equals(Signature other) {
				if (_hashCode != other._hashCode) return false;
				if (returnType != other.returnType) return false;
				if (parameterTypes.Length != other.parameterTypes.Length) return false;
				for (int i = 0; i < parameterTypes.Length; i++) {
					if (!parameterTypes[i].Equals(other.parameterTypes[i])) return false;
				}
				return true;
			}
		}
	}
#endif
}
