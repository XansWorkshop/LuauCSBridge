using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Text;

using Luau.Native;

namespace Luau.Implementation.Wrapper.IL {

	/// <summary>
	/// Contains IL utilities related to storing values in locals.
	/// </summary>
	internal static class VariableStorageILUtilities {


		/// <summary>
		/// Emits IL that writes the default value of a parameter to a local variable.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="variable">The local variable representing the function parameter.</param>
		/// <param name="resolvedType">Information about the parameter type.</param>
		/// <param name="parameterDefaultValue">The default value as present in its method signature, if it has one. <see cref="DBNull.Value"/> if the default value is null, and <see langword="null"/> if there is not a default value.</param>
		internal static void EmitStoreDefaultParameterValue(ILGenerator il, LocalBuilder variable, Type resolvedType, object? parameterDefaultValue) {
			bool isNullableStruct = resolvedType.IsConstructedGenericType && resolvedType.GetGenericTypeDefinition() == typeof(Nullable<>);
			if (isNullableStruct) {
				resolvedType = resolvedType.GetGenericArguments()[0];
			}
			if (isNullableStruct || parameterDefaultValue != null) {
				if (parameterDefaultValue != null) {
					if (isNullableStruct) {
						// Our default value is nullable. We need to get the default value out of the nullable struct.
						// This is hacky and slow, but most convenient to write and understand:
						dynamic defaultValueDyn = parameterDefaultValue!;
						if (defaultValueDyn.HasValue) {
							parameterDefaultValue = defaultValueDyn.Value;
						} else {
							// The nullable has nothing in it. Short circuit to load an empty Nullable<T>
							il.Emit(OpCodes.Ldloca, variable);
							il.Emit(OpCodes.Initobj);
							return;
						}
					}

					if (parameterDefaultValue is string defaultString) {
						// Strings can have defaults
						il.Emit(OpCodes.Ldstr, defaultString);

					} else if (parameterDefaultValue is bool valBoolean) {
						il.Emit(valBoolean ? OpCodes.Ldc_I4_1 : OpCodes.Ldc_I4_0);

					} else if (parameterDefaultValue is sbyte valInt8) {
						il.Emit(OpCodes.Ldc_I4_S, valInt8);
						il.Emit(OpCodes.Conv_I1);

					} else if (parameterDefaultValue is byte valUInt8) {
						il.Emit(OpCodes.Ldc_I4_S, unchecked((sbyte)valUInt8));
						il.Emit(OpCodes.Conv_U1);

					} else if (parameterDefaultValue is short valInt16) {
						il.Emit(OpCodes.Ldc_I4, (int)valInt16);
						il.Emit(OpCodes.Conv_I2);

					} else if (parameterDefaultValue is ushort valUInt16) {
						il.Emit(OpCodes.Ldc_I4, (int)valUInt16);
						il.Emit(OpCodes.Conv_U2);

					} else if (parameterDefaultValue is int valInt32) {
						il.Emit(OpCodes.Ldc_I4, valInt32);

					} else if (parameterDefaultValue is uint valUInt32) {
						il.Emit(OpCodes.Ldc_I4, unchecked((int)valUInt32));
						il.Emit(OpCodes.Conv_U4);

					} else if (parameterDefaultValue is long valInt64) {
						il.Emit(OpCodes.Ldc_I8, valInt64);

					} else if (parameterDefaultValue is ulong valUInt64) {
						il.Emit(OpCodes.Ldc_I8, unchecked((long)valUInt64));
						il.Emit(OpCodes.Conv_U8);

					} else if (parameterDefaultValue is float valSingle) {
						il.Emit(OpCodes.Ldc_R4, valSingle);

					} else if (parameterDefaultValue is double valDouble) {
						il.Emit(OpCodes.Ldc_R8, valDouble);

					} else if (parameterDefaultValue is ssize_t valssize_t) {
						il.Emit(OpCodes.Ldc_I8, (long)valssize_t);
						il.Emit(OpCodes.Conv_I);

					} else if (parameterDefaultValue is size_t valsize_t) {
						il.Emit(OpCodes.Ldc_I8, unchecked((long)(ulong)valsize_t));
						il.Emit(OpCodes.Conv_U);

					} else {
						il.Emit(OpCodes.Ldloca, variable);
						il.Emit(OpCodes.Initobj, resolvedType);
						return;
					}
				} else {
					// If we don't have a default value, just initialize it to its null/zero state.
					// This is done in one of two ways, depending on if it's nullable:
					if (resolvedType.IsValueType) {
						il.Emit(OpCodes.Ldloca, variable);
						il.Emit(OpCodes.Initobj, resolvedType);
					} else {
						il.Emit(OpCodes.Ldnull);
						il.Emit(OpCodes.Stloc, variable);
					}
					return;
				}

				EmitStoreInVariable(il, variable, resolvedType, isNullableStruct);
			}
		}

		/// <summary>
		/// Emits IL which performs any necessary conversions (such as to generic type parameters or to <see cref="Nullable{T}"/>) and then
		/// stores the resultant value in the provided local variable.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> to write the emitted code to.</param>
		/// <param name="convertedValueStorage">The local variable storing the value.</param>
		/// <param name="resolvedType">The resolved type parameter.</param>
		/// <param name="makeNullable">If true, <paramref name="resolvedType"/> is the type parameter of a <see cref="Nullable{T}"/>.</param>
		private static void EmitStoreInVariable(ILGenerator il, LocalBuilder convertedValueStorage, Type resolvedType, bool makeNullable) {
			/*
			if (typeMeta.GenericCastType != null) {
				il.Emit(OpCodes.Castclass, typeMeta.GenericCastType);
			}
			*/
			if (makeNullable) il.Emit(OpCodes.Newobj, typeof(Nullable<>).MakeGenericType(resolvedType).GetConstructor([resolvedType])!);
			il.Emit(OpCodes.Stloc, convertedValueStorage);
		}

	}
}
