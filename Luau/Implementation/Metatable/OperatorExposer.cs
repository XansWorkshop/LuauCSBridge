using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Xml.Linq;

using Luau.API;
using Luau.API.Access;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

using static Godot.RenderingServer;
using static Godot.RichTextLabel;

namespace Luau.Implementation.Metatable {

	/// <summary>
	/// A helper class which assembles cached methods that can be called on a <see cref="LuauState"/> to invoke operator overloads
	/// directly. Note that where possible, some operators will avoid this, in favor of using standard means i.e. <see cref="object.Equals(object?, object?)"/>
	/// </summary>
	internal static class OperatorExposer {

		private static readonly Dictionary<Type, Dictionary<Type, OperatorDelegateStorage>> BINARY_CACHE = [];

		private static readonly Dictionary<Type, OperatorDelegateStorage> UNARY_CACHE = [];

		private const string BINARY_OPERATOR_NOT_SUPPORTED_FORMAT = "{0} is not supported; ({1} {2} {3}) is not implemented.";

		internal static readonly ImmutableArray<Func<LuauState, int>> OPERATOR_NOT_SUPPORTED_ERRORS = [
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing equality between these types", state.RichTypeNameOf(1), "==", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing if one type is less than another", state.RichTypeNameOf(1), "<", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing if one type is less than or equal to another", state.RichTypeNameOf(1), "<=", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Addition between these types", state.RichTypeNameOf(1), "+", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Subtraction between these types", state.RichTypeNameOf(1), "-", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Multiplication between these types", state.RichTypeNameOf(1), "*", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Division between these types", state.RichTypeNameOf(1), "/", state.RichTypeNameOf(2))),
			static state => state.Error($"Unary negation is not supported by this type; -{state.RichTypeNameOf(1)} is not implemented."),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Modulo between these types", state.RichTypeNameOf(1), "%%", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Conversion between these types", state.RichTypeNameOf(1), "::", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Conversion between these types", state.RichTypeNameOf(1), "::", state.RichTypeNameOf(2)))
		];

		/// <summary>
		/// This set contains the name of every C# operator method that is supported by Luau.
		/// Note that for comparisons, only one direction is supported (i.e. <c>==</c> is <c>__eq</c>, but <c>!=</c> has no analogue).
		/// </summary>
		public static readonly ImmutableArray<string> SUPPORTED_OPERATORS = [
			"op_Equality",
			"op_LessThan",
			"op_LessThanOrEqual",
			"op_Addition",
			"op_Subtraction",
			"op_Multiply",
			"op_Division",
			"op_UnaryNegation",
			"op_Modulus",

			// CUSTOM:
			"<LUAU_CS_BRIDGE>_UncheckedCast",
			"op_CheckedExplicit", // Actually a real name
		];

