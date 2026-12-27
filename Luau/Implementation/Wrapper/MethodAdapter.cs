using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using Luau.API;
using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation.Wrapper.IL;
using Luau.Implementation.Wrapper.IL.ExtensionTypeSystem;
using Luau.Native;

namespace Luau.Implementation.Wrapper {

	/// <summary>
	/// This type is responsible for dynamically generating adapters which permit C# methods to be called from Luau.
	/// </summary>
	internal static class MethodAdapter {

		private static readonly Dictionary<int, LuauCFunction> CACHE = [];
		private static readonly Dictionary<int, LuauCFunction> NONVIRTUAL_CACHE = [];


		/// <summary>
		/// Wraps the provided member into a newly compiled delegate which can be passed directly to Luau, to allowing invoking C# code from the VM.
		/// Calling this more than once will try to pull from a cache.
		/// <para/>
		/// <strong>Note for <see cref="Delegate"/> arguments:</strong> Instance delegates are valid, but note that the returned adapter is implemented
		/// statically (meaning you can reuse an instance delegate even across other instances, as it is transformed into a static method where the first
		/// parameter is the target type, not an instance method).
		/// </summary>
		/// <returns></returns>
		public static LuauCFunction MakeAdapter(Delegate @delegate) => MakeAdapter(@delegate.Method);

		/// <summary>
		/// The same as <see cref="MakeAdapter(MethodInfo)"/> but this <strong>explicitly</strong> calls the provided <paramref name="method"/>.
		/// It is intended for use by the custom Luau type extender system.
		/// </summary>
		/// <param name="method"></param>
		/// <returns></returns>
		internal static LuauCFunction MakeNonvirtualAdapter(MethodInfo method) {
			if (NONVIRTUAL_CACHE.TryGetValue(method.MetadataToken, out LuauCFunction? existing)) {
				return existing;
			}
			if (method.DeclaringType!.IsGenericTypeDefinition) {
				throw new NotSupportedException("Invalid attempt to use a generic type with unspecified type parameters. Consider using :MakeGenericType(...) first.");
			}
			if (method.IsGenericMethodDefinition) {
				bool hasUndefinedGenericTypeParams = method.GetGenericArguments().Any(static g => g.IsGenericTypeParameter);
				bool hasUndefinedGenericMethodParams = method.GetGenericArguments().Any(static g => g.IsGenericMethodParameter);
				if (hasUndefinedGenericMethodParams) {
					// This is always a failure either way.
					throw new NotSupportedException("This method has unspecified generic method parameters.");
				} else if (hasUndefinedGenericTypeParams) {
					throw new NotSupportedException("This method belongs to a generic type which has unspecified generic type parameters. If you loaded this type, try using type:MakeGenericType(...) first, then call this method.");
				}
			}

			(DynamicMethod dyn, MethodBuilder? builder) = LuauStateILUtilities.MakeLuauStateMethods(DYNAMIC_TYPE, $"{method.DeclaringType!.FullName}::{method.Name} MD[0x{method.MetadataToken:X8}] NONVIRTUAL");
			List<ParameterInfo> parameters = method.GetParameters().ToList();
			if (!method.IsStatic) {
				parameters.Insert(0, new ThisParameterInfo(method.DeclaringType));
			}
			CompileAdapter(dyn.GetILGenerator(), method, parameters, true);
			if (builder != null) {
				CompileAdapter(builder.GetILGenerator(), method, parameters, true);
			}
			try {
				LuauCFunction result = NONVIRTUAL_CACHE[method.MetadataToken] = dyn.CreateDelegate<LuauCFunction>();
				DynamicMethodCleaner.DestroyILGenerator(dyn);
				return result;
			} catch {
#if GENERATE_DEBUGGING_ASSEMBLY
				_ = DYNAMIC_TYPE.CreateType();
				DYNAMIC_ASSEMBLY.Save("./debug_luau_adapter_assembly.dll");
#endif
				throw;
			}
		}

