#if false
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml.Linq;

using Luau.API;
using Luau.Delegates;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {

		/// <summary>
		/// Given the "raw function name", which is the generated name as made by <see cref="CoreFunctions.MakeLuauStateMethods(MethodBase, ref int, string?)"/>,
		/// this will attempt to locate the original data.
		/// </summary>
		/// <param name="rawFunctionName">The name of the function as it was declared</param>
		/// <param name="adaptedMethod">If available, this is the information about the original method, it's pretty name, and its adapter.</param>
		/// <returns></returns>
		internal static bool TryGetFunctionByName(string rawFunctionName, [NotNullWhen(true)] out AdaptedMethod? adaptedMethod) {
			if (rawFunctionName.Length < 22) {
				adaptedMethod = null;
				return false;
			}
			string hexSegment = rawFunctionName[14..22];
			if (int.TryParse(hexSegment, System.Globalization.NumberStyles.HexNumber, null, out int index)) {
				if (index >= 0 && index < INDEXED_LOOKUP.Length) {
					adaptedMethod = INDEXED_LOOKUP[index];
					return true;
				}
			}
			adaptedMethod = null;
			return false;
		}

		/// <summary>
		/// Contains code that assists in <c>__tostring</c> metamethod functionality.
		/// </summary>
		private static class ToStringHelpers {

			private static readonly MethodInfo ENUM_TO_STRING_SHARED = typeof(ToStringHelpers).GetMethod(nameof(EnumToStringShared), BindingFlags.Static | BindingFlags.NonPublic)!;

			/// <summary>
			/// An implementation for <c>__tostring</c>.
			/// </summary>
			/// <param name="L"></param>
			/// <returns></returns>
			internal static int ToStringC(PLuaState L) {
				using LuauState state = new LuauState(L);
				state.GetClassValueType(1);
			}

			/// <summary>
			/// Emits a method that converts the current Luau value to a string. This can either be the static type table of a Luau type, or
			/// an instance of such a supported type. This method adapts as needed based on what it is, as well as by implementing different
			/// behavior depending on if the type is an enum or a class/struct.
			/// <para/>
			/// This can be used on both classes and enums.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write the method body.</param>
			/// <param name="declaringType">Information about the type that this method is being made for.</param>
			[Obsolete("Object/Struct __tostring is now written manually, and is not emitted on a per-class basis since it's the same code every time.", true)]
			internal static void EmitUniversalToString(ILGenerator il, Type declaringType) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
					Label isStatic = il.EmitJump(OpCodes.Beq);

					// Instance:
					LocalBuilder valueLocal = il.DeclareNamedLocal(declaringType, "self");
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, valueLocal, new TypeMetadata(declaringType), null, "self", 1);

					il.Emit(OpCodes.Ldloc, stateLocal);
					if (declaringType.IsEnum) {
						il.Emit(OpCodes.Ldloc, valueLocal);
						il.Emit(OpCodes.Call, ENUM_TO_STRING_SHARED.MakeGenericMethod(declaringType));
					} else {
						il.Emit(OpCodes.Ldloca, valueLocal);
						il.Emit(OpCodes.Constrained, declaringType);
						il.Emit(OpCodes.Callvirt, OBJECT_TO_STRING);
					}
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);
					il.Emit(OpCodes.Ldc_I4_1);
					il.EmitAutoReturn();

					il.MarkLabel(isStatic);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_GET_CLASS_VALUE_TYPE);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
					Label isActuallyTable = il.EmitJump(OpCodes.Beq);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, $"Unexpected static invocation of {declaringType.Name}::__tostring on an impostor(?) type.");
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.EmitAutoReturn();

					il.MarkLabel(isActuallyTable);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, declaringType.Name);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);
					il.Emit(OpCodes.Ldc_I4_1);
					il.EmitAutoReturn();
				}
			}

			/// <summary>
			/// A helper method which converts an enum value into a string by analyzing its values. This assembles it in the form of
			/// <c>TypeName[Flag1 | Flag2 | Flag3 | ... | 0xABCD]</c> where all named flags are first, and then any numeric value that
			/// is not covered by any flags is added as a hex value.
			/// <para/>
			/// If the enum is not a flag-type enum, it will try to get the named constant. If none exists, the numeric value is displayed
			/// as hex. If the value is zero and is not named, it is displayed as "&lt;none&gt;".
			/// </summary>
			/// <typeparam name="T"></typeparam>
			/// <param name="value"></param>
			/// <returns></returns>
			private static unsafe string EnumToStringShared<T>(T value) where T : unmanaged, Enum {
				bool isFlags = typeof(T).GetCustomAttribute<FlagsAttribute>() != null;
				if (isFlags) {
					T[] values = Enum.GetValues<T>();
					List<string> namedFlags = [];
					ulong value64 = EnumIntConverter.EnumAsUInt64(value);
					foreach (T defined in values) {
						ulong defined64 = EnumIntConverter.EnumAsUInt64(defined);
						if ((value64 & defined64) != 0) {
							bool isPO2 = defined64 != 0 && (defined64 & (defined64 - 1)) == 0;
							if (isPO2) {
								namedFlags.Add(Enum.GetName(defined)!);
								value64 &= ~defined64;
							}
						}
					}
					if (value64 != 0) {
						namedFlags.Add(sizeof(T) switch {
							1 => $"0x{value64:X2}",
							2 => $"0x{value64:X4}",
							4 => $"0x{value64:X8}",
							8 => $"0x{value64:X16}",
							_ => throw new NotSupportedException($"Size of enum backing type is {sizeof(T)} (expected 1, 2, 4, or 8. Are you in the future?)"),
						});
					}
					if (namedFlags.Count == 0) {
						return $"{typeof(T).Name}[{Enum.GetName(default(T)) ?? "<none>"}]";
					} else {
						return $"{typeof(T).Name}[{string.Join(" | ", namedFlags)}]";
					}
				} else {
					string? name = Enum.GetName(value);
					if (name == null) {
						ulong value64 = EnumIntConverter.EnumAsUInt64(value);
						if (value64 == 0) {
							return $"{typeof(T).Name}[<none>]";
						} else {
							return sizeof(T) switch {
								1 => $"{typeof(T).Name}[0x{value64:X2}]",
								2 => $"{typeof(T).Name}[0x{value64:X4}]",
								4 => $"{typeof(T).Name}[0x{value64:X8}]",
								8 => $"{typeof(T).Name}[0x{value64:X16}]",
								_ => throw new NotSupportedException($"Size of enum backing type is {sizeof(T)} (expected 1, 2, 4, or 8. Are you in the future?)"),
							};
						}
					} else {
						return name;
					}
				}
			}
		}
	}
}
#endif