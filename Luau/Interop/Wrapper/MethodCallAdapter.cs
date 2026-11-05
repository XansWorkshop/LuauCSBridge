using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Data;
using System.Data.SqlTypes;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Loader;
using System.Text;
using System.Threading;
using System.Xml.Linq;

using Luau.API;
using Luau.API.Types;
using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Native;

using static Luau.Interop.Wrapper.MethodCallAdapter;

using GD = Godot.GD;
using StringName = Godot.StringName;
using Variant = Godot.Variant;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// A utility which wraps a C# method call in code that allows Lua to interact with it.
	/// </summary>
	internal static unsafe partial class MethodCallAdapter {

#if false
		private static readonly Dictionary<int, (MethodBase, MethodBuilder?, DynamicMethod)> PENDING_CACHE = [];
		private static readonly Dictionary<Type, ((MethodBuilder?, DynamicMethod) __index, (MethodBuilder?, DynamicMethod) __newindex)> PENDING_METAMETHOD_CACHE = [];
		private static readonly Dictionary<Type, (MethodBuilder?, DynamicMethod)[]> PENDING_ENUM_METHOD_CACHE = [];
		
		[AllowNull] private static FrozenDictionary<int, LuauCFunction> CACHE;
		[AllowNull] private static FrozenDictionary<Type, (LuauCFunction __index, LuauCFunction __newindex)> METAMETHOD_CACHE;
		[AllowNull] private static FrozenDictionary<Type, ImmutableArray<LuauCFunction>> ENUM_METHOD_CACHE;

		private static bool _hasInitialized;
#endif

		/// <summary>
		/// Used for the <see cref="INDEXED_LOOKUP"/> to add an ordinal onto the name of every function.
		/// </summary>
		private static int _nextAllocatedMethodIndex = 0;

		/// <summary>
		/// The cache from every metadata token to its corresponding <see cref="LuauCFunction"/>.
		/// </summary>
		[AllowNull] private static FrozenDictionary<int, AdaptedMethod> MDTOKEN_LOOKUP;

		/// <summary>
		/// An indexed lookup from method ordinal to its original C# method (if it has one) and the adapter.
		/// </summary>
		private static ImmutableArray<AdaptedMethod> INDEXED_LOOKUP;

		/// <summary>
		/// The sgaging version of <see cref="MDTOKEN_LOOKUP"/>.
		/// </summary>
		[AllowNull] private static ConcurrentDictionary<int, AdaptedMethod> MDTOKEN_LOOKUP_PENDING = [];

		/// <summary>
		/// The staging version of <see cref="INDEXED_LOOKUP"/>.
		/// </summary>
		[AllowNull] private static AdaptedMethod[] INDEXED_LOOKUP_WIP = new AdaptedMethod[128];

		private static readonly Lock INDEXED_LOOKUP_RESIZE_LOCK = new Lock();

		/// <summary>
		/// A type array containing one element of either <see cref="size_t"/> or <see cref="void"/>* depending on if safe IL types are enabled.
		/// </summary>
		private static readonly Type[] LUAU_STATE_CTOR_TYPE_ARRAY = [typeof(lua_State)];

#if GENERATE_DEBUGGING_ASSEMBLY
		private static readonly PersistedAssemblyBuilder DYNAMIC_ASSEMBLY;

		private static readonly ModuleBuilder DYNAMIC_MODULE;

		private static readonly TypeBuilder DYNAMIC_TYPE;
#endif

		#region Constructors

		/// <summary>
		/// A reference to the <see cref="LuauState(lua_State)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_LUAU_STATE;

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
		/// A reference to the <see cref="LuauFunctionHandle(LuauState, int)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_LUAU_FUNCTION_HANDLE;

		/// <summary>
		/// A reference to the <see cref="LuauTableHandle(LuauState, int)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_LUAU_TABLE_HANDLE;

#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
		/// <summary>
		/// A reference to the <see cref="NewROSHack(size_t, int)"/> method, used when the system needs to use safe code for ILVerify
		/// </summary>
		private static readonly MethodInfo FAKE_CTOR_READ_ONLY_SPAN_BYTE;
#else
		/// <summary>
		/// A reference to the <see cref="ReadOnlySpan{T}(void*, int)"/> constructor.
		/// </summary>
		private static readonly ConstructorInfo CTOR_READ_ONLY_SPAN_BYTE;
#endif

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
		/// A reference to the <see cref="LuauState.RichTypeNameOf(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_RICH_TYPE_NAME_OF;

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
		/// A reference to the <see cref="LuauState.ToVector(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_VECTOR;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToFunction(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_FUNCTION;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToTable(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_TABLE;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetUserdataTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_USERDATA_TAG;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetLightUserdataTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_LIGHT_USERDATA_TAG;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToLightUserdata(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_LIGHT_USERDATA;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToManaged(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_MANAGED_NONGENERIC;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToManaged{T}(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_MANAGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.ToEnum{TEnum}(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TO_ENUM;

		/*
		/// <summary>
		/// A reference to the <see cref="LuauState.Error(string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_ERROR;
		*/

		/// <summary>
		/// A reference to the <see cref="LuauState.ObjLen(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_OBJLEN;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushNil()"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_NIL;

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
		/// A reference to the <see cref="LuauState.PushLightUserdataTagged(void*, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_LIGHT_USERDATA_TAGGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushManaged"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_MANAGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushUnmanaged{T}(in T)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_UNMANAGED;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushEnum{TEnum}(TEnum)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_ENUM;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushEnum{TEnum}(long)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_ENUM_I64;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushCSFunction(Delegate)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_DELEGATE;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushCSFunction(MethodInfo)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_METHOD_INFO;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushCSFunction(ConstructorInfo)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_CONSTRUCTOR_INFO;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushFunction(LuauFunctionHandle)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_FUNCTION;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushFunction(LuauFunctionHandle)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_TABLE;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushVector(Vector2)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_VECTOR2;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushVector(Vector3)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_VECTOR3;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushVector(Vector4)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_VECTOR4;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushVector(Vector128{float})"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_VECTOR128F;

		/// <summary>
		/// A reference to the <see cref="LuauState.PCall(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PCALL;

		/// <summary>
		/// A reference to the <see cref="LuauState.Call(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_CALL;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushValue(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_VALUE;

		/// <summary>
		/// A reference to the <see cref="LuauState.Swap"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_SWAP;

		/// <summary>
		/// A reference to the <see cref="LuauState.Insert"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_INSERT;

		/// <summary>
		/// A reference to the <see cref="LuauState.Replace(int)/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_REPLACE;

		/// <summary>
		/// A reference to the <see cref="LuauState.Remove(int)/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_REMOVE;

		/// <summary>
		/// A reference to the <see cref="LuauState.Dispose()"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_DISPOSE;

		/// <summary>
		/// A reference to the <see cref="LuauState.EnterLock"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_ENTER_LOCK;

		/// <summary>
		/// A reference to the <see cref="LuauState.ExitLock"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_EXIT_LOCK;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetMetatable(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_METATABLE;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetMetatableField(int, string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_METATABLE_FIELD;

		/// <summary>
		/// A reference to the <see cref="LuauState.PushClassMetatableForType"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_PUSH_CLASS_METATABLE_FOR_TYPE;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetClassValueType(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_CLASS_VALUE_TYPE;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetMatchingClassValueType"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE;

		/// <summary>
		/// A reference to the <see cref="LuauState.RawEqual"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_RAWEQUAL;

		/// <summary>
		/// A reference to the <see cref="LuauState.LessThan"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_LESS_THAN;

		/// <summary>
		/// A reference to the <see cref="LuauState.LessThanOrEqual(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_LESS_EQUAL;

		/// <summary>
		/// A reference to the <see cref="LuauState.GreaterThan"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GREATER_THAN;

		/// <summary>
		/// A reference to the <see cref="LuauState.GreaterThanOrEqual(int, int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GREATER_EQUAL;

		/// <summary>
		/// A reference to the <see cref="LuauState.Pop(int)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_POP;

		/// <summary>
		/// A reference to the <see cref="LuauState.DumpStackValues"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_DUMP_STACK_VALUES;

		/// <summary>
		/// A reference to the <see cref="LuauState.RawGetField(int, string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_RAW_GET_FIELD;

		/// <summary>
		/// A reference to the <see cref="LuauState.GetField(int, string)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_GET_FIELD;

		/// <summary>
		/// A reference to the <see cref="LuauState.Ref"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_REF;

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
		/// A reference to the <see cref="MethodBase.GetMethodFromHandle(RuntimeMethodHandle)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_METHOD_FROM_HANDLE;

		/// <summary>
		/// A reference to the <see cref="LuauTypeToIDBinding.GetTypeByTag(int)"/> method.
		/// </summary>
		private static readonly MethodInfo GET_TYPE_BY_TAG;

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
		/// A reference to the <see cref="StringName.ToString()"/> method.
		/// </summary>
		private static readonly MethodInfo STRINGNAME_TO_STRING;

		/// <summary>
		/// A reference to the <see cref="string.Concat(string?, string?)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_CONCAT_2;

		/// <summary>
		/// A reference to the <see cref="string.Concat(string?, string?, string?)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_CONCAT_3;

		/// <summary>
		/// A reference to the <see cref="string.Concat(string?, string?, string?, string?)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_CONCAT_4;

		/// <summary>
		/// A reference to the getter of the <see cref="string.Length"/> property.
		/// </summary>
		private static readonly MethodInfo STRING_GET_LENGTH;

		/// <summary>
		/// A refernece to the <see cref="string.Equals(string?, string?, StringComparison)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_EQUALS;

		/// <summary>
		/// A refernece to the <see cref="string.StartsWith(string)"/> method.
		/// </summary>
		private static readonly MethodInfo STRING_STARTS_WITH;

		/// <summary>
		/// A reference to the getter of the <see cref="MemberInfo.Name"/> property.
		/// </summary>
		private static readonly MethodInfo MEMBER_INFO_GET_NAME;

		/// <summary>
		/// A reference to the <see cref="MemoryMarshal.Read{T}(ReadOnlySpan{byte})"/> method.
		/// </summary>
		private static readonly MethodInfo MEMORY_MARSHAL_READ;

		/// <summary>
		/// The same as <see cref="MEMORY_MARSHAL_READ"/> but this is a constructed generic method which returns <see cref="UserdataHandle"/>
		/// </summary>
		private static readonly MethodInfo MEMORY_MARSHAL_READ_USERDATA_HANDLE;

		/// <summary>
		/// A reference to the <see cref="GCHandle.Alloc(object?)"/> method.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_ALLOC;

		/// <summary>
		/// A reference to the <see cref="GCHandle.FromIntPtr(ssize_t)"/> method.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_FROM_INTPTR;

		/// <summary>
		/// A reference to the <see cref="GCHandle.ToIntPtr(GCHandle)"/> method.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_TO_INTPTR;

		/// <summary>
		/// A reference to the getter of the <see cref="GCHandle.Target"/> property.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_GET_TARGET;

		/// <summary>
		/// A reference to the getter of the <see cref="GCHandle.IsAllocated"/> property.
		/// </summary>
		private static readonly MethodInfo GC_HANDLE_IS_ALLOCATED;

		/// <summary>
		/// A reference to the getter of the <see cref="Exception.Message"/> property.
		/// </summary>
		private static readonly MethodInfo EXCEPTION_GET_MESSAGE;

		/// <summary>
		/// A method which raises an error. This may change depending on compiler flags.
		/// </summary>
		private static readonly MethodInfo ERROR_DEBUG;

		/// <summary>
		/// A reference to the <see cref="PrintDebug"/> method.
		/// </summary>
		private static readonly MethodInfo PRINT_DEBUG;

		/// <summary>
		/// A reference to the <see cref="Vector.AsVector2(Vector4)"/> method.
		/// </summary>
		private static readonly MethodInfo AS_VECTOR2;

		/// <summary>
		/// A reference to the <see cref="Vector.AsVector3(Vector4)"/> method.
		/// </summary>
		private static readonly MethodInfo AS_VECTOR3;

		/// <summary>
		/// A reference to the <see cref="Vector.AsVector4(Vector2)"/> method.
		/// </summary>
		private static readonly MethodInfo FROM_VECTOR2_TO_4;

		/// <summary>
		/// A reference to the <see cref="Vector.AsVector4(Vector3)"/> method.
		/// </summary>
		private static readonly MethodInfo FROM_VECTOR3_TO_4;

		/// <summary>
		/// A reference to the <see cref="Vector128.AsVector128(Vector4)"/> method.
		/// </summary>
		private static readonly MethodInfo AS_VECTOR128F;

		#endregion

		#region Fields

		/// <summary>
		/// A reference to <see cref="UserdataHandle.type"/>.
		/// </summary>
		private static readonly FieldInfo USERDATA_HANDLE_TYPE;


		/// <summary>
		/// A reference to <see cref="UserdataHandle.value"/>.
		/// </summary>
		private static readonly FieldInfo USERDATA_HANDLE_VALUE;

		/// <summary>
		/// A reference to <see cref="LuauState._current"/>.
		/// </summary>
		private static readonly FieldInfo LUAU_STATE_CURRENT;

		#endregion

		static MethodCallAdapter() {
			CTOR_LUAU_STATE = typeof(LuauState).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, LUAU_STATE_CTOR_TYPE_ARRAY)!;
			CTOR_STRINGNAME_FROM_STRING = typeof(StringName).GetConstructor(BindingFlags.Instance | BindingFlags.Public, [typeof(string)])!;
			CTOR_INVALID_OPERATION_EXCEPTION = typeof(InvalidOperationException).GetConstructor([typeof(string)])!;
			CTOR_ARGUMENT_NULL_EXCEPTION = typeof(ArgumentNullException).GetConstructor([typeof(string)])!;
			CTOR_ARGUMENT_NULL_EXCEPTION_2 = typeof(ArgumentNullException).GetConstructor([typeof(string), typeof(string)])!;
			CTOR_LUAU_FUNCTION_HANDLE = typeof(LuauFunctionHandle).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)[0];
			CTOR_LUAU_TABLE_HANDLE = typeof(LuauTableHandle).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)[0];
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
			FAKE_CTOR_READ_ONLY_SPAN_BYTE = typeof(MethodCallAdapter).GetMethod(nameof(NewROSHack), BindingFlags.NonPublic | BindingFlags.Static)!;