		/// <inheritdoc cref="MakeAdapter(Delegate)"/>
		public static LuauCFunction MakeAdapter(MethodInfo method) {
			if (CACHE.TryGetValue(method.MetadataToken, out LuauCFunction? existing)) {
				return existing;
			}
			if (method.DeclaringType!.IsGenericTypeDefinition) {
				throw new NotSupportedException("Invalid attempt to use a generic type with unspecified type parameters. Consider using :MakeGenericType(...) first.");
			}
			if (method.IsGenericMethodDefinition) {
				bool hasUndefinedGenericTypeParams = method.GetGenericArguments().Any(static g => g.IsGenericTypeParameter);
				bool hasUndefinedGenericMethodParams = method.GetGenericArguments().Any(static g => g.IsGenericMethodParameter);
				if (hasUndefinedGenericMethodParams) {
					// This is always a failure either way.
					throw new NotSupportedException("This method has unspecified generic method parameters.");
				} else if (hasUndefinedGenericTypeParams) {
					throw new NotSupportedException("This method belongs to a generic type which has unspecified generic type parameters. If you loaded this type, try using type:MakeGenericType(...) first, then call this method.");
				}
			}

			(DynamicMethod dyn, MethodBuilder? builder) = LuauStateILUtilities.MakeLuauStateMethods(DYNAMIC_TYPE, $"{method.DeclaringType!.FullName}::{method.Name} MD[0x{method.MetadataToken:X8}]");
			List<ParameterInfo> parameters = method.GetParameters().ToList();
			if (!method.IsStatic) {
				parameters.Insert(0, new ThisParameterInfo(method.DeclaringType));
			}
			CompileAdapter(dyn.GetILGenerator(), method, parameters, false);
			if (builder != null) {
				CompileAdapter(builder.GetILGenerator(), method, parameters, false);
			}
			try {
				LuauCFunction result = CACHE[method.MetadataToken] = dyn.CreateDelegate<LuauCFunction>();
				DynamicMethodCleaner.DestroyILGenerator(dyn);
				return result;
			} catch {
#if GENERATE_DEBUGGING_ASSEMBLY
				_ = DYNAMIC_TYPE.CreateType();
				DYNAMIC_ASSEMBLY.Save("./debug_luau_adapter_assembly.dll");
#endif
				throw;
			}
		}

		/// <inheritdoc cref="MakeAdapter(Delegate)"/>
		public static LuauCFunction MakeAdapter(ConstructorInfo ctor) {
			if (CACHE.TryGetValue(ctor.MetadataToken, out LuauCFunction? existing)) {
				return existing;
			}
			if (ctor.DeclaringType!.IsGenericTypeDefinition) {
				throw new NotSupportedException("Cannot create a constructor for a generic type definition. From Luau, use type:MakeGenericType(...) first.");
			}

			(DynamicMethod dyn, MethodBuilder? builder) = LuauStateILUtilities.MakeLuauStateMethods(DYNAMIC_TYPE, $"{ctor.DeclaringType!.FullName}::{ctor.DeclaringType!.Name} MD[0x{ctor.MetadataToken:X8}]");
			List<ParameterInfo> parameters = ctor.GetParameters().ToList();
			CompileAdapter(dyn.GetILGenerator(), ctor, parameters, false);
			if (builder != null) {
				CompileAdapter(builder.GetILGenerator(), ctor, parameters, false);
			}
			try {
				return CACHE[ctor.MetadataToken] = dyn.CreateDelegate<LuauCFunction>();
			} catch {
#if GENERATE_DEBUGGING_ASSEMBLY
				_ = DYNAMIC_TYPE.CreateType();
				DYNAMIC_ASSEMBLY.Save("./debug_luau_adapter_assembly.dll");
#endif
				throw;
			}
		}

