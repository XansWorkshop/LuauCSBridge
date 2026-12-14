using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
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
			if (!delegateType.IsDelegateImplementation) throw new NotSupportedException("The provided type must be a delegate implementation.");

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
				if (method.IsGenericMethodDefinition) {
					return method.MakeGenericMethod(parameterTypes).CreateDelegate(Expression.GetActionType(parameterTypes), this);
				} else {
					return method.CreateDelegate<Action>(this);
				}
			} else {
				parameterTypes = parameterTypes.Append(returnType).ToArray();
				return method.MakeGenericMethod(parameterTypes).CreateDelegate(Expression.GetFuncType(parameterTypes), this);
			}
		}

		private static MethodInfo GetInvocationMethod(Type[] parameterTypes, Type returnType) {
			if (CALL_METHODS.IsDefault) {
				static Type[] _makeGenericMethodParameterArray(int length) {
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
					Type[] paramArray = _makeGenericMethodParameterArray(i);
					callMethods[i] = typeof(StrongFunctionReference).GetMethod(nameof(Call), i, paramArray)!;
					callReturningMethods[i] = typeof(StrongFunctionReference).GetMethod(nameof(CallReturning), i + 1, paramArray)!;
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

	}
}