#else
			CTOR_READ_ONLY_SPAN_BYTE = typeof(ReadOnlySpan<byte>).GetConstructor([typeof(void*), typeof(int)])!;
#endif
			LUAU_STATE_GET_TOP = typeof(LuauState).GetMethod(nameof(LuauState.GetTop))!;
			LUAU_STATE_POP = typeof(LuauState).GetMethod(nameof(LuauState.Pop))!;
			LUAU_STATE_TYPE_OF = typeof(LuauState).GetMethod(nameof(LuauState.TypeOf))!;
			LUAU_STATE_RICH_TYPE_NAME_OF = typeof(LuauState).GetMethod(nameof(LuauState.RichTypeNameOf))!;
			LUAU_STATE_TO_INTEGER = typeof(LuauState).GetMethod(nameof(LuauState.ToInteger))!;
			LUAU_STATE_TO_NUMBER = typeof(LuauState).GetMethod(nameof(LuauState.ToNumber))!;
			LUAU_STATE_TO_STRING = typeof(LuauState).GetMethod(nameof(LuauState.ToString), [typeof(int)])!;
			LUAU_STATE_TO_BOOLEAN = typeof(LuauState).GetMethod(nameof(LuauState.ToBoolean))!;
			LUAU_STATE_TO_VECTOR = typeof(LuauState).GetMethod(nameof(LuauState.ToVector))!;
			LUAU_STATE_TO_FUNCTION = typeof(LuauState).GetMethod(nameof(LuauState.ToFunction))!;
			LUAU_STATE_TO_TABLE = typeof(LuauState).GetMethod(nameof(LuauState.ToTable))!;
			LUAU_STATE_GET_USERDATA_TAG = typeof(LuauState).GetMethod(nameof(LuauState.GetUserdataTag))!;
			LUAU_STATE_GET_LIGHT_USERDATA_TAG = typeof(LuauState).GetMethod(nameof(LuauState.GetLightUserdataTag))!;
			LUAU_STATE_TO_LIGHT_USERDATA = typeof(LuauState).GetMethod(nameof(LuauState.ToLightUserdata))!;
			LUAU_STATE_TO_MANAGED_NONGENERIC = typeof(LuauState).GetMethod(nameof(LuauState.ToManaged), 0, [typeof(int)])!;
			LUAU_STATE_TO_MANAGED = typeof(LuauState).GetMethod(nameof(LuauState.ToManaged), 1, [typeof(int)])!;
			LUAU_STATE_TO_ENUM = typeof(LuauState).GetMethod(nameof(LuauState.ToEnum), 1, [typeof(int)])!;
			//LUAU_STATE_ERROR = typeof(LuauState).GetMethod(nameof(LuauState.Error))!;
			LUAU_STATE_OBJLEN = typeof(LuauState).GetMethod(nameof(LuauState.ObjLen))!;

			LUAU_STATE_GET_METATABLE = typeof(LuauState).GetMethod(nameof(LuauState.GetMetatable))!;
			LUAU_STATE_GET_METATABLE_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.GetMetatableField), [typeof(int), typeof(string)])!;

			LUAU_STATE_RAWEQUAL = typeof(LuauState).GetMethod(nameof(LuauState.RawEqual))!;
			LUAU_STATE_LESS_THAN = typeof(LuauState).GetMethod(nameof(LuauState.LessThan))!;
			LUAU_STATE_LESS_EQUAL = typeof(LuauState).GetMethod(nameof(LuauState.LessThanOrEqual))!;
			LUAU_STATE_GREATER_THAN = typeof(LuauState).GetMethod(nameof(LuauState.GreaterThan))!;
			LUAU_STATE_GREATER_EQUAL = typeof(LuauState).GetMethod(nameof(LuauState.GreaterThanOrEqual))!;

			LUAU_STATE_RAW_GET_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.RawGetField), [typeof(int), typeof(string)])!;
			LUAU_STATE_GET_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.GetField), [typeof(int), typeof(string)])!;

			LUAU_STATE_PUSH_CLASS_METATABLE_FOR_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.PushClassMetatableForType))!;
			LUAU_STATE_GET_CLASS_VALUE_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.GetClassValueType))!;
			LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.GetMatchingClassValueType))!;

