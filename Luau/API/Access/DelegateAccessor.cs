using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Implementation.Wrapper;

namespace Luau.API.Access {

	/// <summary>
	/// Tools to identify delegates.
	/// </summary>
	internal static class DelegateAccessor {

		extension (Type type) {

			/// <summary>
			/// Returns <see langword="true"/> if this type is a delegate type, but not <see cref="Delegate"/> itself.
			/// </summary>
			public bool IsDelegateImplementation => type.IsAssignableTo(typeof(Delegate)) && type != typeof(Delegate);

			/// <summary>
			/// If this type is a delegate type, this method will return the parameters of the delegate as well as its return type.
			/// </summary>
			/// <param name="returnParameter">The return type of the delegate.</param>
			/// <returns></returns>
			public ParameterInfo[] GetDelegateParameters(out ParameterInfo returnParameter) {
				if (!type.IsDelegateImplementation) throw new NotSupportedException("This method can only be called on delegate types, not including System.Delegate itself.");

				MethodInfo? invokeMethod = type.GetMethod("Invoke", BindingFlags.Public | BindingFlags.Instance);
				if (invokeMethod == null) throw new NotSupportedException("A invocation method is not available.");

				returnParameter = invokeMethod.ReturnParameter;
				return invokeMethod.GetParameters();
			}

		}

		private static readonly Type[] DELEGATE_CTOR_ARG_TYPES = [typeof(object), typeof(ssize_t)];

		[ThreadStatic, AllowNull]
		private static object?[] CACHED_CTOR_ARGS;

		/// <summary>
		/// Constructs a delegate from a target object (an instance) and the method to invoke. The method must have a matching signature.
		/// </summary>
		/// <typeparam name="TDelegate"></typeparam>
		/// <param name="target"></param>
		/// <param name="method"></param>
		/// <returns></returns>
		internal static TDelegate ConstructDelegate<TDelegate>(object? target, MethodInfo method) where TDelegate : Delegate => ConstructDelegate<TDelegate>(target, method.MethodHandle.GetFunctionPointer());

		/// <inheritdoc cref="ConstructDelegate{TDelegate}(object?, MethodInfo)"/>
		internal static TDelegate ConstructDelegate<TDelegate>(object? target, RuntimeMethodHandle method) where TDelegate : Delegate => ConstructDelegate<TDelegate>(target, method.GetFunctionPointer());

		/// <inheritdoc cref="ConstructDelegate{TDelegate}(object?, MethodInfo)"/>
		internal static TDelegate ConstructDelegate<TDelegate>(object? target, ssize_t method) where TDelegate : Delegate => (TDelegate)ConstructDelegate(typeof(TDelegate), target, method);

		/// <inheritdoc cref="ConstructDelegate{TDelegate}(object?, MethodInfo)"/>
		internal static Delegate ConstructDelegate(Type delegateType, object? target, MethodInfo method) => ConstructDelegate(delegateType, target, method.MethodHandle.GetFunctionPointer());

		/// <inheritdoc cref="ConstructDelegate{TDelegate}(object?, MethodInfo)"/>
		internal static Delegate ConstructDelegate(Type delegateType, object? target, RuntimeMethodHandle method) => ConstructDelegate(delegateType, target, method.GetFunctionPointer());

		/// <inheritdoc cref="ConstructDelegate{TDelegate}(object?, MethodInfo)"/>
		internal static Delegate ConstructDelegate(Type delegateType, object? target, ssize_t method) {
			if (!delegateType.IsDelegateImplementation) throw new ArgumentException("The provided type must be a delegate type, and not Delegate itself.");
			ConstructorInfo ctor = delegateType.GetConstructor(DELEGATE_CTOR_ARG_TYPES) ?? throw new InvalidOperationException("Unable to find Delegate constructor?!");
			CACHED_CTOR_ARGS ??= new object[2];
			CACHED_CTOR_ARGS[0] = target;
			CACHED_CTOR_ARGS[1] = method;
			return (Delegate)ctor.Invoke(CACHED_CTOR_ARGS);
		}

		/// <summary>
		/// Attempts to represent the method's signature as an <see cref="Action"/> or <see cref="Func{TResult}"/> (or one of its siblings).
		/// Raises <see cref="ArgumentException"/> if this action fails due to unsupported parameter types.
		/// <para/>
		/// If the method is not static, this will prepend a "this" parameter automatically.
		/// </summary>
		/// <param name="method">The method to try to create an action or function type from.</param>
		/// <returns></returns>
		internal static Type TryCreateActionOrFunc(MethodBase method) {
			IEnumerable<Type> parameters = method.GetParameters().Select(static parameter => parameter.ParameterType);
			if (!method.IsStatic) parameters = parameters.Prepend(method.DeclaringType!);

			if (method is MethodInfo info && info.ReturnType != typeof(void)) {
				parameters = parameters.Append(info.ReturnType);
				return Expression.GetFuncType(parameters.ToArray());
			} else {
				return Expression.GetActionType(parameters.ToArray());
			}
		}

