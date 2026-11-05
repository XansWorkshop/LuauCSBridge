using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel.Design;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

using Luau.Delegates;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {

		private static class EnumMethodHelpers {
			private static readonly MethodInfo ENUM_GET_NAME = typeof(Enum).GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(static mtd => mtd.Name == nameof(Enum.GetName) && mtd.IsGenericMethodDefinition)!;

			private static readonly MethodInfo ENUM_IS_DEFINED = typeof(Enum).GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(static mtd => mtd.Name == nameof(Enum.IsDefined) && mtd.IsGenericMethodDefinition)!;


			/// <summary>
			/// Represents the kind of method that one of the enum methods is.
			/// <para/>
			/// This is a somewhat strange setup, but due to the similarity in code generation for these methods, it was determined to be easier to
			/// make a common writer and then have slight deviations based on an identifier for which method was being written specifically.
			/// </summary>
			internal enum EnumMethodKind {
				/// <summary>
				/// This is the combine method, used for logical OR operators.
				/// </summary>
				Combine,

				/// <summary>
				/// This is the filter method, used for logical AND operators.
				/// </summary>
				Filter,

				/// <summary>
				/// This operator is the same as <c>(left & (rightA | rightB | rightC | ...)) != 0</c>
				/// </summary>
				HasAnyOf,

				/// <summary>
				/// This operator is the same as <c>(left & (rightA | rightB | rightC | ...)) == (rightA | rightB | rightC | ...)</c>
				/// </summary>
				HasAllOf,

				/// <summary>
				/// This operator is the same as <c>(left & (rightA | rightB | rightC | ...)) == 0</c>
				/// </summary>
				HasNoneOf,

				/// <summary>
				/// This is the invert method, used for a logical NOT operator.
				/// </summary>
				Invert,

				/// <summary>
				/// Used for <c>__tostring</c>.
				/// </summary>
				ToString,

				/// <summary>
				/// Used for <c>__index</c>
				/// </summary>
				Index,

				/// <summary>
				/// Used for <c>__iter</c>
				/// </summary>
				Iterate,

				/// <summary>
				/// This is not a valid value, and is used for iteration.
				/// </summary>
				Max
			}

			/// <summary>
			/// All methods that can be found via <c>__index</c>.
			/// </summary>
			private static readonly ImmutableArray<EnumMethodKind> INDEXABLE_METHODS = [
				EnumMethodKind.Combine,
				EnumMethodKind.Filter,
				EnumMethodKind.HasAnyOf,
				EnumMethodKind.HasAllOf,
				EnumMethodKind.HasNoneOf,
				EnumMethodKind.Invert
			];

			/// <summary>
			/// The mames of each enum method, in order. Each element is a sub array of every name to assign, most will have just one element.
			/// </summary>
			public static readonly ImmutableArray<string> ENUM_METHOD_KIND_NAMES = [
				nameof(EnumMethodKind.Combine),
				nameof(EnumMethodKind.Filter),
				nameof(EnumMethodKind.HasAnyOf),
				nameof(EnumMethodKind.HasAllOf),
				nameof(EnumMethodKind.HasNoneOf),
				nameof(EnumMethodKind.Invert),
				"__tostring", // Tostring metamethod, do not use "ToString"
				"__index", // Index metamethod, do not use "ToString"
				"__iter" // Iterate metamethod, do not use "Iterate"
			];


			/// <summary>
			/// Generates and collects every method for a specific enum into an array. The order is the same as <see cref="EnumMethodKind"/>.
			/// </summary>
			internal static LuauCFunction[] MakeAllEnumMethods(TypeMetadata enumType, ref int methodID) {
				// Represents the last method that gets a common generated method. Any beyond this must be defined custom.
				const EnumMethodKind FINAL_COMMON_GENERATED = EnumMethodKind.Invert;
				Type enumTypeResolved = enumType.ResolvedType;
				string fullName = enumTypeResolved.FullName!;

				LuauCFunction[] result = new LuauCFunction[(int)EnumMethodKind.Max];
				for (int i = 0; i <= (int)FINAL_COMMON_GENERATED; i++) {
					EnumMethodKind kind = (EnumMethodKind)i;

					string name = CoreFunctions.GenerateName(ref methodID, fullName, kind.ToString());
					(DynamicMethod adapter, MethodBuilder? debugMethod) = CoreFunctions.MakeLuauStateMethods(name);

					EmitCompleteFlagsEnumMethod(adapter.GetILGenerator(), enumType, kind);
					if (debugMethod != null) {
						EmitCompleteFlagsEnumMethod(debugMethod.GetILGenerator(), enumType, kind);
					}
					result[i] = adapter.CreateDelegate<LuauCFunction>();
					DynamicMethodCleaner.DestroyILGenerator(adapter);
				}

				// Equals, ToString, Index, Iterate
				string tostringName = CoreFunctions.GenerateName(ref methodID, fullName, "__tostring");
				string indexName = CoreFunctions.GenerateName(ref methodID, fullName, "__index");
				string iterName = CoreFunctions.GenerateName(ref methodID, fullName, "__iter");
				(DynamicMethod tostringAdapter, MethodBuilder? tostringDebugMethod) = CoreFunctions.MakeLuauStateMethods(tostringName);
				(DynamicMethod indexAdapter, MethodBuilder? indexDebugMethod) = CoreFunctions.MakeLuauStateMethods(indexName);
				(DynamicMethod iterAdapter, MethodBuilder? iterDebugMethod) = CoreFunctions.MakeLuauStateMethods(iterName);

				int writeHead = (int)FINAL_COMMON_GENERATED;
				ToStringHelpers.EmitUniversalToString(tostringAdapter.GetILGenerator(), enumType.ResolvedType);
				EnumMethodHelpers.EmitCompleteEnumIndexMethod(indexAdapter.GetILGenerator(), enumType);
				IteratorHelpers.EmitCompleteEnumIterMetamethod(iterAdapter.GetILGenerator(), enumType);
				if (tostringDebugMethod != null) {
					ToStringHelpers.EmitUniversalToString(tostringDebugMethod.GetILGenerator(), enumType.ResolvedType);
				}
				if (indexDebugMethod != null) {
					EnumMethodHelpers.EmitCompleteEnumIndexMethod(indexDebugMethod.GetILGenerator(), enumType);
				}
				if (iterDebugMethod != null) {
					IteratorHelpers.EmitCompleteEnumIterMetamethod(iterDebugMethod.GetILGenerator(), enumType);
				}
				// VITAL: ++ first!
				result[++writeHead] = tostringAdapter.CreateDelegate<LuauCFunction>();
				result[++writeHead] = indexAdapter.CreateDelegate<LuauCFunction>();
				result[++writeHead] = iterAdapter.CreateDelegate<LuauCFunction>();

				DynamicMethodCleaner.DestroyILGenerator(tostringAdapter);
				DynamicMethodCleaner.DestroyILGenerator(indexAdapter);
				DynamicMethodCleaner.DestroyILGenerator(iterAdapter);

				return result;
			}

			/// <summary>
			/// Generates the IL for one of the enum methods described by <see cref="EnumMethodKind"/> that is pertanent to flags. 
			/// Most of these have the exact same method body, so this code is recycled a lot.
			/// <para/>
			/// This method is complete; do not use it inside of a <see cref="CoreFunctions.LuauMethod(ILGenerator, out LocalBuilder)"/> block.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="enumType">The actual C# type for the enum.</param>
			/// <param name="kind">The kind of method that this is.</param>
			private static void EmitCompleteFlagsEnumMethod(ILGenerator il, TypeMetadata enumType, EnumMethodKind kind) {
				bool needsBoolReturnType = kind is EnumMethodKind.HasAnyOf or EnumMethodKind.HasAllOf or EnumMethodKind.HasNoneOf;// or EnumMethodKind.Equals;

				// Stores the number of iterations to perform on top of the first parameter handling.
				// A value of -1 indicates varargs (an unknown value, must be acquired during runtime).
				int parameterCountWithoutSelf = kind switch {
					EnumMethodKind.Invert => 0,
					_ => -1
				};

				bool needsIteration = parameterCountWithoutSelf != 0;

				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					LocalBuilder? argumentCountLocal = null;
					LocalBuilder? iterationLocal = null;
					LocalBuilder luauStackIndexLocal = il.DeclareNamedLocal(typeof(int), "luauStackIndex");
					LocalBuilder parameterNameLocal = il.DeclareNamedLocal(typeof(string), "parameterName");

					LocalBuilder currentArgumentValue = il.DeclareNamedLocal(enumType.ResolvedType, "argument");

					// Used on the first iteration for self/this and also to store the resulting enum value.
					LocalBuilder resultingNumericValue = il.DeclareNamedLocal(typeof(ulong), "resultingNumericValue");

					// Used in iterative methods that join multiple flags.
					LocalBuilder? maskNumericValue = null;

					// FIRST STEP:
					// If we are doing iteration, we need to set up the variables of a for loop, and also get the amount of iterations to perform
					// in the case of a varargs method.
					if (needsIteration) {
						argumentCountLocal = il.DeclareNamedLocal(typeof(int), "argumentCount");
						iterationLocal = il.DeclareNamedLocal(typeof(int), "i");
						maskNumericValue = il.DeclareNamedLocal(typeof(ulong), "maskNumericValue");

						il.Emit(OpCodes.Ldc_I4_0);
						il.Emit(OpCodes.Stloc, iterationLocal);
						if (parameterCountWithoutSelf == -1) {
							// varargs, use GetTop() to find out where the stack is for the number of iterations.
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Call, LUAU_STATE_GET_TOP);
							il.Emit(OpCodes.Stloc, argumentCountLocal);
						} else {
							// Otherwise, we have a constant iteration count.
							il.Emit(OpCodes.Ldc_I4, parameterCountWithoutSelf);
							il.Emit(OpCodes.Stloc, argumentCountLocal);
						}
						il.Emit(OpCodes.Ldloc, argumentCountLocal); // Emit argument count for comparison.
					} else {
						// In this case, there is no iteration required. We run this code once and never loop.
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Stloc, luauStackIndexLocal);
						il.Emit(OpCodes.Ldc_I4, parameterCountWithoutSelf); // Emit constant argument count for comparison.
					}

					// Now make sure we actually have something on the stack, prevents invalid static calls.
					il.Emit(OpCodes.Ldc_I4_0);
					Label startOfLoop = il.EmitJump(OpCodes.Bgt);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, $"Method '{kind}' is an instance method and should be called on an instance of {enumType.ResolvedType.Name} with a ':' symbol, not a '.' symbol.");
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.EmitAutoReturn();

					Label continueLabel = il.DefineLabel();
					il.MarkLabel(startOfLoop);
					if (needsIteration) {
						// Set the Luau stack index to the iteration local plus one, because Luau starts at 1, not 0.
						il.Emit(OpCodes.Ldloc, iterationLocal!);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Add);
						il.Emit(OpCodes.Stloc, luauStackIndexLocal!);

						// To assist debugging, we need to store the name of the current parameter since its a varargs method...
						il.Emit(OpCodes.Ldloc, iterationLocal!);
						Label notFirstIterationForParamName = il.EmitJump(OpCodes.Brtrue);

						// This is the first iteration, so we use "self" since that's the first argument (in C# it would be "this", Luau uses "self").
						il.Emit(OpCodes.Ldstr, "self");
						il.Emit(OpCodes.Stloc, parameterNameLocal);
						Label skipNotFirstIterationForParamName = il.EmitJump(OpCodes.Br);

						// But if it isn't the first iteration, we use the format "values... (argument #n)" where n is from 1 to #args.
						il.MarkLabel(notFirstIterationForParamName);
						il.Emit(OpCodes.Ldstr, "values... (argument #");
						il.Emit(OpCodes.Ldloca, luauStackIndexLocal);
						il.Emit(OpCodes.Constrained, typeof(int));
						il.Emit(OpCodes.Callvirt, OBJECT_TO_STRING);
						il.Emit(OpCodes.Ldstr, ")");
						il.Emit(OpCodes.Call, STRING_CONCAT_3);
						il.Emit(OpCodes.Stloc, parameterNameLocal);

						il.MarkLabel(skipNotFirstIterationForParamName);
					}

					// Now that the loop variable has been set as has the parameter name,
					// try to load the value on the stack as the correct type using our common code:
					TypeHelpers.EmitLuauToCSharpConversion(
						il,
						stateLocal,
						currentArgumentValue,
						enumType,
						null,
						// Likewise, since we only might need to actually do iterations over varargs, conditionally use local variables or constants for the debugging.
						needsIteration ? parameterNameLocal : "self",
						needsIteration ? luauStackIndexLocal : 0
					);

					Label notFirstIteration = default;
					if (needsIteration) {
						// Some code only runs on the first iteration, if we are actually iterating,
						// we need to check if we are on the first iteration and skip it if we are not.
						il.Emit(OpCodes.Ldloc, iterationLocal!);
						il.Emit(OpCodes.Ldc_I4_0);
						notFirstIteration = il.EmitJump(OpCodes.Bne_Un);
					}

					// On the first iteration, we just want to read the literal value from self/this and store it, then move on.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldloc, luauStackIndexLocal);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_LIGHT_USERDATA); // Remember: The pointer value returned by ToLightUserdata is used as an integer value.
					il.Emit(OpCodes.Conv_U8);
					il.Emit(OpCodes.Stloc, resultingNumericValue);
					il.Emit(OpCodes.Br, continueLabel);
					// ^ Go to the next iteration now.

					// But on subsequent iterations, we need to actually perform some kind of operation.
					if (needsIteration) il.MarkLabel(notFirstIteration);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldloc, luauStackIndexLocal);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_LIGHT_USERDATA);
					il.Emit(OpCodes.Conv_U8);
					if (kind == EnumMethodKind.Combine) {
						// When combining, we directly edit the resulting numeric value.
						il.Emit(OpCodes.Ldloc, resultingNumericValue);
						il.Emit(OpCodes.Or);
						il.Emit(OpCodes.Stloc, resultingNumericValue);
					} else if (kind is EnumMethodKind.Filter or EnumMethodKind.HasAnyOf or EnumMethodKind.HasAllOf or EnumMethodKind.HasNoneOf) {
						// When using a filtering kind of method, we need to combine all of the arguments passed into one giant value,
						// and then we do the bitwise and *after* the flags are combined.

						// This way, something:Filter(Enum.FlagA, Enum.FlagB, Enum.FlagC) is the same as something & (FlagA | FlagB | FlagC)
						// Or something:HasAnyOf(A, B, C) is (something & (A | B | C)) != 0
						// Or something:HasAllOf(A, B, C) is (something & (A | B | C)) == (A | B | C)
						il.Emit(OpCodes.Ldloc, maskNumericValue!);
						il.Emit(OpCodes.Or);
						il.Emit(OpCodes.Stloc, maskNumericValue!);
						/*} else if (kind == EnumMethodKind.Equals) {
							// For equality checks, just do the check and store the result.
							il.Emit(OpCodes.Ldloc, resultingNumericValue);
							il.Emit(OpCodes.Ceq);
							il.Emit(OpCodes.Conv_U8);
							il.Emit(OpCodes.Stloc, resultingNumericValue);*/
					}

					// End of loop, increment iteration, check size, go back to start.
					il.MarkLabel(continueLabel);
					if (needsIteration) {
						il.Emit(OpCodes.Ldloc, iterationLocal!);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Add);
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Stloc, iterationLocal!);
						il.Emit(OpCodes.Ldloc, argumentCountLocal!);
						il.Emit(OpCodes.Blt, startOfLoop);
					}
					// ^ Next iteration.

					// Runs after the end of the loop for final processing:
					if (kind == EnumMethodKind.Filter) {
						il.Emit(OpCodes.Ldloc, maskNumericValue!);
						il.Emit(OpCodes.Ldloc, resultingNumericValue);
						il.Emit(OpCodes.And);
						il.Emit(OpCodes.Stloc, resultingNumericValue);
					} else if (kind is EnumMethodKind.HasAnyOf or EnumMethodKind.HasAllOf or EnumMethodKind.HasNoneOf) {
						il.Emit(OpCodes.Ldloc, maskNumericValue!);
						il.Emit(OpCodes.Ldloc, resultingNumericValue);
						il.Emit(OpCodes.And);
						if (kind == EnumMethodKind.HasAllOf) {
							// Equal to the mask itself.
							il.Emit(OpCodes.Ldloc, maskNumericValue!);
							il.Emit(OpCodes.Ceq);
							il.Emit(OpCodes.Conv_U8);
							il.Emit(OpCodes.Stloc, resultingNumericValue);
						} else {
							// HasAnyOf and HasNoneOf are opposites, but relate to equality with 0.
							il.Emit(OpCodes.Ldc_I4_0);

							if (kind == EnumMethodKind.HasAnyOf) {
								// Unsigned >0 means nonzero.
								il.Emit(OpCodes.Cgt_Un);
							} else {
								il.Emit(OpCodes.Ceq);
							}
							il.Emit(OpCodes.Conv_U8);
							il.Emit(OpCodes.Stloc, resultingNumericValue);
						}
					} else if (kind == EnumMethodKind.Invert) {
						il.Emit(OpCodes.Ldloc, resultingNumericValue);
						il.Emit(OpCodes.Not);
						il.Emit(OpCodes.Stloc, resultingNumericValue);
					}

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldloc, resultingNumericValue);
					if (needsBoolReturnType) {
						il.Emit(OpCodes.Ldc_I4_0);
						il.Emit(OpCodes.Conv_U8);
						il.Emit(OpCodes.Cgt_Un);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_BOOLEAN);
					} else {
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_ENUM_I64.MakeGenericMethod(enumType.ResolvedType));
					}

					il.Emit(OpCodes.Ldc_I4_1);
					il.EmitAutoReturn();
				}
			}

			/// <summary>
			/// Generates the IL that is used by the <c>__index</c> metamethod for all enums.
			/// <para/>
			/// This method is complete; do not use it inside of a <see cref="CoreFunctions.LuauMethod(ILGenerator, out LocalBuilder)"/> block.
			/// </summary>
			/// <param name="il"></param>
			/// <param name="enumType"></param>
			/// <param name="enumTypeID"></param>
			private static void EmitCompleteEnumIndexMethod(ILGenerator il, TypeMetadata enumType) {

				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					LocalBuilder typeOnStackLocal = il.DeclareNamedLocal(typeof(LuauType), "typeOnStack");
					LocalBuilder desiredPropertyLocal = il.DeclareNamedLocal(typeof(string), "desiredPropertyName");

					// Do this up here even though it's the second argument so that I only have to emit the code once.
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, desiredPropertyLocal, TypeMetadata.STRING, null, "index", 2);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Ldc_I4, enumType.TypeTag);
					il.Emit(OpCodes.Ldc_I4_0); // Do not allow inheritance (unused here, actually)
					il.Emit(OpCodes.Call, LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE);
					il.Emit(OpCodes.Stloc, typeOnStackLocal);

					il.Emit(OpCodes.Ldloc, typeOnStackLocal);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table); // Reminder, matching class value type only returns table if it's a type match.
					Label isStatic = il.EmitJump(OpCodes.Beq);

					il.Emit(OpCodes.Ldloc, typeOnStackLocal);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.LightUserdata);
					Label isInstance = il.EmitJump(OpCodes.Beq);

					// Not static or instance,
					GeneralUtilities.EmitInvalidTypeError(
						il,
						stateLocal,
						enumType.ResolvedType.Name,
						1,
						"self",
						false
					);

					il.MarkLabel(isInstance);
					// On an instance, two property names are valid, otherwise we try to get one of the named methods.
					{
						LocalBuilder selfLocal = il.DeclareNamedLocal(enumType.ResolvedType, "self");
						//TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, selfLocal, enumType, null, "self", 1);
						// ^ Above: We avoid this to dramatically reduce code complexity, since we already did our type checking above.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_ENUM.MakeGenericMethod(enumType.ResolvedType));
						il.Emit(OpCodes.Stloc, selfLocal);

						Label isNotPropNameMatch = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyLocal, "Name");
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldloc, selfLocal);
						il.Emit(OpCodes.Call, ENUM_GET_NAME.MakeGenericMethod(enumType.ResolvedType));
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);
						il.Emit(OpCodes.Ldc_I4_1);
						il.EmitAutoReturn();

						il.MarkLabel(isNotPropNameMatch);
						isNotPropNameMatch = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyLocal, "IsDefined");
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldloc, selfLocal);
						il.Emit(OpCodes.Call, ENUM_IS_DEFINED.MakeGenericMethod(enumType.ResolvedType));
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_BOOLEAN);
						il.Emit(OpCodes.Ldc_I4_1);
						il.EmitAutoReturn();

						il.MarkLabel(isNotPropNameMatch);
						for (int i = 0; i < INDEXABLE_METHODS.Length; i++) {
							string indexableName = INDEXABLE_METHODS[i].ToString();
							isNotPropNameMatch = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyLocal, indexableName);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Ldstr, indexableName);
							il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
							// ^ This field is guaranteed to exist in this case, so no need to check it.
							il.Emit(OpCodes.Ldc_I4_1);
							il.EmitAutoReturn();

							il.MarkLabel(isNotPropNameMatch);
						}

						// And finally:
						GeneralUtilities.EmitRaiseNoSuchMemberError(il, stateLocal, desiredPropertyLocal, enumType.ResolvedType, true);
					}
					il.MarkLabel(isStatic);
					{
						// For static, load the names of every enum.
						string[] names = Enum.GetNames(enumType.ResolvedType);
						Array values = Enum.GetValuesAsUnderlyingType(enumType.ResolvedType);
						bool isConvU64 = enumType.ResolvedType.GetEnumUnderlyingType() == typeof(ulong);
						Type conversionType = isConvU64 ? typeof(ulong) : typeof(long);
						// ^ If the backing type is uint64, then we need to convert to uint64.
						// Otherwise, every other numeric type can fit into signed int64 just fine so we use that.
						for (int i = 0; i < names.Length; i++) {
							string name = names[i];
							object convertedValue = Convert.ChangeType(values.GetValue(i), conversionType)!;
							long value64 = isConvU64 ? unchecked((long)(ulong)convertedValue) : (long)convertedValue; // Need to unbox appropriately.

							Label isNotPropNameMatch = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyLocal, name);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I8, value64);
							il.Emit(OpCodes.Call, LUAU_STATE_PUSH_ENUM_I64.MakeGenericMethod(enumType.ResolvedType));
							il.Emit(OpCodes.Ldc_I4_1);
							il.EmitAutoReturn();

							il.MarkLabel(isNotPropNameMatch);
						}

						// And finally:
						GeneralUtilities.EmitRaiseNoSuchMemberError(il, stateLocal, desiredPropertyLocal, enumType.ResolvedType, true);
					}
				}
			}

		}
	}
}