		/// <summary>
		/// Helper method used by the closure validator which asserts the type stored at the first upvalue
		/// is EXACTLY equal to the type of the "this" argument.
		/// </summary>
		/// <param name="state">The <see cref="LuauState"/> to parse from.</param>
		[StackTraceHidden]
		private static void AssertMatchingType(LuauState state) {
			// First upvalue is a Type
			TypeWrapper? acquisitionType = state.TypeOfUserdata(LuauState.UpvalueIndex(1));
			// First argument is "this".
			TypeWrapper firstArgumentType = state.TypeOfUserdata(1)!;
			if (acquisitionType != null && acquisitionType != firstArgumentType) {
				throw state.EError($"Illegal 'self' parameter (expected {acquisitionType.FullName}, got {firstArgumentType?.FullName ?? "nil"}). Use ':' instead of '.' when calling methods.");
			}
		}

		/// <summary>
		/// Compiles a method call adapter. The generated IL can be applied to a <see cref="DynamicMethod"/> with the same signature
		/// as <see cref="LuauCFunction"/>, which can then be passed into Luau directly.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> for the method.</param>
		/// <param name="methodOrCtor">The method or constructor to call.</param>
		/// <param name="parameters">The parameters that the method accepts. If the method is an instance method, the first parameter should be its "this" parameter.</param>
		/// <param name="forceNotVirtual">If <see langword="true"/>, this forces the method call to not be virtual, which can be used to emulate <c>base.SomeMethod()</c> calls. It is used by the custom type system.</param>
		private static void CompileAdapter(ILGenerator il, MethodBase methodOrCtor, List<ParameterInfo> parameters, bool forceNotVirtual) {
			if (methodOrCtor.DeclaringType == null) throw new NotSupportedException("The method or constructor does not have a declaring type.");

			using (LuauStateILUtilities.LuauMethod(il, out LocalBuilder stateLocal)) {
				LocalBuilder[] parameterLocals = new LocalBuilder[parameters.Count];
				ParameterFlags[] parameterFlags = new ParameterFlags[parameters.Count];

				Type[]? genericTypeArguments = methodOrCtor.DeclaringType.IsConstructedGenericType ? methodOrCtor.DeclaringType.GetGenericArguments() : null;
				Type[]? genericMethodArguments = methodOrCtor.IsConstructedGenericMethod ? methodOrCtor.GetGenericArguments() : null;

				int lastParameterIndex = parameters.Count - 1;
				bool isLastParamVarArgs = false;
				for (int i = 0; i < parameters.Count; i++) {
					ParameterInfo parameter = parameters[i];
					Type type = parameter.ParameterType;

					if (type.IsArray) {
						if ((i != lastParameterIndex) || (i == lastParameterIndex && parameter.GetCustomAttribute<ParamArrayAttribute>() == null)) {
							throw new NotSupportedException($"Parameter '{parameter.Name}' of method {methodOrCtor.Name} (from {methodOrCtor.DeclaringType.FullName}) is an array type. Methods cannot have array parameters, unless the parameter is the last in the method, and is a \"params\" parameter (i.e. params object[] whateverNameHere).");
						}
						isLastParamVarArgs = true;
						parameterFlags[i] |= ParameterFlags.IsVarargs;
					} else if (type.IsByRefLike) {
						if (type.IsConstructedGenericType) {
							Type genDef = type.GetGenericTypeDefinition();
							if (genDef == typeof(Span<>) || genDef == typeof(ReadOnlySpan<>)) {
								throw new NotSupportedException("Span types cannot be used because they are ref structs, which are not supported by Luau.");
							}
						}
						throw new NotSupportedException($"Parameter '{parameter.Name}' of method {methodOrCtor.Name} (from {methodOrCtor.DeclaringType.FullName}) is a ref struct. This is not supported by Luau.");
					} else if (type.IsByRef) {
						throw new NotSupportedException($"Parameter '{parameter.Name}' of method {methodOrCtor.Name} (from {methodOrCtor.DeclaringType.FullName}) is a 'ref', 'in', or 'out' parameter. This is not supported by Luau.");
					}

					if (type.IsGenericTypeParameter) {
						type = genericTypeArguments![type.GenericParameterPosition];
					} else if (type.IsGenericMethodParameter) {
						type = genericMethodArguments![type.GenericParameterPosition];
					}

					LocalBuilder local = parameterLocals[i] = il.DeclareNamedLocal(parameter.ParameterType, parameter.Name ?? $"A_{i}");
					if (parameter.HasDefaultValue) {
						VariableStorageILUtilities.EmitStoreDefaultParameterValue(il, local, parameter.ParameterType, parameter.DefaultValue);
						parameterFlags[i] |= ParameterFlags.HasDefaultValue;
					}
					if (parameter.ParameterType.IsConstructedGenericType && parameter.ParameterType.GetGenericTypeDefinition() == typeof(Nullable<>)) {
						parameterFlags[i] |= ParameterFlags.IsNullable;
					}
					if (parameter is not ThisParameterInfo) {
						bool canBeNil = parameter.GetCustomAttribute<AllowNilAttribute>() != null;
						if (!canBeNil && methodOrCtor is MethodInfo actualMethod && GetPropertyOrEvent(actualMethod) is PropertyInfo property) {
							canBeNil = property.GetCustomAttribute<AllowNilAttribute>() != null;
						}
						if (parameter.GetCustomAttribute<AllowNilAttribute>() != null) {
							parameterFlags[i] |= ParameterFlags.HasAllowNilAttribute;
						}
					}
				}

				LocalBuilder stackTop = il.DeclareNamedLocal(typeof(int), "top");
				LocalBuilder loadedType = il.DeclareNamedLocal(typeof(LuauType), "type");

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_GET_TOP);
				il.Emit(OpCodes.Stloc, stackTop);

				for (int i = 0; i < parameters.Count; i++) {
					ParameterInfo parameter = parameters[i];
					bool isThisParameter = i == 0 && !methodOrCtor.IsStatic && methodOrCtor is not ConstructorInfo;
					string? parameterName = parameter.Name;
					if (string.IsNullOrWhiteSpace(parameterName)) parameterName = null;
					parameterName = isThisParameter ? "this" : parameter.Name ?? $"A_{i}";

					// Can't use ToObjectOrError as it will raise the traditional invalid type parameter error.
					// When we call with nothing i.e something.Method() it works fine, but if we have an argument,
					// like something.Method(123), this special code path needs to run *before* we try to read the arg.
					if (isThisParameter) {
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
						il.Emit(OpCodes.Stloc, loadedType);

						Label isUserdata = il.DefineLabel();
						il.Emit(OpCodes.Ldloc, loadedType);
						il.Emit(OpCodes.Ldc_I4, (int)LuauType.Userdata);
						il.Emit(OpCodes.Beq, isUserdata);
						il.Emit(OpCodes.Ldloc, loadedType);
						il.Emit(OpCodes.Ldc_I4, (int)LuauType.LightUserdata);
						il.Emit(OpCodes.Beq, isUserdata);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, $"Method must be called using a ':', not a '.', like 'something:Method()', not 'something.Method()'");
						il.Emit(OpCodes.Call, LUAU_E_ERROR);
						il.Emit(OpCodes.Throw);

						il.MarkLabel(isUserdata);
					}

					if (i == lastParameterIndex && isLastParamVarArgs) {
						// Push the first Luau stack index allll the way back here. We use it at the end.
						LocalBuilder length = il.DeclareNamedLocal(typeof(int), "length");
						il.Emit(OpCodes.Ldloc, stackTop);
						il.Emit(OpCodes.Ldc_I4, i); 
						// ^ Don't do i + 1 even though that is the start index.
						// stackTop is inclusive, so we would add 1 to the result anyway.
						// By removing 1 from the subtracted amount, we do the same thing without putting an extra addition.
						il.Emit(OpCodes.Sub);
						il.Emit(OpCodes.Stloc, length);
						il.Emit(OpCodes.Ldloc, length);
						il.Emit(OpCodes.Ldc_I4_0);
						Label acceptableLength = il.EmitJump(OpCodes.Bge);
						il.Emit(OpCodes.Ldc_I4_0);
						il.Emit(OpCodes.Stloc, length);

						il.MarkLabel(acceptableLength);
						il.Emit(OpCodes.Ldloc, length);
						il.Emit(OpCodes.Ldc_I4_0);
						Label isNonzero = il.EmitJump(OpCodes.Bne_Un);
						il.Emit(OpCodes.Call, ARRAY_EMPTY.MakeGenericMethod(parameter.ParameterType.GetElementType()!));
						il.Emit(OpCodes.Stloc, parameterLocals[i]);
						Label end = il.EmitJump(OpCodes.Br);
						
						il.MarkLabel(isNonzero);
						il.Emit(OpCodes.Ldtoken, parameter.ParameterType);
						il.EmitCallStaticDelegate(Type.GetTypeFromHandle);
						il.Emit(OpCodes.Ldloc, length);
						il.Emit(OpCodes.Call, ARRAY_FROM_ARRAY_TYPE);

						// Slight detour:
						il.Emit(OpCodes.Castclass, parameter.ParameterType);
						il.Emit(OpCodes.Stloc, parameterLocals[i]);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, parameterName + "...");
						il.Emit(OpCodes.Ldc_I4, i + 1); // Yes it's safe to go above the top of the stack. See: LuauType.None
						il.Emit(OpCodes.Ldloc, parameterLocals[i]);
						il.Emit(OpCodes.Ldc_I4_1); // checkedArithmetic
						il.Emit(OpCodes.Call, LUAU_STATE_TO_MANY_OBJECTS_ARRAY_OR_ERROR);
						
						il.MarkLabel(end);
					} else {
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, parameterName);
						il.Emit(OpCodes.Ldc_I4, i + 1); // Yes it's safe to go above the top of the stack. See: LuauType.None
						il.Emit(OpCodes.Ldloca, parameterLocals[i]);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_OBJECT_OR_ERROR.MakeGenericMethod(parameter.ParameterType));
						il.Emit(OpCodes.Stloc, loadedType);
					}

					if (parameterFlags[i] == 0) {
						// Not nullable, no default value, and not AllowNil

						Label isNotNil = il.DefineLabel();
						il.Emit(OpCodes.Ldloc, loadedType);
						il.Emit(OpCodes.Ldc_I4_0);
						il.Emit(OpCodes.Bgt, isNotNil);

						il.Emit(OpCodes.Ldloc, stateLocal);
						if (isThisParameter) {
							il.Emit(OpCodes.Ldstr, $"2 Method must be called using a ':', not a '.', like 'something:Method()', not 'something.Method()'");
						} else {
							il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameter.Name}' (expected {parameter.ParameterType.Name}, got nil).");
						}
						il.Emit(OpCodes.Call, LUAU_E_ERROR);
						il.Emit(OpCodes.Throw);

						il.MarkLabel(isNotNil);
					}
				}



				// Okay, all parameters primed and ready to go.
				// Now we can call.
				if (methodOrCtor is MethodInfo method) {

					// SUPER IMPORTANT SECURITY CHECK:
					// Basically, in Lua:
					//
					// something:Method(...)
					// is the same as
					// something.Method(something, ...)
					//
					// This can be abused:
					// a:Method() -- Pretend this is not restricted.
					// a.Method(b) -- b.Method overrides a.Method and b.Method *IS* restricted in this example.
					// This will be the same as calling b:Method() anyway, despite it being restricted.
					// 
					// To solve this, adapter functions are now pushed as closures with one upvalue. The upvalue is
					// set to the type of the object being __indexed to return the function.
					// Then, we run the following code:
					if (!method.IsStatic) {
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.EmitCallStaticDelegate(AssertMatchingType);
					}
					// Which asserts that the type of the first passed parameter of an instance method (the 'this' type)
					// is EXACTLY EQUAL to the type that the method was resolved on.
					// In cases where a:Method() is used, this contract is always satisfied.
					// But in cases where a.Method(notA) is used, it is always violated.
					// This doubles as a "static invocation" test.

					for (int i = 0; i < parameters.Count; i++) {
						if (i == 0 && !method.IsStatic && !method.IsFinal && !forceNotVirtual) {
							il.Emit(OpCodes.Ldloca, parameterLocals[i]);
						} else {
							il.Emit(OpCodes.Ldloc, parameterLocals[i]);
						}
						ParameterInfo parameter = parameters[i];
						if (parameter.ParameterType.IsGenericTypeParameter || parameter.ParameterType.IsGenericMethodParameter) {
							il.Emit(OpCodes.Castclass, parameter.ParameterType);
						}
					}
					if (method.IsStatic || method.IsFinal || forceNotVirtual) {
						il.Emit(OpCodes.Call, method);
					} else {
						il.Emit(OpCodes.Constrained, parameterLocals[0].LocalType);
						il.Emit(OpCodes.Callvirt, method);
					}

					// If the return type is a tuple, there is a bit of work to do.
					Type returnType = method.ReturnType;
					if (returnType != typeof(void)) {
						LocalBuilder returnValue = il.DeclareNamedLocal(returnType, "result");
						il.Emit(OpCodes.Stloc, returnValue);

						int size = ValueTupleAccessor.GetValueTupleSize(returnType);
						if (size != -1) {
							// It's a tuple. Zero size is valid!
							if (size > 0) {
								il.Emit(OpCodes.Ldloc, stateLocal);
								il.Emit(OpCodes.Ldc_I4, size);
								il.Emit(OpCodes.Call, LUAU_STATE_CHECK_STACK);
								Label stackOK = il.EmitJump(OpCodes.Brtrue);

								il.Emit(OpCodes.Ldloc, stateLocal);
								il.Emit(OpCodes.Ldstr, "Stack overflow! Unable to allocate space for return values.");
								il.Emit(OpCodes.Call, LUAU_E_ERROR);
								il.Emit(OpCodes.Throw);

								il.MarkLabel(stackOK);
							}

							for (int i = 0; i < size; i++) {
								il.Emit(OpCodes.Ldloc, stateLocal);
								Type fieldType = TupleILUtilities.EmitLoadTupleField(il, returnValue, returnType, i);
								il.Emit(OpCodes.Ldc_I4_0);
								il.Emit(OpCodes.Call, LUAU_STATE_PUSH.MakeGenericMethod(fieldType));
							}
							il.Emit(OpCodes.Ldc_I4, size);
							il.EmitAutoReturn();
						} else {
							// Type might be an array.
							bool isExtractableEnumerable = returnType.IsAssignableTo(typeof(IEnumerable)) && method.ReturnParameter.GetCustomAttribute<ReturnAsTableAttribute>() != null;
							if (!isExtractableEnumerable && returnType.IsConstructedGenericType) {
								Type genericDef = returnType.GetGenericTypeDefinition();
								isExtractableEnumerable = genericDef == typeof(ImmutableArray<>);
							}

							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Call, LUAU_STATE_CHECK_STACK);
							Label stackOK = il.EmitJump(OpCodes.Brtrue);

							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, "Stack overflow! Unable to allocate space for return values.");
							il.Emit(OpCodes.Call, LUAU_E_ERROR);
							il.Emit(OpCodes.Throw);

							il.MarkLabel(stackOK);

							if (returnType.IsArray) {
								il.Emit(OpCodes.Ldloc, stateLocal);
								il.Emit(OpCodes.Ldloc, returnValue);
								il.Emit(OpCodes.Ldc_I4_1);
								il.Emit(OpCodes.Ldc_I4_0);
								il.Emit(OpCodes.Call, LUAU_STATE_PUSH_ARRAY.MakeGenericMethod(returnType));
							} else if (isExtractableEnumerable) {
								il.Emit(OpCodes.Ldloc, stateLocal);
								il.Emit(OpCodes.Ldloc, returnValue);
								il.Emit(OpCodes.Ldc_I4_1);
								il.Emit(OpCodes.Ldc_I4_0);
								il.Emit(OpCodes.Call, LUAU_STATE_PUSH_IENUMERABLE.MakeGenericMethod(returnType));
							} else {
								il.Emit(OpCodes.Ldloc, stateLocal);
								il.Emit(OpCodes.Ldloc, returnValue);
								il.Emit(OpCodes.Ldc_I4_0);
								il.Emit(OpCodes.Call, LUAU_STATE_PUSH.MakeGenericMethod(returnType));
							}
							il.Emit(OpCodes.Ldc_I4_1);
							il.EmitAutoReturn();
						}
					} else {
						il.Emit(OpCodes.Ldc_I4_0);
						il.EmitAutoReturn();
					}

				} else if (methodOrCtor is ConstructorInfo ctor) {
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_CHECK_STACK);
					Label stackOK = il.EmitJump(OpCodes.Brtrue);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, "Stack overflow! Unable to allocate space for return values.");
					il.Emit(OpCodes.Call, LUAU_E_ERROR);
					il.Emit(OpCodes.Throw);

					il.MarkLabel(stackOK);

					il.Emit(OpCodes.Ldloc, stateLocal);
					for (int i = 0; i < parameters.Count; i++) {
						il.Emit(OpCodes.Ldloc, parameterLocals[i]);
					}
					il.Emit(OpCodes.Newobj, ctor);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH.MakeGenericMethod(methodOrCtor.DeclaringType));
					il.Emit(OpCodes.Ldc_I4_1);
					il.EmitAutoReturn();
				} else {
					throw new NotSupportedException("The method must be either a MethodInfo or ConstructorInfo.");
				}
			}
		}

		#region Required Members

