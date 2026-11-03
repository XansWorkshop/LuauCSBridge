using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Native;

namespace Luau.Interop.Wrapper {
	partial class MethodCallAdapter {


		private static class GeneratorImplementations {

			#region Individual Methods, Constructors

			/// <summary>
			/// Generates the method adapter for the specific provided <paramref name="method"/> on a class. Adds the method to a registry.
			/// Depending on some static compiler flags, this may also add the method to a generated assembly which can be saved to disk for
			/// verification via <c>ilverify</c>, to assist in debugging.
			/// </summary>
			/// <param name="method">The method to translate into a Luau C Function.</param>
			/// <param name="methodID">A numeric value which is used to store the method ID. This is part of its generated name and is used to find the method from Luau, for debugging.</param>
			/// <param name="hasILError">If set to <see langword="true"/> by this method, the <see cref="DynamicMethod"/> failed to compile due to an <see cref="InvalidProgramException"/>, indicating some mistake was made. This is primarily for development.</param>
			/// <param name="lookup">The temporary lookup binding the method to its generated counterpart.</param>
			internal static AdaptedMethod? GenerateClassMethodAdapter(MethodInfo method, ref int methodID, ref bool hasILError, Dictionary<int, AdaptedMethod> lookup) {
				(DynamicMethod adapter, MethodBuilder? debuggingCopy) = CoreFunctions.MakeLuauStateMethods(method, ref methodID, null);

				Type? declaringType = method.DeclaringType;
				if (declaringType == null) throw new NotSupportedException("The method must be a real method.");

				List<ParameterInfo> parameters = method.GetParameters().ToList();
				if (!method.IsStatic) parameters.Insert(0, new ThisParameterInfo(declaringType));

				List<object?> defaultValues = parameters.Select(static delegate(ParameterInfo parameter) {
					if (parameter is not ThisParameterInfo) {
						if (parameter.GetCustomAttribute<LuauAllowNilAttribute>() != null) {
							return parameter.DefaultValue ?? TypeHelpers.DefaultParameterValueOf(parameter.ParameterType);
						}
						return parameter.DefaultValue;
					} else {
						return null;
					}
				}).ToList();

				Type[]? genericTypeArgs = declaringType.IsGenericType ? declaringType.GetGenericArguments() : null;
				Type[]? genericMethodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;

				ILGenerator adapterIL = adapter.GetILGenerator();
				GenerateMethodBaseAdapterImpl(adapterIL, method, parameters, defaultValues, method.ReturnType, genericTypeArgs, genericMethodArgs);

				if (debuggingCopy != null) {
					ILGenerator debugIL = debuggingCopy.GetILGenerator();
					GenerateMethodBaseAdapterImpl(debugIL, method, parameters, defaultValues, method.ReturnType, genericTypeArgs, genericMethodArgs);
				}

				try {
					return lookup[method.MetadataToken] = new AdaptedMethod {
						Original = method,
						PrettyName = method.Name,
						Adapter = adapter.CreateDelegate<LuauCFunction>()
					};
				} catch (InvalidProgramException) {
					hasILError = true;
					return null;
				}
			}


