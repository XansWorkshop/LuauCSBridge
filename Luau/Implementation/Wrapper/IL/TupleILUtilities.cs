using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;

using Luau.API.Access;

namespace Luau.Implementation.Wrapper.IL {
	internal static class TupleILUtilities {

		/// <summary>
		/// Emits IL that loads a specific field from a tuple based on index. If the value is not a tuple, this loads the field by value.
		/// Returns the type that the specific field is.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="tupleLocal">The local variable storing the tuple.</param>
		/// <param name="resolvedTupleType">The same as the local's tuple type, but all generic type and method parameters are resolved to their real types.</param>
		/// <param name="index">The zero-based index of the value in the tuple.</param>
		/// <returns></returns>
		internal static Type EmitLoadTupleField(ILGenerator il, LocalBuilder tupleLocal, Type resolvedTupleType, int index) {
			// The maximum index for a tuple is 7.
			// When there is a tuple larger than that, it merges multiple tuples together by setting the last argument to another tuple.

			// (a, b, c, d, e, f, g, (h, i, j, k, l))
			// say I index 10 (k)
			// ldloca tuple
			// (index has 7 subtracted from it)
			// (modifiedIndex = 10-7 = 3)
			// (sizeOfNextTuple = 5)
			// (^ means use ldflda)
			// ldflda ValueTuple{8}[7] (h,i,j,k,l)
			// (modifiedIndex = 3-5 = -2)
			// (sizeOfNextTuple = 0) (k is not a tuple)
			// ldfld ValueTuple{5}[3]

			Type currentBrowsingTuple = resolvedTupleType;
			int modifiedIndex = index;
			int size = ValueTupleAccessor.GetValueTupleSize(resolvedTupleType);

			if (size == -1) {
				il.Emit(OpCodes.Ldloc, tupleLocal);
			} else {
				il.Emit(OpCodes.Ldloca, tupleLocal);
			}

			// What needs to be done is going through the resolved type.
			// Basically, the "raw tuple" might be a generic parameter or something, not an actual declaration of ValueTuple
			// This will break if the assumption is made that they are the same, so the resolved type is the safe bet.
			// That, and we are trying to load the resolved type anyway, we don't care about the generic.
			while (modifiedIndex >= 0 && size > 0) {
				int clampedIndex = int.Min(modifiedIndex, 7);

				FieldInfo field = currentBrowsingTuple.GetField(clampedIndex == 7 ? "Rest" : $"Item{clampedIndex+1}")!;
				modifiedIndex -= size;

				// At this point, it is a known fact that resolvedTupleType is a ValueTuple<...>
				currentBrowsingTuple = currentBrowsingTuple.GetGenericArguments()[clampedIndex];
				size = ValueTupleAccessor.GetValueTupleSize(currentBrowsingTuple);

				// This has one of two scenarios:
				if (modifiedIndex >= 0 && size > 0) {
					// If the final argument is a tuple, sizeOfNextTuple is nonzero.
					// Even if the next index is 0, it means index the first value of the next tuple.
					// Load the field by reference.
					il.Emit(OpCodes.Ldflda, field);
				} else {
					// But if the the size of the next tuple is 0, that indicates it's not actually a tuple, it's a real field.
					// Load the field by value.
					il.Emit(OpCodes.Ldfld, field);
				}
			}

			return currentBrowsingTuple;
		}

	}
}