		internal static bool IsActionType(Type delegateType) {
			ArgumentNullException.ThrowIfNull(delegateType);
			if (delegateType.IsConstructedGenericType) {
				delegateType = delegateType.GetGenericTypeDefinition();
				return	   delegateType == typeof(Action<,>)
						|| delegateType == typeof(Action<,,>)
						|| delegateType == typeof(Action<,,,>)
						|| delegateType == typeof(Action<,,,,>)
						|| delegateType == typeof(Action<,,,,,>)
						|| delegateType == typeof(Action<,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,,,,,>)
						|| delegateType == typeof(Action<,,,,,,,,,,,,,,,>);
			} else {
				return delegateType == typeof(Action);
			}
		}

		internal static bool IsFuncType(Type delegateType) {
			ArgumentNullException.ThrowIfNull(delegateType);
			if (delegateType.IsConstructedGenericType) {
				delegateType = delegateType.GetGenericTypeDefinition();
				return delegateType == typeof(Func<>)
					|| delegateType == typeof(Func<,>)
					|| delegateType == typeof(Func<,,>)
					|| delegateType == typeof(Func<,,,>)
					|| delegateType == typeof(Func<,,,,>)
					|| delegateType == typeof(Func<,,,,,>)
					|| delegateType == typeof(Func<,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,,,,,>)
					|| delegateType == typeof(Func<,,,,,,,,,,,,,,,,>);
			}
			return false;
		}

		#if false
		/// <summary>
		/// Returns a constructed generic type of an <see cref="Action"/> which accepts the provided <paramref name="parameters"/>.
		/// </summary>
		/// <param name="parameters">The types of each parameter. The length of this array determines the overload.</param>
		/// <returns></returns>
		internal static Type GetActionType(Type[] parameters) {
			return parameters.Length switch {
				00 => typeof(Action),
				01 => typeof(Action<>).MakeGenericType(parameters),
				02 => typeof(Action<,>).MakeGenericType(parameters),
				03 => typeof(Action<,,>).MakeGenericType(parameters),
				04 => typeof(Action<,,,>).MakeGenericType(parameters),
				05 => typeof(Action<,,,,>).MakeGenericType(parameters),
				06 => typeof(Action<,,,,,>).MakeGenericType(parameters),
				07 => typeof(Action<,,,,,,>).MakeGenericType(parameters),
				08 => typeof(Action<,,,,,,,>).MakeGenericType(parameters),
				09 => typeof(Action<,,,,,,,,>).MakeGenericType(parameters),
				10 => typeof(Action<,,,,,,,,,>).MakeGenericType(parameters),
				11 => typeof(Action<,,,,,,,,,,>).MakeGenericType(parameters),
				12 => typeof(Action<,,,,,,,,,,,>).MakeGenericType(parameters),
				13 => typeof(Action<,,,,,,,,,,,,>).MakeGenericType(parameters),
				14 => typeof(Action<,,,,,,,,,,,,,>).MakeGenericType(parameters),
				15 => typeof(Action<,,,,,,,,,,,,,,>).MakeGenericType(parameters),
				16 => typeof(Action<,,,,,,,,,,,,,,,>).MakeGenericType(parameters),
				_ => throw new NotSupportedException("Action<...> supports up to 16 parameters.")
			};
		}

		/// <summary>
		/// Returns a constructed generic type of an <see cref="Func{TResult}"/> which accepts the provided <paramref name="parameters"/>
		/// and returns the provided <paramref name="returnType"/>.
		/// </summary>
		/// <param name="returnType">The returned type.</param>
		/// <param name="parameters">The types of each parameter. The length of this array determines the overload.</param>
		/// <returns></returns>
		internal static Type GetFuncType(Type returnType, Type[] parameters) {
			return parameters.Length switch {
				00 => typeof(Func<>).MakeGenericType(parameters.Append(returnType).ToArray()),
				01 => typeof(Func<,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				02 => typeof(Func<,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				03 => typeof(Func<,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				04 => typeof(Func<,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				05 => typeof(Func<,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				06 => typeof(Func<,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				07 => typeof(Func<,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				08 => typeof(Func<,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				09 => typeof(Func<,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				10 => typeof(Func<,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				11 => typeof(Func<,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				12 => typeof(Func<,,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				13 => typeof(Func<,,,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				14 => typeof(Func<,,,,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				15 => typeof(Func<,,,,,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				16 => typeof(Func<,,,,,,,,,,,,,,,,>).MakeGenericType(parameters.Append(returnType).ToArray()),
				_ => throw new NotSupportedException("Func<..., TReturn> supports up to 16 parameters.")
			};
		}
		#endif

	}
}