			/// <summary>
			/// Generates the method adapter for the specific provided <paramref name="ctor"/> on a class. Adds the method to a registry.
			/// Depending on some static compiler flags, this may also add the method to a generated assembly which can be saved to disk for
			/// verification via <c>ilverify</c>, to assist in debugging.
			/// </summary>
			/// <param name="ctor">The constructor to translate into a Luau C Function.</param>
			/// <param name="methodID">A numeric value which is used to store the method ID. This is part of its generated name and is used to find the method from Luau, for debugging.</param>
			/// <param name="hasILError">If set to <see langword="true"/> by this method, the <see cref="DynamicMethod"/> failed to compile due to an <see cref="InvalidProgramException"/>, indicating some mistake was made. This is primarily for development.</param>
			/// <param name="lookup">The temporary lookup binding the constructor to its generated counterpart.</param>
			internal static AdaptedMethod? GenerateClassConstructorAdapter(ConstructorInfo ctor, ref int methodID, ref bool hasILError, Dictionary<int, AdaptedMethod> lookup) {
				(DynamicMethod adapter, MethodBuilder? debuggingCopy) = CoreFunctions.MakeLuauStateMethods(ctor, ref methodID, null);

				Type? declaringType = ctor.DeclaringType;
				if (declaringType == null) throw new NotSupportedException("The method must be a real method.");

				List<ParameterInfo> parameters = ctor.GetParameters().ToList();

				List<object?> defaultValues = parameters.Select(static delegate(ParameterInfo parameter) {
					if (parameter.GetCustomAttribute<LuauAllowNilAttribute>() != null) {
						return parameter.DefaultValue ?? TypeHelpers.DefaultParameterValueOf(parameter.ParameterType);
					}
					return parameter.DefaultValue;
				}).ToList();

				Type[]? genericTypeArgs = declaringType.IsGenericType ? declaringType.GetGenericArguments() : null;

				ILGenerator adapterIL = adapter.GetILGenerator();
				GenerateMethodBaseAdapterImpl(adapterIL, ctor, parameters, defaultValues, declaringType, genericTypeArgs, null);

				if (debuggingCopy != null) {
					ILGenerator debugIL = debuggingCopy.GetILGenerator();
					GenerateMethodBaseAdapterImpl(debugIL, ctor, parameters, defaultValues, declaringType, genericTypeArgs, null);
				}

				try {
					return lookup[ctor.MetadataToken] = new AdaptedMethod {
						Original = ctor,
						PrettyName = declaringType.Name,
						Adapter = adapter.CreateDelegate<LuauCFunction>(),
					};
				} catch (InvalidProgramException) {
					hasILError = true;
					return null;
				}
			}

			/// <summary>
			/// The implementation backing <see cref="GenerateClassMethodAdapter"/> and 
			/// <see cref="GenerateClassConstructorAdapter"/>.
			/// </summary>
			/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
			/// <param name="callable">The actual method being called, either a <see cref="MethodInfo"/> or <see cref="ConstructorInfo"/>.</param>
			/// <param name="parameters">The parameters of this method. If it's an instance method, this may have a virtual <see cref="ThisParameterInfo"/> added to the beginning.</param>
			/// <param name="defaultValues">The default values for the parameters of this method, where defined or asserted to be available due to <see cref="LuauAllowNilAttribute"/>.</param>
			/// <param name="returnType">The return type of this method or constructor.</param>
			/// <param name="genericTypeParameters">If the method is part of a generic type, these are the arguments of the declaring type.</param>
			/// <param name="genericMethodParameters">If the method is generic, these are its type arguments.</param>
			/// <exception cref="NotSupportedException">The <paramref name="callable"/> is not a <see cref="MethodInfo"/> nor a <see cref="ConstructorInfo"/>.</exception>
			private static void GenerateMethodBaseAdapterImpl(ILGenerator il, MethodBase callable, List<ParameterInfo> parameters, List<object?> defaultValues, Type returnType, Type[]? genericTypeParameters, Type[]? genericMethodParameters) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {

					LocalBuilder[] methodCallArgs = new LocalBuilder[parameters.Count];
					for (int paramIndex = 0; paramIndex < parameters.Count; paramIndex++) {
						int luauStackIndex = paramIndex + 1;
						ParameterInfo parameter = parameters[paramIndex];
						Type parameterType = parameter.ParameterType;
						string parameterName = parameter.Name ?? $"A_{paramIndex}";
						object? defaultValue = defaultValues[paramIndex];

						LocalBuilder methodArgLocal = methodCallArgs[paramIndex] = il.DeclareNamedLocal(parameterType, parameterName);

						// FUTURE XAN, VITAL NOTE:
						// We do our static vs. instance call checks in __index, not here.
						// There's no way to tell in here.
						// But in __index, when we query the function itself, we can see what self is to __index.

						// Invoke the Luau => C# conversion for each parameter.
						TypeHelpers.EmitLuauToCSharpConversion(
							il,
							stateLocal,
							methodArgLocal,
							new TypeMetadata(parameterType, genericTypeParameters, genericMethodParameters),
							defaultValue,
							parameterName,
							luauStackIndex
						);
					}

					// At this point, every parameter has been pushed into its local in methodCallArgs
					// They all need to be pushed to the stack.
					for (int paramIndex = 0; paramIndex < parameters.Count; paramIndex++) {
						il.Emit(OpCodes.Ldloc, methodCallArgs[paramIndex]);
					}

					// Now call the method, or invoke the constructor:
					if (callable is MethodInfo info) {
						il.Emit(OpCodes.Call, info);
					} else if (callable is ConstructorInfo ctor) {
						il.Emit(OpCodes.Newobj, ctor);
					} else {
						throw new NotSupportedException($"Invalid MethodBase provided (expected MethodInfo or ConstructorInfo, got {callable.GetType()})");
					}

					if (returnType == typeof(void)) {
						// If it's a void method, return 0 to Luau, indicating no return values.
						il.Emit(OpCodes.Ldc_I4_0);
					} else {
						// Otherwise, make a local variable for the return value, we will need it.
						LocalBuilder returnValue = il.DeclareNamedLocal(returnType, "returnValue");
						il.Emit(OpCodes.Stloc, returnValue);

						// Now invoke the C# => Luau conversion for the return value.
						// Pushes the number of variables pushed to the Luau stack. We just return that.
						TypeHelpers.EmitCSharpToLuauConversion(
							il,
							stateLocal,
							returnValue,
							new TypeMetadata(returnType, genericTypeParameters, genericMethodParameters)
						);
					}

					il.EmitAutoReturn();
				}
			}

