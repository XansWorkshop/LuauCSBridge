using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;

using Luau.API;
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

		private static readonly Func<LuauState, int>[] OPERATOR_NOT_SUPPORTED_ERRORS = [
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing equality between these types", state.RichTypeNameOf(1), "==", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing if one type is less than another", state.RichTypeNameOf(1), "<", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Comparing if one type is less than or equal to another", state.RichTypeNameOf(1), "<=", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Addition between these types", state.RichTypeNameOf(1), "+", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Subtraction between these types", state.RichTypeNameOf(1), "-", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Multiplication between these types", state.RichTypeNameOf(1), "*", state.RichTypeNameOf(2))),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Division between these types", state.RichTypeNameOf(1), "/", state.RichTypeNameOf(2))),
			static state => state.Error($"Unary negation is not supported by this type; -{state.RichTypeNameOf(1)} is not implemented."),
			static state => state.Error(string.Format(BINARY_OPERATOR_NOT_SUPPORTED_FORMAT, "Modulo between these types", state.RichTypeNameOf(1), "%", state.RichTypeNameOf(2)))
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
			"op_Modulus"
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

		#region Generic Implementation for Operators

		private static readonly MethodInfo MAKE_EXECUTE_OPERATOR_UNARY = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteOperatorUnary), 2, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo)])!;
		private static readonly MethodInfo MAKE_EXECUTE_OPERATOR_BINARY = typeof(OperatorExposer).GetMethod(nameof(MakeExecuteOperatorBinary), 3, BindingFlags.Static | BindingFlags.NonPublic, [typeof(MethodInfo)])!;
		private static readonly MethodInfo MAKE_ENUM_EQUAL_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumEqualityOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;
		private static readonly MethodInfo MAKE_ENUM_LESS_THAN_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumLessThanOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;
		private static readonly MethodInfo MAKE_ENUM_LESS_EQUAL_OPERATOR = typeof(OperatorExposer).GetMethod(nameof(MakeEnumLessEqualOperator), 1, BindingFlags.Static | BindingFlags.NonPublic, [])!;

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
				foreach (MethodInfo candidate in candidates) {
					if (method != null) {
						throw new NotSupportedException($"Ambiguous operator match for {name} ({method}, {candidate}, possibly more but the check is stopped here).");
					}
					method = candidate;
				}
			}
			return method;
		}

		#endregion

		/// <summary>
		/// Supported operator types.
		/// </summary>
		internal enum Operator {

			Equals,
			LessThan,
			LessEqual,
			Add,
			Subtract,
			Multiply,
			Divide,
			UnaryMinus,
			Modulus,

			/// <summary>
			/// Not a valid operator. This is used to count.
			/// </summary>
			Max

		}


		private sealed class OperatorDelegateStorage {

#pragma warning disable IDE1006

			public Func<LuauState, int>? __lt;

			public Func<LuauState, int>? __le;

			public Func<LuauState, int>? __add;

			public Func<LuauState, int>? __sub;

			public Func<LuauState, int>? __mul;

			public Func<LuauState, int>? __div;

			public Func<LuauState, int>? __mod;

			public Func<LuauState, int>? __unm;

			public ref Func<LuauState, int>? this[Operator op] {
				get {
					if (op == Operator.LessThan) {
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
					}
					throw new ArgumentOutOfRangeException(nameof(op));
				}
			}

#pragma warning restore IDE1006
		}
	}
}
