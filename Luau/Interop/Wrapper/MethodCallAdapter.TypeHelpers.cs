using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Text;

using Luau.API.Types;
using Luau.Delegates;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {


		/// <summary>
		/// Stores information about types.
		/// </summary>
		private sealed class TypeMetadata {

			/// <summary>
			/// A preset/shared instance wrapping <see cref="object"/>.
			/// </summary>
			public static readonly TypeMetadata OBJECT = new TypeMetadata(typeof(object));

			/// <summary>
			/// A preset/shared instance wrapping <see cref="string"/>.
			/// </summary>
			public static readonly TypeMetadata STRING = new TypeMetadata(typeof(string));

			/// <summary>
			/// A preset/shared instance wrapping <see cref="int"/>.
			/// </summary>
			public static readonly TypeMetadata INT32 = new TypeMetadata(typeof(int));

			/// <summary>
			/// The original type of the parameter or variable.
			/// </summary>
			public required Type OriginalType { get; init; }

			/// <summary>
			/// The resolved type. If the original type is nullable, this is the value type within.
			/// If the type is generic, this is the real generic argument.
			/// </summary>
			public required Type ResolvedType { get; init; }

			/// <summary>
			/// If the type is generic, this is the generic type parameter itself rather than the resolved
			/// argument. Null otherwise.
			/// </summary>
			public required Type? GenericCastType { get; init; }

			/// <summary>
			/// Whether the original type is <see cref="Nullable{T}"/> specifically.
			/// </summary>
			public required bool IsNullableStruct { get; init; }

			/// <summary>
			/// The type tag ID of the <see cref="ResolvedType"/>.
			/// </summary>
			public int TypeTag {
				get {
					if (field == 0) {
						field = LuauTypeToIDBinding.GetTagByType(ResolvedType, true);
					}
					return field;
				}
			}

			public TypeMetadata() { }

			/// <summary>
			/// Create a <see cref="TypeMetadata"/> around a "simple type", wherein the original and resolved type are the same, and there
			/// is no generic parameter resolution.
			/// </summary>
			/// <param name="simpleType">The type to represent.</param>
			/// <exception cref="ArgumentException">The provided type is a generic parameter.</exception>
			[SetsRequiredMembers]
			public TypeMetadata(Type simpleType) {
				if (simpleType.IsGenericParameter) {
					throw new ArgumentException("The simple type must be a concrete, resolved type, like typeof(object) or typeof(string), not a generic type like typeof(T).");
				}
				OriginalType = simpleType;
				ResolvedType = simpleType;
				GenericCastType = null;
				IsNullableStruct = false;
			}

			/// <summary>
			/// Constructs <see cref="TypeMetadata"/> from a method parameter, using the provided <paramref name="genericTypeParameters"/> 
			/// and <paramref name="genericMethodParameters"/> where necessary to resolve generic method arguments. The resolved argument type
			/// <strong>must</strong> be completely resolved (i.e. no lingering generic parameters like <c>T</c>), otherwise an 
			/// <see cref="InvalidOperationException"/> will be thrown since it is not possible to bind to open generics.
			/// </summary>
			/// <param name="parameterType">The original type of the method parameter.</param>
			/// <param name="genericTypeParameters">Acquired from the declaring type of the method, this is every resolved generic type parameter.</param>
			/// <param name="genericMethodParameters">Acquired from the method itself, this is every resolved generic method parameter.</param>
			/// <exception cref="InvalidOperationException"></exception>
			/// <exception cref="NotSupportedException"></exception>
			[SetsRequiredMembers]
			public TypeMetadata(Type parameterType, Type[]? genericTypeParameters, Type[]? genericMethodParameters) {
				Type resolvedType = parameterType;
				bool didResolution = false;
				if (resolvedType.IsGenericTypeParameter) {
					if (genericTypeParameters == null || resolvedType.GenericParameterPosition >= genericTypeParameters.Length) {
						throw new InvalidOperationException($"Unable to resolve parameter type {parameterType} because the generic type parameters are not available, or this parameter's index is out of range of the available resolved parameters.");
					}
					resolvedType = genericTypeParameters[resolvedType.GenericParameterPosition];
					didResolution = true;
				} else if (resolvedType.IsGenericMethodParameter) {
					if (genericMethodParameters == null || resolvedType.GenericParameterPosition >= genericMethodParameters.Length) {
						throw new InvalidOperationException($"Unable to resolve parameter type {parameterType} because the generic method parameters are not available, or this parameter's index is out of range of the available resolved parameters.");
					}
					resolvedType = genericMethodParameters[resolvedType.GenericParameterPosition];
					didResolution = true;
				}

				bool isNullableStruct = false;
				if (resolvedType.IsGenericType) {
					if (resolvedType.IsConstructedGenericType && resolvedType.GetGenericTypeDefinition() == typeof(Nullable<>)) {
						isNullableStruct = true;
					}
					if (resolvedType.GetGenericArguments().Any(static genericArgument => genericArgument.IsGenericParameter)) {
						throw new NotSupportedException($"The parameter type {parameterType} resolved to {resolvedType}, however this resolved type itself has generic parameters that are not resolved. You must use a fully constructed generic type.");
					}
				}

				OriginalType = parameterType;
				ResolvedType = resolvedType;
				GenericCastType = didResolution ? parameterType : null;
				IsNullableStruct = isNullableStruct;
			}
			
			/// <summary>
			/// Alias for <see cref="TypeMetadata(Type, Type[], Type[])"/> which collects the generic arguments from the provided type and method.
			/// </summary>
			/// <param name="parameterType"></param>
			/// <param name="declaringType"></param>
			/// <param name="declaringMethod"></param>

			[SetsRequiredMembers]
			public TypeMetadata(Type parameterType, Type? declaringType, MethodInfo? declaringMethod) : this(
				parameterType,
				(declaringType != null && declaringType.IsGenericType) ? declaringType.GetGenericArguments() : null,
				(declaringMethod != null && declaringMethod.IsGenericMethod) ? declaringMethod.GetGenericArguments() : null
			) {}

		}

		/// <summary>
		/// Utility type used to represent either a constant value or a local variable of the same type. Used for a number of purposes where compilation
		/// may change depending on context.
		/// </summary>
		private readonly struct ConstOrLocal<T> {

			public readonly bool isConst;

			public readonly T? constValue;

			public readonly LocalBuilder? localValue;

			public ConstOrLocal(T constant) {
				Unsafe.SkipInit(out this);
				isConst = true;
				constValue = constant;
				localValue = null;
			}

			public ConstOrLocal(LocalBuilder local) {
				Unsafe.SkipInit(out this);
				if (local.LocalType != typeof(T)) throw new ArgumentException($"The type of the local variable must be {typeof(T)}.");
				isConst = false;
				constValue = default;
				localValue = local;
			}

			/// <summary>
			/// Emits IL which loads this value.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			public readonly void EmitLoad(ILGenerator il) {
				if (localValue != null) {
					il.Emit(OpCodes.Ldloc, localValue);
				} else {
					if (typeof(T) == typeof(int)) {
						il.Emit(OpCodes.Ldc_I4, (int)(object)constValue!);
					} else if (typeof(T) == typeof(string)) {
						il.Emit(OpCodes.Ldstr, (string)(object)constValue!);
					} else {
						throw new NotImplementedException("This type is not implemented. Only strings and ints are implemented.");
					}
				}
			}

			public static implicit operator ConstOrLocal<T>(T value) => new ConstOrLocal<T>(value);
			public static implicit operator ConstOrLocal<T>(LocalBuilder local) => new ConstOrLocal<T>(local);

		}


		/// <summary>
		/// Contains the utilities pertanent to type checking from Luau to C#.
		/// </summary>
		private static class TypeHelpers {

			/// <summary>
			/// This method assembles and emits the IL instructions which check the Luau value at the provided <paramref name="luauStackIndex"/>.
			/// Provided with context in the <paramref name="typeMeta"/>, this will attempt to set the <paramref name="convertedValueStorageLocal"/>
			/// local variable to the equivalent C# representation of the value on the Luau stack, or raise a Luau error indicating the types
			/// mismatch or are not compatible.
			/// <para/>
			/// <strong>Stack modification notice:</strong> This makes no modifications to the C# stack before and after it is called.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="stateLocal">The <see cref="LocalBuilder"/> holding the <see cref="LuauState"/> being executed.</param>
			/// <param name="convertedValueStorageLocal">The <see cref="LocalBuilder"/> which stores the equivalent C# value. Can be null to leave the value on the stack.</param>
			/// <param name="typeMeta">The resolved type from the type of <paramref name="convertedValueStorageLocal"/>, if it's a generic type or is nullable.</param>
			/// <param name="parameterDefaultValue">The default value of the parameter if it has one in the C# method signature.</param>
			/// <param name="parameterName">The name of the parameter or local which is storing this value, used when raising type mismatch errors.</param>
			/// <param name="luauStackIndex">The index of the Luau value to read from the stack. Can either be an integer value for a constant stack index, or a local variable for a varying one.</param>
			internal static void EmitLuauToCSharpConversion(ILGenerator il, LocalBuilder stateLocal, LocalBuilder convertedValueStorageLocal, TypeMetadata typeMeta, object? parameterDefaultValue, ConstOrLocal<string> parameterName, ConstOrLocal<int> luauStackIndex) {
				// So first, the C# type and some context about it:
				Label endSubroutine = il.DefineLabel();

				// Begin with reading the Luau type from the value on the stack.
				LocalBuilder stackValueType = il.GetSharedNamedLocal(typeof(LuauType), "currentLuauStackValueType");
				il.Emit(OpCodes.Ldloc, stateLocal);
				luauStackIndex.EmitLoad(il);
				il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
				il.Emit(OpCodes.Stloc, stackValueType);

				bool isPrimitiveIntegerType = IsPrimitiveIntegerType(typeMeta.ResolvedType, out OpCode? conversionToType);
				if (isPrimitiveIntegerType || IsPrimitiveFloatType(typeMeta.ResolvedType, out conversionToType)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.Number, LuauType.Integer]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, isPrimitiveIntegerType ? LUAU_STATE_TO_INTEGER : LUAU_STATE_TO_NUMBER);

					if (conversionToType != null) il.Emit(conversionToType.Value);
					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else if (typeMeta.ResolvedType == typeof(string) || typeMeta.ResolvedType == typeof(Godot.StringName)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.String]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_STRING);
					if (typeMeta.ResolvedType == typeof(Godot.StringName)) {
						il.Emit(OpCodes.Newobj, CTOR_STRINGNAME_FROM_STRING);
					}

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else if (typeMeta.ResolvedType == typeof(bool)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.Boolean]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_BOOLEAN);

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else if (typeMeta.ResolvedType == typeof(LuauFunctionHandle)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.Function]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_FUNCTION);

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else if (typeMeta.ResolvedType == typeof(LuauTableHandle)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.Table]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_TABLE);

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else if (typeMeta.ResolvedType == typeof(Vector2) || typeMeta.ResolvedType == typeof(Vector3) || typeMeta.ResolvedType == typeof(Vector4) || typeMeta.ResolvedType == typeof(Vector128<float>)) {
					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[LuauType.Vector]
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_VECTOR);
					if (typeMeta.ResolvedType == typeof(Vector3)) {
						il.Emit(OpCodes.Call, AS_VECTOR3);
					} else if (typeMeta.ResolvedType == typeof(Vector2)) {
						il.Emit(OpCodes.Call, AS_VECTOR2);
					} else if (typeMeta.ResolvedType == typeof(Vector128<float>)) {
						il.Emit(OpCodes.Call, AS_VECTOR128F);
					}

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				} else {
					if (!LuauTypeToIDBinding.HasTypeID(typeMeta.ResolvedType)) {
						throw new NotSupportedException($"Illegal attempt to create a Luau to C# converter for unsupported type {typeMeta.ResolvedType}");
					}

					// The complicated one.
					LuauType correctUDType = typeMeta.ResolvedType.IsEnum ? LuauType.LightUserdata : LuauType.Userdata;
					bool isExtendable = !typeMeta.ResolvedType.IsValueType && !typeMeta.ResolvedType.IsSealed;

					EmitAutomaticInitialValueCheck(
						il,
						stateLocal,
						convertedValueStorageLocal,
						stackValueType,
						typeMeta,
						luauStackIndex,
						parameterName,
						parameterDefaultValue,
						endSubroutine,
						[correctUDType],
						typeMeta.ResolvedType.Name
					);

					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					il.Emit(OpCodes.Call, LUAU_STATE_GET_CLASS_VALUE_TYPE);
					il.Emit(OpCodes.Stloc, stackValueType); // REMEMBER: STACK VALUE TYPE OVERRIDDEN WITH UTILITY RETURN

					// As a reminder...
					// None: It's a (light)userdata, but that's all. It's not a known type.
					// Table: A static type itself was passed.
					// (Light)Userdata: An instance of a type was passed.
					// Other: The LuauType was not a table or (light)userdata in the first place. (We won't have this result due to the filter above!)
					il.Emit(OpCodes.Ldloc, stackValueType);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.None);
					Label testForStaticType = il.EmitJump(OpCodes.Bne_Un);
					GeneralUtilities.EmitInvalidTypeError(il, stateLocal, typeMeta.ResolvedType.Name, luauStackIndex, parameterName, isExtendable);

					// Test to see if we passed in the static type itself rather than a value or instance of that type.
					il.MarkLabel(testForStaticType);
					il.Emit(OpCodes.Ldloc, stackValueType);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
					Label testForInstanceType = il.EmitJump(OpCodes.Bne_Un);
					// This has some custom message logic:
					string instancePrefix = typeMeta.ResolvedType.IsEnum ? "a value from " : "an instance of ";
					GeneralUtilities.EmitInvalidTypeError(il, stateLocal, instancePrefix + typeMeta.ResolvedType.Name, luauStackIndex, parameterName, isExtendable, $"the static class declaration of {typeMeta.ResolvedType}");

					// Test to see if we passed in the correct class
					// n.b. IT IS NOT POSSIBLE to pass in the wrong kind of userdata (i.e. light in place of standard or standard in place of light).
					// Likewise, it is not possible for a non-(light)userdata type to make it this far into the code.
					// At this point, we have a valid class. The question now is if it's the *right* class.

					// Null was already handled.
					il.MarkLabel(testForInstanceType);
					il.Emit(OpCodes.Ldloc, stateLocal);
					luauStackIndex.EmitLoad(il);
					if (typeMeta.ResolvedType.IsEnum) {
						il.Emit(OpCodes.Call, LUAU_STATE_GET_LIGHT_USERDATA_TAG);
						il.Emit(OpCodes.Ldc_I4, typeMeta.TypeTag);
						Label isMatchedTypeID = il.EmitJump(OpCodes.Beq);

						GeneralUtilities.EmitInvalidTypeError(il, stateLocal, typeMeta.ResolvedType.Name, luauStackIndex, parameterName, isExtendable);

						il.MarkLabel(isMatchedTypeID);
						il.Emit(OpCodes.Ldloc, stateLocal);
						luauStackIndex.EmitLoad(il);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_ENUM.MakeGenericMethod(typeMeta.ResolvedType));

					} else {
						il.Emit(OpCodes.Call, LUAU_STATE_TO_MANAGED.MakeGenericMethod(typeMeta.ResolvedType));
						il.Emit(OpCodes.Dup);
						Label isNotNull = il.EmitJump(OpCodes.Brtrue); // brtrue checks null since null is 0. This is documented.

						il.Emit(OpCodes.Pop);
						GeneralUtilities.EmitInvalidTypeError(il, stateLocal, typeMeta.ResolvedType.Name, luauStackIndex, parameterName, isExtendable);

						il.MarkLabel(isNotNull);
					}
					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);

				}

				il.MarkLabel(endSubroutine);
			}

			/// <summary>
			/// The opposite of <see cref="EmitLuauToCSharpConversion"/>, this method receives some C# value (stored in <paramref name="csValueStorageLocal"/>, 
			/// and whose type information is represented in <paramref name="typeMeta"/>) and then pushes it to the Luau stack. If the type is a <see cref="ValueTuple"/>,
			/// this will push all parameters in the tuple, in order, onto the Luau stack, which allows C# to implement multiple-return functions.
			/// <para/>
			/// <strong>Stack modification notice:</strong> This method will push the number of variables sent to Luau onto the stack. You must follow this method up
			/// with <see cref="OpCodes.Stloc"/> or some other opcode that consumes the value like <see cref="ILGeneratorExtensions.EmitAutoReturn(ILGenerator)"/>.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="stateLocal">The <see cref="LocalBuilder"/> holding the <see cref="LuauState"/> being executed.</param>
			/// <param name="csValueStorageLocal"></param>
			/// <param name="typeMeta">The resolved type from the type of <paramref name="csValueStorageLocal"/>, if it's a generic type or is nullable.</param>
			internal static void EmitCSharpToLuauConversion(ILGenerator il, LocalBuilder stateLocal, LocalBuilder csValueStorageLocal, TypeMetadata typeMeta) {
				Type[] returnTypes = GetTupleTypes(typeMeta.ResolvedType).ToArray();
				for (int index = 0; index < returnTypes.Length; index++) {
					EmitPushToLuauStack(il, stateLocal, csValueStorageLocal, typeMeta, index);
				}
				il.Emit(OpCodes.Ldc_I4, returnTypes.Length);
			}

			/// <summary>
			/// Returns the appropriate value for the default value of a parameter of a given type.
			/// For reference types, this returns <see langword="null"/>.
			/// </summary>
			/// <param name="type"></param>
			/// <returns></returns>
			internal static object? DefaultParameterValueOf(Type type) {
				if (!type.IsValueType) {
					return null;
				} else {
					if (type == typeof(bool)) {
						return default(bool);
					} else if (type == typeof(sbyte)) {
						return default(sbyte);
					} else if (type == typeof(byte)) {
						return default(byte);
					} else if (type == typeof(short)) {
						return default(short);
					} else if (type == typeof(ushort)) {
						return default(ushort);
					} else if (type == typeof(int)) {
						return default(int);
					} else if (type == typeof(uint)) {
						return default(uint);
					} else if (type == typeof(long)) {
						return default(long);
					} else if (type == typeof(ulong)) {
						return default(ulong);
					} else if (type == typeof(float)) {
						return default(float);
					} else if (type == typeof(double)) {
						return default(double);
					} else if (type == typeof(Vector2)) {
						return default(Vector2);
					} else if (type == typeof(Vector3)) {
						return default(Vector3);
					} else if (type == typeof(Vector4)) {
						return default(Vector4);
					} else if (type == typeof(Vector128<float>)) {
						return default(Vector128<float>);
					} else if (type.IsEnum) {
						object? defaultUnderlying = DefaultParameterValueOf(type.GetEnumUnderlyingType());
						// I don't want a boxed enum.
						return defaultUnderlying; //Convert.ChangeType(defaultUnderlying, type);
					} else {
						throw new NotSupportedException($"The type {type} is not supported by Luau so it is not accounted for by this method.");
					}
				}
			}

			/// <summary>
			/// Emits IL that pushes the appropriate value onto the stack representing the default value for
			/// a parameter of the given <paramref name="type"/>.
			/// </summary>
			/// <param name="type"></param>
			/// <returns></returns>
			internal static void EmitDefaultParameterValueOf(ILGenerator il, Type type) {
				if (!type.IsValueType) {
					il.Emit(OpCodes.Ldnull);
				} else {
					if (type == typeof(bool)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(sbyte)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(byte)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(short)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(ushort)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(int)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(uint)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(long)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(ulong)) {
						il.Emit(OpCodes.Ldc_I4_0);
					} else if (type == typeof(float)) {
						il.Emit(OpCodes.Ldc_R4, 0.0f);
					} else if (type == typeof(double)) {
						il.Emit(OpCodes.Ldc_R8, 0.0D);
					} else if (type == typeof(Vector2) || type == typeof(Vector3) || type == typeof(Vector4) || type == typeof(Vector128<float>)) {
						
					} else if (type.IsEnum) {
						EmitDefaultParameterValueOf(il, type.GetEnumUnderlyingType());
					} else {
						throw new NotSupportedException($"The type {type} is not supported by Luau so it is not accounted for by this method.");
					}
				}
			}

			/*
			/// <summary>
			/// Emits the IL that checks the first argument on the call stack for method calls. Depending on the type of the first argument,
			/// this will raise an appropriate error message alerting the user of an incorrect static/instance invocation.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="methodName">The name of the method being called.</param>
			/// <param name="expectingType">The <see cref="Type"/> that should be the first argument on the stack. Can be an enum type.</param>
			/// <param name="isStatic">If true, the type must be static. Otherwise, the first argument must be an instance of the type.</param>
			internal static void EmitFirstArgumentStaticCheck(ILGenerator il, LocalBuilder stateLocal, string methodName, Type expectingType, bool isStatic) {
				LocalBuilder firstArgTypeLocal = il.GetSharedNamedLocal(typeof(LuauType), "firstArgumentType", false);
				Label endOfRoutine = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ldc_I4, isStatic ? 0 : 1); // allowInheritance
				il.Emit(OpCodes.Call, LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE);
				il.Emit(OpCodes.Stloc, firstArgTypeLocal);

				if (isStatic) {
					// For a static method call, we want arg1 to be whatever the first parameter of the method is.
					// If the first argument is the table itself, we did `StaticType:StaticMethod()` (: instead of .)
					// If the first argument is a userdata of this table, we did 'instance:StaticMethod()'
					// If the first argument is 


					// We want a table. If it's a table in this scenario, it's already OK.
					il.Emit(OpCodes.Ldloc, firstArgTypeLocal);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
					il.Emit(OpCodes.Beq, endOfRoutine);

					// Otherwise, an appropriate error must be raised.
					// If there's a userdata or lightuserdata on the stack, we did something:StaticMethod()
					il.Emit(OpCodes.Ldloc, firstArgTypeLocal);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Userdata);
					Label isUserdataOrLight = il.EmitJump(OpCodes.Beq);

					il.Emit(OpCodes.Ldloc, firstArgTypeLocal);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.LightUserdata);
					il.Emit(OpCodes.Beq, isUserdataOrLight);
					Label isGarbageType = il.EmitJump(OpCodes.Br);

					il.MarkLabel(isUserdataOrLight);
					GeneralUtilities.EmitStaticInstanceInvocationError(
						il,
						stateLocal,
						methodName,
						expectingType.Name,
						isStatic,
						false,
						true,
						false
					);

					il.MarkLabel(isGarbageType);
					// If the type is not applicable at all, that's a mixup.
					GeneralUtilities.EmitStaticInstanceInvocationError(
						il,
						stateLocal,
						methodName,
						expectingType.Name,
						isStatic,
						true,
						false,
						false
					);

				} else {

				}

				il.MarkLabel(endOfRoutine);
			}
			*/

			#region Private Stuff

			#region Automation

			/// <summary>
			/// Utility method which allows jumping for multiple valid targets. Returns the label to add which is jumped to when valid.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write the emitted code to.</param>
			/// <param name="typeLocal">The local variable storing Luau type of the value.</param>
			/// <param name="allowedTypes">The list of allowed Luau types that will jump to the returned <see cref="Label"/>.</param>
			/// <returns></returns>
			private static Label JumpIfIsTypes(ILGenerator il, LocalBuilder typeLocal, params ReadOnlySpan<LuauType> allowedTypes) {
				Label typeOK = il.DefineLabel();
				for (int i = 0; i < allowedTypes.Length; i++) {
					il.Emit(OpCodes.Ldloc, typeLocal);
					il.Emit(OpCodes.Ldc_I4, (int)allowedTypes[i]);
					il.Emit(OpCodes.Beq, typeOK);
				}
				return typeOK;
			}

			/// <summary>
			/// A combination of <see cref="JumpIfIsTypes"/>,
			/// <see cref="EmitStoreDefaultParameterValue"/>,
			/// and <see cref="GeneralUtilities.EmitInvalidTypeError"/>.
			/// <para/>
			/// This checks if the type of the value on the Luau stack is one of the <paramref name="allowedTypes"/>, or if the value
			/// on the Luau stack is nil. If the value is nil and the type is supports it (see <see cref="LuauAllowNilAttribute"/>) then
			/// the default value for that parameter will be set and the routine will end there.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write the emitted code to.</param>
			/// <param name="stateLocal">The local variable storing the <see cref="LuauState"/>.</param>
			/// <param name="convertedValueStorage">The local variable storing the value.</param>
			/// <param name="stackValueType">The local variable storing the Luau type.</param>
			/// <param name="typeMeta">Information about the type to determine what conversions may need to be done before storage.</param>
			/// <param name="luauStackIndex">The index of the value being checked on the Luau stack.</param>
			/// <param name="parameterName">The name of the parameter or local variable being stored within, for the error message.</param>
			/// <param name="endSubroutine">A label that jumps to the end of the type check subroutine.</param>
			/// <param name="allowedTypes">The types that are considered valid.</param>
			/// <param name="managedTypeNameOverride">An optional override for the name of the type to display.</param>
			private static void EmitAutomaticInitialValueCheck(ILGenerator il, LocalBuilder stateLocal, LocalBuilder convertedValueStorage, LocalBuilder stackValueType, TypeMetadata typeMeta, ConstOrLocal<int> luauStackIndex, ConstOrLocal<string> parameterName, object? parameterDefaultValue, Label endSubroutine, ReadOnlySpan<LuauType> allowedTypes, string? managedTypeNameOverride = null) {
				Label ok = JumpIfIsTypes(il, stackValueType, allowedTypes);
				EmitStoreDefaultParameterValue(il, stackValueType, convertedValueStorage, typeMeta, parameterDefaultValue, endSubroutine);
				GeneralUtilities.EmitInvalidTypeError(il, stateLocal, managedTypeNameOverride ?? AssembleTypeNameString(allowedTypes, typeMeta.IsNullableStruct), luauStackIndex, parameterName, !convertedValueStorage.LocalType.IsValueType && !convertedValueStorage.LocalType.IsSealed);
				il.MarkLabel(ok);
			}

			#endregion

			#region Value Storage (Luau => C#)

			/// <summary>
			/// Emits IL that, if the type is nullable or has a default parameter value, will check if the Luau value on the stack is nil.
			/// If it is nil, the emitted IL will store either <see langword="default"/> or, when defined, the default value of the C# method parameter.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
			/// <param name="stackValueType">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
			/// <param name="convertedValueStorageLocal">The local variable representing the function parameter.</param>
			/// <param name="typeMeta">Information about the parameter type.</param>
			/// <param name="endSubroutine">The label to the end of the type check subroutine.</param>
			/// <param name="parameterDefaultValue">The default value as present in its method signature, if it has one. <see cref="DBNull.Value"/> if the default value is null, and <see langword="null"/> if there is not a default value.</param>
			private static void EmitStoreDefaultParameterValue(ILGenerator il, LocalBuilder stackValueType, LocalBuilder convertedValueStorageLocal, TypeMetadata typeMeta, object? parameterDefaultValue, Label endSubroutine) {
				if (typeMeta.IsNullableStruct || parameterDefaultValue != null) {
					// We jump to this if the value is not null because we are done type checking, and need to go to the following code,
					// which is RaiseInvalidTypeError by default.
					Label valueNotNull = il.DefineLabel();

					il.Emit(OpCodes.Ldloc, stackValueType);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
					il.Emit(OpCodes.Bne_Un, valueNotNull);

					// Value is nil. Do we have a default?
					if (parameterDefaultValue != DBNull.Value) {

						// Yes, but is that default Nullable<T>?
						if (typeMeta.IsNullableStruct) {
							// Our default value is nullable. We need to get the default value out of the nullable struct.
							// This is hacky and slow, but most convenient to write and understand:
							dynamic defaultValueDyn = parameterDefaultValue!;
							if (defaultValueDyn.HasValue) {
								parameterDefaultValue = defaultValueDyn.Value;
							} else {
								// The nullable has nothing in it. Short circuit to load an empty Nullable<T>
								il.Emit(OpCodes.Ldloca, convertedValueStorageLocal);
								il.Emit(OpCodes.Initobj);
								il.Emit(OpCodes.Br, endSubroutine); // We set thisParameterLocal. Good to go.
								il.MarkLabel(valueNotNull);
								return;
							}
						}

						if (parameterDefaultValue == null) {
							// The default value is null, as in a null literal, not missing.
							il.Emit(OpCodes.Ldnull);

						} else if (parameterDefaultValue is string defaultString) {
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
							il.Emit(OpCodes.Ldloca, convertedValueStorageLocal);
							il.Emit(OpCodes.Initobj, typeMeta.ResolvedType);
							il.Emit(OpCodes.Br, endSubroutine);
							il.MarkLabel(valueNotNull);
							return;
						}
					} else {
						// If we don't have a default value, just initialize it to its null/zero state.
						// This is done in one of two ways, depending on if it's nullable:
						if (typeMeta.ResolvedType.IsValueType) {
							il.Emit(OpCodes.Ldloca, convertedValueStorageLocal);
							il.Emit(OpCodes.Initobj, typeMeta.ResolvedType);
						} else {
							il.Emit(OpCodes.Ldnull);
							il.Emit(OpCodes.Stloc, convertedValueStorageLocal);
						}
						il.Emit(OpCodes.Br, endSubroutine);
						il.MarkLabel(valueNotNull);
						return;
					}

					EmitStoreInVariable(il, convertedValueStorageLocal, typeMeta);
					il.Emit(OpCodes.Br, endSubroutine);
					il.MarkLabel(valueNotNull);
				}
			}

			/// <summary>
			/// Emits IL which performs any necessary conversions (such as to generic type parameters or to <see cref="Nullable{T}"/>) and then
			/// stores the resultant value in the provided local variable.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write the emitted code to.</param>
			/// <param name="convertedValueStorage">The local variable storing the value.</param>
			/// <param name="typeMeta">Information about the type to determine what conversions may need to be done before storage.</param>
			private static void EmitStoreInVariable(ILGenerator il, LocalBuilder convertedValueStorage, TypeMetadata typeMeta) {
				if (typeMeta.GenericCastType != null) {
					il.Emit(OpCodes.Castclass, typeMeta.GenericCastType);
				}
				if (typeMeta.IsNullableStruct) il.Emit(OpCodes.Newobj, typeMeta.ResolvedType.GetConstructor(typeMeta.ResolvedType.GetGenericArguments())!);
				il.Emit(OpCodes.Stloc, convertedValueStorage);
			}

			#endregion

			#region Value Storage (C# => Luau)

			/// <summary>
			/// Pushes one specific value onto the Luau stack. The value may be sampled from a <see cref="ValueTuple"/> by <paramref name="tupleIndex"/> when applicable,
			/// but otherwise the <paramref name="tupleIndex"/> should be zero. 
			/// <para/>
			/// This is a helper method for <see cref="EmitCSharpToLuauConversion"/>.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
			/// <param name="genericTypeArguments">The generic arguments of the type which contains the method, if it has any.</param>
			/// <param name="genericMethodArguments">The generic arguments of the method, if it has any.</param>
			/// <param name="csValueStorageLocal">The local variable for the return type.</param>
			/// <param name="tupleIndex">The index of the value within the tuple, or 0 if it's not a tuple. This can be greater than or equal to 8 for convenience.</param>
			private static void EmitPushToLuauStack(ILGenerator il, LocalBuilder stateLocal, LocalBuilder csValueStorageLocal, TypeMetadata typeMeta, int tupleIndex) {
				il.Emit(OpCodes.Ldloc, stateLocal);
				Type currentReturnValueType = EmitLoadTupleField(il, csValueStorageLocal, typeMeta.ResolvedType, tupleIndex);

				// This works regardless of if it's a tuple.
				// The tuple field is on the stack right now.
				if (IsPrimitiveIntegerType(currentReturnValueType, out _)) {
					// Pushing to Luau requires int64
					if (currentReturnValueType != typeof(long)) {
						il.Emit(OpCodes.Conv_I8);
					}
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_INTEGER);

				} else if (IsPrimitiveFloatType(currentReturnValueType, out _)) {
					// Pushing to Luau requires double
					if (currentReturnValueType != typeof(double)) {
						il.Emit(OpCodes.Conv_R8);
					}
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_NUMBER);

				} else if (currentReturnValueType == typeof(bool)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_BOOLEAN);

				} else if (currentReturnValueType == typeof(string)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);

				} else if (currentReturnValueType == typeof(Godot.StringName)) {
					il.Emit(OpCodes.Call, STRINGNAME_TO_STRING); // Explicit call of StringName.ToString() specifically, it's a micro-optimization.
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);

				} else if (currentReturnValueType.IsAssignableTo(typeof(Delegate))) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_DELEGATE);

				} else if (currentReturnValueType.IsAssignableTo(typeof(MethodInfo))) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_METHOD_INFO);

				} else if (currentReturnValueType.IsAssignableTo(typeof(ConstructorInfo))) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CONSTRUCTOR_INFO);

				} else if (currentReturnValueType == typeof(LuauFunctionHandle)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_FUNCTION);

				} else if (currentReturnValueType == typeof(LuauTableHandle)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_TABLE);

				} else if (currentReturnValueType == typeof(Vector2)) {
					il.Emit(OpCodes.Call, FROM_VECTOR2_TO_4);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VECTOR4);

				} else if (currentReturnValueType == typeof(Vector3)) {
					il.Emit(OpCodes.Call, FROM_VECTOR3_TO_4);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VECTOR4);

				} else if (currentReturnValueType == typeof(Vector4)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VECTOR4);

				} else if (currentReturnValueType == typeof(Vector128<float>)) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VECTOR128F);

				} else if (currentReturnValueType.IsEnum) {
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_ENUM.MakeGenericMethod(currentReturnValueType));

				} else {
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_MANAGED/*.MakeGenericMethod(currentReturnValueType)*/);
				}
			}

			#endregion

			#region Tuples

			/// <summary>
			/// Emits IL that loads a specific field from a tuple based on index. If the value is not a tuple, this loads the field by value.
			/// Returns the type that the specific field is.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
			/// <param name="tupleLocal">The local variable storing the tuple.</param>
			/// <param name="index">The zero-based index of the value in the tuple.</param>
			/// <returns></returns>
			private static Type EmitLoadTupleField(ILGenerator il, LocalBuilder tupleLocal, Type resolvedTupleType, int index) {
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
				int size = GetTupleSize(resolvedTupleType);

				if (size == 0) {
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
					size = GetTupleSize(currentBrowsingTuple);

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

			/// <summary>
			/// Provided with the generic definition of a <see cref="ValueTuple"/> type, this returns the number of generic arguments it has.
			/// </summary>
			/// <param name="tupleType"></param>
			/// <returns></returns>
			private static int GetTupleSize(Type tupleType) {
				if (tupleType.IsConstructedGenericType) {
					tupleType = tupleType.GetGenericTypeDefinition();
				}

				if (tupleType == typeof(ValueTuple<>)) {
					return 1;
				} else if (tupleType == typeof(ValueTuple<,>)) {
					return 2;
				} else if (tupleType == typeof(ValueTuple<,,>)) {
					return 3;
				} else if (tupleType == typeof(ValueTuple<,,,>)) {
					return 4;
				} else if (tupleType == typeof(ValueTuple<,,,,>)) {
					return 5;
				} else if (tupleType == typeof(ValueTuple<,,,,,>)) {
					return 6;
				} else if (tupleType == typeof(ValueTuple<,,,,,,>)) {
					return 7;
				} else if (tupleType == typeof(ValueTuple<,,,,,,,>)) {
					return 8;
				}
				return 0;
			}



			/// <summary>
			/// Extracts all types within a <see cref="ValueTuple"/> in order from first to last type argument.
			/// If a type argument is itself a <see cref="ValueTuple"/>, this will recurse into it.
			/// </summary>
			/// <param name="constructedTuple"></param>
			/// <returns></returns>
			private static IEnumerable<Type> GetTupleTypes(Type constructedTuple) {
				if (constructedTuple.IsConstructedGenericType) {
					Type genericDef = constructedTuple.GetGenericTypeDefinition();
					if (genericDef == typeof(ValueTuple<>)
						|| genericDef == typeof(ValueTuple<,>)
						|| genericDef == typeof(ValueTuple<,,>)
						|| genericDef == typeof(ValueTuple<,,,>)
						|| genericDef == typeof(ValueTuple<,,,,>)
						|| genericDef == typeof(ValueTuple<,,,,,>)
						|| genericDef == typeof(ValueTuple<,,,,,,>)
						|| genericDef == typeof(ValueTuple<,,,,,,,>)) {
						foreach (Type arg in constructedTuple.GetGenericArguments()) {
							foreach (Type inner in GetTupleTypes(arg)) {
								// Just in case it's a tuple larger than 8 items.
								yield return inner;
							}
						}
						yield break;
					}
				}
				yield return constructedTuple;
			}

			#endregion

			#region Type Identification

			/// <summary>
			/// Returns <see langword="true"/> if the provided <paramref name="type"/> is a primitive integer type.
			/// </summary>
			/// <param name="type">The type to check.</param>
			/// <param name="conversionToType">The IL opcode that will convert a 64 bit signed integer (as returned by Luau) into the proper type to store. Null if the type is <see cref="long"/>, the native type of Luau integers.</param>
			/// <returns></returns>
			private static bool IsPrimitiveIntegerType(Type type, out OpCode? conversionToType) {
				if (type == typeof(sbyte)) {
					conversionToType = OpCodes.Conv_I1;
					return true;

				} else if (type == typeof(byte)) {
					conversionToType = OpCodes.Conv_U1;
					return true;

				} else if (type == typeof(short)) {
					conversionToType = OpCodes.Conv_I2;
					return true;

				} else if (type == typeof(ushort)) {
					conversionToType = OpCodes.Conv_U2;
					return true;

				} else if (type == typeof(int)) {
					conversionToType = OpCodes.Conv_I4;
					return true;

				} else if (type == typeof(uint)) {
					conversionToType = OpCodes.Conv_U4;
					return true;

				} else if (type == typeof(long)) {
					conversionToType = null;
					return true;

				} else if (type == typeof(ulong)) {
					conversionToType = OpCodes.Conv_U8;
					return true;

				} else if (type == typeof(ssize_t)) {
					conversionToType = OpCodes.Conv_I;
					return true;

				} else if (type == typeof(size_t)) {
					conversionToType = OpCodes.Conv_U;
					return true;

				}

				conversionToType = default;
				return false;
			}

			/// <summary>
			/// Returns <see langword="true"/> if the provided <paramref name="type"/> is <see cref="float"/> or <see cref="double"/>
			/// </summary>
			/// <param name="type">The type to check.</param>
			/// <param name="conversionToType">The IL opcode that will convert a 64 bit double precision float (as returned by Luau) into the proper type to store. Null if the type is <see cref="double"/>, the native type of Luau numbers.</param>
			/// <returns></returns>
			private static bool IsPrimitiveFloatType(Type type, out OpCode? conversionToType) {
				// TODO: Support Half?
				if (type == typeof(float)) {
					conversionToType = OpCodes.Conv_R4;
					return true;

				} else if (type == typeof(double)) {
					conversionToType = null;
					return true;

				}

				conversionToType = default;
				return false;
			}

			#endregion

			/// <summary>
			/// Provided with a list of allowed types, this assembles a compound type name in the same syntax as Luau's type annotations,
			/// for instance passing <see cref="LuauType.Number"/>, <see cref="LuauType.String"/>, and setting <paramref name="nullable"/> to <see langword="true"/>
			/// will have the output <c>(number | string)?</c>.
			/// </summary>
			/// <param name="allowedTypes">All allowed types.</param>
			/// <param name="nullable">If true, the type union (or type, if it's just one) is nullable.</param>
			/// <returns></returns>
			/// <exception cref="InvalidOperationException"></exception>
			private static string AssembleTypeNameString(ReadOnlySpan<LuauType> allowedTypes, bool nullable) {
				int length = allowedTypes.Length;
				if (length == 0) throw new InvalidOperationException("Must have at least one allowed type.");
				StringBuilder sb = new StringBuilder();
				if (length > 1) sb.Append('(');
				bool didNumberAlready = false;
				bool didUserdataAlready = false;
				for (int i = 0; i < length; i++) {
					LuauType type = allowedTypes[i];
					if (type is LuauType.Number or LuauType.Integer) {
						if (didNumberAlready) continue;
						didNumberAlready = true;
					}
					if (type is LuauType.Userdata or LuauType.LightUserdata) {
						if (didUserdataAlready) continue;
						didUserdataAlready = true;
					}
					sb.Append(type.ToString().ToLower());
					if (i < (length - 1)) {
						sb.Append(" | ");
					}
				}
				if (length > 1) sb.Append(')');
				if (nullable) sb.Append('?');
				return sb.ToString();
			}

			#endregion
		}

	}
}