			#endregion

			#region Properties, Enumerators

			/// <summary>
			/// Provided with the declaring type, an optional enumerable type (which is the interface of <see cref="IEnumerable{T}"/> that is being implemented into Luau),
			/// and a list of zero or more properties as collected by the <see cref="MetatableBuilder"/>, this will generate the <c>__index</c>, <c>__newindex</c>, and
			/// <c>__iter</c> metamethods for the type.
			/// </summary>
			/// <param name="declaringType">The type which has the properties and/or iterator.</param>
			/// <param name="enumerableType">The interface implementation of <see cref="IEnumerable{T}"/> to expose to Luau.</param>
			/// <param name="properties">The list of properties to expose to Luau.</param>
			/// <returns></returns>
			internal static (AdaptedMethod? index, AdaptedMethod? newindex, AdaptedMethod? tostring, AdaptedMethod? iter) GenerateIndexersAndIterator(Type declaringType, Type? enumerableType, ImmutableArray<MetatableBuilder.PropertyBinding> properties, ImmutableArray<MetatableBuilder.MethodBinding> methods, ref int methodID, ref bool hasILError) {
				if (declaringType.IsEnum) throw new NotSupportedException($"Enums need to use {nameof(GenerateEnumMethods)}.");
				string typeFullName = declaringType.FullName ?? throw new InvalidOperationException("Missing full name from declaring type?");
				TypeMetadata declaringTypeMeta = new TypeMetadata(declaringType);

				string indexName = CoreFunctions.GenerateName(ref methodID, typeFullName, "__index");
				string newindexName = CoreFunctions.GenerateName(ref methodID, typeFullName, "__newindex");
				string tostringName = CoreFunctions.GenerateName(ref methodID, typeFullName, "__tostring");
				//string iterName = CoreFunctions.GenerateName(ref methodID, typeFullName, "__iter");
				// ^ n.b. may need to decrement methodID if __iter isn't used!

				(DynamicMethod indexAdapter, MethodBuilder? indexDebug) = CoreFunctions.MakeLuauStateMethods(indexName);
				(DynamicMethod newindexAdapter, MethodBuilder? newindexDebug) = CoreFunctions.MakeLuauStateMethods(newindexName);
				(DynamicMethod tostringAdapter, MethodBuilder? tostringDebug) = CoreFunctions.MakeLuauStateMethods(tostringName);
				DynamicMethod? iterAdapter = null;

				GenerateIndexImpl(indexAdapter.GetILGenerator(), declaringTypeMeta, properties, methods);
				if (indexDebug != null) {
					GenerateIndexImpl(indexDebug.GetILGenerator(), declaringTypeMeta, properties, methods);
				}

				GenerateNewIndexImpl(newindexAdapter.GetILGenerator(), declaringTypeMeta, properties);
				if (newindexDebug != null) {
					GenerateNewIndexImpl(newindexDebug.GetILGenerator(), declaringTypeMeta, properties);
				}

				ToStringHelpers.EmitUniversalToString(tostringAdapter.GetILGenerator(), declaringTypeMeta.ResolvedType);
				if (tostringDebug != null) {
					ToStringHelpers.EmitUniversalToString(tostringDebug.GetILGenerator(), declaringTypeMeta.ResolvedType);
				}

				if (enumerableType != null) {
					string iterName = CoreFunctions.GenerateName(ref methodID, typeFullName, "__iter");
					(iterAdapter, MethodBuilder? iterDebug) = CoreFunctions.MakeLuauStateMethods(iterName);
					GenerateIterImpl(iterAdapter.GetILGenerator(), declaringTypeMeta, enumerableType);
					if (iterDebug != null) {
						GenerateIterImpl(iterDebug.GetILGenerator(), declaringTypeMeta, enumerableType);
					}
				}

				try {
					AdaptedMethod indexAdapted = new AdaptedMethod {
						Original = null,
						PrettyName = "__index",
						Adapter = indexAdapter.CreateDelegate<LuauCFunction>()
					};
					AdaptedMethod newindexAdapted = new AdaptedMethod {
						Original = null,
						PrettyName = "__newindex",
						Adapter = newindexAdapter.CreateDelegate<LuauCFunction>()
					};
					AdaptedMethod tostringAdapted = new AdaptedMethod {
						Original = null,
						PrettyName = "__tostring",
						Adapter = tostringAdapter.CreateDelegate<LuauCFunction>()
					};
					AdaptedMethod? iterAdapted = null;
					if (iterAdapter != null) {
						iterAdapted = new AdaptedMethod {
							Original = null,
							PrettyName = "__iter",
							Adapter = iterAdapter.CreateDelegate<LuauCFunction>()
						};
					}
					return (indexAdapted, newindexAdapted, tostringAdapted, iterAdapted);
				} catch (InvalidProgramException) {
					hasILError = true;
					return (null, null, null, null);
				}
			}