#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
			LUAU_STATE_TO_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToUserdataTaggedSafe))!;
			LUAU_STATE_TO_LIGHT_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToLightUserdataTaggedSafe))!;
#else
			LUAU_STATE_TO_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToUserdataTagged))!;
			LUAU_STATE_TO_LIGHT_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.ToLightUserdataTagged))!;
#endif

			LUAU_STATE_PUSH_NIL = typeof(LuauState).GetMethod(nameof(LuauState.PushNil))!;
			LUAU_STATE_PUSH_NUMBER = typeof(LuauState).GetMethod(nameof(LuauState.PushNumber))!;
			LUAU_STATE_PUSH_INTEGER = typeof(LuauState).GetMethod(nameof(LuauState.PushInteger))!;
			LUAU_STATE_PUSH_BOOLEAN = typeof(LuauState).GetMethod(nameof(LuauState.PushBoolean))!;
			LUAU_STATE_PUSH_STRING = typeof(LuauState).GetMethod(nameof(LuauState.PushString), [typeof(string)])!;
			LUAU_STATE_PUSH_MANAGED = typeof(LuauState).GetMethod(nameof(LuauState.PushManaged))!;
			LUAU_STATE_PUSH_UNMANAGED = typeof(LuauState).GetMethod(nameof(LuauState.PushUnmanaged))!;
			LUAU_STATE_PUSH_ENUM = typeof(LuauState).GetMethods().FirstOrDefault(mtd => mtd.Name == nameof(LuauState.PushEnum) && mtd.GetGenericArguments().Length == 1 && mtd.GetParameters()[0].ParameterType.IsGenericMethodParameter)!;
			LUAU_STATE_PUSH_ENUM_I64 = typeof(LuauState).GetMethods().FirstOrDefault(mtd => mtd.Name == nameof(LuauState.PushEnum) && mtd.GetParameters()[0].ParameterType == typeof(long))!;
			LUAU_STATE_PUSH_DELEGATE = typeof(LuauState).GetMethod(nameof(LuauState.PushCSFunction), [typeof(Delegate)])!;
			LUAU_STATE_PUSH_METHOD_INFO = typeof(LuauState).GetMethod(nameof(LuauState.PushCSFunction), [typeof(MethodInfo)])!;
			LUAU_STATE_PUSH_CONSTRUCTOR_INFO = typeof(LuauState).GetMethod(nameof(LuauState.PushCSFunction), [typeof(ConstructorInfo)])!;
			LUAU_STATE_PUSH_FUNCTION = typeof(LuauState).GetMethod(nameof(LuauState.PushFunction))!;
			LUAU_STATE_PUSH_TABLE = typeof(LuauState).GetMethod(nameof(LuauState.PushTable))!;
			LUAU_STATE_PUSH_VECTOR2 = typeof(LuauState).GetMethod(nameof(LuauState.PushVector), [typeof(Vector2)])!;
			LUAU_STATE_PUSH_VECTOR3 = typeof(LuauState).GetMethod(nameof(LuauState.PushVector), [typeof(Vector3)])!;
			LUAU_STATE_PUSH_VECTOR4 = typeof(LuauState).GetMethod(nameof(LuauState.PushVector), [typeof(Vector4)])!;
			LUAU_STATE_PUSH_VECTOR128F = typeof(LuauState).GetMethod(nameof(LuauState.PushVector), [typeof(Vector128<float>)])!;
			LUAU_STATE_PUSH_LIGHT_USERDATA_TAGGED = typeof(LuauState).GetMethod(nameof(LuauState.PushLightUserdataTagged))!;

			LUAU_STATE_CALL = typeof(LuauState).GetMethod(nameof(LuauState.Call), [typeof(int), typeof(int)])!;
			LUAU_STATE_PCALL = typeof(LuauState).GetMethod(nameof(LuauState.PCall), [typeof(int), typeof(int)])!;
			LUAU_STATE_PUSH_VALUE = typeof(LuauState).GetMethod(nameof(LuauState.PushValue))!;
			LUAU_STATE_SWAP = typeof(LuauState).GetMethod(nameof(LuauState.Swap))!;
			LUAU_STATE_INSERT = typeof(LuauState).GetMethod(nameof(LuauState.Insert))!;
			LUAU_STATE_REPLACE = typeof(LuauState).GetMethod(nameof(LuauState.Replace))!;
			LUAU_STATE_REMOVE = typeof(LuauState).GetMethod(nameof(LuauState.Remove))!;
			LUAU_STATE_DISPOSE = typeof(LuauState).GetMethod("DisposeExtern", BindingFlags.Instance | BindingFlags.NonPublic)!;

			LUAU_STATE_ENTER_LOCK = typeof(LuauState).GetMethod(nameof(LuauState.EnterLock), BindingFlags.Instance | BindingFlags.NonPublic)!;
			LUAU_STATE_EXIT_LOCK = typeof(LuauState).GetMethod(nameof(LuauState.ExitLock), BindingFlags.Instance | BindingFlags.NonPublic)!;

			LUAU_REF = typeof(LuauState).GetMethod(nameof(LuauState.Ref))!;

			TYPE_IS_ASSIGNABLE_TO = typeof(Type).GetMethod(nameof(Type.IsAssignableTo))!;
			GET_TYPE_FROM_HANDLE = typeof(Type).GetMethod(nameof(Type.GetTypeFromHandle))!;
			GET_METHOD_FROM_HANDLE = typeof(MethodBase).GetMethod(nameof(MethodBase.GetMethodFromHandle), [typeof(RuntimeMethodHandle)])!;
			GET_TYPE_BY_TAG = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.GetTypeByTag))!;
			TYPE_ID_IS_ASSIGNABLE_TO = typeof(LuauTypeToIDBinding).GetMethod(nameof(LuauTypeToIDBinding.IsAssignableTo))!;
			IS_REFERENCE_OR_CONTAINS_REFERENCES = typeof(RuntimeHelpers).GetMethod(nameof(RuntimeHelpers.IsReferenceOrContainsReferences))!;
			SIZE_OF = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!;
			ENUM_TO_STRING = typeof(Enum).GetMethod(nameof(Enum.ToString), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, Type.EmptyTypes)!;
			OBJECT_TO_STRING = typeof(object).GetMethod(nameof(ToString), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public, Type.EmptyTypes)!;
			STRINGNAME_TO_STRING = typeof(StringName).GetMethod(nameof(StringName.ToString), BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public)!;
			STRING_CONCAT_2 = typeof(string).GetMethod(nameof(string.Concat), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string)])!;
			STRING_CONCAT_3 = typeof(string).GetMethod(nameof(string.Concat), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string), typeof(string)])!;
			STRING_CONCAT_4 = typeof(string).GetMethod(nameof(string.Concat), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string), typeof(string), typeof(string)])!;
			STRING_GET_LENGTH = typeof(string).GetProperty(nameof(string.Length))!.GetMethod!;
			STRING_EQUALS = typeof(string).GetMethod(nameof(string.Equals), BindingFlags.Public | BindingFlags.Static, [typeof(string), typeof(string), typeof(StringComparison)])!;
			STRING_STARTS_WITH = typeof(string).GetMethod(nameof(string.StartsWith), BindingFlags.Public | BindingFlags.Instance, [typeof(string)])!;
			MEMBER_INFO_GET_NAME = typeof(MemberInfo).GetProperty(nameof(MemberInfo.Name))!.GetMethod!;
			MEMORY_MARSHAL_READ = typeof(MemoryMarshal).GetMethod(nameof(MemoryMarshal.Read))!;
			MEMORY_MARSHAL_READ_USERDATA_HANDLE = MEMORY_MARSHAL_READ.MakeGenericMethod(typeof(UserdataHandle));
			GC_HANDLE_ALLOC = typeof(GCHandle).GetMethod(nameof(GCHandle.Alloc), [typeof(object)])!;
			GC_HANDLE_FROM_INTPTR = typeof(GCHandle).GetMethod(nameof(GCHandle.FromIntPtr))!;
			GC_HANDLE_TO_INTPTR = typeof(GCHandle).GetMethod(nameof(GCHandle.ToIntPtr))!;
			GC_HANDLE_GET_TARGET = typeof(GCHandle).GetProperty(nameof(GCHandle.Target))!.GetMethod!;
			GC_HANDLE_IS_ALLOCATED = typeof(GCHandle).GetProperty(nameof(GCHandle.IsAllocated))!.GetMethod!;
			USERDATA_HANDLE_TYPE = typeof(UserdataHandle).GetField(nameof(UserdataHandle.type), BindingFlags.NonPublic | BindingFlags.Instance)!;
			USERDATA_HANDLE_VALUE = typeof(UserdataHandle).GetField(nameof(UserdataHandle.value), BindingFlags.NonPublic | BindingFlags.Instance)!;
			EXCEPTION_GET_MESSAGE = typeof(Exception).GetProperty(nameof(Exception.Message))!.GetMethod!;

			AS_VECTOR2 = typeof(Vector).GetMethod(nameof(Vector.AsVector2), [typeof(Vector4)])!;
			AS_VECTOR3 = typeof(Vector).GetMethod(nameof(Vector.AsVector3), [typeof(Vector4)])!;
			FROM_VECTOR2_TO_4 = typeof(Vector).GetMethod(nameof(Vector.AsVector4), [typeof(Vector2)])!;
			FROM_VECTOR3_TO_4 = typeof(Vector).GetMethod(nameof(Vector.AsVector4), [typeof(Vector3)])!;
			AS_VECTOR128F = typeof(Vector128).GetMethod(nameof(Vector128.AsVector128), [typeof(Vector4)])!;

