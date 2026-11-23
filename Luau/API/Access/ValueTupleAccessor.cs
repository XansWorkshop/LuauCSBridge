using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Luau.API.Access {

	/// <summary>
	/// Helpers for accessing <see cref="ValueTuple"/> types generically.
	/// </summary>
	internal static class ValueTupleAccessor {

		/// <summary>
		/// Indexed first by the number of tuple generic arguments (0 to 8 inclusively, for a length of 9),
		/// and then by the field ordinal.
		/// </summary>
		private static readonly FieldInfo[][] TUPLE_FIELDS;

		private static readonly Dictionary<Type, FieldInfo[]> TUPLE_FIELDS_BY_TYPE;

		static ValueTupleAccessor() {
			TUPLE_FIELDS = new FieldInfo[9][];

			ReadOnlySpan<Type> types = [
				typeof(ValueTuple),
				typeof(ValueTuple<>),
				typeof(ValueTuple<,>),
				typeof(ValueTuple<,,>),
				typeof(ValueTuple<,,,>),
				typeof(ValueTuple<,,,,>),
				typeof(ValueTuple<,,,,,>),
				typeof(ValueTuple<,,,,,,>),
				typeof(ValueTuple<,,,,,,,>)
			];
			TUPLE_FIELDS[0] = [];
			TUPLE_FIELDS_BY_TYPE = [];
			TUPLE_FIELDS_BY_TYPE[typeof(ValueTuple)] = [];
			for (int i = 1; i < 9; i++) {
				TUPLE_FIELDS_BY_TYPE[types[i]] = TUPLE_FIELDS[i] = From(types[i], i);
			}

			static FieldInfo[] From(Type type, int amount) {
				FieldInfo[] result = new FieldInfo[amount];
				for (int i = 1; i <= amount; i++) {
					string name = $"Item{i}";
					if (i == 8) {
						name = "Rest";
					}
					result[i - 1] = type.GetField(name)!;
				}
				return result;
			}
		}

#if false
		/// <summary>
		/// Stores methods to create <see cref="ValueTuple"/>. The integer index is the amount of generic arguments the function has,
		/// from 0 to 7 inclusively. Note that 8 is not included as it spans two tuples.
		/// </summary>
		public static readonly ImmutableArray<MethodInfo> VALUE_TUPLE_CREATE;

		static ValueTupleAccessor() {
			MethodInfo[] methods = new MethodInfo[8];
			for (int i = 0; i < methods.Length; i++) {
				methods[i] = typeof(ValueTuple).GetMethod(
					nameof(ValueTuple.Create), 
					i, 
					BindingFlags.Public | BindingFlags.Static, 
					CreateSequentialGenericTypeArgs(i)
				)!;
			}
			VALUE_TUPLE_CREATE = methods.ToImmutableArray();
		}

		private static readonly MethodInfo VALUE_TUPLE_CTOR_8 = typeof(ValueTupleAccessor).GetMethod(nameof(CreateWithManualTuple), BindingFlags.NonPublic | BindingFlags.Static)!;

		[Obsolete("The nongeneric variation can be used for this.", true)]
		private static ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest> CreateWithManualTuple<T1, T2, T3, T4, T5, T6, T7, TRest>(T1 t1, T2 t2, T3 t3, T4 t4, T5 t5, T6 t6, T7 t7, TRest rest) where TRest : struct {
			return new ValueTuple<T1, T2, T3, T4, T5, T6, T7, TRest>(t1, t2, t3, t4, t5, t6, t7, rest);
		}

		/// <summary>
		/// Creates a <see cref="ValueTuple"/> from the provided values. The types are acquired from each
		/// object automatically, with null values being stored as an <see cref="object"/> literal.
		/// </summary>
		/// <param name="values">The values to store.</param>
		/// <returns></returns>
		[Obsolete("The nongeneric variation can be used for this.", true)]
		public static object CreateValueTupleFromMany(params object?[] values) {
			Type[] types = new Type[values.Length];
			for (int i = 0; i < values.Length; i++) types[i] = values[i]?.GetType() ?? typeof(object);
			return CreateValueTupleFromMany(types, values);
		}

		/// <summary>
		/// Creates a <see cref="ValueTuple"/> from the provided values, usign the provided types. The values
		/// must be able to be stored as the provided types.
		/// </summary>
		/// <param name="types">The types to use for each value.</param>
		/// <param name="values">The values to store.</param>
		/// <returns></returns>
		[Obsolete("The nongeneric variation can be used for this.", true)]
		public static object CreateValueTupleFromMany(Type[] types, object?[] values) {
			if (types.Length != values.Length) throw new ArgumentException($"The length of the types array ({types.Length}) mismatches the length of the object array ({values.Length}).");
			if (types.Length < 8) {
				// Easy.
				return VALUE_TUPLE_CREATE[types.Length].MakeGenericMethod(types).Invoke(null, values)!;
			} else {
				// Not so easy.
				// Need to work backwards to create each tuple type.

				// The issue is that a tuple can only hold *7* values. There is an 8th, but it's reserved for an additional ValueTuple.
				// Need to work backwards becasue the outer types 

				(int fullTuples, int overflow) = int.DivRem(types.Length, 7);
				object?[] workingArguments = new object?[8];
				Type[] workingTypes = new Type[8];
				object previousTupleValue;
				if (overflow > 0) {
					previousTupleValue = VALUE_TUPLE_CREATE[overflow].MakeGenericMethod(types[^overflow..]).Invoke(null, values[^overflow..])!;
				} else {
					// The last tuple is still different.
					fullTuples--;
					previousTupleValue = VALUE_TUPLE_CREATE[overflow].MakeGenericMethod(types[^7..]).Invoke(null, values[^7..])!;
				}

				Type previousTupleType = previousTupleValue.GetType();
				for (int i = fullTuples - 1; i >= 0; i--) {
					int realIndex = i * 7;
					types.AsSpan(realIndex, 7).CopyTo(workingTypes);
					values.AsSpan(realIndex, 7).CopyTo(workingArguments);
					workingTypes[^1] = previousTupleType;
					workingArguments[^1] = previousTupleValue;
					
					object? value = VALUE_TUPLE_CTOR_8.MakeGenericMethod(workingTypes).Invoke(null, workingArguments)!;
					previousTupleValue = value;
					previousTupleType = value.GetType();
				}

				return previousTupleValue;
			}
		}

		[Obsolete("The nongeneric variation can be used for this.", true)]
		private static Type[] CreateSequentialGenericTypeArgs(int n) {
			if (n == 0) return [];
			Type[] ret = new Type[n];
			for (int i = 0; i < n; i++) {
				ret[i] = Type.MakeGenericMethodParameter(i);
			}
			return ret;
		}
#endif

		#region ValueTuple-Optimized

		/// <summary>
		/// Provided with the generic definition of a <see cref="ValueTuple"/> type, this returns the number of generic arguments it has.
		/// If the type is not a tuple, this returns -1 (since zero-size tuples are technically legal).
		/// </summary>
		/// <param name="type"></param>
		/// <returns></returns>
		internal static int GetValueTupleSize(Type type) {
			if (IsValueTupleType(type)) {
				return GetValueTupleTypes(type).Count();
			}
			return -1;
		}

		/// <summary>
		/// Extracts all types within a <see cref="ValueTuple"/> in order from first to last type argument.
		/// If a type argument is itself a <see cref="ValueTuple"/>, this will recurse into it. Otherwise,
		/// this will return the type argument only.
		/// </summary>
		/// <param name="constructedTuple"></param>
		/// <returns></returns>
		internal static IEnumerable<Type> GetValueTupleTypes(Type constructedTuple) {
			if (IsValueTupleType(constructedTuple)) {
				if (constructedTuple.IsConstructedGenericType) {
					// Zero-value tuple is possible.
					foreach (Type arg in constructedTuple.GetGenericArguments()) {
						foreach (Type inner in GetValueTupleTypes(arg)) {
							// Just in case it's a tuple larger than 8 items.
							yield return inner;
						}
					}
				}
				yield break;
			}
			yield return constructedTuple;
		}

		/// <summary>
		/// Returns <see langword="true"/> if the <paramref name="type"/> is one of the <see cref="ValueTuple"/> types.
		/// </summary>
		/// <param name="type"></param>
		/// <returns></returns>
		internal static bool IsValueTupleType(Type type) {
			if (type.IsConstructedGenericType) {
				Type genericDef = type.GetGenericTypeDefinition();
				return genericDef == typeof(ValueTuple<>)
					|| genericDef == typeof(ValueTuple<,>)
					|| genericDef == typeof(ValueTuple<,,>)
					|| genericDef == typeof(ValueTuple<,,,>)
					|| genericDef == typeof(ValueTuple<,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,,>);
			} else if (type == typeof(ValueTuple)) {
				return true;
			}
			return false;
		}

		/// <summary>
		/// Provided with a specific <see cref="ValueTuple"/> <paramref name="type"/> and a linear array of
		/// <paramref name="parameters"/>, this will assemble a resulting <see cref="ValueTuple"/> of that type.
		/// <para/>
		/// This uses the same ordering of <see cref="GetValueTupleTypes(Type)"/>.
		/// </summary>
		/// <param name="type"></param>
		/// <param name="parameters"></param>
		/// <returns></returns>
		internal static object MakeValueTuple(Type type, object?[] parameters) {
			object tuple = Activator.CreateInstance(type) ?? throw new InvalidOperationException("The type must be a non-nullable ValueTuple");
			int currentIndex = 0;
			SetValueTuples(type, tuple, parameters, ref currentIndex);
			return tuple;
		}

		private static void SetValueTuples(Type tupleType, object tuple, object?[] values, ref int currentTestIndex) {
			if (IsValueTupleType(tupleType)) {
				if (tupleType.IsConstructedGenericType) {
					// Zero-value tuple is possible.
					int i = 0;
					foreach (Type arg in tupleType.GetGenericArguments()) {
						if (IsValueTupleType(arg)) {
							object? childTuple = ((ITuple)tuple)[i];
							if (childTuple == null) throw new InvalidOperationException("Tuple contained null reference tuple, which is not supported.");
							SetValueTuples(arg, childTuple, values, ref currentTestIndex);
						} else {
							TUPLE_FIELDS_BY_TYPE[tupleType][i].SetValue(tuple, values[currentTestIndex]);
							currentTestIndex++;
						}
						i++;
					}
				}
			}
		}

		#endregion

		#region Nongeneric Tuple


		/// <summary>
		/// Flattens the provided <paramref name="tuple"/> and returns all of its values in order as an enumerable.
		/// The tuple must not be recursive.
		/// </summary>
		/// <param name="tuple">The tuple to flatten.</param>
		/// <returns></returns>
		internal static IEnumerable<object?> GetTupleValues(ITuple tuple) => GetTupleValues(tuple, []);

		/// <summary>
		/// Provided with an absolute index, this will flatten the provided <paramref name="tuple"/> and then return the
		/// specific <see cref="ITuple"/> instance and its internal index needed to get or set the value at that index.
		/// </summary>
		/// <param name="tuple">The tuple to flatten.</param>
		/// <param name="absoluteIndex">The index of the value to get or set in the flattened tuple.</param>
		/// <returns></returns>
		/// <exception cref="IndexOutOfRangeException">The <paramref name="absoluteIndex"/> is beyond the size of the flattened tuple.</exception>
		internal static (ITuple, int) GetTupleAndField(ITuple tuple, int absoluteIndex) {
			int currentTestIndex = 0;
			return GetTupleAndField(tuple, absoluteIndex, ref currentTestIndex, []);
		}

		private static IEnumerable<object?> GetTupleValues(ITuple tuple, HashSet<ITuple> visited) {
			if (!visited.Add(tuple)) throw new NotSupportedException("Recursive tuples cannot be turned into an array.");

			for (int i = 0; i < tuple.Length; i++) {
				object? obj = tuple[i];
				if (obj is ITuple subTuple) {
					foreach (object? child in GetTupleValues(subTuple, visited)) {
						yield return child;
					}
				} else {
					yield return obj;
				}
			}
		}

		private static (ITuple, int) GetTupleAndField(ITuple tuple, int absoluteIndex, ref int currentTestIndex, HashSet<ITuple> visited) {
			if (!visited.Add(tuple)) throw new NotSupportedException("Recursive tuples cannot be queried linearly.");

			for (int i = 0; i < tuple.Length; i++) {
				object? obj = tuple[i];
				if (obj is ITuple subTuple) {
					return GetTupleAndField(subTuple, absoluteIndex, ref currentTestIndex, visited);
				} else {
					if (currentTestIndex == absoluteIndex) {
						return (tuple, i);
					}
					currentTestIndex++;
				}
			}

			throw new IndexOutOfRangeException();
		}

		extension(ITuple tuple) {

			/// <summary>
			/// Provided the given <paramref name="tuple"/> is a nested instance, this will traverse
			/// the instance and return the value at the provided <paramref name="absoluteIndex"/>.
			/// The order is the same as <see cref="GetValueTupleTypes(Type)"/>
			/// </summary>
			/// <param name="absoluteIndex">The absolute index of the value to read, counting all nested tuples as if they are sequential.</param>
			/// <returns></returns>
			internal object? GetRecursively(int absoluteIndex) {
				(ITuple target, int index) = GetTupleAndField(tuple, absoluteIndex);
				return target[index];
			}

			/// <summary>
			/// Provided the given <paramref name="tuple"/> is a nested instance, this will traverse
			/// the instance and modify the value at the provided <paramref name="absoluteIndex"/>.
			/// The order is the same as <see cref="GetValueTupleTypes(Type)"/>
			/// </summary>
			/// <param name="absoluteIndex">The absolute index of the value to read, counting all nested tuples as if they are sequential.</param>
			/// <param name="obj">The value to set.</param>
			internal void SetRecursively(int absoluteIndex, object? obj) {

			}
		}
		
		#endregion

	}
}