			private static void GenerateIndexImpl(ILGenerator il, TypeMetadata declaringType, ImmutableArray<MetatableBuilder.PropertyBinding> properties, ImmutableArray<MetatableBuilder.MethodBinding> methods) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					LocalBuilder isStaticAccess = EmitCheckStaticAccess(il, stateLocal, declaringType.TypeTag);

					LocalBuilder desiredPropertyName = il.DeclareNamedLocal(typeof(string), "desiredPropertyName");
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, desiredPropertyName, TypeMetadata.STRING, null, "index", 2);
					EmitShortCircuitMetaAccess(il, stateLocal, desiredPropertyName, declaringType);

					LocalBuilder self = il.DeclareNamedLocal(declaringType.ResolvedType, "self");
					il.Emit(OpCodes.Ldloc, isStaticAccess);
					Label dontSetSelf = il.EmitJump(OpCodes.Brtrue);
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, self, declaringType, null, "self", 1);
					il.MarkLabel(dontSetSelf);

					// Properties first.
					for (int i = 0; i < properties.Length; i++) {
						MetatableBuilder.PropertyBinding property = properties[i];
						if (property.IsNull) continue;

						Label notMatchingName = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyName, property.Name);
						TypeMetadata propertyTypeMetadata = new TypeMetadata(property.Type, declaringType.ResolvedType, null);

						if (property.Getter == null) {
							il.Emit(OpCodes.Ldloc, stateLocal);
							GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, "' is write-only. You can change it, but you cannot see its value.");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.EmitAutoReturn();

						} else {
							LocalBuilder resultStorage = il.GetSharedNamedLocal(propertyTypeMetadata.ResolvedType, "result");

							il.Emit(OpCodes.Ldloc, isStaticAccess);
							if (property.IsStatic) {
								Label correctAccess = il.EmitJump(OpCodes.Brtrue);
								il.Emit(OpCodes.Ldloc, stateLocal);
								GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, $"' is a static property. You must access it from the actual {declaringType.ResolvedType.Name} table itself, not from an instance of this type.");
								il.Emit(OpCodes.Call, ERROR_DEBUG);
								il.EmitAutoReturn();

								il.MarkLabel(correctAccess);
								il.Emit(OpCodes.Call, property.Getter);
							} else {
								Label correctAccess = il.EmitJump(OpCodes.Brfalse);
								il.Emit(OpCodes.Ldloc, stateLocal);
								GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, $"' is an instance property. You must access it from an instance of this type, not from the actual {declaringType.ResolvedType.Name} table itself.");
								il.Emit(OpCodes.Call, ERROR_DEBUG);
								il.EmitAutoReturn();

								il.MarkLabel(correctAccess);
								il.Emit(OpCodes.Ldloca, self);
								il.Emit(OpCodes.Constrained, declaringType.ResolvedType);
								il.Emit(OpCodes.Callvirt, property.Getter);
							}

							il.Emit(OpCodes.Stloc, resultStorage);
							TypeHelpers.EmitCSharpToLuauConversion(il, stateLocal, resultStorage, propertyTypeMetadata);
							il.EmitAutoReturn();
						}

						il.MarkLabel(notMatchingName);
					}

					// Now methods.
					for (int i = 0; i < methods.Length; i++) {
						MetatableBuilder.MethodBinding method = methods[i];
						if (method.IsPropertyAccessor) continue;

						Label notMatchingName = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyName, method.Name);

						if (method.Method != null) {
							il.Emit(OpCodes.Ldloc, isStaticAccess);
						}
						if (method.Method == null || method.Method.IsStatic) {
							Label correctAccess = default;
							if (method.Method != null) {
								correctAccess = il.EmitJump(OpCodes.Brtrue);
								il.Emit(OpCodes.Ldloc, stateLocal);
								GeneralUtilities.EmitManyStrings(il, "Method '", desiredPropertyName, $"' is a static method. You must call it from the actual {declaringType.ResolvedType.Name} table itself, not on an instance of this type.");
								il.Emit(OpCodes.Call, ERROR_DEBUG);
								il.EmitAutoReturn();
							}

							if (method.Method != null) {
								il.MarkLabel(correctAccess);
							}
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Ldstr, method.Name);
							il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
							// ^ The metatable stores everything in C# types.
							Label present = il.EmitJump(OpCodes.Brtrue);
							il.Emit(OpCodes.Ldloc, stateLocal);
							if (method.Method != null) {
								il.Emit(OpCodes.Ldstr, "CRITICAL: Valid static method was not found when indexing C# class?!");
							} else {
								il.Emit(OpCodes.Ldstr, $"CRITICAL: Missing synthetic method {method.Name}?!");
							}
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.EmitAutoReturn();

							il.MarkLabel(present);
						} else {
							Label correctAccess = il.EmitJump(OpCodes.Brfalse);
							il.Emit(OpCodes.Ldloc, stateLocal);
							GeneralUtilities.EmitManyStrings(il, "Method '", desiredPropertyName, $"' is an instance method. You must call it on instance of this type, not from the actual {declaringType.ResolvedType.Name} table itself.");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.EmitAutoReturn();

							il.MarkLabel(correctAccess);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Ldstr, method.Name);
							il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
							// ^ The metatable stores everything in C# types.
							Label present = il.EmitJump(OpCodes.Brtrue);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, "CRITICAL INTERNAL ERROR: Valid instance method was not found when indexing C# class?!");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.EmitAutoReturn();

							il.MarkLabel(present);
						}

						// Return the literal function that was resolved.
						il.Emit(OpCodes.Ldc_I4_1);
						il.EmitAutoReturn();

						il.MarkLabel(notMatchingName);
					}

					// Okay wait!! Inheritance.
					if (declaringType.ResolvedType != typeof(object) && !declaringType.ResolvedType.IsValueType) {
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Ldstr, "__super");
						il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
						Label noBaseType = il.EmitJump(OpCodes.Brfalse);

						// Resolve super table
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_INTEGER);
						il.Emit(OpCodes.Conv_I4);
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Call, LUAU_STATE_POP);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CLASS_METATABLE_FOR_TYPE);

						// Get __index from the super table.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Ldstr, "__index");
						il.Emit(OpCodes.Call, LUAU_STATE_RAW_GET_FIELD);

						// Push the arguments back onto the stack:
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VALUE);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_2);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VALUE);

						// Invoke using call, not pcall. Errors should propagate.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_2);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_CALL);

						// This isn't so bad. If we do the base invocation, we stay in Luau.
						// Even though this function is meant to return a C# value, it only does so if it finds a result.
						// Down here, it asks the parent type purely from within Luau, so no conversion occurs until
						// we actually have the result.

						il.Emit(OpCodes.Ldc_I4_1);
						il.EmitAutoReturn();

						il.MarkLabel(noBaseType);
					}

					GeneralUtilities.EmitRaiseNoSuchMemberError(il, stateLocal, desiredPropertyName, declaringType.ResolvedType, null);
				}
			}

			private static void GenerateNewIndexImpl(ILGenerator il, TypeMetadata declaringType, ImmutableArray<MetatableBuilder.PropertyBinding> properties) {
				using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
					LocalBuilder isStaticAccess = EmitCheckStaticAccess(il, stateLocal, declaringType.TypeTag);

					LocalBuilder desiredPropertyName = il.DeclareNamedLocal(typeof(string), "desiredPropertyName");
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, desiredPropertyName, TypeMetadata.STRING, null, "index", 2);
					EmitShortCircuitMetaAccess(il, stateLocal, desiredPropertyName, declaringType);

					LocalBuilder self = il.DeclareNamedLocal(declaringType.ResolvedType, "self");
					il.Emit(OpCodes.Ldloc, isStaticAccess);
					Label dontSetSelf = il.EmitJump(OpCodes.Brtrue);
					TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, self, declaringType, null, "self", 1);
					il.MarkLabel(dontSetSelf);

					// Properties first.
					for (int i = 0; i < properties.Length; i++) {
						MetatableBuilder.PropertyBinding property = properties[i];
						if (property.IsNull) continue;

						Label notMatchingName = GeneralUtilities.EmitStringNotEqualsJump(il, desiredPropertyName, property.Name);
						TypeMetadata propertyTypeMetadata = new TypeMetadata(property.Type, declaringType.ResolvedType, null);

						if (property.Setter == null) {
							il.Emit(OpCodes.Ldloc, stateLocal);
							GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, "' is read-only. You cannot modify its value.");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.EmitAutoReturn();

						} else {
							LocalBuilder valueStorage = il.GetSharedNamedLocal(propertyTypeMetadata.ResolvedType, "value");
							TypeHelpers.EmitLuauToCSharpConversion(il, stateLocal, valueStorage, propertyTypeMetadata, null, "value", 3);

							il.Emit(OpCodes.Ldloc, isStaticAccess);
							if (property.IsStatic) {
								Label correctAccess = il.EmitJump(OpCodes.Brtrue);
								il.Emit(OpCodes.Ldloc, stateLocal);
								GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, $"' is a static property. You must access it from the actual {declaringType.ResolvedType.Name} table itself, not from an instance of this type.");
								il.Emit(OpCodes.Call, ERROR_DEBUG);
								il.EmitAutoReturn();

								il.MarkLabel(correctAccess);
								il.Emit(OpCodes.Ldloc, valueStorage);
								il.Emit(OpCodes.Call, property.Setter);
							} else {
								Label correctAccess = il.EmitJump(OpCodes.Brfalse);
								il.Emit(OpCodes.Ldloc, stateLocal);
								GeneralUtilities.EmitManyStrings(il, "Property '", desiredPropertyName, $"' is an instance property. You must access it from an instance of this type, not from the actual {declaringType.ResolvedType.Name} table itself.");
								il.Emit(OpCodes.Call, ERROR_DEBUG);
								il.EmitAutoReturn();

								il.MarkLabel(correctAccess);
								il.Emit(OpCodes.Ldloca, self);
								il.Emit(OpCodes.Ldloc, valueStorage);
								il.Emit(OpCodes.Constrained, declaringType.ResolvedType);
								il.Emit(OpCodes.Callvirt, property.Setter);
							}

							il.Emit(OpCodes.Ldc_I4_0);
							il.EmitAutoReturn();
						}

						il.MarkLabel(notMatchingName);
					}

					// Okay wait!! Inheritance.
					if (declaringType.ResolvedType != typeof(object) && !declaringType.ResolvedType.IsValueType) {
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Ldstr, "__super");
						il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
						Label noBaseType = il.EmitJump(OpCodes.Brfalse);

						// Resolve super table
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_INTEGER);
						il.Emit(OpCodes.Conv_I4);
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Call, LUAU_STATE_POP);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CLASS_METATABLE_FOR_TYPE);

						// Get __newindex from the super table.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_M1);
						il.Emit(OpCodes.Ldstr, "__newindex");
						il.Emit(OpCodes.Call, LUAU_STATE_RAW_GET_FIELD);

						// Push the arguments back onto the stack:
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VALUE);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_2);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VALUE);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_3);
						il.Emit(OpCodes.Call, LUAU_STATE_PUSH_VALUE);

						// Invoke using call, not pcall. Errors should propagate.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_3);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_CALL);

						il.Emit(OpCodes.Ldc_I4_0);
						il.EmitAutoReturn();

						il.MarkLabel(noBaseType);
					}

					GeneralUtilities.EmitRaiseNoSuchMemberError(il, stateLocal, desiredPropertyName, declaringType.ResolvedType, null);
				}
			}

			private static void GenerateIterImpl(ILGenerator il, TypeMetadata declaringType, Type enumerableType) {
				if (declaringType.ResolvedType.IsEnum) {
					IteratorHelpers.EmitCompleteEnumIterMetamethod(il, declaringType);
				} else {
					IteratorHelpers.EmitCompleteIterMetamethod(il, declaringType, enumerableType);
				}
			}

			private static LocalBuilder EmitCheckStaticAccess(ILGenerator il, LocalBuilder stateLocal, int typeTag) {
				LocalBuilder isStaticAccess = il.DeclareNamedLocal(typeof(bool), "isStaticAccess");
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1); // Stack location
				il.Emit(OpCodes.Ldc_I4, typeTag);
				il.Emit(OpCodes.Ldc_I4_0); // Do not allow inheritance. Static bindings must be exact.
				il.Emit(OpCodes.Call, LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table); // Only emits table if the type is a match.
				il.Emit(OpCodes.Ceq);
				il.Emit(OpCodes.Stloc, isStaticAccess);
				return isStaticAccess;
			}

			/// <summary>
			/// Emits IL that short-circuits attempts to access properties starting with "__".
			/// </summary>
			/// <param name="il"></param>
			/// <param name="stateLocal"></param>
			private static void EmitShortCircuitMetaAccess(ILGenerator il, LocalBuilder stateLocal, LocalBuilder desiredPropertyName, TypeMetadata declaringType) {
				// PROTECTION: Prevent acccessing meta-stuff.
				il.Emit(OpCodes.Ldloc, desiredPropertyName);
				il.Emit(OpCodes.Ldstr, "__");
				il.Emit(OpCodes.Call, STRING_STARTS_WITH);
				Label isNotMeta = il.EmitJump(OpCodes.Brfalse);
				// If we tried indexing a property with a name that starts with double underscores, just fail as if we indexed a garbage name.
				GeneralUtilities.EmitRaiseNoSuchMemberError(il, stateLocal, desiredPropertyName, declaringType.ResolvedType, null);

				il.MarkLabel(isNotMeta);
			}

			#endregion

			#region Enums

			/// <summary>
			/// Generates every method for an entire enum type. The returned dictionary is key/value pairs based on the name of the method.
			/// </summary>
			/// <param name="enumType">The type definition of the enum.</param>
			/// <param name="hasILError">If set to <see langword="true"/> by this method, the <see cref="DynamicMethod"/> failed to compile due to an <see cref="InvalidProgramException"/>, indicating some mistake was made. This is primarily for development.</param>
			/// <returns></returns>
			internal static OrderedDictionary<string, AdaptedMethod> GenerateEnumMethods(Type enumType, ref int methodID, ref bool hasILError) {
				try {
					LuauCFunction[] orderedResults = EnumMethodHelpers.MakeAllEnumMethods(new TypeMetadata(enumType), ref methodID);
					OrderedDictionary<string, AdaptedMethod> result = [];
					for (int i = 0; i < EnumMethodHelpers.ENUM_METHOD_KIND_NAMES.Length; i++) {
						string name = EnumMethodHelpers.ENUM_METHOD_KIND_NAMES[i];
						result[name] = new AdaptedMethod {
							Original = null,
							PrettyName = name,
							Adapter = orderedResults[i]
						};
					}
					return result;
				} catch (InvalidProgramException) {
					hasILError = true;
					return [];
				}
			}

			#endregion


			/// <summary>
			/// A dummy <see cref="ParameterInfo"/> for the static representation of instance methods.
			/// </summary>
			private sealed class ThisParameterInfo : ParameterInfo {

				public override string? Name => "self";

				public override Type ParameterType { get; }

				public override bool HasDefaultValue => false;

				public override object? DefaultValue => null;

				public ThisParameterInfo(Type type) {
					ParameterType = type;
				}

			}
		}
	}
}