		/// <summary>
		/// Observes the type of the values on the Luau stack at indices <c>1</c> and <c>2</c>, and then returns an action which
		/// invokes the appropriate operator and pushes the result onto the Luau stack or raises an error.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to get the method from.</param>
		/// <param name="op">The operator to invoke. Note that equals is not supported as it uses <see cref="object.Equals(object?, object?)"/></param>
		/// <returns></returns>
		internal static Func<LuauState, int> GetOperatorFrom(LuauState state, Operator op) {
			ArgumentNullException.ThrowIfNull(state);
			if (!Enum.IsDefined(op) || op == Operator.Max) throw new ArgumentException("The operator must be defined.", nameof(op));
			state.EnterLock();
			try {
				bool isBinary = op != Operator.UnaryMinus;
				Type? leftType = state.TypeOfUserdata(1);
				Type? rightType = isBinary ? state.TypeOfUserdata(2) : null;
				if (leftType == null || (rightType == null && isBinary)) {
					return OPERATOR_NOT_SUPPORTED_ERRORS[(int)op];
				}

				// In all C# operations, the left operand takes precedence.
				// If the value is null, we have to assume any reference type.
				if (!BINARY_CACHE.TryGetValue(leftType, out Dictionary<Type, OperatorDelegateStorage>? subcache)) {
					subcache = [];
					BINARY_CACHE[leftType] = subcache;
				}
				OperatorDelegateStorage? storage = null;
				if (!isBinary) {
					if (UNARY_CACHE.TryGetValue(leftType, out OperatorDelegateStorage? unaryStorage)) {
						storage = unaryStorage;
					} else {
						storage = new OperatorDelegateStorage();
						UNARY_CACHE[leftType] = storage;
					}
				} else {
					if (subcache.TryGetValue(rightType!, out OperatorDelegateStorage? binaryStorage)) {
						storage = binaryStorage;
					} else {
						storage = new OperatorDelegateStorage();
						subcache[rightType!] = storage;
					}
				}

				ref Func<LuauState, int>? function = ref storage[op];
				if (function == null) {
					// Fast path for comparing enums:
					if (isBinary && leftType.IsEnum && leftType == rightType) {
						if (op == Operator.Equals) {
							return function = (Func<LuauState, int>)MAKE_ENUM_EQUAL_OPERATOR.MakeGenericMethod(leftType).Invoke(null, null)!;
						} else if (op == Operator.LessThan) {
							return function = (Func<LuauState, int>)MAKE_ENUM_LESS_THAN_OPERATOR.MakeGenericMethod(leftType).Invoke(null, null)!;
						} else if (op == Operator.LessEqual) {
							return function = (Func<LuauState, int>)MAKE_ENUM_LESS_EQUAL_OPERATOR.MakeGenericMethod(leftType).Invoke(null, null)!;
						} else {
							return function = OPERATOR_NOT_SUPPORTED_ERRORS[(int)op];
						}
					}

					// We need to resolve it.
					MethodInfo? method = FindOperator(op, leftType, rightType);

					if (method == null || method.ReturnType == typeof(void)) {
						if (method == null) {
							// We may have a fallback.
							if (isBinary) {
								Type? interfaceImpl = null;
								if (op == Operator.Equals) {
									interfaceImpl = FindBestInterfaceImplementation(leftType, rightType!, typeof(IEquatable<>));
									if (interfaceImpl == null) {
										// Okay just use the common / dumb implementation...
										return function = DefaultEqualityFunction;
									}
								} else if (op is Operator.LessEqual or Operator.LessThan) {
									interfaceImpl = FindBestInterfaceImplementation(leftType, rightType!, typeof(IComparable<>));
								}

								if (interfaceImpl != null) {
									Type genericArg = interfaceImpl.GetGenericArguments()[0];
									if (op == Operator.Equals) {
										return function = MakeExecuteInterface(STATIC_IEQUATABLE_EQUALS, leftType, interfaceImpl);
									} else if (op == Operator.LessThan) {
										return function = MakeExecuteInterface(STATIC_ICOMPARABLE_COMPARETO_LESSTHAN, leftType, interfaceImpl);
									} else if (op == Operator.LessEqual) {
										return function = MakeExecuteInterface(STATIC_ICOMPARABLE_COMPARETO_LESSEQUAL, leftType, interfaceImpl);
									}
								}
							}
						}
						return function = OPERATOR_NOT_SUPPORTED_ERRORS[(int)op];
					}
					function = MakeExecuteOperator(method!, leftType, rightType);
				}

				return function;

			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Observes the type of the values on the Luau stack at indices <c>1</c> and <c>2</c>, and then returns an action which
		/// invokes the appropriate cast operator and pushes the result onto the Luau stack or raises an error.
		/// </summary>
		/// <param name="state"></param>
		/// <param name="op"></param>
		/// <param name="errorOnFail"></param>
		/// <returns></returns>
		/// <exception cref="ArgumentException"></exception>
		internal static Func<LuauState, int> GetCastOperatorFrom(LuauState state, Operator op, bool errorOnFail) {
			ArgumentNullException.ThrowIfNull(state);
			if (!Enum.IsDefined(op) || op == Operator.Max) throw new ArgumentException("The operator must be defined.", nameof(op));
			state.EnterLock();
			try {
				Type? fromType = state.TypeOfUserdata(1);
				Type? toType = state.TypeOfUserdata(2);
				if (fromType == null || toType == null) {
					return OPERATOR_NOT_SUPPORTED_ERRORS[(int)op];
				}

				// In all C# operations, the left operand takes precedence.
				// If the value is null, we have to assume any reference type.
				if (!BINARY_CACHE.TryGetValue(fromType, out Dictionary<Type, OperatorDelegateStorage>? subcache)) {
					subcache = [];
					BINARY_CACHE[fromType] = subcache;
				}
				OperatorDelegateStorage? storage = null;
				if (subcache.TryGetValue(toType!, out OperatorDelegateStorage? binaryStorage)) {
					storage = binaryStorage;
				} else {
					storage = new OperatorDelegateStorage();
					subcache[toType] = storage;
				}

				ref Func<LuauState, int>? function = ref storage[op];
				if (function == null) {
					MethodInfo? cast = FindCastOperator(fromType, toType, op == Operator.CheckedCast, true);
					if (cast != null) {
						function = (Func<LuauState, int>)MAKE_EXECUTE_OPERATOR_CAST.MakeGenericMethod(fromType, toType).Invoke(null, [cast, errorOnFail])!;
					} else {
						function = errorOnFail ? OPERATOR_NOT_SUPPORTED_ERRORS[(int)op] : CastSoftFail;
					}
				}

				return function;

			} finally {
				state.ExitLock();
			}
		}

		#region Generic Implementation for Operators

		private static readonly MethodInfo MAKE_EXECUTE_OPERATOR_UNARY = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteOperatorUnary), 2, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo)])!;
		private static readonly MethodInfo MAKE_EXECUTE_OPERATOR_BINARY = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteOperatorBinary), 3, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo)])!;
		private static readonly MethodInfo MAKE_EXECUTE_OPERATOR_CAST = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteOperatorCast), 2, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo), typeof(bool)])!;
		private static readonly MethodInfo MAKE_ENUM_EQUAL_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumEqualityOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;
		private static readonly MethodInfo MAKE_ENUM_LESS_THAN_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumLessThanOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;
		private static readonly MethodInfo MAKE_ENUM_LESS_EQUAL_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumLessEqualOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;

		private static int CastSoftFail(LuauState state) {
			state.EnterLock();
			try {
				state.PushBoolean(false);
				state.PushNil();
				return 2;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// An implementation of an equality method which uses <see cref="object.Equals(object?, object?)"/>
		/// </summary>
		/// <param name="state"></param>
		/// <returns></returns>
		private static int DefaultEqualityFunction(LuauState state) {
			state.EnterLock();
			try {
				object? left = null;
				object? right = null;
				state.ToObjectOrLuauError("left", 1, ref left);
				state.ToObjectOrLuauError("right", 2, ref right);
				state.PushBoolean(Equals(left, right));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		private static Func<LuauState, int> MakeExecuteOperator(MethodInfo op, Type left, Type? right) {
			Func<MethodInfo, Func<LuauState, int>> del;
			if (right == null) {
				del = MAKE_EXECUTE_OPERATOR_UNARY.MakeGenericMethod(left, op.ReturnType).CreateDelegate<Func<MethodInfo, Func<LuauState, int>>>();
			} else {
				del = MAKE_EXECUTE_OPERATOR_BINARY.MakeGenericMethod(left, right, op.ReturnType).CreateDelegate<Func<MethodInfo, Func<LuauState, int>>>();
			}
			return del(op);
		}

		private static Func<LuauState, int> MakeExecuteOperatorUnary<TValue, TReturn>(MethodInfo op) {
			Func<TValue?, TReturn> @delegate = op.CreateDelegate<Func<TValue?, TReturn>>();
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TValue? value = default;
					state.ToObjectOrLuauError("value", 1, ref value);
					state.Push(@delegate(value));
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static Func<LuauState, int> MakeExecuteOperatorBinary<TLeft, TRight, TReturn>(MethodInfo op) {
			Func<TLeft?, TRight?, TReturn> @delegate = op.CreateDelegate<Func<TLeft?, TRight?, TReturn>>();
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TLeft? left = default;
					TRight? right = default;
					state.ToObjectOrLuauError("left", 1, ref left);
					state.ToObjectOrLuauError("right", 2, ref right);
					state.Push(@delegate(left, right));
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static Func<LuauState, int> MakeExecuteOperatorCast<TFrom, TTo>(MethodInfo op, bool errorOnFail) {
			Func<TFrom?, TTo?> @delegate = op.CreateDelegate<Func<TFrom?, TTo?>>();
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TFrom? value = default;
					if (!errorOnFail) {
						if (state.TypeOf(1) is not LuauType.Userdata and not LuauType.LightUserdata) {
							state.PushBoolean(false);
							state.PushNil();
							return 2;
						}
					}
					state.ToObjectOrLuauError("from", 1, ref value);
					if (!errorOnFail) state.PushBoolean(true);
					state.Push(@delegate(value));
					return errorOnFail ? 1 : 2;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static Func<LuauState, int> MakeEnumEqualityOperator<TEnum>() where TEnum : unmanaged, Enum {
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TEnum left = default;
					TEnum right = default;
					state.ToObjectOrLuauError("left", 1, ref left);
					state.ToObjectOrLuauError("right", 2, ref right);
					state.Push(EnumIntConverter.EnumAsUInt64(left) == EnumIntConverter.EnumAsUInt64(right));
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static Func<LuauState, int> MakeEnumLessThanOperator<TEnum>() where TEnum : unmanaged, Enum {
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TEnum left = default;
					TEnum right = default;
					state.ToObjectOrLuauError("left", 1, ref left);
					state.ToObjectOrLuauError("right", 2, ref right);
					unchecked {
						if (EnumIntConverter.IsEnumSignedType<TEnum>()) {
							state.Push((long)EnumIntConverter.EnumAsUInt64(left) < (long)EnumIntConverter.EnumAsUInt64(right));
						} else {
							state.Push(EnumIntConverter.EnumAsUInt64(left) < EnumIntConverter.EnumAsUInt64(right));
						}
					}
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static Func<LuauState, int> MakeEnumLessEqualOperator<TEnum>() where TEnum : unmanaged, Enum {
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TEnum left = default;
					TEnum right = default;
					state.ToObjectOrLuauError("left", 1, ref left);
					state.ToObjectOrLuauError("right", 2, ref right);
					unchecked {
						if (EnumIntConverter.IsEnumSignedType<TEnum>()) {
							state.Push((long)EnumIntConverter.EnumAsUInt64(left) <= (long)EnumIntConverter.EnumAsUInt64(right));
						} else {
							state.Push(EnumIntConverter.EnumAsUInt64(left) <= EnumIntConverter.EnumAsUInt64(right));
						}
					}
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		#endregion

		#region Generic Implementation for Interfaces

		private static readonly MethodInfo MAKE_EXECUTE_INTERFACE_IMPL = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteInterfaceImpl), 3, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo)])!;

		private static readonly MethodInfo STATIC_IEQUATABLE_EQUALS = typeof(OperatorExposer).GetMethod(nameof(StaticIEquatableEquals), 2, BindingFlags.Static | BindingFlags.NonPublic, [Type.MakeGenericMethodParameter(0), Type.MakeGenericMethodParameter(1)])!;

		private static readonly MethodInfo STATIC_ICOMPARABLE_COMPARETO_LESSTHAN = typeof(OperatorExposer).GetMethod(nameof(StaticIComparableCompareToLessThan), 2, BindingFlags.Static | BindingFlags.NonPublic, [Type.MakeGenericMethodParameter(0), Type.MakeGenericMethodParameter(1)])!;

		private static readonly MethodInfo STATIC_ICOMPARABLE_COMPARETO_LESSEQUAL = typeof(OperatorExposer).GetMethod(nameof(StaticIComparableCompareToLessEqual), 2, BindingFlags.Static | BindingFlags.NonPublic, [Type.MakeGenericMethodParameter(0), Type.MakeGenericMethodParameter(1)])!;

		/// <summary>
		/// 
		/// </summary>
		/// <param name="staticGenericImpl">For <see cref="IEquatable{T}"/>, pass <see cref="STATIC_IEQUATABLE_EQUALS"/>. For <see cref="IComparable{T}"/>, pass <c>STATIC_ICOMPARABLE_COMPARETO</c> variants</param>
		/// <param name="implementor">The type that implements the interface.</param>
		/// <param name="genericMethodArg0">The generic argument for the implementation of <see cref="IEquatable{T}"/> or <see cref="IComparable{T}"/></param>
		/// <returns></returns>
		private static Func<LuauState, int> MakeExecuteInterface(MethodInfo staticGenericImpl, Type implementor, Type genericMethodArg0) {
			Func<MethodInfo, Func<LuauState, int>> del = MAKE_EXECUTE_INTERFACE_IMPL.MakeGenericMethod(implementor, genericMethodArg0, staticGenericImpl.ReturnType).CreateDelegate<Func<MethodInfo, Func<LuauState, int>>>();
			return del(staticGenericImpl);
		}

		/// <summary>
		/// Only for use by <see cref="MakeExecuteInterface(MethodInfo, Type, Type)"/>.
		/// </summary>
		/// <typeparam name="TImplementor"></typeparam>
		/// <typeparam name="TInterfaceGenericArg"></typeparam>
		/// <typeparam name="TReturn"></typeparam>
		/// <param name="genericImpl"></param>
		/// <returns></returns>
		private static Func<LuauState, int> MakeExecuteInterfaceImpl<TImplementor, TInterfaceGenericArg, TReturn>(MethodInfo genericImpl) {
			/*
			// Get the actual interface argument, this is vital for IEquatable which is not contravariant.
			Type actualInterfaceType = genericImpl.GetGenericArguments()[0];

			// Below: As far as I know this *SHOULD* work because Func<> has contravariant parameters, so casting to it is legal?...
			Func<TLeft, TInterfaceGenericArg?, TReturn> runInterfaceMethod = CREATE_AND_RUN_DELEGATE_INTERFACE.MakeGenericMethod([typeof(TLeft), actualInterfaceType, typeof(TReturn)]).CreateDelegate<Func<TLeft, TInterfaceGenericArg?, TReturn>>();
			*/
			Func<TImplementor, TInterfaceGenericArg?, TReturn> runInterfaceMethod = genericImpl.CreateDelegate<Func<TImplementor, TInterfaceGenericArg?, TReturn>>();
			return delegate (LuauState state) {
				state.EnterLock();
				try {
					TImplementor? impl = default;
					TInterfaceGenericArg? arg = default;
					state.ToObjectOrLuauError("left", 1, ref impl);
					state.ToObjectOrLuauError("right", 2, ref arg);

					if (impl is null) return state.Error($"Attempt to call comparison method on a nil value.");
					//Func<TInterfaceGenericArg?, TReturn> runInterfaceMethod = genericImpl.CreateDelegate<Func<TInterfaceGenericArg?, TReturn>>(left);
					state.Push(runInterfaceMethod(impl, arg));
					return 1;
				} finally {
					state.ExitLock();
				}
			};
		}

		private static bool StaticIEquatableEquals<TImplementor, TInterfaceGenericArg>(TImplementor left, TInterfaceGenericArg right) where TImplementor : IEquatable<TInterfaceGenericArg> => left.Equals(right);

		private static bool StaticIComparableCompareToLessThan<TImplementor, TInterfaceGenericArg>(TImplementor left, TInterfaceGenericArg right) where TImplementor : IComparable<TInterfaceGenericArg> => left.CompareTo(right) < 0;

		private static bool StaticIComparableCompareToLessEqual<TImplementor, TInterfaceGenericArg>(TImplementor left, TInterfaceGenericArg right) where TImplementor : IComparable<TInterfaceGenericArg> => left.CompareTo(right) <= 0;

		#endregion

		#region Search

		/// <summary>
		/// Searches for an implementation of <see cref="IEquatable{T}"/> (or a similar single argument interface) on <paramref name="left"/> where the 
		/// type parameter is equal to, or is a base type of, <paramref name="right"/>. This also finds the most derived implementation, or, the one which 
		/// is the closest base type to <paramref name="right"/>.
		/// </summary>
		/// <param name="left">The type that may or may not implement the interface.</param>
		/// <param name="right">The generic type argument that serves as the nearest match to that interface implementation.</param>
		/// <param name="interfaceDefinition">The generic type definition of the interface to find.</param>
		/// <returns></returns>
		public static Type? FindBestInterfaceImplementation(Type left, Type right, Type interfaceDefinition) {
			// Future Xan: Yes, you need to do this when TArgument is a struct too.
			// It is possible to implement things like IEquatable<Enum> and IEquatable<ValueType>
			if (!interfaceDefinition.IsGenericType) throw new ArgumentException("The interface definition must be a generic type.", nameof(interfaceDefinition));
			if (interfaceDefinition.IsConstructedGenericType) throw new ArgumentException("The type must be the generic type definition.", nameof(interfaceDefinition));

			IEnumerable<Type> candidates = left.GetInterfaces().Where(itf => itf.IsConstructedGenericType && itf.GetGenericTypeDefinition() == interfaceDefinition);
			Type? mostDerivedGenericType = null;
			Type? mostDerivedImplementation = null;
			foreach (Type implementation in candidates) {
				Type proposedArgument = implementation.GetGenericArguments()[0];
				if (right.IsAssignableTo(proposedArgument)) {
					if (mostDerivedGenericType != null) {
						if (!proposedArgument.IsAssignableTo(mostDerivedGenericType)) continue;
						// If it's not assignable to the most derived generic type, then it's less derived (or, less specific)
					}
					mostDerivedGenericType = proposedArgument;
					mostDerivedImplementation = implementation;
				}
			}
			return mostDerivedImplementation;
		}

		/// <summary>
		/// Calls <see cref="FindOperator(Operator, Type, Type, Type)"/> twice, first with left being the declaring type,
		/// then with right.
		/// </summary>
		/// <param name="op"></param>
		/// <param name="left"></param>
		/// <param name="right"></param>
		/// <returns></returns>
		private static MethodInfo? FindOperator(Operator op, Type left, Type? right) {
			return FindOperator(op, left, left, right) ?? (right != null ? FindOperator(op, right, left, right) : null);
		}

		private static MethodInfo? FindOperator(Operator op, Type declaringType, Type left, Type? right) {
			string name = SUPPORTED_OPERATORS[(int)op];
			MethodInfo? method = declaringType.GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, right != null ? [left, right] : [left]);
			if (method == null) {
				IEnumerable<MethodInfo> candidates = declaringType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
				candidates = candidates.Where(mtd => mtd.Name == name);
				candidates = candidates.Where(delegate (MethodInfo mtd) {
					ParameterInfo[] parameters = mtd.GetParameters();
					int necessaryLength = right != null ? 2 : 1;
					if (parameters.Length != necessaryLength) return false;
					ParameterInfo leftP = parameters[0];
					ParameterInfo? rightP = necessaryLength != 1 ? parameters[1] : null;

					bool leftOK = !leftP.IsOut && !leftP.IsOptional;
					bool rightOK = rightP != null && !rightP.IsOut && !rightP.IsOptional;

					if (!leftOK) return false;
					if (rightP != null && !rightOK) return false;
					return left.IsAssignableTo(leftP.ParameterType) && (rightP == null || right!.IsAssignableTo(rightP.ParameterType));
				});
#if ENABLE_LIMITING_OPERATORS
				candidates = candidates.Where(candidate => LuauState.MemberAccessMarshals.Any(marshal => marshal.OnCheckingOperatorCompatibility(candidate, op)));
#endif
				foreach (MethodInfo candidate in candidates) {
					if (method != null) {
						throw new AmbiguousMatchException($"Ambiguous operator match for {name} ({method}, {candidate}, possibly more but the check is stopped here).");
					}
					method = candidate;
				}
			}
			return method;
		}

		/// <summary>
		/// A special helper method which finds cast operator methods. Implicit and unchecked explicit casts are considered identically as
		/// there is no such distinction in the Luau API.
		/// </summary>
		/// <param name="from">The type that is passed into the cast.</param>
		/// <param name="to">The type that comes out of the cast.</param>
		/// <param name="checked">Find the checked explicit cast operator, or otherwise find the implicit and explicit unchecked operators.</param>
		/// <param name="doFallback">If <see langword="true"/>, search again under checked (or unchecked, depending on the value of <paramref name="checked"/>) by recursively calling this method once.</param>
		/// <returns></returns>
		private static MethodInfo? FindCastOperator(Type from, Type to, bool @checked, bool doFallback) {
			const BindingFlags SEARCH = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
			IEnumerable<MethodInfo> candidates = from.GetMethods(SEARCH).Concat(to.GetMethods(SEARCH));
			candidates = candidates.Where(static mtd => mtd.Name is "op_Implicit" or "op_Explicit" or "op_CheckedExplicit");
			candidates = candidates.Where(static delegate (MethodInfo mtd) {
				ParameterInfo[] parameters = mtd.GetParameters();
				if (parameters.Length != 1) return false;
				Type type = parameters[0].ParameterType;
				if (type.IsByRef || type.IsByRefLike) return false;
				return true;
			});


			// Filtering this is somewhat involved, since both types can declare the cast methods.
			// If there is a type hierarchy, A, with child B, with child C, with child D, with child E
			// And a type declares casts from itself to A, B, D, and E
			// If I try to cast it to (C), it will cast to (D) instead.
			// This means that C# tries to find the LEAST derived type extending the desired cast type.
			// Basically, it won't get more specific than it needs to.

			// C# will allow compilation of conflicting casts to occur, but using them is not possible.
			// Conflicting casts are those which overlap, but also those which introduce an uncertain
			// situation where it's not clear which is a "better match".

			// This is very hard to explain so consider this example:
			/*
			class AA {}
			class AB : AA {}
			class AC : AB {}

			class BA {}
			class BB : BA {}
			class BC : BB {}
			class BD : BC {}

			// AA declares a cast from AA => BC
			// BB declares a cast from AC => BD
			// I make an instance of AC and try to cast to BC
			// This fails, because both casts are possible, and it's not clear which is better.
			//	1. Cast AC => BD, then implicit cast result to BC from type hierarchy.
			//	2. Implicit cast of AC => AA from type hierarchy, then cast AA => BC
			*/

			// Thus, the solution is:
			// 1. If there is ONE exact match of either type, that is used.
			//	1a.	If there are multiple exact matches, where the match is the destination type,
			//		then the most derived source is used since there's an obvious best option.
			//			explicit AA(BA)
			//			explicit AA(BB)
			//			Casting BC => AA will use AA(BB) because that's the best option, most derived compared to BC.
			//	1b.	If there are multiple exact matches where the match is the source type,
			//		then C# will select the most derived destination and then do an unsafe
			//		implicit cast, which might (read: will probably) error during runtime.
			//		> This is because it is technically possible for the cast method itself to return a more derived type, possibly
			//		> equal to or more derived than the desired destination type, and the existence of that possibility is why it's
			//		> allowed.
			// 2. If there is ONE inexact match of either type, that is used.
			// 3. If there is MORE THAN ONE inexact match, it is ambiguous and fails.

			// I want to assert that 1b is a failure condition as well.

			// The initial candidates were screened but there is one more test, filter out the checked/unchecked casts.
			candidates = candidates.Where(mtd => (mtd.Name is "op_Implicit" or "op_Explicit") != @checked);
#if ENABLE_LIMITING_OPERATORS
			candidates = candidates.Where(candidate => LuauState.MemberAccessMarshals.Any(marshal => marshal.OnCheckingOperatorCompatibility(candidate, @checked ? Operator.CheckedCast : Operator.UncheckedCast)));
#endif

			// Now, maybe we got lucky?
			MethodInfo? perfectMatch = candidates.FirstOrDefault(delegate (MethodInfo mtd) {
				return mtd.GetParameters()[0].ParameterType == from && mtd.ReturnType == to;
			});
			if (perfectMatch != null) return perfectMatch;

			// Start finding close enough matches.
			IEnumerable<MethodInfo> exactMatchesFromType = candidates.Where(mtd => mtd.GetParameters()[0].ParameterType == from);
			IEnumerable<MethodInfo> exactMatchesToType = candidates.Where(mtd => mtd.ReturnType == to);

			// Now find the matches in exactMatchesSourceType in which the return type is more derived than the destination.
			// Then filter those to find the least derived among them.
			MethodInfo? nearestToMatch = null;
			Type? nearestTo = null;
			foreach (MethodInfo exactMatchFrom in exactMatchesFromType) {
				Type testTo = exactMatchFrom.ReturnType;
				if (!testTo.IsAssignableTo(to)) continue; // It's unrelated.

				if (nearestTo == null || nearestTo.IsAssignableTo(testTo)) {
					// If the old nearest destination can be assigned to the new one, that means the new one is less derived
					nearestTo = testTo;
					nearestToMatch = exactMatchFrom;
				}
			}

			// And likewise the matches in exactMatchesDestinationType in which the input parameter is *less* derived than the source.
			MethodInfo? nearestFromMatch = null;
			Type? nearestFrom = null;
			foreach (MethodInfo exactMatchTo in exactMatchesToType) {
				Type testFrom = exactMatchTo.GetParameters()[0].ParameterType;
				if (!from.IsAssignableTo(testFrom)) continue; // Can't pass it in as a parameter

				if (nearestFrom == null || testFrom.IsAssignableTo(nearestFrom)) {
					nearestFrom = testFrom;
					nearestFromMatch = exactMatchTo;
				}
			}

			if (nearestToMatch != null && nearestFromMatch != null) {
				throw new AmbiguousMatchException($"Ambiguous cast methods are present (when going from {from} to {to}, one candidate goes from {nearestFrom} => {to}, and the other goes from {from} => {nearestTo}).");
			}

			MethodInfo? result = nearestToMatch ?? nearestFromMatch;
			if (result == null && doFallback) {
				return FindCastOperator(from, to, !@checked, false);
			} else {
				return result;
			}
		}

#endregion



		private sealed class OperatorDelegateStorage {

#pragma warning disable IDE1006
			public Func<LuauState, int>? __eq;

			public Func<LuauState, int>? __lt;

			public Func<LuauState, int>? __le;

			public Func<LuauState, int>? __add;

			public Func<LuauState, int>? __sub;

			public Func<LuauState, int>? __mul;

			public Func<LuauState, int>? __div;

			public Func<LuauState, int>? __mod;

			public Func<LuauState, int>? __unm;

			public Func<LuauState, int>? @unchecked;

			public Func<LuauState, int>? @checked;

			public ref Func<LuauState, int>? this[Operator op] {
				get {
					if (op == Operator.Equals) {
						return ref __eq;
					} else if (op == Operator.LessThan) {
						return ref __lt;
					} else if (op == Operator.LessEqual) {
						return ref __le;
					} else if (op == Operator.Add) {
						return ref __add;
					} else if (op == Operator.Subtract) {
						return ref __sub;
					} else if (op == Operator.Multiply) {
						return ref __mul;
					} else if (op == Operator.Divide) {
						return ref __div;
					} else if (op == Operator.Modulus) {
						return ref __mod;
					} else if (op == Operator.UnaryMinus) {
						return ref __unm;
					} else if (op == Operator.UncheckedCast) {
						return ref @unchecked;
					} else if (op == Operator.CheckedCast) {
						return ref @checked;
					}
					throw new ArgumentOutOfRangeException(nameof(op));
				}
			}

#pragma warning restore IDE1006
		}
	}
}