#if LUAU_ALWAYS_PRINT_ERRORS
			ERROR_DEBUG = typeof(LuauState).GetMethod(nameof(LuauState.RichError))!;
#else
			ERROR_DEBUG = typeof(LuauState).GetMethod(nameof(LuauState.Error), [typeof(string)])!;
#endif
			PRINT_DEBUG = typeof(MethodCallAdapter).GetMethod(nameof(PrintDebug), BindingFlags.Static | BindingFlags.NonPublic)!;
			LUAU_STATE_DUMP_STACK_VALUES = typeof(LuauState).GetMethod(nameof(LuauState.DumpStackValues))!;

			LUAU_STATE_CURRENT = typeof(LuauState).GetField(nameof(LuauState._current), BindingFlags.Static | BindingFlags.NonPublic)!;

#if GENERATE_DEBUGGING_ASSEMBLY
			DYNAMIC_ASSEMBLY = new PersistedAssemblyBuilder(new AssemblyName("LuauBindingCode"), typeof(object).Assembly);
			DYNAMIC_MODULE = DYNAMIC_ASSEMBLY.DefineDynamicModule("LuauBindingCode");
			DYNAMIC_TYPE = DYNAMIC_MODULE.DefineType("LuauTranslationLayer");
#endif

		}

		internal static void PrintDebug(object message) => GD.Print(message);

		/// <summary>
		/// Emits <see cref="PrintDebug"/> with a convenience for strings that involve literals and variables.
		/// </summary>
		/// <param name="il"></param>
		/// <param name="text"></param>
		private static void EmitPrintDebug(ILGenerator il, params List<ConstOrLocal<string>> text) {
			GeneralUtilities.EmitManyStrings(il, text);
			il.Emit(OpCodes.Call, PRINT_DEBUG);
		}