#if GENERATE_DEBUGGING_ASSEMBLY
		private static readonly PersistedAssemblyBuilder DYNAMIC_ASSEMBLY;

		private static readonly ModuleBuilder DYNAMIC_MODULE;

		private static readonly TypeBuilder DYNAMIC_TYPE;

		static MethodAdapter() { 
			DYNAMIC_ASSEMBLY = new PersistedAssemblyBuilder(new AssemblyName("LuauBindingCode"), typeof(object).Assembly);
			DYNAMIC_MODULE = DYNAMIC_ASSEMBLY.DefineDynamicModule("LuauBindingCode");
			DYNAMIC_TYPE = DYNAMIC_MODULE.DefineType("LuauTranslationLayer");
		}
#else

		private static readonly TypeBuilder? DYNAMIC_TYPE = null;
#endif

		private static readonly MethodInfo LUAU_STATE_GET_TOP = typeof(LuauState).GetMethod(nameof(LuauState.GetTop), BindingFlags.Instance | BindingFlags.Public)!;

		private static readonly MethodInfo LUAU_STATE_TO_OBJECT_OR_ERROR = typeof(LuauState).GetMethod(nameof(LuauState.ToObjectOrLuauError), 1, BindingFlags.Public | BindingFlags.Instance, [typeof(string), typeof(int), Type.MakeGenericMethodParameter(0).MakeByRefType(), typeof(bool)])!;

		private static readonly MethodInfo LUAU_STATE_TO_MANY_OBJECTS_ARRAY_OR_ERROR = typeof(LuauState).GetMethod(nameof(LuauState.ToManyObjectsArrayOrError), BindingFlags.Public | BindingFlags.Instance)!;

		private static readonly MethodInfo LUAU_STATE_PUSH = typeof(LuauState).GetMethod(nameof(LuauState.Push), 1, BindingFlags.Public | BindingFlags.Instance, [Type.MakeGenericMethodParameter(0), typeof(bool)])!;

		private static readonly MethodInfo LUAU_STATE_PUSH_ARRAY = typeof(LuauState).GetMethod(nameof(LuauState.PushArray), BindingFlags.Public | BindingFlags.Instance, [typeof(Array), typeof(bool), typeof(bool)])!;

		private static readonly MethodInfo LUAU_STATE_PUSH_IENUMERABLE = typeof(LuauState).GetMethod(nameof(LuauState.PushArray), BindingFlags.Public | BindingFlags.Instance, [typeof(IEnumerable), typeof(bool), typeof(bool)])!;

		private static readonly MethodInfo LUAU_STATE_TYPE_OF = typeof(LuauState).GetMethod(nameof(LuauState.TypeOf), BindingFlags.Public | BindingFlags.Instance)!;

		private static readonly MethodInfo LUAU_STATE_CHECK_STACK = typeof(LuauState).GetMethod(nameof(LuauState.CheckStack), BindingFlags.Public | BindingFlags.Instance)!;

		private static readonly MethodInfo LUAU_E_ERROR = typeof(LuauState).GetMethod(nameof(LuauState.EError), BindingFlags.Public | BindingFlags.Instance, [typeof(string)])!;
		private static readonly MethodInfo NULLABLE_HAS_VALUE = typeof(Nullable<>).GetProperty(nameof(Nullable<>.HasValue), BindingFlags.Public | BindingFlags.Instance)!.GetMethod!;

		private static readonly MethodInfo NULLABLE_LUAUTYPE_HAS_VALUE = typeof(LuauType?).GetProperty(nameof(Nullable<>.HasValue), BindingFlags.Public | BindingFlags.Instance)!.GetMethod!;
		private static readonly MethodInfo NULLABLE_GET_VALUE = typeof(Nullable<>).GetProperty(nameof(Nullable<>.Value), BindingFlags.Public | BindingFlags.Instance)!.GetMethod!;

		private static readonly MethodInfo NULLABLE_LUAUTYPE_GET_VALUE = typeof(LuauType?).GetProperty(nameof(Nullable<>.Value), BindingFlags.Public | BindingFlags.Instance)!.GetMethod!;

		private static readonly MethodInfo ARRAY_FROM_ARRAY_TYPE = typeof(Array).GetMethod(nameof(Array.CreateInstanceFromArrayType), BindingFlags.Public | BindingFlags.Static, [typeof(Type), typeof(int)])!;
		private static readonly MethodInfo ARRAY_EMPTY = typeof(Array).GetMethod(nameof(Array.Empty), BindingFlags.Public | BindingFlags.Static, [])!;

		private static readonly MethodInfo GET_METHOD_FROM_HANDLE = typeof(MethodBase).GetMethod(nameof(MethodBase.GetMethodFromHandle), BindingFlags.Public | BindingFlags.Static, [typeof(RuntimeMethodHandle)])!;
		#endregion

		/// <summary>
		/// Provided with an <paramref name="accessor"/> method, this will return the <see cref="EventInfo"/> or <see cref="PropertyInfo"/>
		/// it belongs to, or <see langword="null"/> if it does not belong to any event or property.
		/// </summary>
		/// <returns></returns>
		private static MemberInfo? GetPropertyOrEvent(MethodBase accessor) {
			ArgumentNullException.ThrowIfNull(accessor);
			if (accessor.ReflectedType == null) return null;
			foreach (MemberInfo candidate in accessor.ReflectedType.GetMembers(BindingFlags.Public | BindingFlags.NonPublic | (accessor.IsStatic ? BindingFlags.Static : BindingFlags.Instance))) {
				if (candidate is PropertyInfo property) {
					if (property.GetMethod == accessor || property.SetMethod == accessor) return candidate;
				} else if (candidate is EventInfo @event) {
					if (@event.AddMethod == accessor || @event.RemoveMethod == accessor || @event.RaiseMethod == accessor) return candidate;
				}
			}
			return null;
		}

		[Flags]
		private enum ParameterFlags {

			HasDefaultValue = 1 << 0,

			IsNullable = 1 << 1,

			HasAllowNilAttribute = 1 << 2,

			IsVarargs = 1 << 3

		}

	}

	/// <summary>
	/// A dummy <see cref="ParameterInfo"/> for the static representation of instance methods.
	/// </summary>
	file class ThisParameterInfo : ParameterInfo {

		public override string? Name => "self";

		public override Type ParameterType { get; }

		public override bool HasDefaultValue => false;

		public override object? DefaultValue => null;

		public ThisParameterInfo(Type type) {
			ParameterType = type;
		}

	}
}
