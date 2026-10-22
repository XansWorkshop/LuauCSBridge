using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;

using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Interop.Debugging;
using Luau.Native;

using StringName = Godot.StringName;
using Variant = Godot.Variant;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// A utility which wraps a C# method call in code that allows Lua to interact with it.
	/// </summary>
	public static class MethodCallAdapter {

		public const bool GENERATED_ASSEMBLY_DEBUGGING = true;
		public const bool LIGHT_USERDATA_IN_USE_FOR_OBJECTS = false;

		private static readonly Dictionary<int, LuauFunction> CACHE = [];
		private static readonly Dictionary<int, (MethodBuilder?, DynamicMethod)> PENDING_CACHE = [];

		private static bool _hasInitialized;

		/// <summary>
		/// A type array containing one element of type <c><see cref="void"/>*</c>
		/// </summary>
		private static readonly Type[] VOIDPTR_TYPE_ARRAY;

		private static readonly PersistedAssemblyBuilder DYNAMIC_ASSEMBLY;

		private static readonly ModuleBuilder DYNAMIC_MODULE;

		private static readonly TypeBuilder DYNAMIC_TYPE;

		#region Constructors

		/// <summary>
		/// A reference to the <see cref="LuauState(void*)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_LUAU_STATE_FROM_PTR;

		/// <summary>
		/// A reference to the <see cref="Godot.StringName(string)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_STRINGNAME_FROM_STRING;

		/// <summary>
		/// A reference to the <see cref="InvalidOperationException(string?)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_INVALID_OPERATION_EXCEPTION;

		/// <summary>
		/// A reference to the <see cref="ArgumentNullException(string)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_ARGUMENT_NULL_EXCEPTION;

		/// <summary>
		/// A reference to the <see cref="ArgumentNullException(string, string)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_ARGUMENT_NULL_EXCEPTION_2;

		/// <summary>
		/// A reference to the <see cref="Nullable{T}(T)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_NULLABLE;

		/// <summary>
		/// A reference to the <see cref="ReadOnlySpan{T}(void*, int)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_READ_ONLY_SPAN_BYTE;

		#endregion

		#region LuauState Methods

		/// <summary>
		/// A reference to the <see cref="LuauState.GetTop()"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_TOP;

		/// <summary>
		/// A reference to the <see cref="LuauState.TypeOf(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TYPE_OF;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToInteger(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_INTEGER;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToNumber(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_NUMBER;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToString(int, bool)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_STRING;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToBoolean(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_BOOLEAN;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToUserdataTagged(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_USERDATA_TAGGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToLightUserdataTagged(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_LIGHT_USERDATA_TAGGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetUserdataTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_USERDATA_TAG;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetLightUserdataTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_LIGHT_USERDATA_TAG;

		/// <summary>
		/// A reference to the <see cref="LuauState.Error(string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_ERROR;

		/// <summary>
		/// A reference to the <see cref="LuauState.ObjLen(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_OBJLEN;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushNumber(double)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_NUMBER;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushInteger(long)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_INTEGER;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushBoolean(bool)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_BOOLEAN;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushString(string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_STRING;

		/// <summary>
		/// A reference to the <see cref="LuauStateExtensions.PushManaged{T}(LuauState, T)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXTENSION_PUSH_MANAGED;

		/// <summary>
		/// A reference to the <see cref="LuauStateExtensions.PushUnmanaged{T}(LuauState, in T)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXTENSION_PUSH_UNMANAGED;

		/// <summary>
		/// A reference to the <see cref="LuauStateExtensions.PushCSFunction(LuauState, Delegate)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXTENSION_PUSH_DELEGATE;

		/// <summary>
		/// A reference to the <see cref="LuauStateExtensions.PushCSFunction(LuauState, MethodInfo)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXTENSION_PUSH_METHOD_INFO;

		/// <summary>
		/// A reference to the <see cref="LuauStateExtensions.PushCSFunction(LuauState, ConstructorInfo)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXTENSION_PUSH_CONSTRUCTOR_INFO;

		#endregion

		#region Other Library Methods

		/// <summary>
		/// A reference to the <see cref="Type.IsAssignableTo(Type?)"/> method.
		/// </summary>
		private static readonly MethodInfo TYPE_IS_ASSIGNABLE_TO;

		/// <summary>
		/// A reference to the <see cref="Type.GetTypeFromHandle(RuntimeTypeHandle)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_TYPE_FROM_HANDLE;

		/// <summary>
		/// A reference to the <see cref="LuauTypeToIDBinding.GetTagByType(Type)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_TAG_BY_TYPE;

		/// <summary>
		/// A reference to the <see cref="LuauTypeToIDBinding.GetTypeByTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_TYPE_BY_TAG;

		/// <summary>
		/// A reference to the <see cref="LuauTypeToIDBinding.GetTypeByTag_NoExcept(int)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_TYPE_BY_TAG_NO_EXCEPTION;

		/// <summary>
		/// A reference to the <see cref="LuauTypeToIDBinding.IsAssignableTo(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo TYPE_ID_IS_ASSIGNABLE_TO;

		/// <summary>
		/// A reference to the <see cref="RuntimeHelpers.IsReferenceOrContainsReferences{T}"/> method.
		/// </summary>
		private static readonly MethodInfo IS_REFERENCE_OR_CONTAINS_REFERENCES;

		/// <summary>
		/// A reference to the <see cref="Unsafe.SizeOf"/> method.
		/// </summary>
		private static readonly MethodInfo SIZE_OF;

		/// <summary>
		/// A reference to the <see cref="Enum.ToString()"/> method.
		/// </summary>
		private static readonly MethodInfo ENUM_TO_STRING;

		/// <summary>
		/// A reference to the <see cref="object.ToString()"/> method.
		/// </summary>
		private static readonly MethodInfo OBJECT_TO_STRING;

		/// <summary>
		/// A reference to the <see cref="string.Concat(string?, string?)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_CONCAT_2;

		/// <summary>
		/// A reference to the <see cref="string.Concat(string?, string?, string?)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_CONCAT_3;

		/// <summary>
		/// A reference to the getter of the <see cref="MemberInfo.Name"/> property.
		/// </summary>
		private static readonly MethodInfo MEMBER_INFO_GET_NAME;

		/// <summary>
		/// A reference to the <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/> method.
		/// </summary>
		private static readonly MethodInfo MEMORY_MARSHAL_READ;

		/// <summary>
		/// A reference to the <see cref="GCHandle.FromIntPtr(nint)"/> method.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_FROM_NINT;

		/// <summary>
		/// A reference to the getter of the <see cref="GCHandle.Target"/> property.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_GET_TARGET;

		/// <summary>
		/// A reference to the getter of the <see cref="GCHandle.IsAllocated"/> property.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_IS_ALLOCATED;

		/// <summary>
		/// The <see cref="ErrorHandler(string)"/> method.
		/// </summary>
		private static readonly MethodInfo ERROR_DEBUG;

		#endregion

		#region Fields

		/// <summary>
		/// A reference to <see cref="UserdataHandle.type"/>
		/// </summary>
		private static readonly FieldInfo USERDATA_HANDLE_TYPE;


		/// <summary>
		/// A reference to <see cref="UserdataHandle.value"/>
		/// </summary>
		private static readonly FieldInfo USERDATA_HANDLE_VALUE;

		/// <summary>
		/// A binding from <see cref="ValueTuple"/> size (1 through 8, index 0 is invalid), and then in that array,
		/// the index of the item (0 through n) i.e. <c>VALUE_TUPLE_FIELD_LOOKUP[2][0]</c> is the field of <see cref="ValueTuple{T1, T2}.Item1"/>
		/// </summary>
		private static readonly FieldInfo[][] VALUE_TUPLE_FIELD_LOOKUP;

		#endregion

		private static readonly Dictionary<string, LuauFunction> IMPLEMENTATIONS = [];

		private static unsafe ReadOnlySpan<byte> UtilGetROSFromPtr(void* ptr, int length) => new ReadOnlySpan<byte>(ptr, length);

		static MethodCallAdapter() {
			VOIDPTR_TYPE_ARRAY = [typeof(void*)];
			CTOR_LUAU_STATE_FROM_PTR = typeof(LuauState).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, VOIDPTR_TYPE_ARRAY)!;
			CTOR_STRINGNAME_FROM_STRING = typeof(StringName).GetConstructor(BindingFlags.Instance | BindingFlags.Public, [typeof(string)])!;
			CTOR_INVALID_OPERATION_EXCEPTION = typeof(InvalidOperationException).GetConstructor([typeof(string)])!;
			CTOR_ARGUMENT_NULL_EXCEPTION = typeof(ArgumentNullException).GetConstructor([typeof(string)])!;
			CTOR_ARGUMENT_NULL_EXCEPTION_2 = typeof(ArgumentNullException).GetConstructor([typeof(string), typeof(string)])!;
			CTOR_NULLABLE = typeof(Nullable<>).GetConstructors()[0];
			CTOR_READ_ONLY_SPAN_BYTE = typeof(ReadOnlySpan<byte>).GetConstructor([typeof(void*), typeof(int)])!;
			LUAU_STATE_GET_TOP = typeof(LuauState).GetMethod(nameof(LuauState.GetTop))!;
			LUAU_STATE_TYPE_OF = typeof(LuauState).GetMethod(nameof(LuauState.TypeOf))!;
			LUAU_STATE_TO_INTEGER = typeof(LuauState).GetMethod(nameof(LuauState.ToInteger))!;
			LUAU_STATE_TO_NUMBER = typeof(LuauState).GetMethod(nameof(LuauState.ToNumber))!;
			LUAU_STATE_TO_STRING = typeof(LuauState).GetMethod(nameof(LuauState.ToString), [typeof(int)])!;
			LUAU_STATE_TO_BOOLEAN = typeof(LuauState).GetMethod(nameof(LuauState.ToBoolean))!;
			LUAU_STATE_TO_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToUserdataTagged))!;
			LUAU_STATE_TO_LIGHT_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToLightUserdataTagged))!;
			LUAU_STATE_GET_USERDATA_TAG = typeof(LuauState).GetMethod(nameof(LuauState.GetUserdataTag))!;
			LUAU_STATE_GET_LIGHT_USERDATA_TAG = typeof(LuauState).GetMethod(nameof(LuauState.GetLightUserdataTag))!;
			LUAU_STATE_ERROR = typeof(LuauState).GetMethod(nameof(LuauState.Error))!;
			LUAU_STATE_OBJLEN = typeof(LuauState).GetMethod(nameof(LuauState.ObjLen))!;

			LUAU_STATE_PUSH_NUMBER = typeof(LuauState).GetMethod(nameof(LuauState.PushNumber))!;
			LUAU_STATE_PUSH_INTEGER = typeof(LuauState).GetMethod(nameof(LuauState.PushInteger))!;
			LUAU_STATE_PUSH_BOOLEAN = typeof(LuauState).GetMethod(nameof(LuauState.PushBoolean))!;
			LUAU_STATE_PUSH_STRING = typeof(LuauState).GetMethod(nameof(LuauState.PushString))!;
			LUAU_STATE_EXTENSION_PUSH_MANAGED = typeof(LuauStateExtensions).GetMethod(nameof(LuauStateExtensions.PushManaged))!;
			LUAU_STATE_EXTENSION_PUSH_UNMANAGED = typeof(LuauStateExtensions).GetMethod(nameof(LuauStateExtensions.PushUnmanaged))!;
			LUAU_STATE_EXTENSION_PUSH_DELEGATE = typeof(LuauStateExtensions).GetMethod(nameof(LuauStateExtensions.PushCSFunction), [typeof(LuauState), typeof(Delegate)])!;
			LUAU_STATE_EXTENSION_PUSH_METHOD_INFO = typeof(LuauStateExtensions).GetMethod(nameof(LuauStateExtensions.PushCSFunction), [typeof(LuauState), typeof(MethodInfo)])!;
			LUAU_STATE_EXTENSION_PUSH_CONSTRUCTOR_INFO = typeof(LuauStateExtensions).GetMethod(nameof(LuauStateExtensions.PushCSFunction), [typeof(LuauState), typeof(ConstructorInfo)])!;

			TYPE_IS_ASSIGNABLE_TO = typeof(Type).GetMethod(nameof(Type.IsAssignableTo))!;
			GET_TYPE_FROM_HANDLE = typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle))!;
			GET_TAG_BY_TYPE = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.GetTagByType))!;
			GET_TYPE_BY_TAG = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.GetTypeByTag))!;
			GET_TYPE_BY_TAG_NO_EXCEPTION = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.GetTypeByTag_NoExcept), BindingFlags.NonPublic | BindingFlags.Static)!;
			TYPE_ID_IS_ASSIGNABLE_TO = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.IsAssignableTo))!;
			IS_REFERENCE_OR_CONTAINS_REFERENCES = typeof(RuntimeHelpers).GetMethod(nameof(RuntimeHelpers.IsReferenceOrContainsReferences))!;
			SIZE_OF = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!;
			ENUM_TO_STRING = typeof(Enum).GetMethod(nameof(Enum.ToString), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, Type.EmptyTypes)!;
			OBJECT_TO_STRING = typeof(object).GetMethod(nameof(object.ToString), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, Type.EmptyTypes)!;
			STRING_CONCAT_2 = typeof(string).GetMethod(nameof(string.Concat), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string)])!;
			STRING_CONCAT_3 = typeof(string).GetMethod(nameof(string.Concat), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string), typeof(string)])!;
			MEMBER_INFO_GET_NAME = typeof(MemberInfo).GetProperty(nameof(MemberInfo.Name))!.GetMethod!;
			MEMORY_MARSHAL_READ = typeof(MemoryMarshal).GetMethod(nameof(MemoryMarshal.Read))!;
			GC_HANDLE_FROM_NINT = typeof(GCHandle).GetMethod(nameof(GCHandle.FromIntPtr))!;
			GC_HANDLE_GET_TARGET = typeof(GCHandle).GetProperty(nameof(GCHandle.Target))!.GetMethod!;
			GC_HANDLE_IS_ALLOCATED = typeof(GCHandle).GetProperty(nameof(GCHandle.IsAllocated))!.GetMethod!;
			USERDATA_HANDLE_TYPE = typeof(UserdataHandle).GetField(nameof(UserdataHandle.type), BindingFlags.NonPublic | BindingFlags.Instance)!;
			USERDATA_HANDLE_VALUE = typeof(UserdataHandle).GetField(nameof(UserdataHandle.value), BindingFlags.NonPublic | BindingFlags.Instance)!;
			ERROR_DEBUG = typeof(MethodCallAdapter).GetMethod(nameof(ErrorHandler), BindingFlags.Static | BindingFlags.NonPublic)!;

			DYNAMIC_ASSEMBLY = new PersistedAssemblyBuilder(new AssemblyName("LuauBindingCode"), typeof(object).Assembly);
			DYNAMIC_MODULE = DYNAMIC_ASSEMBLY.DefineDynamicModule("LuauBindingCode");
			DYNAMIC_TYPE = DYNAMIC_MODULE.DefineType("LuauTranslationLayer");

			scoped ReadOnlySpan<Type?> tuples = [
				null,
				typeof(ValueTuple<>),
				typeof(ValueTuple<,>),
				typeof(ValueTuple<,,>),
				typeof(ValueTuple<,,,>),
				typeof(ValueTuple<,,,,>),
				typeof(ValueTuple<,,,,,>),
				typeof(ValueTuple<,,,,,,>),
				typeof(ValueTuple<,,,,,,,>)
			];
			VALUE_TUPLE_FIELD_LOOKUP = new FieldInfo[9][];
			for (int i = 0; i < tuples.Length; i++) {
				Type? tuple = tuples[i];
				VALUE_TUPLE_FIELD_LOOKUP[i] = new FieldInfo[i];
				if (tuple != null) {
					for (int j = 0; j < i; j++) {
						if (j + 1 == 8) {
							VALUE_TUPLE_FIELD_LOOKUP[i][j] = tuple!.GetField("Rest")! ?? throw new InvalidOperationException();
						} else {
							VALUE_TUPLE_FIELD_LOOKUP[i][j] = tuple!.GetField($"Item{j + 1}")! ?? throw new InvalidOperationException();
						}
					}
				}
			}
		}

		internal static void ErrorHandler(string error) {
			Debugger.Break();
		}

		private static ReadOnlySpan<byte> NewROSHack(nint ptr, int length) {
			unsafe {
				return new ReadOnlySpan<byte>((void*)ptr, length);
			}
		}

		#region Prep

		/// <summary>
		/// This function generates all adapter methods.
		/// <para/>
		/// Called by <see cref="LuauMasterInitializer.Initialize"/>, do not use elsewhere.
		/// </summary>
		internal static void InitializeAdapters(IEnumerable<LuauMemberCandidacyTester> testers) {
			if (_hasInitialized) throw new InvalidOperationException("Wrappers have already initialized.");
			_hasInitialized = true;

			// Use all type tags to assemble the member cache.
			MetatableBuilder.PrepareMembers(testers);

			// Now assemble the cache
			if (GENERATED_ASSEMBLY_DEBUGGING) {
				_ = DYNAMIC_TYPE.CreateType();
				using MemoryStream fakeAssembly = SaveAssembly(GENERATED_ASSEMBLY_DEBUGGING);
			}

			foreach (KeyValuePair<int, (MethodBuilder?, DynamicMethod)> pending in PENDING_CACHE) {
				DynamicMethod realMethod = pending.Value.Item2;
				CACHE[pending.Key] = realMethod.CreateDelegate<LuauFunction>();
			}

			// Clear these since their data is no longer useful.
			PENDING_CACHE.Clear();
		}

		/// <summary>
		/// Instructs the adapter layer that this method should be callable by Luau, and so an adapter should be prepped for it.
		/// </summary>
		/// <param name="method">A specific <see cref="MethodInfo"/> for a method, or a <see cref="ConstructorInfo"/>.</param>
		/// <param name="isProperty">If <see langword="true"/>, the static invocation error message is tweaked to properly display the name of the property rather than the internal C# getter/setter method name.</param>
		internal static (MethodBuilder?, DynamicMethod) MakeLuaCallable(MethodBase method, bool isProperty) {
			if (PENDING_CACHE.TryGetValue(method.MetadataToken, out (MethodBuilder?, DynamicMethod) existing)) {
				return existing;
			}
			// For optimization, I'll build an expression for the call ahead of time. This will increase memory usage, however.
			// Small price to pay. I'd rather not have the wrapper be a bottleneck though.
			ValidateDecoratedMethod(method);

			MethodBuilder? methodAdapter = null;
			string name = "<LUAU_BRIDGE>_" + (method.DeclaringType!?.FullName ?? "") + "::" + method.Name;
			if (GENERATED_ASSEMBLY_DEBUGGING) {
				methodAdapter = DYNAMIC_TYPE.DefineMethod(
					name,
					MethodAttributes.Static,
					typeof(int),
					VOIDPTR_TYPE_ARRAY
				);
			}

			DynamicMethod dynamicMethod = new DynamicMethod(
				name,
				typeof(int),
				VOIDPTR_TYPE_ARRAY,
				true
			);

			if (GENERATED_ASSEMBLY_DEBUGGING) {
				WriteILToILGenerator(method, new ILGeneratorWithString(methodAdapter.GetILGenerator()), isProperty);
			}
			WriteILToILGenerator(method, new ILGeneratorWithString(dynamicMethod.GetILGenerator()), isProperty);

			PENDING_CACHE[method.MetadataToken] = (methodAdapter, dynamicMethod);
			return (methodAdapter, dynamicMethod);
		}

		/// <summary>
		/// The actual routine that writes IL code to the method. The <paramref name="method"/> can be a <see cref="MethodInfo"/> or <see cref="ConstructorInfo"/>.
		/// </summary>
		/// <param name="method">The <see cref="MethodInfo"/> or <see cref="ConstructorInfo"/> to wrap.</param>
		/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
		/// <param name="isProperty">If <see langword="true"/>, the static invocation error message is tweaked to properly display the name of the property rather than the internal C# getter/setter method name.</param>
		/// <exception cref="NotSupportedException"></exception>
		/// <exception cref="NotImplementedException"></exception>
		private static void WriteILToILGenerator(MethodBase method, ILGeneratorWithString il, bool isProperty) {
			LocalBuilder stateLocal = il.DeclareLocal(typeof(LuauState), false);
			LocalBuilder luauTypeLocal = il.DeclareLocal(typeof(LuauType), false);
			LocalBuilder userdataTagLocal = il.DeclareLocal(typeof(int), false);
			LocalBuilder userdataCLRTypeLocal = il.DeclareLocal(typeof(Type), false);
			LocalBuilder? userdataPtr = null;
			LocalBuilder? gcHandle = null;
			LocalBuilder? userdataHandle = null;
			LocalBuilder? userdataHandleType = null;

			Label stateNotNull = il.DefineLabel();
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Ldc_I4_0);
			il.Emit(OpCodes.Conv_I);
			il.Emit(OpCodes.Bne_Un, stateNotNull);
			il.Emit(OpCodes.Ldstr, "L");
			il.Emit(OpCodes.Ldstr, "Lua state is null!");
			il.Emit(OpCodes.Newobj, CTOR_ARGUMENT_NULL_EXCEPTION_2);
			il.Emit(OpCodes.Throw);


			il.MarkLabel(stateNotNull);
			il.Emit(OpCodes.Ldarg_0);
			il.Emit(OpCodes.Newobj, CTOR_LUAU_STATE_FROM_PTR);
			il.Emit(OpCodes.Stloc, stateLocal);

			// All method arguments will be pushed onto the Luau stack.
			// To extract them, we will store them in an object array.
			List<ParameterInfo> methodParams = method.GetParameters().ToList();

			if (!method.IsStatic && method is not ConstructorInfo) {
				Label parameterCountOK = il.DefineLabel();
				// If it's an instance method, throw a fake ParameterInfo for "this" at the start.
				methodParams.Insert(0, new ThisParameterInfo(method.DeclaringType!));

				// WAIT: New check!
				// Luau will push nil onto the stack to fill all method parameter slots, except in one scenario:
				// If an instance method is called with . instead of :, it will *not* push a nil value in place of self
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_GET_TOP);
				il.Emit(OpCodes.Ldc_I4, methodParams.Count);
				il.Emit(OpCodes.Bge, parameterCountOK);
				il.Emit(OpCodes.Ldloc, stateLocal);
				string methodName = method.Name;
				if (isProperty) {
					// lmao
					methodName = char.ToUpper(methodName[0]) + "et" + methodName[4..];
				}
				il.Emit(OpCodes.Ldstr, $"Method '{methodName}' is an instance method and should be called on an instance of {method.DeclaringType!.Name} with a ':' symbol, not a '.' symbol.");
				il.Emit(OpCodes.Dup);
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
				il.Emit(OpCodes.Ret);

				il.MarkLabel(parameterCountOK);
			}

			LocalBuilder[] localsForParameters = new LocalBuilder[methodParams.Count];
			Type[]? genericMethodArguments = method.IsConstructedGenericMethod ? method.GetGenericArguments() : null;
			Type[]? genericTypeArguments = (method.DeclaringType?.IsConstructedGenericType ?? false) ? method.DeclaringType!.GetGenericArguments() : null;

			for (int i = 0; i < methodParams.Count; i++) {
				ParameterInfo parameterInfo = methodParams[i];
				LocalBuilder thisParameterLocal = il.DeclareLocal(parameterInfo.ParameterType, false);
				localsForParameters[i] = thisParameterLocal;

				Type parameterType = parameterInfo.ParameterType;
				if (parameterType.IsGenericMethodParameter) {
					if (genericMethodArguments == null) {
						throw new NotSupportedException("Generic methods must be constructed (have their types defined). It is not possible to bind to an open generic.");
					}
					parameterType = genericMethodArguments[parameterType.GenericParameterPosition];
				} else if (parameterType.IsGenericTypeParameter) {
					if (genericTypeArguments == null) {
						throw new NotSupportedException("Methods using generic parameters from their declaring type must be acquired from a constructed generic type. It is not possible to bind to an open generic.");
					}
					parameterType = genericTypeArguments[parameterType.GenericParameterPosition];
				}
				// ^ YES, THIS TECHNICALLY LETS GENERIC METHODS THAT DON'T USE THEIR TYPE BYPASS THE LIMIT.
				// However this is not a problem; ValidateMethod does that check.

				bool isNullable = false;
				if (parameterType.IsConstructedGenericType && parameterType.GetGenericTypeDefinition() == typeof(Nullable<>)) {
					isNullable = true;
					parameterType = parameterType.GetGenericArguments()[0];
				}

				bool isLuauType = LuauTypeToIDBinding.IsLuauCompatibleType(parameterType); //parameterType.GetCustomAttribute<ExposeToLuaAttribute>() != null;
				bool isUnmanaged = !IsReferenceOrContainsReferences(parameterType);
				bool hasDefaultValue = parameterInfo.HasDefaultValue;

				int luauStackIndex = -(methodParams.Count - i);
				// Starts at (-methodParams.Length) and ends at (-1)

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, luauStackIndex);
				il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
				il.Emit(OpCodes.Stloc, luauTypeLocal);

				Label nextIteration = il.DefineLabel();

				bool isInteger = IsPrimitiveIntegerType(parameterType, out OpCode intConversionCode);
				bool isFloat = IsPrimitiveFloatType(parameterType, out OpCode floatConversionCode);
				if (isInteger || isFloat) {
					EmitValidateLuaTypeSub(il, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, "number", [LuauType.Number, LuauType.Integer]);
					EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterInfo.DefaultValue, nextIteration);


					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Call, isInteger ? LUAU_STATE_TO_INTEGER : LUAU_STATE_TO_NUMBER);

					if (intConversionCode != OpCodes.Conv_I8 && floatConversionCode != OpCodes.Conv_R8) {
						// Only emit a conversion operator if we are not already the right type (int64, double)
						il.Emit(isInteger ? intConversionCode : floatConversionCode);
					}

					EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

				} else if (parameterType == typeof(bool)) {
					EmitValidateLuaTypeSub(il, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, "boolean", [LuauType.Boolean]);
					EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterInfo.DefaultValue, nextIteration);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_BOOLEAN);

					EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

				} else if (parameterType == typeof(string) || parameterType == typeof(StringName)) {
					EmitValidateLuaTypeSub(il, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, "string", [LuauType.String]);
					EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterInfo.DefaultValue, nextIteration);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_STRING);
					if (parameterType == typeof(StringName)) {
						il.Emit(OpCodes.Newobj, CTOR_STRINGNAME_FROM_STRING);
					}

					EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

				} else if (parameterType == typeof(Variant)) {
					// This can be any Lua type.
					throw new NotImplementedException("Variants not yet implemented.");

				} else if (isLuauType) {
					gcHandle ??= il.DeclareLocal(typeof(GCHandle));
					userdataPtr ??= il.DeclareLocal(typeof(void*));
					userdataHandle ??= il.DeclareLocal(typeof(UserdataHandle));
					userdataHandleType ??= il.DeclareLocal(typeof(UserdataType));

					EmitValidateLuaUserdataTypeSub(il, luauStackIndex, parameterInfo, stateLocal, luauTypeLocal, userdataTagLocal, userdataCLRTypeLocal, isNullable, false);
					EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, parameterInfo.HasDefaultValue, parameterInfo.DefaultValue, nextIteration);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Ldloc, userdataTagLocal);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_USERDATA_TAGGED);
					// If the tag is -1 this won't load anything.
					// void* is now on the stack.

					// For security, I need to actually validate the data.
					// In Lua, it's possible to query the size of the userdata buffer using lua_objlen:

					// Userdata stores a UserdataHandle

					Label sizeIsOK = il.DefineLabel();
					il.Emit(OpCodes.Stloc, userdataPtr);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Call, LUAU_STATE_OBJLEN);    // As a note, ObjLen is an odd one out in that it actually returns the value
																 // It doesn't push it onto the Luau stack.
					il.Emit(OpCodes.Ldc_I4, Unsafe.SizeOf<UserdataHandle>());
					il.Emit(OpCodes.Beq, sizeIsOK);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, $"CRITICAL: Unexpected size mismatch between C# type and userdata's reported buffer size!");
					il.Emit(OpCodes.Dup);
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
					il.Emit(OpCodes.Ret);

					il.MarkLabel(sizeIsOK);
					il.Emit(OpCodes.Ldloc, userdataPtr);
					il.Emit(OpCodes.Ldc_I4, Unsafe.SizeOf<UserdataHandle>());
					il.Emit(OpCodes.Newobj, CTOR_READ_ONLY_SPAN_BYTE);
					il.Emit(OpCodes.Call, MEMORY_MARSHAL_READ.MakeGenericMethod(typeof(UserdataHandle)));
					il.Emit(OpCodes.Stloc, userdataHandle);

					il.Emit(OpCodes.Ldloc, userdataHandle);
					il.Emit(OpCodes.Ldfld, USERDATA_HANDLE_TYPE);
					il.Emit(OpCodes.Stloc, userdataHandleType);

					Label isUnmanagedUD = il.DefineLabel();
					Label isManagedUD = il.DefineLabel();
					il.Emit(OpCodes.Ldloc, userdataHandleType);
					il.Emit(OpCodes.Ldc_I4, (int)UserdataType.GCHandle);
					il.Emit(OpCodes.Beq, isManagedUD);

					il.Emit(OpCodes.Ldloc, userdataHandleType);
					il.Emit(OpCodes.Ldc_I4, (int)UserdataType.UnmanagedMemory);
					il.Emit(OpCodes.Beq, isUnmanagedUD);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, "CRITICAL: Invalid UserdataHandle type! Type was none, which should never occur.");
					il.Emit(OpCodes.Dup);
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
					il.Emit(OpCodes.Ret);

					if (isUnmanaged) {
						// We are unmanaged. If we got managed, error:
						il.MarkLabel(isManagedUD);
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, $"CRITICAL: Invalid UserdataHandle type! Got managed handle for unmanaged type {parameterType.Name}");
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
						il.Emit(OpCodes.Ret);

						// Otherwise, carry on:
						il.MarkLabel(isUnmanagedUD);
						il.Emit(OpCodes.Ldloc, userdataHandle);
						il.Emit(OpCodes.Ldfld, USERDATA_HANDLE_VALUE);

						// It's already nint, interchangeable with void*. Just load the size.
						il.Emit(OpCodes.Ldc_I4, SizeOf(parameterType));
						il.Emit(OpCodes.Newobj, CTOR_READ_ONLY_SPAN_BYTE);
						il.Emit(OpCodes.Call, MEMORY_MARSHAL_READ.MakeGenericMethod(parameterType));

						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);
					} else {
						// We are managed. If we got unmanaged, error:
						il.MarkLabel(isUnmanagedUD);
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, $"CRITICAL: Invalid UserdataHandle type! Got unmanaged handle for managed type {parameterType.Name}");
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
						il.Emit(OpCodes.Ret);

						// Otherwise, carry on:
						il.MarkLabel(isManagedUD);
						Label gcHandleIsAllocated = il.DefineLabel();

						il.Emit(OpCodes.Ldloc, userdataHandle);
						il.Emit(OpCodes.Ldfld, USERDATA_HANDLE_VALUE); // Goodbye UserdataHandle
						il.Emit(OpCodes.Call, GC_HANDLE_FROM_NINT);
						il.Emit(OpCodes.Stloc, gcHandle);
						il.Emit(OpCodes.Ldloca, gcHandle);
						il.Emit(OpCodes.Call, GC_HANDLE_IS_ALLOCATED);
						il.Emit(OpCodes.Brtrue, gcHandleIsAllocated);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, "CRITICAL: UserdataHandle's GCHandle was not allocated!");
						il.Emit(OpCodes.Dup);
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
						il.Emit(OpCodes.Ret);

						il.MarkLabel(gcHandleIsAllocated);
						il.Emit(OpCodes.Ldloca, gcHandle);
						il.Emit(OpCodes.Call, GC_HANDLE_GET_TARGET);
						if (parameterType != typeof(object)) {
							il.Emit(OpCodes.Castclass, parameterType);
						}
						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);
					}

				}

				il.MarkLabel(nextIteration);
			}

			for (int i = 0; i < localsForParameters.Length; i++) {
				il.Emit(OpCodes.Ldloc, localsForParameters[i]);
			}
			// If it's an instance method, use callvirt.
			if (method is MethodInfo methodInfo) { 
				il.Emit((method.IsStatic || !method.IsVirtual) ? OpCodes.Call : OpCodes.Callvirt, methodInfo);
				if (methodInfo.ReturnType != typeof(void)) {
					Type[] returnTypes = GetTupleTypes(methodInfo.ReturnType).ToArray();

					LocalBuilder returnTypeLocal = il.DeclareLocal(methodInfo.ReturnType);
					il.Emit(OpCodes.Stloc, returnTypeLocal);
					for (int index = 0; index < returnTypes.Length; index++) {
						EmitPushToLuauStack(il, genericTypeArguments, genericMethodArguments, stateLocal, returnTypeLocal, index);
					}
					il.Emit(OpCodes.Ldc_I4, returnTypes.Length);
				} else {
					il.Emit(OpCodes.Ldc_I4_0);
				}
			} else if (method is ConstructorInfo ctorInfo) {
				LocalBuilder returnTypeLocal = il.DeclareLocal(ctorInfo.DeclaringType!);
				il.Emit(OpCodes.Newobj, ctorInfo);
				il.Emit(OpCodes.Stloc, returnTypeLocal);
				EmitPushToLuauStack(il, genericTypeArguments, genericMethodArguments, stateLocal, returnTypeLocal, 0);
				il.Emit(OpCodes.Ldc_I4_1);
			}
			il.Emit(OpCodes.Ret);
		}

		internal static MemoryStream SaveAssembly(bool saveToDisk) {
			MemoryStream asm = new MemoryStream();
			DYNAMIC_ASSEMBLY.Save(asm);
			if (saveToDisk) {
				using FileStream fs = File.OpenWrite("./debug_luau_adapter_assembly.dll");
				asm.Position = 0;
				asm.CopyTo(fs);
			}
			asm.Position = 0;
			return asm;
		}

		#endregion

		#region Acquisition

		/// <summary>
		/// Returns the wrapper for the provided constructor or method. This wrapper can be passed to Luau via <see cref="LuauState.PushCFunction(LuauFunction, string, int)"/>
		/// and will create and return an instance of its type when called.
		/// </summary>
		/// <param name="method"></param>
		/// <returns></returns>
		/// <exception cref="KeyNotFoundException">The provided constructor or method was never given an adapter.</exception>
		public static LuauFunction GetLuaCallable(MethodBase method) {
			if (!_hasInitialized) throw new InvalidOperationException("The method call adapter was not initialized. Did you forget to call WrapperInitializer.Initialize()?");
			if (CACHE.TryGetValue(method.MetadataToken, out LuauFunction? existing)) {
				return existing;
			}
			if (method is ConstructorInfo) {
				throw new KeyNotFoundException($"The constructor for {method.DeclaringType!} has no adapter. It was either not part of a class decorated with [{nameof(ExposeToLuauAttribute)}], or was not decorated with [{nameof(LuauConstructorAttribute)}].");
			} else {
				throw new KeyNotFoundException($"The method {method} has no adapter. It was either not part of a class decorated with [{nameof(ExposeToLuauAttribute)}], or was not decorated with [{nameof(LuauMethodAttribute)}].");
			}
		}

		/// <inheritdoc cref="GetLuaCallable(MethodInfo)"/>
		public static LuauFunction GetLuaCallable(Delegate method) {
			return GetLuaCallable(method.Method);
		}

		#endregion

		#region Granular Utilities

		/// <summary>
		/// Utility method which emits IL that jumps if the provided <paramref name="luauTypeLocal"/> is equal to the desired <paramref name="type"/>.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="typeIsCorrectJmp">The label to jump to if the type matches.</param>
		/// <param name="type">The actual type that <paramref name="luauTypeLocal"/> needs to be.</param>
		private static void EmitJumpIfCorrectType(ILGeneratorWithString il, LocalBuilder luauTypeLocal, Label typeIsCorrectJmp, LuauType type) {
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, (int)type);
			il.Emit(OpCodes.Beq, typeIsCorrectJmp);
		}

		/// <summary>
		/// The same as <see cref="EmitJumpIfCorrectType(ILGenerator, LocalBuilder, Label, LuauType)"/>, but allows declaring multiple types for convenience.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="typeIsCorrectJmp">The label to jump to if the type matches.</param>
		/// <param name="isNullable">If true, nil is allowed. A special case is added for this explicitly.</param>
		/// <param name="types">The actual types that <paramref name="luauTypeLocal"/> needs to be, excluding <see cref="LuauType.Nil"/>.</param>
		private static void EmitJumpIfCorrectTypes(ILGeneratorWithString il, LocalBuilder luauTypeLocal, Label typeIsCorrectJmp, bool isNullable, scoped ReadOnlySpan<LuauType> types) {
			for (int i = 0; i < types.Length; i++) {
				EmitJumpIfCorrectType(il, luauTypeLocal, typeIsCorrectJmp, types[i]);
			}
			if (isNullable) {
				EmitJumpIfCorrectType(il, luauTypeLocal, typeIsCorrectJmp, LuauType.Nil);
			}
		}

		/// <summary>
		/// Emits the IL for a piece of code that sets the value of a local to its default value, if the value is null.
		/// This will exit the function if the value is nil and it is set.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="thisParameterLocal">The local variable representing the function parameter.</param>
		/// <param name="nextIteration">The label that skips all other operations, a bit like <see langword="continue"/>.</param>
		[Obsolete("Use EmitNullableAndDefaultHandler")]
		private static void EmitNullableShortCircuit(ILGeneratorWithString il, LocalBuilder luauTypeLocal, LocalBuilder thisParameterLocal, object? parameterDefaultValue, Label nextIteration) {
			Label nullableJump = il.DefineLabel();
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
			il.Emit(OpCodes.Bne_Un, nullableJump); // Not nil, we carry on.

			// Otherwise, load default, store it, move on to the next iteration.
			il.Emit(OpCodes.Ldloca, thisParameterLocal);
			il.Emit(OpCodes.Initobj);
			il.MarkLabel(nullableJump);
		}

		/// <summary>
		/// Where applicable (based on <paramref name="isNullable"/> and <paramref name="hasDefaultValue"/>), this will emit IL that short circuits the loader
		/// to load the default value or <see langword="null"/> when the Lua value is nil.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="thisParameterLocal">The local variable representing the function parameter.</param>
		/// <param name="parameterType">The filtered type of the parameter (that is, if it was nullable, this is the inner type).</param>
		/// <param name="isNullable">If true, this parameter is a struct of type <see cref="Nullable{T}"/></param>
		/// <param name="hasDefaultValue">If true, the parameter has a default value in its method signature.</param>
		/// <param name="parameterDefaultValue">The default value as present in its method signature, if it has one.</param>
		private static void EmitNullableAndDefaultHandler(ILGeneratorWithString il, LocalBuilder luauTypeLocal, LocalBuilder thisParameterLocal, Type parameterType, bool isNullable, bool hasDefaultValue, object? parameterDefaultValue, Label nextIteration) {
			if (isNullable || hasDefaultValue) {
				Label nullableNotNullJump = il.DefineLabel();

				il.Emit(OpCodes.Ldloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
				il.Emit(OpCodes.Bne_Un, nullableNotNullJump); // Not nil, so skip all the complex garbage.

				if (hasDefaultValue) {
					// There is a default value in the C# signature. Let's load it.

					Type? storedParameterType = parameterDefaultValue?.GetType();
					if (isNullable && storedParameterType != null && storedParameterType.IsConstructedGenericType && storedParameterType.GetGenericTypeDefinition() == typeof(Nullable<>)) {
						// Our default value is nullable. Get it out of there.
						// This is hacky and slow, but most convenient.
						dynamic defaultValueDyn = parameterDefaultValue!;
						if (defaultValueDyn.HasValue) {
							parameterDefaultValue = defaultValueDyn.Value;
						} else {
							// The nullable has nothing in it. Short circuit to load an empty Nullable<T>
							il.Emit(OpCodes.Ldloca, thisParameterLocal);
							il.Emit(OpCodes.Initobj);
							il.Emit(OpCodes.Br, nextIteration); // We set thisParameterLocal. Good to go.
							il.MarkLabel(nullableNotNullJump);
							return;
						}
					}

					if (parameterDefaultValue == null) {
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

					} else if (parameterDefaultValue is nint valssize_t) {
						il.Emit(OpCodes.Ldc_I8, (long)valssize_t);
						il.Emit(OpCodes.Conv_I);

					} else if (parameterDefaultValue is nuint valsize_t) {
						il.Emit(OpCodes.Ldc_I8, unchecked((long)(ulong)valsize_t));
						il.Emit(OpCodes.Conv_U);

						// Decimal technically too, but that's not supported.

					} else if (!parameterDefaultValue.GetType().IsPrimitive) {
						// The only valid default for non-primitive structs is its blankly initialized form.
						il.Emit(OpCodes.Ldloca, thisParameterLocal);
						il.Emit(OpCodes.Initobj);
						il.Emit(OpCodes.Br, nextIteration); // We set thisParameterLocal. Good to go.

						// Doesn't use stloc so we have to write this in manually here
						il.MarkLabel(nullableNotNullJump);
						return;
					}
				} else {
					// If we don't have a default value, just initialize it to its null/zero state.
					// This is done in one of two ways, depending on if it's nullable:
					if (isNullable) {
						il.Emit(OpCodes.Ldloca, thisParameterLocal);
						il.Emit(OpCodes.Initobj);
					} else {
						il.Emit(OpCodes.Ldnull);
						il.Emit(OpCodes.Stloc, thisParameterLocal);
					}
					il.Emit(OpCodes.Br, nextIteration); // We set thisParameterLocal. Good to go.
					il.MarkLabel(nullableNotNullJump);
					return;
				}

				EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);
				il.Emit(OpCodes.Br, nextIteration); // We set thisParameterLocal. Good to go.
				il.MarkLabel(nullableNotNullJump);
			}
		}

		/// <summary>
		/// Emits the IL to store a value in a local variable that may or may not be nullable. The value must not be null.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="thisParameterLocal">The local variable representing the function parameter.</param>
		/// <param name="isNullable">If true, the value is <see cref="Nullable{T}"/> and should be wrapped.</param>
		private static void EmitStoreNullable(ILGeneratorWithString il, Type parameterType, LocalBuilder thisParameterLocal, bool isNullable) {
			if (isNullable) {
				il.Emit(OpCodes.Newobj, typeof(Nullable<>).MakeGenericType(parameterType).GetConstructor([parameterType])!);
				il.Emit(OpCodes.Stloc, thisParameterLocal);
			} else {
				il.Emit(OpCodes.Stloc, thisParameterLocal);
			}
		}

		/// <summary>
		/// Pushes one or more return values to the Lua stack
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="genericTypeArguments">The generic arguments of the type which contains the method, if it has any.</param>
		/// <param name="genericMethodArguments">The generic arguments of the method, if it has any.</param>
		/// <param name="returnParameterLocal">The local variable for the return type.</param>
		/// <param name="tupleIndex">The index of the value within the tuple. This can be greater than or equal to 8 for convenience.</param>
		private static void EmitPushToLuauStack(ILGeneratorWithString il, Type[]? genericTypeArguments, Type[]? genericMethodArguments, LocalBuilder stateLocal, LocalBuilder returnParameterLocal, int tupleIndex) {
			il.Emit(OpCodes.Ldloc, stateLocal);
			Type currentReturnValueType = EmitLoadTupleField(il, returnParameterLocal, tupleIndex, false); 
			if (currentReturnValueType.IsGenericMethodParameter) {
				if (genericMethodArguments == null) {
					throw new InvalidOperationException("Return parameter was a generic method argument, but the generic method was not constructed. This error should be unreachable.");
				}
				currentReturnValueType = genericMethodArguments[currentReturnValueType.GenericParameterPosition];
			} else if (currentReturnValueType.IsGenericTypeParameter) {
				if (genericTypeArguments == null) {
					throw new InvalidOperationException("Return parameter was a generic type argument, but the generic type was not constructed. This error should be unreachable.");
				}
				currentReturnValueType = genericTypeArguments[currentReturnValueType.GenericParameterPosition];
			}

			// This works regardless of if it's a tuple.
			// The tuple field is on the stack right now.
			if (IsPrimitiveIntegerType(currentReturnValueType, out _)) {
				if (currentReturnValueType != typeof(long)) {
					il.Emit(OpCodes.Conv_I8);
				}
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_INTEGER);

			} else if (IsPrimitiveFloatType(currentReturnValueType, out _)) {
				if (currentReturnValueType != typeof(double)) {
					il.Emit(OpCodes.Conv_R8);
				}
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_NUMBER);

			} else if (currentReturnValueType == typeof(bool)) {
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_BOOLEAN);

			} else if (currentReturnValueType == typeof(string)) {
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);

			} else if (currentReturnValueType == typeof(StringName)) {
				il.Emit(OpCodes.Callvirt, OBJECT_TO_STRING);
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);

			} else if (currentReturnValueType.IsAssignableTo(typeof(Delegate))) {
				il.Emit(OpCodes.Call, LUAU_STATE_EXTENSION_PUSH_DELEGATE);

			} else if (currentReturnValueType.IsAssignableTo(typeof(MethodInfo))) {
				il.Emit(OpCodes.Call, LUAU_STATE_EXTENSION_PUSH_METHOD_INFO);

			} else if (currentReturnValueType.IsAssignableTo(typeof(ConstructorInfo))) {
				il.Emit(OpCodes.Call, LUAU_STATE_EXTENSION_PUSH_CONSTRUCTOR_INFO);

			} else {
				if (IsReferenceOrContainsReferences(currentReturnValueType)) {
					il.Emit(OpCodes.Call, LUAU_STATE_EXTENSION_PUSH_MANAGED.MakeGenericMethod(currentReturnValueType));
				} else {
					il.Emit(OpCodes.Call, LUAU_STATE_EXTENSION_PUSH_UNMANAGED.MakeGenericMethod(currentReturnValueType));
				}
			}
		}

		/// <summary>
		/// Emits IL that loads a specific field from a tuple based on index. If the value is not a tuple, this loads the field by value.
		/// Returns the type that the specific field is.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="tupleLocal">The local variable storing the tuple.</param>
		/// <param name="index">The zero-based index of the value in the tuple.</param>
		/// <param name="byRefIfStruct">If true, and if the field at the desired index (or if the type isn't a tuple, the local itself) is a struct, use ldflda/ldloca to load by refernce.</param>
		/// <returns></returns>
		private static Type EmitLoadTupleField(ILGeneratorWithString il, LocalBuilder tupleLocal, int index, bool byRefIfStruct) {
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

			Type localType = tupleLocal.LocalType;
			Type currentBrowsingTuple = localType;
			int modifiedIndex = index;
			int size = GetTupleSize(localType);

			if (size == 0) {
				il.Emit(byRefIfStruct && localType.IsValueType ? OpCodes.Ldloca : OpCodes.Ldloc, tupleLocal);
			} else {
				il.Emit(OpCodes.Ldloca, tupleLocal);
			}

			while (modifiedIndex >= 0 && size > 0) {
				int clampedIndex = int.Min(modifiedIndex, 7);
				FieldInfo field = VALUE_TUPLE_FIELD_LOOKUP[size][clampedIndex];
				modifiedIndex -= size; // If the index is over 7, this will make the value

				currentBrowsingTuple = localType.GetGenericArguments()[clampedIndex];
				size = GetTupleSize(currentBrowsingTuple);

				if (modifiedIndex >= 0 && size > 0) {
					// This has one of two scenarios.
					// If the final argument is a tuple, sizeOfNextTuple is nonzero, so even if the next index is 0, it means index the first value of the next tuple
					il.Emit(OpCodes.Ldflda, field);
				} else {
					// But if the the size of the next tuple is 0, that indicates it's not actually a tuple, it's a real field.
					il.Emit(byRefIfStruct && currentBrowsingTuple.IsValueType ? OpCodes.Ldflda : OpCodes.Ldfld);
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
		/// A non-generic variation of <see cref="RuntimeHelpers.IsReferenceOrContainsReferences{T}"/>.
		/// </summary>
		/// <param name="type">The type to check.</param>
		/// <returns></returns>
		private static bool IsReferenceOrContainsReferences(Type type) {
			return (bool)IS_REFERENCE_OR_CONTAINS_REFERENCES.MakeGenericMethod(type).Invoke(null, null)!;
		}

		/// <summary>
		/// A non-generic version of <see cref="Unsafe.SizeOf{T}"/>.
		/// </summary>
		/// <param name="type">The type to check.</param>
		/// <returns></returns>
		private static int SizeOf(Type type) {
			return (int)SIZE_OF.MakeGenericMethod(type).Invoke(null, null)!;
		}

		#endregion

		#region Greater Utilities

		/// <summary>
		/// This method will emit the complete Luau type validation subroutine, jumps included.
		/// <para/>
		/// The generated routine will ensure that the type of the Luau value on the stack is one of the desired <paramref name="types"/>. If not, it will raise
		/// <see cref="InvalidOperationException"/> with the message 
		/// <c>Unexpected type for parameter 'parameter_name' (expected <paramref name="desiredLuaTypeName"/>, got (luau type name))</c>
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="parameterInfo">The <see cref="ParameterInfo"/> of the C# parameter associated with the Lua parameter.</param>
		/// <param name="stateLocal">The local variable storing the <see cref="LuauState"/>.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="isNullable">If true, nil is allowed. A special case is added for this explicitly.</param>
		/// <param name="desiredLuaTypeName">The type name as shown in Lua, like "number" or "boolean" or "string".</param>
		/// <param name="types">The actual types that <paramref name="luauTypeLocal"/> needs to be, excluding <see cref="LuauType.Nil"/>.</param>
		public static void EmitValidateLuaTypeSub(ILGeneratorWithString il, ParameterInfo parameterInfo, LocalBuilder stateLocal, LocalBuilder luauTypeLocal, bool isNullable, string desiredLuaTypeName, scoped ReadOnlySpan<LuauType> types) {
			Label typeIsCorrectJmp = il.DefineLabel();
			EmitJumpIfCorrectTypes(il, luauTypeLocal, typeIsCorrectJmp, isNullable, types);

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {desiredLuaTypeName}, got ");
			il.Emit(OpCodes.Ldloca, luauTypeLocal);
			il.Emit(OpCodes.Constrained, luauTypeLocal.LocalType);
			il.Emit(OpCodes.Callvirt, OBJECT_TO_STRING);
			il.Emit(OpCodes.Ldstr, ")");
			il.Emit(OpCodes.Call, STRING_CONCAT_3);

			il.Emit(OpCodes.Dup);
			il.Emit(OpCodes.Call, ERROR_DEBUG);

			il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
			il.Emit(OpCodes.Ret);
			//il.Emit(OpCodes.Newobj, CTOR_INVALID_OPERATION_EXCEPTION);
			//il.Emit(OpCodes.Throw);

			il.MarkLabel(typeIsCorrectJmp);
		}

		/// <summary>
		/// A special variation of <see cref="EmitValidateLuaTypeSub(ILGenerator, ParameterInfo, LocalBuilder, bool, string, ReadOnlySpan{LuauType})"/> which handles (light) userdata
		/// to output the correct type to the console.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauStackIndex">The index of the current parameter as it exists on the Luau stack.</param>
		/// <param name="parameterInfo">The <see cref="ParameterInfo"/> of the C# parameter associated with the Lua parameter.</param>
		/// <param name="stateLocal">The local variable storing the <see cref="LuauState"/>.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="userdataTagLocal">The local variable storing the tag integer for the userdata.</param>
		/// <param name="userdataCLRTypeLocal">The local variable storing the C# <see cref="Type"/> for the userdata.</param>
		/// <param name="isNullable">If true, nil is allowed. A special case is added for this explicitly.</param>
		/// <param name="correctTypeIsLightUserdata">If true, the correct type that we want classifies as a light userdata. This is true if the parameter type is managed.</param>
		public static void EmitValidateLuaUserdataTypeSub(ILGeneratorWithString il, int luauStackIndex, ParameterInfo parameterInfo, LocalBuilder stateLocal, LocalBuilder luauTypeLocal, LocalBuilder userdataTagLocal, LocalBuilder userdataCLRTypeLocal, bool isNullable, bool correctTypeIsLightUserdata) {
			Label luaInternalTypeIsCorrect = il.DefineLabel();
			Label processTypeTag = il.DefineLabel();
			Label correctType = il.DefineLabel();
			Label correctTypeNull = default;

			bool isExtendable = parameterInfo.ParameterType.IsClass && !parameterInfo.ParameterType.IsSealed;

			int rightUserdataType = correctTypeIsLightUserdata ? (int)LuauType.LightUserdata : (int)LuauType.Userdata;
			int wrongUserdataType = correctTypeIsLightUserdata ? (int)LuauType.Userdata : (int)LuauType.LightUserdata;

			// First, see if we have a matching Lua type (userdata/userdata, or lightuserdata/lightuserdata)...
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, rightUserdataType);
			il.Emit(OpCodes.Beq, luaInternalTypeIsCorrect);

			if (LIGHT_USERDATA_IN_USE_FOR_OBJECTS) {
				Label typeIsWrongEntirelyOrUnknown = il.DefineLabel();

				// But if not, what if we have the opposite type? (userdata/lightuserdata or lightuserdata/userdata)...
				il.Emit(OpCodes.Ldloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, wrongUserdataType);
				il.Emit(OpCodes.Bne_Un, typeIsWrongEntirelyOrUnknown);
				// Bne says "unsigned" but this isn't true in practice? Even Roslyn outputs this for signed integers.

				// If there was no jump here, we have a userdata value that should be a light userdata (or the other way around).
				// This warrants a special error message to try to get the name of the actual C# types involved. This message is constructed down below though.
				// We can reuse the message for having the wrong type entirely, since the difference between light vs. standard userdata is the same difference
				// between tag numbers.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, luauStackIndex);
				il.Emit(OpCodes.Call, correctTypeIsLightUserdata ? LUAU_STATE_GET_USERDATA_TAG : LUAU_STATE_GET_LIGHT_USERDATA_TAG); // Remember to flip it here.
				il.Emit(OpCodes.Stloc, userdataTagLocal); // Store the tag for later.
				il.Emit(OpCodes.Br, processTypeTag); // Then jump to the part of the code that matches the types.
													 // ^ This only works because by virtue of how (un)managed types work, they won't have the same ID anyway, and won't inherit.
													 // So basically we piggyback off of this fact to generate the correct error message.

				// Stock error message, same as the other method.
				il.MarkLabel(typeIsWrongEntirelyOrUnknown);
			}

			// WAAAAIT!
			if (isNullable) {
				correctTypeNull = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
				il.Emit(OpCodes.Beq, correctTypeNull);
				// ok
			}

			il.Emit(OpCodes.Ldloc, stateLocal);
			if (isExtendable) {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {parameterInfo.ParameterType.Name} or a derived type, got <unknown userdata>)");
			} else {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {parameterInfo.ParameterType.Name}, got <unknown userdata>)");
			}

			il.Emit(OpCodes.Dup);
			il.Emit(OpCodes.Call, ERROR_DEBUG);

			il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
			il.Emit(OpCodes.Ret);

			// At *this* point, we now need to validate the type hierarchy. It is CORRECT.
			il.MarkLabel(luaInternalTypeIsCorrect);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, luauStackIndex);
			il.Emit(OpCodes.Call, correctTypeIsLightUserdata ? LUAU_STATE_GET_LIGHT_USERDATA_TAG : LUAU_STATE_GET_USERDATA_TAG); // Remember to NOT flip it here.
			il.Emit(OpCodes.Stloc, userdataTagLocal);

			// Now try to get the Type, strictly.
			il.MarkLabel(processTypeTag);
			il.Emit(OpCodes.Ldloc, userdataTagLocal);
			il.Emit(OpCodes.Call, GET_TYPE_BY_TAG);
			il.Emit(OpCodes.Stloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Ldloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Ldtoken, parameterInfo.ParameterType);
			il.Emit(OpCodes.Call, GET_TYPE_FROM_HANDLE);
			il.Emit(OpCodes.Call, TYPE_IS_ASSIGNABLE_TO);
			il.Emit(OpCodes.Brtrue, correctType);

			// If the type is unassignable, generate the error message.
			il.Emit(OpCodes.Ldloc, stateLocal);
			if (isExtendable) {
				// Can say "or a derived type" if it's an unsealed class.
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {parameterInfo.ParameterType.Name} or a derived type, got ");
			} else {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {parameterInfo.ParameterType.Name}, got ");
			}

			il.Emit(OpCodes.Ldloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Callvirt, MEMBER_INFO_GET_NAME);
			il.Emit(OpCodes.Ldstr, ")");
			il.Emit(OpCodes.Call, STRING_CONCAT_3);

			il.Emit(OpCodes.Dup);
			il.Emit(OpCodes.Call, ERROR_DEBUG);

			il.Emit(OpCodes.Call, LUAU_STATE_ERROR);
			il.Emit(OpCodes.Ret);


			if (isNullable) {
				il.MarkLabel(correctTypeNull);
				il.Emit(OpCodes.Ldc_I4_M1);
				il.Emit(OpCodes.Stloc, userdataTagLocal);
				il.Emit(OpCodes.Ldnull);
				il.Emit(OpCodes.Stloc, userdataCLRTypeLocal);
			}

			il.MarkLabel(correctType);
			// No ret, the function has more code to run.
		}

		#endregion

		#region Type Tests

		/// <summary>
		/// Returns <see langword="true"/> if the provided <paramref name="type"/> is a primitive integer type.
		/// </summary>
		/// <param name="type">The type to check.</param>
		/// <param name="conversionToType">The IL opcode that will convert a 64 bit signed integer (as returned by Lua) into the proper type to store.</param>
		/// <returns></returns>
		private static bool IsPrimitiveIntegerType(Type type, out OpCode conversionToType) {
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
				conversionToType = OpCodes.Conv_I8;
				return true;

			} else if (type == typeof(ulong)) {
				conversionToType = OpCodes.Conv_U8;
				return true;

			} else if (type == typeof(nint)) {
				conversionToType = OpCodes.Conv_I;
				return true;

			} else if (type == typeof(nuint)) {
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
		/// <param name="conversionToType">The IL opcode that will convert a 64 bit double precision float (as returned by Lua) into the proper type to store.</param>
		/// <returns></returns>
		public static bool IsPrimitiveFloatType(Type type, out OpCode conversionToType) {
			// TODO: Support Half?
			if (type == typeof(float)) {
				conversionToType = OpCodes.Conv_R4;
				return true;

			} else if (type == typeof(double)) {
				conversionToType = OpCodes.Conv_R8;
				return true;

			}

			conversionToType = default;
			return false;
		}

		public static bool IsValidMethod(MethodInfo method) {
			if (method.ReturnType != typeof(void) && !IsLuaCompatibleType(method.ReturnType, true)) return false;
			ParameterInfo[] parameters = method.GetParameters();
			for (int i = 0; i < parameters.Length; i++) {
				ParameterInfo parameter = parameters[i];
				if (!IsLuaCompatibleType(parameter.ParameterType, true)) {
					return false;
				}
			}

			if (method.IsGenericMethod && !method.IsConstructedGenericMethod && method.GetGenericArguments().Any(static type => type.IsGenericMethodParameter)) {
				return false;
			}
			if (method.DeclaringType != null) {
				if (method.DeclaringType.IsGenericType && !method.DeclaringType.IsConstructedGenericType && method.GetGenericArguments().Any(static type => type.IsGenericTypeParameter)) {
					return false;
				}
			}

			return true;
		}

		/// <summary>
		/// Provided with a method that is assumed to have <see cref="LuauMethodAttribute"/>, this ensures it is actually usable by Lua,
		/// and raises an exception otherwise.
		/// </summary>
		/// <param name="method"></param>
		public static void ValidateDecoratedMethod(MethodBase method) {
			Type? returnType = null;
			if (method is MethodInfo methodInfo) {
				returnType = methodInfo.ReturnType;
			} else if (method is ConstructorInfo constructor) {
				returnType = constructor.DeclaringType!;
			}
			if (returnType == null) {
				throw new InvalidOperationException("Return type or constructor class type is null?");
			}
			if (returnType != typeof(void) && !IsLuaCompatibleType(returnType, true)) throw new NotSupportedException($"The type '{returnType}' is not able to be represented in Lua.");
			ParameterInfo[] parameters = method.GetParameters();
			for (int i = 0; i < parameters.Length; i++) {
				ParameterInfo parameter = parameters[i];
				if (!IsLuaCompatibleType(parameter.ParameterType, true)) {
					throw new NotSupportedException($"Parameter '{parameter.Name}' (index {i}, type {parameter.ParameterType}) is not a type that is able to be represented in Lua, or is not allowed to be used as a parameter type.");
				}
			}
			if (method.IsGenericMethod && !method.IsConstructedGenericMethod && method.GetGenericArguments().Any(static type => type.IsGenericMethodParameter)) {
				throw new NotSupportedException("Generic methods must be constructed (have their types defined). It is not possible to bind to an open generic.");
			}
			if (method.DeclaringType != null) {
				if (method.DeclaringType.IsGenericType && !method.DeclaringType.IsConstructedGenericType && method.GetGenericArguments().Any(static type => type.IsGenericTypeParameter)) {
					throw new NotSupportedException("Methods using generic parameters from their declaring type must be acquired from a constructed generic type. It is not possible to bind to an open generic.");
				}
			}
		}

		/// <summary>
		/// Determines if the provided <see cref="Type"/> can be sent into or returned by Lua.
		/// </summary>
		/// <param name="type">The type to validate.</param>
		/// <returns></returns>
		public static bool IsLuaCompatibleType(Type type, bool allowValueTuple) {
			// Disallow "ref SomeType" parameters, and disallow ref structs.
			if (type.IsByRef || type.IsByRefLike) return false;

			if (type.IsAssignableTo(typeof(Delegate))) {
				// Can't do this, we need an instance of a delegate.
				// Basically this is asking "is every method that does or could exist that conforms with this delegate compatible".
				// You can see why this is not really applicable.
				return false;

			} else if (type.IsConstructedGenericType) {
				Type genericDef = type.GetGenericTypeDefinition();
				if (genericDef == typeof(Nullable<>)) {
					return IsLuaCompatibleType(type.GetGenericArguments()[0], allowValueTuple);
				} else if (genericDef == typeof(ValueTuple<>)
					|| genericDef == typeof(ValueTuple<,>)
					|| genericDef == typeof(ValueTuple<,,>)
					|| genericDef == typeof(ValueTuple<,,,>)
					|| genericDef == typeof(ValueTuple<,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,>)
					|| genericDef == typeof(ValueTuple<,,,,,,,>)) {
					if (!allowValueTuple) {
						return false;
					}
					foreach (Type genericArgument in type.GetGenericArguments()) {
						if (!IsLuaCompatibleType(genericArgument, allowValueTuple)) return false;
					}
					return true;
				}
			}
			if (type.IsGenericType) return false;
			if (type.IsPointer) return false;
			if (type.IsInterface) return false;
			if (type.IsAbstract) return false;

			if (type == typeof(string)) return true;
			if (type.IsPrimitive) return true;
			return LuauTypeToIDBinding.IsLuauCompatibleType(type);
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

	}

	file class ThisParameterInfo : ParameterInfo {

		public override string? Name => "@this";

		public override Type ParameterType { get; }

		public override bool HasDefaultValue => false;

		public override object? DefaultValue => null;

		public ThisParameterInfo(Type type) {
			ParameterType = type;
		}

	}
}