#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
		internal static ReadOnlySpan<byte> NewROSHack(size_t ptr, int length) {
			return new ReadOnlySpan<byte>((void*)ptr, length);
		}
#endif

		/// <summary>
		/// A helper method which allows adding things to the indexed lookup in parallel, ensuring a
		/// deterministic order without locking (other than to resize the array).
		/// </summary>
		/// <param name="method"></param>
		private static void AddToIndexedLookup(AdaptedMethod method) {
			if (method.Adapter.Method.Name.StartsWith("<LUAU_BRIDGE>", StringComparison.Ordinal)) {
				string hex = method.Adapter.Method.Name[14..22];
				int ordinal = int.Parse(hex, System.Globalization.NumberStyles.HexNumber);
				if (ordinal >= INDEXED_LOOKUP_WIP.Length) {
					lock (INDEXED_LOOKUP_RESIZE_LOCK) {
						if (ordinal >= INDEXED_LOOKUP_WIP.Length) {
							Array.Resize(ref INDEXED_LOOKUP_WIP, INDEXED_LOOKUP_WIP.Length << 1);
						}
					}
				}
				INDEXED_LOOKUP_WIP[ordinal] = method;
			}
		}

		/// <summary>
		/// Given member information acquired by <see cref="MetatableBuilder"/>, this will translate every member that is applicable
		/// into a C function, which can be used to build a metatable. The returned list has the names of the metatable field,
		/// and the corresponding C function.
		/// </summary>
		/// <param name="members"></param>
		internal static List<(string, AdaptedMethod)> GetAllMembers(Type type, MetatableBuilder.WrappedMembersCache members) {
			try {
				bool hasILError = false;
				if (members.Type == typeof(void)) return [];

				List<(string, AdaptedMethod)> returnValues = [];
				if (members.Constructor != null) {
					AdaptedMethod? ctor = GenerateAdapter(members.Constructor, ref hasILError, MDTOKEN_LOOKUP_PENDING);
					if (hasILError) throw new InvalidProgramException($"Member {members.Constructor} failed to translate due to malformed IL.");
					AddToIndexedLookup(ctor!);
#if CONSTRUCTORS_USE_CALL
					returnValues.Add(("__call", ctor!));
#else
					returnValues.Add(("new", ctor!));
#endif
				}
				foreach (MetatableBuilder.MethodBinding method in members.Methods) {
					if (method.IsPropertyAccessor) continue;
					// Skip [string ToString()], we always want it no matter what and it'll be part of the metamethods.
					if (method.Method != null) {
						if (!method.Method.IsStatic && method.Method.Name == nameof(ToString) && method.Method.ReturnType == typeof(string) && method.Method.GetParameters().Length == 0) continue;

						AdaptedMethod? function = GenerateAdapter(method.Method, ref hasILError, MDTOKEN_LOOKUP_PENDING);
						if (hasILError) throw new InvalidProgramException($"Member {method.Method} failed to translate due to malformed IL.");
						AddToIndexedLookup(function!);
						returnValues.Add((function!.PrettyName, function));
					} else {
						AdaptedMethod function = new AdaptedMethod {
							Adapter = method.CFunction!,
							Original = null,
							PrettyName = method.Name
						};
						AddToIndexedLookup(function!);
						returnValues.Add((function!.PrettyName, function));
					}
				}
				foreach (KeyValuePair<string, AdaptedMethod> binding in GenerateMetamethodsAndUtils(members.Type, members.Properties, members.Methods, ref hasILError)) {
					if (hasILError) throw new InvalidProgramException($"Metamethod for {members.Type} failed to translate due to malformed IL.");
					AddToIndexedLookup(binding.Value);
					returnValues.Add((binding.Key, binding.Value));
				}

				if (hasILError) throw new InvalidProgramException();

				return returnValues;
			} catch (InvalidProgramException) {
#if GENERATE_DEBUGGING_ASSEMBLY
				_ = DYNAMIC_TYPE.CreateType();
				GenerateAssembly(true);
#endif
				Debugger.Break();
				throw;
			}
		}

		/// <summary>
		/// To be called after all metatables have been created. This turns all of the caches into their frozen/immutable counterparts
		/// for performance.
		/// </summary>
		/// <exception cref="InvalidOperationException">This is called more than once.</exception>
		internal static void FreezeLookups() {
			if (MDTOKEN_LOOKUP != null) {
				throw new InvalidOperationException("Attempt to freeze twice.");
			}
			INDEXED_LOOKUP = INDEXED_LOOKUP_WIP.AsSpan(0, _nextAllocatedMethodIndex).ToImmutableArray();
			MDTOKEN_LOOKUP = MDTOKEN_LOOKUP_PENDING.ToFrozenDictionary();
			INDEXED_LOOKUP_WIP = null;
			MDTOKEN_LOOKUP_PENDING = null;

#if GENERATE_DEBUGGING_ASSEMBLY
			_ = DYNAMIC_TYPE.CreateType();
			GenerateAssembly(true);
#endif
		}

		/// <summary>
		/// Resolves the translation layer function for the provided <paramref name="callback"/>, or raises <see cref="KeyNotFoundException"/>.
		/// </summary>
		/// <param name="callback"></param>
		/// <returns></returns>
		internal static LuauCFunction GetCFunction(Delegate callback) {
			return MDTOKEN_LOOKUP[callback.Method.MetadataToken].Adapter;
		}

		/// <summary>
		/// Resolves the translation layer function for the provided <paramref name="method"/>, or raises <see cref="KeyNotFoundException"/>.
		/// </summary>
		/// <param name="callback"></param>
		/// <returns></returns>
		internal static LuauCFunction GetCFunction(MethodBase method) {
			return MDTOKEN_LOOKUP[method.MetadataToken].Adapter;
		}

		/// <summary>
		/// Resolves the translation layer function for the provided <paramref name="callback"/>, or raises <see cref="KeyNotFoundException"/>,
		/// and returns its plain English name.
		/// </summary>
		/// <param name="callback"></param>
		/// <returns></returns>
		internal static string GetPrettyName(Delegate callback) {
			return MDTOKEN_LOOKUP[callback.Method.MetadataToken].PrettyName;
		}

		/// <summary>
		/// Resolves the translation layer function for the provided <paramref name="method"/>, or raises <see cref="KeyNotFoundException"/>,
		/// and returns its plain English name.
		/// </summary>
		/// <param name="callback"></param>
		/// <returns></returns>
		internal static string GetPrettyName(MethodBase method) {
			return MDTOKEN_LOOKUP[method.MetadataToken].PrettyName;
		}


#if GENERATE_DEBUGGING_ASSEMBLY
		private static MemoryStream GenerateAssembly(bool saveToDisk) {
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
#endif

		/// <summary>
		/// Provided with the original copy of an implemented method, this will generate its Luau C Function, which can be pushed to Luau.
		/// When called, its arguments are all translated into their corresponding C# types, and then the <paramref name="method"/> is invoked
		/// naturally.
		/// <para/>
		/// Returns null if method compilation failed due to an IL mistake.
		/// </summary>
		/// <param name="method">The method to wrap.</param>
		/// <param name="hasILError">Will be set to true if compilation fails.</param>
		/// <returns></returns>
		private static AdaptedMethod? GenerateAdapter(MethodInfo method, ref bool hasILError, ConcurrentDictionary<int, AdaptedMethod> cache) {
			return GeneratorImplementations.GenerateClassMethodAdapter(method, ref _nextAllocatedMethodIndex, ref hasILError, cache);
		}

		/// <summary>
		/// Provided with the original copy of a constructor, this will generate its Luau C Function, which can be pushed to Luau.
		/// When called, its arguments are all translated into their corresponding C# types, and then the <paramref name="constructor"/> is invoked
		/// naturally, returning the new instance to Luau.
		/// <para/>
		/// Returns null if method compilation failed due to an IL mistake.
		/// </summary>
		/// <param name="constructor">The constructor to wrap.</param>
		/// <param name="hasILError">Will be set to true if compilation fails.</param>
		/// <returns></returns>
		private static AdaptedMethod? GenerateAdapter(ConstructorInfo constructor, ref bool hasILError, ConcurrentDictionary<int, AdaptedMethod> cache) {
			return GeneratorImplementations.GenerateClassConstructorAdapter(constructor, ref _nextAllocatedMethodIndex, ref hasILError, cache);
		}

		/// <summary>
		/// Provided with a supported type, this will generate the appropriate C Function(s) which represent the metamethods supported by the type.
		/// The returned dictionary contains keys of the metamethod names, and values of the <see cref="LuauCFunction"/> that represents them.
		/// <para/>
		/// On classes, this will generate <c>__index</c> and <c>__newindex</c> to allow accessing properties. If the type is enumerable, and the
		/// <see cref="ExposeToLuauAttribute"/>
		/// <para/>
		/// <strong>Note:</strong> Not all metamethods use this technique. Some will actually fall back to a standard adapter.
		/// </summary>
		/// <param name="type">The type to generate the indexer for.</param>
		/// <param name="properties">Only required if the type is <em>not</em> an enum type. Stores the properties as acquired by <see cref="MetatableBuilder"/>.</param>
		/// <param name="methods">Only required if the type is <em>not</em> an enum type. Stores the methods as acquired by <see cref="MetatableBuilder"/>.</param>
		/// <param name="hasILError">Will be set to true if compilation fails.</param>
		/// <returns></returns>
		private static OrderedDictionary<string, AdaptedMethod> GenerateMetamethodsAndUtils(Type type, ImmutableArray<MetatableBuilder.PropertyBinding> properties, ImmutableArray<MetatableBuilder.MethodBinding> methods, ref bool hasILError) {
			if (type.IsEnum) {
				return GeneratorImplementations.GenerateEnumMethods(type, ref _nextAllocatedMethodIndex, ref hasILError);
			} else {
				ExposeToLuauAttribute attribute = type.GetCustomAttribute<ExposeToLuauAttribute>()!;
				Type? enumerableType = attribute?.IterateAs;
				/*
				int candidateCount = 0;
				if (enumerableType == null) {
					foreach (Type itf in type.GetInterfaces()) {
						if (itf.IsGenericType && itf.GetGenericTypeDefinition() == typeof(IEnumerable<>)) {
							Type enumeratedType = itf.GetGenericArguments()[0];
							if (LuauCompliance.IsLuauCompatibleType(enumeratedType, true)) {
								enumerableType ??= itf;
								candidateCount++;
							}
						}
					}
				}
				// If there's ambiguity, don't pick.
				if (candidateCount > 1) {
					enumerableType = null;
				}
				*/

				OrderedDictionary<string, AdaptedMethod> result = [];
				(AdaptedMethod? index, AdaptedMethod? newindex, AdaptedMethod? tostring, AdaptedMethod? iter) = GeneratorImplementations.GenerateIndexersAndIterator(type, enumerableType, properties, methods, ref _nextAllocatedMethodIndex, ref hasILError);
				if (index != null) result["__index"] = index;
				if (newindex != null) result["__newindex"] = newindex;
				if (tostring != null) result["__tostring"] = tostring;
				if (iter != null) result["__iter"] = iter;
				
				return result;
			}
		}

		public sealed class AdaptedMethod {

			/// <summary>
			/// The original method that was adapted. This will be <see langword="null"/> on synthetic methods like
			/// property accessors (which are actually just a long switch statement in <c>__(new)index</c>, not the
			/// literal getter/setter) or <see cref="IEnumerable{T}.GetEnumerator"/> which is used as a backing call
			/// in a synthetic <c>__iter</c> metamethod.
			/// </summary>
			public required MethodBase? Original { get; init; }

			/// <summary>
			/// The pretty name of this method. When available, this is the same as <see cref="Original"/>'s name, but
			/// otherwise it is some manually chosen name, like the name of the metamethod or the name of the type for constructors.
			/// </summary>
			public required string PrettyName { get; init; }

			/// <summary>
			/// The compiled adapter delegate. This may be an entire metamethod.
			/// </summary>
			public required LuauCFunction Adapter { get; init; }

			internal AdaptedMethod() { }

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
