using System;
using System.Collections;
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
using System.Xml.Linq;

using Luau.API;
using Luau.API.Types;
using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Native;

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
		[AllowNull] private static Dictionary<int, AdaptedMethod> MDTOKEN_LOOKUP_PENDING = [];

		/// <summary>
		/// The staging version of <see cref="INDEXED_LOOKUP"/>.
		/// </summary>
		[AllowNull] private static List<AdaptedMethod> INDEXED_LOOKUP_WIP = [];

		/// <summary>
		/// Stores every single member, by type.
		/// </summary>
		private static readonly Dictionary<Type, ImmutableArray<(string, AdaptedMethod)>> ALL_MEMBERS = [];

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
		/// A reference to the <see cref="LuauState.TypeNameOf(LuauType)"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_TYPE_NAME_OF_ENUM;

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
		/// A reference to the <see cref="LuauState.RepresentsSameCSType"/> method.
		/// </summary>
		private static readonly MethodInfo LUAU_STATE_REPRESENTS_SAME_CSHARP_TYPE;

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
		/// A reference to the <see cref="PrintDebug(string)"/> method.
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
			LUAU_STATE_TYPE_NAME_OF_ENUM = typeof(LuauState).GetMethod(nameof(LuauState.TypeNameOf))!;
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
			LUAU_STATE_GET_METATABLE_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.GetMetatableField))!;

			LUAU_STATE_RAWEQUAL = typeof(LuauState).GetMethod(nameof(LuauState.RawEqual))!;
			LUAU_STATE_LESS_THAN = typeof(LuauState).GetMethod(nameof(LuauState.LessThan))!;
			LUAU_STATE_LESS_EQUAL = typeof(LuauState).GetMethod(nameof(LuauState.LessThanOrEqual))!;
			LUAU_STATE_GREATER_THAN = typeof(LuauState).GetMethod(nameof(LuauState.GreaterThan))!;
			LUAU_STATE_GREATER_EQUAL = typeof(LuauState).GetMethod(nameof(LuauState.GreaterThanOrEqual))!;

			LUAU_STATE_RAW_GET_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.RawGetField))!;
			LUAU_STATE_GET_FIELD = typeof(LuauState).GetMethod(nameof(LuauState.GetField))!;

			LUAU_STATE_PUSH_CLASS_METATABLE_FOR_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.PushClassMetatableForType))!;
			LUAU_STATE_GET_CLASS_VALUE_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.GetClassValueType))!;
			LUAU_STATE_GET_MATCHING_CLASS_VALUE_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.GetMatchingClassValueType))!;
			LUAU_STATE_REPRESENTS_SAME_CSHARP_TYPE = typeof(LuauState).GetMethod(nameof(LuauState.RepresentsSameCSType))!;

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
			LUAU_STATE_PUSH_STRING = typeof(LuauState).GetMethod(nameof(LuauState.PushString))!;
			LUAU_STATE_PUSH_MANAGED = typeof(LuauState).GetMethod(nameof(LuauState.PushManaged))!;
			LUAU_STATE_PUSH_UNMANAGED = typeof(LuauState).GetMethod(nameof(LuauState.PushUnmanaged))!;
			LUAU_STATE_PUSH_ENUM = typeof(LuauState).GetMethod(nameof(LuauState.PushEnum))!;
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
			ERROR_DEBUG = typeof(LuauState).GetMethod(nameof(LuauState.Error))!;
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

		internal static void PrintDebug(string message) => GD.Print(message);

		/// <summary>
		/// Emits <see cref="PrintDebug(string)"/> with a convenience for strings that involve literals and variables.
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
#if false

		/// <summary>
		/// Provided with a pointer value acquired via <see cref="LuauState.ToPointer(int)"/>, this will attempt
		/// to find and return the <see cref="LuauCFunction"/> that it represents.
		/// <para/>
		/// This also returns the original <see cref="MethodBase"/> which is represented. Note that this will be
		/// <see langword="null"/> on <c>__index</c> and <c>__newindex</c>, which are entirely synthetic and have
		/// no underlying C# method to call.
		/// </summary>
		/// <param name="pointer">The pointer to the function as acquired by <see cref="LuauState.ToPointer(int)"/>.</param>
		/// <returns></returns>
		internal static bool TryGetCSFunctionFromName(string name, out (MethodBase? originalCSharp, LuauCFunction adapter) result) {
			if (name.Length < 22) {
				result = default;
				return false;
			}
			string hexSegment = name[14..22];
			if (int.TryParse(hexSegment, System.Globalization.NumberStyles.HexNumber, null, out int index)) {
				if (index >= 0 && index < INDEXED_LOOKUP.Length) {
					result = INDEXED_LOOKUP[index];
					return true;
				}
			}
			result = default;
			return false;
		}


		#region Core Generation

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
#if GENERATE_DEBUGGING_ASSEMBLY
			_ = DYNAMIC_TYPE.CreateType();
			GenerateAssembly(true);
#endif

			Dictionary<int, LuauCFunction> cache = [];
			Dictionary<Type, (LuauCFunction, LuauCFunction)> metamethodCache = [];
			Dictionary<Type, ImmutableArray<LuauCFunction>> enumMetamethodsCache = [];
			Dictionary<size_t, (MethodBase?, LuauCFunction)> pointerLookup = [];
			(MethodBase? originalCSharp, LuauCFunction adapter)[] lookup = new (MethodBase? originalCSharp, LuauCFunction adapter)[_nextAllocatedMethodIndex];

			foreach (KeyValuePair<int, (MethodBase, MethodBuilder?, DynamicMethod)> pending in PENDING_CACHE) {
				DynamicMethod realMethod = pending.Value.Item3;
				LuauCFunction function = realMethod.CreateDelegate<LuauCFunction>();
				string hexSegment = realMethod.Name[14..22];
				lookup[int.Parse(hexSegment, System.Globalization.NumberStyles.HexNumber)] = (pending.Value.Item1, function);
				cache[pending.Key] = function;
			}

			foreach (KeyValuePair<Type, ((MethodBuilder?, DynamicMethod) __index, (MethodBuilder?, DynamicMethod) __newindex)> pending in PENDING_METAMETHOD_CACHE) {
				DynamicMethod realIndex = pending.Value.__index.Item2;
				DynamicMethod realNewIndex = pending.Value.__newindex.Item2;
				LuauCFunction index = realIndex.CreateDelegate<LuauCFunction>();
				LuauCFunction newindex = realNewIndex.CreateDelegate<LuauCFunction>();
				string hexSegmentIndex = realIndex.Name[14..22];
				string hexSegmentNewIndex = realNewIndex.Name[14..22];
				lookup[int.Parse(hexSegmentIndex, System.Globalization.NumberStyles.HexNumber)] = (null, index);
				lookup[int.Parse(hexSegmentNewIndex, System.Globalization.NumberStyles.HexNumber)] = (null, newindex);
				metamethodCache[pending.Key] = (index, newindex);
			}

			foreach (KeyValuePair<Type, (MethodBuilder?, DynamicMethod)[]> pending in PENDING_ENUM_METHOD_CACHE) {
				(MethodBuilder?, DynamicMethod)[] methods = pending.Value;
				LuauCFunction[] functions = new LuauCFunction[methods.Length];
				for (int i = 0; i < methods.Length; i++) {
					DynamicMethod realMethod = methods[i].Item2;
					LuauCFunction function = realMethod.CreateDelegate<LuauCFunction>();
					string hexSegment = realMethod.Name[14..22];
					lookup[int.Parse(hexSegment, System.Globalization.NumberStyles.HexNumber)] = (null, function);
					functions[i] = function;
				}
				enumMetamethodsCache[pending.Key] = functions.ToImmutableArray();
			}

			CACHE = cache.ToFrozenDictionary();
			METAMETHOD_CACHE = metamethodCache.ToFrozenDictionary();
			INDEXED_LOOKUP = lookup.ToImmutableArray();
			ENUM_METHOD_CACHE = enumMetamethodsCache.ToFrozenDictionary();

			// Clear these since their data is no longer useful.
			PENDING_CACHE.Clear();
			PENDING_METAMETHOD_CACHE.Clear();
			PENDING_ENUM_METHOD_CACHE.Clear();
		}

		/// <summary>
		/// Instructs the adapter layer that this method should be callable by Luau, and so an adapter should be prepped for it.
		/// </summary>
		/// <param name="method">A specific <see cref="MethodInfo"/> for a method, or a <see cref="ConstructorInfo"/>.</param>
		/// <param name="isProperty">If <see langword="true"/>, the static invocation error message is tweaked to properly display the name of the property rather than the internal C# getter/setter method name.</param>
		internal static (MethodBase, MethodBuilder?, DynamicMethod) MakeLuaCallable(MethodBase method, bool isProperty) {
			if (PENDING_CACHE.TryGetValue(method.MetadataToken, out (MethodBase, MethodBuilder?, DynamicMethod) existing)) {
				return existing;
			}
			// For optimization, I'll build an expression for the call ahead of time. This will increase memory usage, however.
			// Small price to pay. I'd rather not have the wrapper be a bottleneck though.
			// ValidateDecoratedMethod(method, !isProperty);

			string name = $"<LUAU_BRIDGE>_{_nextAllocatedMethodIndex++:X8}_{(method.DeclaringType?.FullName ?? "")}::{method.Name}";

#if GENERATE_DEBUGGING_ASSEMBLY
			MethodBuilder methodAdapter = DYNAMIC_TYPE.DefineMethod(
				name,
				MethodAttributes.Static,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY
			);
#endif

			DynamicMethod dynamicMethod = new DynamicMethod(
				name,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY,
				true
			);

			WriteILToILGenerator(method, dynamicMethod.GetILGenerator(), isProperty);
#if GENERATE_DEBUGGING_ASSEMBLY
			WriteILToILGenerator(method, methodAdapter.GetILGenerator(), isProperty);
			PENDING_CACHE[method.MetadataToken] = (method, methodAdapter, dynamicMethod);
#else
			PENDING_CACHE[method.MetadataToken] = (method, null, dynamicMethod);
#endif

			return (method, methodAdapter, dynamicMethod);
		}


		private static void WriteILToILGenerator(MethodBase method, ILGenerator il, bool isProperty) {
			using (CoreFunctions.LuauMethod(il, out LocalBuilder stateLocal)) {
				
			}
		}

		/// <summary>
		/// The actual routine that writes IL code to the method. The <paramref name="method"/> can be a <see cref="MethodInfo"/> or <see cref="ConstructorInfo"/>.
		/// </summary>
		/// <param name="method">The <see cref="MethodInfo"/> or <see cref="ConstructorInfo"/> to wrap.</param>
		/// <param name="il">The <see cref="ILGenerator"/> to write to.</param>
		/// <param name="isProperty">If <see langword="true"/>, the static invocation error message is tweaked to properly display the name of the property rather than the internal C# getter/setter method name.</param>
		/// <exception cref="NotSupportedException"></exception>
		/// <exception cref="NotImplementedException"></exception>
		private static void WriteILToILGenerator_OLD(MethodBase method, ILGenerator il, bool isProperty) {
			LocalBuilder stateLocal = il.DeclareLocal(typeof(LuauState), false);
			LocalBuilder luauTypeLocal = il.DeclareLocal(typeof(LuauType), false);
			LocalBuilder userdataTagLocal = il.DeclareLocal(typeof(int), false);
			LocalBuilder userdataCLRTypeLocal = il.DeclareLocal(typeof(Type), false);
			LocalBuilder exceptionStorage = il.DeclareLocal(typeof(Exception), false);
			LocalBuilder returnedValueCount = il.DeclareLocal(typeof(int));
			LocalBuilder? userdataPtr = null;
			LocalBuilder? gcHandle = null;
			LocalBuilder? userdataHandle = null;
			LocalBuilder? userdataHandleType = null;

			EmitGetLuauStateOrThrow(il, stateLocal);

			// Begin a try/finally here. We MUST dispose of the LuauState. We also need to lock it.
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Call, LUAU_STATE_ENTER_LOCK);
			Label endOfExceptionBlock = il.BeginExceptionBlock();
			{
				if (method is MethodInfo inf && inf.Name == "ToString" && inf.GetParameters().Length == 0 && inf.ReturnType == typeof(string)) {

					////////////////// SPECIAL CASE BLOCK //////////////////
					// This allows __tostring() to work statically, by short circuiting the method when self is a table instead of a userdata,
					// and that table is rawequal to the original constructed metatable representing the C# type.

					Label notApplicableToStatic = il.DefineLabel();
					// Check type of self (table?):
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
					il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
					il.Emit(OpCodes.Bne_Un, notApplicableToStatic);

					// Check type tag:
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4_1);
					il.Emit(OpCodes.Ldstr, "__typetag");
					il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
					il.Emit(OpCodes.Brfalse, notApplicableToStatic);

					// Check real type:
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Dup);
					il.Emit(OpCodes.Ldc_I4_M1);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_INTEGER);
					il.Emit(OpCodes.Conv_I4);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, 1);
					il.Emit(OpCodes.Call, LUAU_STATE_POP);

					// Duplicated local used here
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CLASS_TABLE_FOR_TYPE);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, -2);
					il.Emit(OpCodes.Ldc_I4, -1);
					il.Emit(OpCodes.Call, LUAU_STATE_RAWEQUAL);

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, 2);
					il.Emit(OpCodes.Call, LUAU_STATE_POP);

					il.Emit(OpCodes.Brfalse, notApplicableToStatic);

					// Okay. It's a static access. Push the string and return right now!
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldstr, inf.DeclaringType!.Name ?? "<?>");
					il.Emit(OpCodes.Call, LUAU_STATE_PUSH_STRING);
					il.Emit(OpCodes.Ldc_I4, 1);
					il.Emit(OpCodes.Stloc, returnedValueCount);
					il.Emit(OpCodes.Leave, endOfExceptionBlock);

					il.MarkLabel(notApplicableToStatic);
				}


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
					il.Emit(OpCodes.Ldstr, $"Method '{method.Name}' is an instance method and should be called on an instance of {method.DeclaringType!.Name} with a ':' symbol, not a '.' symbol.");
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.Emit(OpCodes.Stloc, returnedValueCount);
					il.Emit(OpCodes.Leave, endOfExceptionBlock);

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
					object? parameterDefaultValue = hasDefaultValue ? parameterInfo.DefaultValue : null;

					// New hack:
					// [AllowNull] needs to allow null.
					// In this system, we can do it by actually declaring that the parameter has a default value.
					if (!parameterType.IsValueType && parameterInfo is not ThisParameterInfo && parameterInfo.GetCustomAttribute<AllowNullAttribute>() != null) {
						hasDefaultValue = true;
					}

					// The stack is fresh for a function call. At 0, it's the function we just called. So start from i+1.
					int luauStackIndex = i + 1;

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, luauStackIndex);
					il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
					il.Emit(OpCodes.Stloc, luauTypeLocal);

					Label nextIteration = il.DefineLabel();

					bool isInteger = IsPrimitiveIntegerType(parameterType, out OpCode intConversionCode);
					bool isFloat = IsPrimitiveFloatType(parameterType, out OpCode floatConversionCode);
					if (isInteger || isFloat) {
						EmitValidateLuaTypeSubOld(il, endOfExceptionBlock, returnedValueCount, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, luauStackIndex, [LuauType.Number, LuauType.Integer]);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);


						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4, luauStackIndex);
						il.Emit(OpCodes.Call, isInteger ? LUAU_STATE_TO_INTEGER : LUAU_STATE_TO_NUMBER);

						if (intConversionCode != OpCodes.Conv_I8 && floatConversionCode != OpCodes.Conv_R8) {
							// Only emit a conversion operator if we are not already the right type (int64, double)
							il.Emit(isInteger ? intConversionCode : floatConversionCode);
						}

						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

					} else if (parameterType == typeof(bool)) {
						EmitValidateLuaTypeSubOld(il, endOfExceptionBlock, returnedValueCount, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, luauStackIndex, [LuauType.Boolean]);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4, luauStackIndex);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_BOOLEAN);

						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

					} else if (parameterType == typeof(string) || parameterType == typeof(StringName)) {
						EmitValidateLuaTypeSubOld(il, endOfExceptionBlock, returnedValueCount, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, luauStackIndex, [LuauType.String]);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);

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

					} else if (parameterType == typeof(LuauFunctionHandle)) {
						EmitValidateLuaTypeSubOld(il, endOfExceptionBlock, returnedValueCount, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, luauStackIndex, [LuauType.Function]);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);

						// Make a reference to the function.
						// It does all the hard work of getting the reference and stuff.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4, luauStackIndex);
						il.Emit(OpCodes.Newobj, CTOR_LUAU_FUNCTION_HANDLE);

						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

					} else if (parameterType == typeof(Vector4) || parameterType == typeof(Vector3) || parameterType == typeof(Vector2) || parameterType == typeof(Vector128<float>)) {
						EmitValidateLuaTypeSubOld(il, endOfExceptionBlock, returnedValueCount, parameterInfo, stateLocal, luauTypeLocal, isNullable || hasDefaultValue, luauStackIndex, [LuauType.Vector]);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);

						// Make a reference to the function.
						// It does all the hard work of getting the reference and stuff.
						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldc_I4, luauStackIndex);
						il.Emit(OpCodes.Call, LUAU_STATE_TO_VECTOR);
						if (parameterType == typeof(Vector3)) {
							il.Emit(OpCodes.Call, AS_VECTOR3);
						} else if (parameterType == typeof(Vector2)) {
							il.Emit(OpCodes.Call, AS_VECTOR2);
						} else if (parameterType == typeof(Vector128<float>)) {
							il.Emit(OpCodes.Call, AS_VECTOR128F);
						}

						EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);

					} else if (parameterType.IsEnum) {
						throw new NotSupportedException("You forgot to implement enums, Xan!");

					} else if (isLuauType) {
						gcHandle ??= il.DeclareLocal(typeof(GCHandle));
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
						userdataPtr ??= il.DeclareLocal(typeof(size_t));
#else
						userdataPtr ??= il.DeclareLocal(typeof(void*));
#endif
						userdataHandle ??= il.DeclareLocal(typeof(UserdataHandle));
						userdataHandleType ??= il.DeclareLocal(typeof(UserdataType));

						EmitValidateLuaUserdataTypeSubOld(il, endOfExceptionBlock, returnedValueCount, luauStackIndex, parameterInfo.Name, parameterInfo.ParameterType, stateLocal, luauTypeLocal, userdataTagLocal, userdataCLRTypeLocal, isNullable);
						EmitNullableAndDefaultHandler(il, luauTypeLocal, thisParameterLocal, parameterType, isNullable, hasDefaultValue, parameterDefaultValue, nextIteration);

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
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Stloc, returnedValueCount);
						il.Emit(OpCodes.Leave, endOfExceptionBlock);

						il.MarkLabel(sizeIsOK);
						il.Emit(OpCodes.Ldloc, userdataPtr);
						il.Emit(OpCodes.Ldc_I4, Unsafe.SizeOf<UserdataHandle>());
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
						il.Emit(OpCodes.Call, FAKE_CTOR_READ_ONLY_SPAN_BYTE);
#else
						il.Emit(OpCodes.Newobj, CTOR_READ_ONLY_SPAN_BYTE);
#endif
						il.Emit(OpCodes.Call, MEMORY_MARSHAL_READ_USERDATA_HANDLE);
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
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Stloc, returnedValueCount);
						il.Emit(OpCodes.Leave, endOfExceptionBlock);

						if (isUnmanaged) {
							// We are unmanaged. If we got managed, error:
							il.MarkLabel(isManagedUD);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, $"CRITICAL: Invalid UserdataHandle type! Got managed handle for unmanaged type {parameterType.Name}");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.Emit(OpCodes.Stloc, returnedValueCount);
							il.Emit(OpCodes.Leave, endOfExceptionBlock);

							// Otherwise, carry on:
							il.MarkLabel(isUnmanagedUD);
							il.Emit(OpCodes.Ldloc, userdataHandle);
							il.Emit(OpCodes.Ldfld, USERDATA_HANDLE_VALUE);

							// It's already ssize_t, interchangeable with void*. Just load the size.
							il.Emit(OpCodes.Ldc_I4, SizeOf(parameterType));
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
							il.Emit(OpCodes.Call, FAKE_CTOR_READ_ONLY_SPAN_BYTE);
#else
							il.Emit(OpCodes.Newobj, CTOR_READ_ONLY_SPAN_BYTE);
#endif
							il.Emit(OpCodes.Call, MEMORY_MARSHAL_READ.MakeGenericMethod(parameterType));

							EmitStoreNullable(il, parameterType, thisParameterLocal, isNullable);
						} else {
							// We are managed. If we got unmanaged, error:
							il.MarkLabel(isUnmanagedUD);
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, $"CRITICAL: Invalid UserdataHandle type! Got unmanaged handle for managed type {parameterType.Name}");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.Emit(OpCodes.Stloc, returnedValueCount);
							il.Emit(OpCodes.Leave, endOfExceptionBlock);

							// Otherwise, carry on:
							il.MarkLabel(isManagedUD);
							Label gcHandleIsAllocated = il.DefineLabel();

							il.Emit(OpCodes.Ldloc, userdataHandle);
							il.Emit(OpCodes.Ldfld, USERDATA_HANDLE_VALUE); // Goodbye UserdataHandle
							il.Emit(OpCodes.Call, GC_HANDLE_FROM_INTPTR);
							il.Emit(OpCodes.Stloc, gcHandle);
							il.Emit(OpCodes.Ldloca, gcHandle);
							il.Emit(OpCodes.Call, GC_HANDLE_IS_ALLOCATED);
							il.Emit(OpCodes.Brtrue, gcHandleIsAllocated);

							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, "CRITICAL: UserdataHandle's GCHandle was not allocated!");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.Emit(OpCodes.Stloc, returnedValueCount);
							il.Emit(OpCodes.Leave, endOfExceptionBlock);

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


				// Must be up here; stack must be empty to enter a try block.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Stsfld, LUAU_STATE_CURRENT);
				il.BeginExceptionBlock();
				{
					for (int i = 0; i < localsForParameters.Length; i++) {
						il.Emit(OpCodes.Ldloc, localsForParameters[i]);
					}
					// If it's an instance method, use callvirt.
					if (method is MethodInfo methodInfo) {
						il.Emit((method.IsStatic || !method.IsVirtual) ? OpCodes.Call : OpCodes.Callvirt, methodInfo);

						LocalBuilder? methodReturnValue = null;
						EmitPushAllToLuauStack(il, methodInfo.ReturnType, genericTypeArguments, genericMethodArguments, stateLocal, returnedValueCount, ref methodReturnValue);

					} else if (method is ConstructorInfo ctorInfo) {
						LocalBuilder ctorReturnType = il.DeclareLocal(ctorInfo.DeclaringType!);

						il.Emit(OpCodes.Newobj, ctorInfo);
						il.Emit(OpCodes.Stloc, ctorReturnType);
						EmitPushToLuauStack(il, genericTypeArguments, genericMethodArguments, stateLocal, ctorReturnType, 0);
						il.Emit(OpCodes.Ldc_I4_1);
						il.Emit(OpCodes.Stloc, returnedValueCount);

					}
				}
				il.BeginCatchBlock(typeof(Exception));
				{
					il.Emit(OpCodes.Stloc, exceptionStorage);
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldloc, exceptionStorage);
					il.Emit(OpCodes.Callvirt, EXCEPTION_GET_MESSAGE);
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.Emit(OpCodes.Stloc, returnedValueCount);
				}
				il.BeginFinallyBlock();
				{
					il.Emit(OpCodes.Ldnull);
					il.Emit(OpCodes.Stsfld, LUAU_STATE_CURRENT);
				}
				il.EndExceptionBlock();
			}
			il.BeginFinallyBlock();
			{
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_EXIT_LOCK);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_DISPOSE);
			}
			il.EndExceptionBlock();

			il.Emit(OpCodes.Ldloc, returnedValueCount);
			il.Emit(OpCodes.Ret);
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


		#region (New)Index Metamethods

		/// <summary>
		/// Generates <c>__index</c> and <c>__newindex</c> functions for the table representing a type.
		/// </summary>
		/// <param name="declaringType">The type that the properties belong to.</param>
		/// <param name="properties">Every property of a type, regardless of if they are static.</param>
		/// <param name="isStatic">If <see langword="true"/>, access static properties. Otherwise, access instance properties.</param>
		/// <returns></returns>
		public static void MakeIndexingMetamethods_OLD(Type declaringType, ImmutableArray<PropertyBinding> properties) {
			// One shortcut I can take to optimize the lookup is to use the length of the string to filter the possibilities.

			string indexName = $"<LUAU_BRIDGE>_{_nextAllocatedMethodIndex++:X8}_{declaringType.FullName ?? ""}::<METAMETHOD>__index";
			string newindexName = $"<LUAU_BRIDGE>_{_nextAllocatedMethodIndex++:X8}_{declaringType.FullName ?? ""}::<METAMETHOD>__newindex";

			DynamicMethod index = new DynamicMethod(
				indexName,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY,
				true
			);
			DynamicMethod newindex = new DynamicMethod(
				newindexName,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY,
				true
			);
			ILGenerator indexIL = index.GetILGenerator();
			ILGenerator newindexIL = newindex.GetILGenerator();

#if GENERATE_DEBUGGING_ASSEMBLY
			MethodBuilder indexSaved = DYNAMIC_TYPE.DefineMethod(
				indexName,
				MethodAttributes.Static,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY
			);

			MethodBuilder newindexSaved = DYNAMIC_TYPE.DefineMethod(
				newindexName,
				MethodAttributes.Static,
				typeof(int),
				LUAU_STATE_CTOR_TYPE_ARRAY
			);

#endif

			Type[]? genericTypeArguments = declaringType.IsGenericType ? declaringType.GetGenericArguments() : null;
			EmitIndexingMetamethod(indexIL, declaringType, genericTypeArguments, properties, true);
			EmitIndexingMetamethod(newindexIL, declaringType, genericTypeArguments, properties, false);
			PENDING_METAMETHOD_CACHE[declaringType] = ((null, index), (null, newindex));
#if GENERATE_DEBUGGING_ASSEMBLY
			EmitIndexingMetamethod(indexSaved.GetILGenerator(), declaringType, genericTypeArguments, properties, true);
			EmitIndexingMetamethod(newindexSaved.GetILGenerator(), declaringType, genericTypeArguments, properties, false);
			PENDING_METAMETHOD_CACHE[declaringType] = ((indexSaved, index), (newindexSaved, newindex));
#endif
		}

		/// <summary>
		/// This is used by <see cref="MetatableBuilder"/> when assembling metatables so that properties work. It emits the IL necessary to query for every known
		/// property in both <c>__index</c> and <c>__newindex</c>, and either access that property, display an error indicating the property is read-only/write-only,
		/// or emit an error for no such property existing. This also handles the location of methods.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> to write the method with.</param>
		/// <param name="declaringType">The type that the property is declared on.</param>
		/// <param name="genericTypeArguments">If the type that the property is declared on is generic, these are the type arguments of the constructed generic type. <see langword="null"/> otherwise.</param>
		/// <param name="properties">The list of all properties of a class or instance (see <paramref name="isStatic"/>). This stores both getter, setter, and name, so that appropriate code can be generated for reading/writing.</param>
		/// <param name="isWritingIndex">If true, this is being called for <c>__index</c>. Otherwise, it is being called for <c>__newindex</c>.</param>
		private static void EmitIndexingMetamethod_OLD(ILGenerator il, Type declaringType, Type[]? genericTypeArguments, ImmutableArray<PropertyBinding> properties, bool isWritingIndex) {
			int shortestName = int.MaxValue;
			int longestName = int.MinValue;
			foreach (PropertyBinding property in properties) {
				if (!property.IsNull) {
					int length = property.Name.Length;
					shortestName = int.Min(shortestName, length);
					longestName = int.Max(longestName, length);
				}
			}

			LocalBuilder stateLocal = il.DeclareLocal(typeof(LuauState), false);
			LocalBuilder luauTypeLocal = il.DeclareLocal(typeof(LuauType), false);
			LocalBuilder userdataTagLocal = il.DeclareLocal(typeof(int), false);
			LocalBuilder userdataCLRTypeLocal = il.DeclareLocal(typeof(Type), false);
			LocalBuilder desiredPropertyName = il.DeclareLocal(typeof(string), false);
			LocalBuilder returnedValueCount = il.DeclareLocal(typeof(int), false);
			LocalBuilder isIndexedObjectStatic = il.DeclareLocal(typeof(bool), false);
			LocalBuilder selfTypeLocal = il.DeclareLocal(typeof(LuauType), false);
			Dictionary<Type, LocalBuilder> propertyStorageLocalsByType = [];

			EmitGetLuauStateOrThrow(il, stateLocal);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Call, LUAU_STATE_ENTER_LOCK);
			Label endOfExceptionBlock = il.BeginExceptionBlock();
			{
				Label propertyTypeValid = il.DefineLabel();

				// Okay so first things first, C# indexers aren't supported yet.
				// This means only strings can be used as keys.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
				il.Emit(OpCodes.Dup);
				il.Emit(OpCodes.Stloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.String);
				il.Emit(OpCodes.Beq, propertyTypeValid);

				// If it wasn't a string, error out.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldstr, $"Attempt to index {declaringType.Name} with a key of type '");
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
				il.Emit(OpCodes.Ldstr, "'. Properties are strings.");
				il.Emit(OpCodes.Call, STRING_CONCAT_3);
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);

				il.MarkLabel(propertyTypeValid);

				// Now that I have a state, I need to get the arguments of the function.
				// I assign the class as its own metatable, so the static variation is going to be a table, but real instances are a userdata.
				Label isUserdata = il.DefineLabel();
				Label isTable = il.DefineLabel();
				Label continueProcessing = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_TYPE_OF);
				il.Emit(OpCodes.Stloc, selfTypeLocal);

				il.Emit(OpCodes.Ldloc, selfTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Userdata);
				il.Emit(OpCodes.Beq, isUserdata);

				il.Emit(OpCodes.Ldloc, selfTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
				il.Emit(OpCodes.Beq, isTable);

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldstr, "Invalid metamethod target.");
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);

				// If it's a userdata, validate the type:
				il.MarkLabel(isUserdata);
				il.Emit(OpCodes.Ldc_I4_0);
				il.Emit(OpCodes.Stloc, isIndexedObjectStatic);
				EmitValidateLuaUserdataTypeSubOld(
					il,
					endOfExceptionBlock,
					returnedValueCount,
					2,
					"self",
					declaringType,
					stateLocal,
					selfTypeLocal,
					userdataTagLocal,
					userdataCLRTypeLocal,
					false
				);
				il.Emit(OpCodes.Br, continueProcessing);

				// If it's a table, validate the type by reference to the registered class table
				// We also need to store the type tag manually, since we can't grab it from userdata:
				il.MarkLabel(isTable);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Stloc, isIndexedObjectStatic);

				Label hasNoTypeTag = il.DefineLabel();
				Label hasTypeTag = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ldstr, "__typetag");
				il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE_FIELD);
				il.Emit(OpCodes.Brfalse, hasNoTypeTag);

				// If there is a tag, load it.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_M1);
				il.Emit(OpCodes.Call, LUAU_STATE_TO_INTEGER);
				il.Emit(OpCodes.Conv_I4);
				il.Emit(OpCodes.Stloc, userdataTagLocal);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_POP);
				il.Emit(OpCodes.Br, hasTypeTag);

				il.MarkLabel(hasNoTypeTag);
				il.Emit(OpCodes.Ldc_I4_0); // Just load 0 in as the tag if it fails.
				il.Emit(OpCodes.Stloc, userdataTagLocal);

				il.MarkLabel(hasTypeTag);

				Label hasMetatable = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE);
				il.Emit(OpCodes.Brtrue, hasMetatable);

				// If there is no metatable, this is a misuse of the indexer.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldstr, $"Invalid attempt to index an object of an unrelated type using the indexer of {declaringType.Name}.");
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);

				// But if there is a metatable, is it the *right* metatable?
				// The metatable is on the stack still, so push the class table
				// and then compare by raw equality.
				il.MarkLabel(hasMetatable);

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldloc, userdataTagLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CLASS_TABLE_FOR_TYPE);

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, -1);
				il.Emit(OpCodes.Ldc_I4, -2);
				il.Emit(OpCodes.Call, LUAU_STATE_REPRESENTS_SAME_CSHARP_TYPE);

				// Now pop the operands off of the stack.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, 2);
				il.Emit(OpCodes.Call, LUAU_STATE_POP);

				// THEN we can act on the result of rawequal()
				il.Emit(OpCodes.Brtrue, continueProcessing);

				// The metatable is a mismatch. Someone tried to use setmetatable({}, SomeClass), probably.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldstr, $"Invalid attempt to utilize an impostor instance of {declaringType.Name}.");
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);

				Label invalidProperty = il.DefineLabel();
				Label invalidPropertyPrePop = il.DefineLabel();

				// Get and store the key:
				il.MarkLabel(continueProcessing);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, 2);
				il.Emit(OpCodes.Call, LUAU_STATE_TO_STRING);
				il.Emit(OpCodes.Stloc, desiredPropertyName);

				// Pop the key from the stack now. We don't use it in the C# invocation and it just gets in the way.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, 2);
				il.Emit(OpCodes.Call, LUAU_STATE_REMOVE);

				// EARLY CHECK:
				// In the C side, __index overrides EVERYTHING. Even explicit declarations. I did not know this.
				// So we have to manually do the access to rawget and see if the field exists.
				// If it does, I want to return it, because I use this behavior for methods.
				Label noRawAccess = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Ldloc, desiredPropertyName);
				il.Emit(OpCodes.Call, LUAU_STATE_RAW_GET_FIELD);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
				il.Emit(OpCodes.Beq, noRawAccess);

				// Okay, cool. The field exists, so that's what we'll return.
				// Overwrite the metatable on the stack with the value of the field. We'll return that.
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, -2);
				il.Emit(OpCodes.Call, LUAU_STATE_REPLACE);

				// Also remove the object reference at the bottom of the stack, because we aren't going to be using that anymore
				// (Even if we are calling a function. We are returning that function, Luau will push the other parameters as needed from the script).
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_REMOVE);

				// And now store the return value count, exit this section. We are good to go.
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);

				il.MarkLabel(noRawAccess);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4_2); // field, metatable
				il.Emit(OpCodes.Call, LUAU_STATE_POP);

				// First check: String bounds. If the key is shorter than the shortest property name,
				// or longer than the longest property name, abort early.
				il.Emit(OpCodes.Ldloc, desiredPropertyName);
				il.Emit(OpCodes.Call, STRING_GET_LENGTH);
				il.Emit(OpCodes.Dup);
				il.Emit(OpCodes.Ldc_I4, shortestName);
				il.Emit(OpCodes.Blt, invalidPropertyPrePop);
				il.Emit(OpCodes.Ldc_I4, longestName);
				il.Emit(OpCodes.Bgt, invalidProperty);

				// Name is in range, and we got the top of the stack (if we needed to).
				// Now we should test each property for a match.
				foreach (PropertyBinding binding in properties) {
					LocalBuilder? returnParameterLocal = null;
					if (isWritingIndex) {
						// If it's a getter, we need temporary storage for the return value. Each property may have its own return type,
						// but we don't want to spam locals for each property. Instead, make a local for each unique type.
						if (!propertyStorageLocalsByType.TryGetValue(binding.Type, out returnParameterLocal)) {
							returnParameterLocal = il.DeclareLocal(binding.Type, false);
							propertyStorageLocalsByType[binding.Type] = returnParameterLocal;
						}
					}

					Label next = il.DefineLabel();
					// Compare property name:
					il.Emit(OpCodes.Ldstr, binding.Name);
					il.Emit(OpCodes.Ldloc, desiredPropertyName);
					il.Emit(OpCodes.Ldc_I4, (int)StringComparison.Ordinal);
					il.Emit(OpCodes.Call, STRING_EQUALS);
					il.Emit(OpCodes.Brfalse, next);

					Label validAccess = il.DefineLabel();
					if (binding.IsStatic) {
						il.Emit(OpCodes.Ldloc, isIndexedObjectStatic);
						il.Emit(OpCodes.Brtrue, validAccess);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, $"Invalid attempt to access static property '{binding.Name}' from an instance. To use this property, you must use it on the {declaringType.Name} class directly.");
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Stloc, returnedValueCount);
						il.Emit(OpCodes.Leave, endOfExceptionBlock);
					} else {
						il.Emit(OpCodes.Ldloc, isIndexedObjectStatic);
						il.Emit(OpCodes.Brfalse, validAccess);

						il.Emit(OpCodes.Ldloc, stateLocal);
						il.Emit(OpCodes.Ldstr, $"Invalid attempt to access instance property '{binding.Name}' statically. To use this property, you must have an instance of this type.");
						il.Emit(OpCodes.Call, ERROR_DEBUG);
						il.Emit(OpCodes.Stloc, returnedValueCount);
						il.Emit(OpCodes.Leave, endOfExceptionBlock);
					}

					il.MarkLabel(validAccess);
					if (isWritingIndex) {
						if (binding.Getter == null) {
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, $"Invalid attempt to get property '{binding.Name}' from {(binding.IsStatic ? "class" : "an instance of")} {declaringType.Name}. This property is write-only.");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.Emit(OpCodes.Stloc, returnedValueCount);
							il.Emit(OpCodes.Leave, endOfExceptionBlock);
						} else {
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldtoken, binding.Getter);
							il.Emit(OpCodes.Call, GET_METHOD_FROM_HANDLE);
							il.Emit(OpCodes.Castclass, typeof(MethodInfo));
							il.Emit(OpCodes.Call, LUAU_STATE_PUSH_METHOD_INFO);

							// self/class, method
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Call, LUAU_STATE_INSERT);
						}
					} else {
						if (binding.Setter == null) {
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldstr, $"Invalid attempt to set property '{binding.Name}' on {(binding.IsStatic ? "class" : "an instance of")} {declaringType.Name}. This property is read-only.");
							il.Emit(OpCodes.Call, ERROR_DEBUG);
							il.Emit(OpCodes.Stloc, returnedValueCount);
							il.Emit(OpCodes.Leave, endOfExceptionBlock);
						} else {
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldtoken, binding.Setter);
							il.Emit(OpCodes.Call, GET_METHOD_FROM_HANDLE);
							il.Emit(OpCodes.Castclass, typeof(MethodInfo));
							il.Emit(OpCodes.Call, LUAU_STATE_PUSH_METHOD_INFO);

							// self/class, value, method
							il.Emit(OpCodes.Ldloc, stateLocal);
							il.Emit(OpCodes.Ldc_I4_1);
							il.Emit(OpCodes.Call, LUAU_STATE_INSERT);
						}
					}

					Label invocationOK = il.DefineLabel();

					// Push argument count, return value count, then pcall the CS function of the property's method:

					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Ldc_I4, isWritingIndex ? 1 : 2); // (self) or (self, value)
					il.Emit(OpCodes.Ldc_I4, isWritingIndex ? 1 : 0); // Getters return 1 value. Setters 0.
					il.Emit(OpCodes.Call, LUAU_STATE_PCALL);
					il.Emit(OpCodes.Ldc_I4, (int)LuauStatus.OK);
					il.Emit(OpCodes.Beq, invocationOK);

					// An error occurred during invocation. Error is at the top of the stack.
					il.Emit(OpCodes.Ldloc, stateLocal);
					il.Emit(OpCodes.Dup);
					il.Emit(OpCodes.Ldc_I4_M1);
					il.Emit(OpCodes.Call, LUAU_STATE_TO_STRING);
					il.Emit(OpCodes.Call, ERROR_DEBUG);
					il.Emit(OpCodes.Stloc, returnedValueCount);
					il.Emit(OpCodes.Leave, endOfExceptionBlock);

					il.MarkLabel(invocationOK);
					if (isWritingIndex) {
						// Getters can only return 1 value. Tuples are not valid on properties.
						il.Emit(OpCodes.Ldc_I4_1);
					} else {
						// Setters don't return anything, so just return 0 instead.
						il.Emit(OpCodes.Ldc_I4_0);
					}
					il.Emit(OpCodes.Stloc, returnedValueCount);
					il.Emit(OpCodes.Leave, endOfExceptionBlock);

					il.MarkLabel(next);
				}
				il.Emit(OpCodes.Br, invalidProperty);

				il.MarkLabel(invalidPropertyPrePop);
				il.Emit(OpCodes.Pop);
				il.MarkLabel(invalidProperty);

				// The last contingency:
				// They *might* have been getting a method?
				// n.b. No actual code goes here, due to how (new)indexers work.
				// We declare the methods as fields of the type, unlike properties where we don't.
				// When a field is directly found, __(new)index is skipped.

				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldstr, $"{declaringType.Name} has no such property or method named '");
				il.Emit(OpCodes.Ldloc, desiredPropertyName);
				il.Emit(OpCodes.Ldstr, $"'");
				il.Emit(OpCodes.Call, STRING_CONCAT_3);
				il.Emit(OpCodes.Call, ERROR_DEBUG);
				il.Emit(OpCodes.Stloc, returnedValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock);
			}
			il.BeginFinallyBlock();
			{
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_EXIT_LOCK);
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Call, LUAU_STATE_DISPOSE);
			}
			il.EndExceptionBlock();

			il.Emit(OpCodes.Ldloc, returnedValueCount);
			il.Emit(OpCodes.Ret);
		}


		#endregion

		#endregion

		#region Acquisition

		/// <summary>
		/// Returns the wrapper for the provided constructor or method. This wrapper can be passed to Luau via <see cref="LuauState.PushCFunction(LuauCFunction, string, int)"/>
		/// and will create and return an instance of its type when called.
		/// </summary>
		/// <param name="method"></param>
		/// <returns></returns>
		/// <exception cref="KeyNotFoundException">The provided constructor or method was never given an adapter.</exception>
		public static LuauCFunction GetLuaCallable(MethodBase method) {
			if (!_hasInitialized) throw new InvalidOperationException("The method call adapter was not initialized. Did you forget to call WrapperInitializer.Initialize()?");
			if (CACHE.TryGetValue(method.MetadataToken, out LuauCFunction? existing)) {
				return existing;
			}
			if (method is ConstructorInfo) {
				throw new KeyNotFoundException($"The constructor for {method.DeclaringType!} has no adapter. It was either not part of a class decorated with [{nameof(ExposeToLuauAttribute)}], or was not decorated with [{nameof(LuauConstructorAttribute)}].");
			} else {
				throw new KeyNotFoundException($"The method {method} has no adapter. It was either not part of a class decorated with [{nameof(ExposeToLuauAttribute)}], or was not decorated with [{nameof(LuauMethodAttribute)}].");
			}
		}

		/// <inheritdoc cref="GetLuaCallable(MethodInfo)"/>
		public static LuauCFunction GetLuaCallable(Delegate method) {
			return GetLuaCallable(method.Method);
		}

		/// <summary>
		/// Returns the <c>__index</c> and <c>__newindex</c> metamethods assigned to the provided type, if they exist.
		/// </summary>
		/// <param name="declaringType"></param>
		/// <returns></returns>
		public static (LuauCFunction __index, LuauCFunction __newindex) GetMetamethods(Type declaringType) {
			if (METAMETHOD_CACHE.TryGetValue(declaringType, out (LuauCFunction __index, LuauCFunction __newindex) result)) {
				return result;
			}
			throw new KeyNotFoundException($"Type {declaringType} has no metamethods. Was it registered to Luau?");
		}
		
		/// <summary>
		/// Returns the ordered methods for an enum, as well as the names of all of those methods. The names array contains its own arrays; in this scenario,
		/// each name out of the child array should be used. This is used for aliases under the same name.
		/// </summary>
		/// <param name="declaringType">The enum type which needs these methods.</param>
		/// <param name="methods">The ordered list of methods.</param>
		/// <param name="names">The names of each element in the list of methods.</param>
		/// <exception cref="KeyNotFoundException"></exception>
		public static void GetEnumMethods(Type declaringType, out ImmutableArray<LuauCFunction> methods, out ImmutableArray<ImmutableArray<string>> names) {
			if (ENUM_METHOD_CACHE.TryGetValue(declaringType, out methods)) {
				names = ENUM_METHOD_KIND_NAMES;
				return;
			}
			throw new KeyNotFoundException($"Type {declaringType} has no methods. Was it registered to Luau?");
		}

		#endregion

		#region Granular Utilities

		/// <summary>
		/// Emits a debug print statement. This statement cannot include any local variables, if you need that, you'll need custom logic.
		/// </summary>
		/// <param name="il"></param>
		/// <param name="message"></param>
		private static void EmitDebugPrint(ILGenerator il, string message) {
			il.Emit(OpCodes.Ldstr, message);
			il.Emit(OpCodes.Call, PRINT_DEBUG);
		}

		/// <summary>
		/// Utility method which emits IL that jumps if the provided <paramref name="luauTypeLocal"/> is equal to the desired <paramref name="type"/>.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="typeIsCorrectJmp">The label to jump to if the type matches.</param>
		/// <param name="type">The actual type that <paramref name="luauTypeLocal"/> needs to be.</param>
		private static void EmitJumpIfCorrectType(ILGenerator il, LocalBuilder luauTypeLocal, Label typeIsCorrectJmp, LuauType type) {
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
		private static void EmitJumpIfCorrectTypes(ILGenerator il, LocalBuilder luauTypeLocal, Label typeIsCorrectJmp, bool isNullable, scoped ReadOnlySpan<LuauType> types) {
			for (int i = 0; i < types.Length; i++) {
				EmitJumpIfCorrectType(il, luauTypeLocal, typeIsCorrectJmp, types[i]);
			}
			if (isNullable) {
				EmitJumpIfCorrectType(il, luauTypeLocal, typeIsCorrectJmp, LuauType.Nil);
			}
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
		private static void EmitNullableAndDefaultHandler(ILGenerator il, LocalBuilder luauTypeLocal, LocalBuilder thisParameterLocal, Type parameterType, bool isNullable, bool hasDefaultValue, object? parameterDefaultValue, Label nextIteration) {
			if (isNullable || hasDefaultValue) {
				Label nullableNotNullJump = il.DefineLabel();

				il.Emit(OpCodes.Ldloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
				il.Emit(OpCodes.Bne_Un, nullableNotNullJump); // Not nil, so skip all the complex garbage.

				if (hasDefaultValue) {
					// There is a default value in the C# signature. Let's load it.
					if (parameterDefaultValue == DBNull.Value) {
						// dbnull is used when the parameter doesn't actually have a default value and we are just spoofing it.
						il.Emit(OpCodes.Ldnull);
					}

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

					} else if (parameterDefaultValue is ssize_t valssize_t) {
						il.Emit(OpCodes.Ldc_I8, (long)valssize_t);
						il.Emit(OpCodes.Conv_I);

					} else if (parameterDefaultValue is size_t valsize_t) {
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
		private static void EmitStoreNullable(ILGenerator il, Type parameterType, LocalBuilder thisParameterLocal, bool isNullable) {
			if (isNullable) {
				il.Emit(OpCodes.Newobj, typeof(Nullable<>).MakeGenericType(parameterType).GetConstructor([parameterType])!);
				il.Emit(OpCodes.Stloc, thisParameterLocal);
			} else {
				il.Emit(OpCodes.Stloc, thisParameterLocal);
			}
		}

		/// <summary>
		/// Pushes one specific value onto the Luau stack. The value may be sampled from a <see cref="ValueTuple"/> by <paramref name="tupleIndex"/> when applicable,
		/// but otherwise the <paramref name="tupleIndex"/> should be zero. 
		/// <para/>
		/// This is a helper method for <see cref="EmitPushAllToLuauStack"/>, which you should probably be using.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="genericTypeArguments">The generic arguments of the type which contains the method, if it has any.</param>
		/// <param name="genericMethodArguments">The generic arguments of the method, if it has any.</param>
		/// <param name="returnParameterLocal">The local variable for the return type.</param>
		/// <param name="tupleIndex">The index of the value within the tuple, or 0 if it's not a tuple. This can be greater than or equal to 8 for convenience.</param>
		private static void EmitPushToLuauStack(ILGenerator il, Type[]? genericTypeArguments, Type[]? genericMethodArguments, LocalBuilder stateLocal, LocalBuilder returnParameterLocal, int tupleIndex) {
			il.Emit(OpCodes.Ldloc, stateLocal);
			Type currentReturnValueType = EmitLoadTupleField(il, returnParameterLocal, tupleIndex);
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
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_DELEGATE);

			} else if (currentReturnValueType.IsAssignableTo(typeof(MethodInfo))) {
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_METHOD_INFO);

			} else if (currentReturnValueType.IsAssignableTo(typeof(ConstructorInfo))) {
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CONSTRUCTOR_INFO);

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

			} else {
				il.Emit(OpCodes.Ldc_I4_1);
				il.Emit(OpCodes.Call, LUAU_STATE_PUSH_MANAGED/*.MakeGenericMethod(currentReturnValueType)*/);
			}
		}

		/// <summary>
		/// Pushes a subroutine which, depending on the <paramref name="returnType"/>, will emit the code necessary to unpack a <see cref="ValueTuple"/> (when necessary)
		/// such that all of the values returned by a C# method are pushed onto the Luau stack in order.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> to write the method with.</param>
		/// <param name="returnType">The type of the method's return value.</param>
		/// <param name="genericTypeArguments">If the method is in a generic type, these are the types that the generic type was constructed with. Must be <see langword="null"/> otherwise.</param>
		/// <param name="genericMethodArguments">If the method is generic, these are the types that it was constructed with. Must be <see langword="null"/> otherwise.</param>
		/// <param name="stateLocal">The <see cref="LocalBuilder"/> storing the <see cref="LuauState"/>.</param>
		/// <param name="returnValueCountLocal">The <see cref="LocalBuilder"/> storing an <see cref="int"/> value which represents how many Luau values were pushed onto the Luau stack.</param>
		/// <param name="returnTypeLocal">The <see cref="LocalBuilder"/> which contains the return value from the method that was invoked.</param>
		private static void EmitPushAllToLuauStack(ILGenerator il, Type returnType, Type[]? genericTypeArguments, Type[]? genericMethodArguments, LocalBuilder stateLocal, LocalBuilder returnValueCountLocal, ref LocalBuilder? returnTypeLocal) {
			if (returnType != typeof(void)) {
				Type[] returnTypes = GetTupleTypes(returnType).ToArray();

				returnTypeLocal ??= il.DeclareLocal(returnType);
				il.Emit(OpCodes.Stloc, returnTypeLocal);
				for (int index = 0; index < returnTypes.Length; index++) {
					EmitPushToLuauStack(il, genericTypeArguments, genericMethodArguments, stateLocal, returnTypeLocal, index);
				}
				il.Emit(OpCodes.Ldc_I4, returnTypes.Length);
			} else {
				il.Emit(OpCodes.Ldc_I4_0);
			}
			il.Emit(OpCodes.Stloc, returnValueCountLocal);
		}

		/// <summary>
		/// Emits IL that loads a specific field from a tuple based on index. If the value is not a tuple, this loads the field by value.
		/// Returns the type that the specific field is.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="tupleLocal">The local variable storing the tuple.</param>
		/// <param name="index">The zero-based index of the value in the tuple.</param>
		/// <returns></returns>
		private static Type EmitLoadTupleField(ILGenerator il, LocalBuilder tupleLocal, int index) {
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
				il.Emit(OpCodes.Ldloc, tupleLocal);
			} else {
				il.Emit(OpCodes.Ldloca, tupleLocal);
			}

			while (modifiedIndex >= 0 && size > 0) {
				int clampedIndex = int.Min(modifiedIndex, 7);
				FieldInfo field = currentBrowsingTuple.GetField(clampedIndex == 7 ? "Rest" : $"Item{clampedIndex+1}")!; //VALUE_TUPLE_FIELD_LOOKUP[size][clampedIndex];
				modifiedIndex -= size; // If the index is over 7, this will make the value

				currentBrowsingTuple = localType.GetGenericArguments()[clampedIndex];
				size = GetTupleSize(currentBrowsingTuple);

				if (modifiedIndex >= 0 && size > 0) {
					// This has one of two scenarios.
					// If the final argument is a tuple, sizeOfNextTuple is nonzero, so even if the next index is 0, it means index the first value of the next tuple
					il.Emit(OpCodes.Ldflda, field);
				} else {
					// But if the the size of the next tuple is 0, that indicates it's not actually a tuple, it's a real field.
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
		/// This method emits IL that loads the value from the provided <paramref name="luauTypeLocal"/> and then esures that the type
		/// corresponds to one of the values listed in <paramref name="types"/>. If it does not, Luau will raise an error.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="endOfExceptionBlock">If this is used inside of an exception block, this is the label at the end of the block.</param>
		/// <param name="returnValueCount">If this is used inside of an exception block, this is the local variable storing the return value count from the call.</param>
		/// <param name="parameterInfo">The <see cref="ParameterInfo"/> of the C# parameter associated with the Lua parameter.</param>
		/// <param name="stateLocal">The local variable storing the <see cref="LuauState"/>.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="isNullable">If true, nil is allowed. A special case is added for this explicitly.</param>
		/// <param name="desiredLuaTypeName">The type name as shown in Lua, like "number" or "boolean" or "string".</param>
		/// <param name="types">The actual types that <paramref name="luauTypeLocal"/> needs to be, excluding <see cref="LuauType.Nil"/>.</param>
		[Obsolete]
		private static void EmitValidateLuaTypeSubOld(ILGenerator il, Label? endOfExceptionBlock, LocalBuilder? returnValueCount, ParameterInfo parameterInfo, LocalBuilder stateLocal, LocalBuilder luauTypeLocal, bool isNullable, int luauStackIndex, scoped ReadOnlySpan<LuauType> types) {
			Label typeIsCorrectJmp = il.DefineLabel();
			EmitJumpIfCorrectTypes(il, luauTypeLocal, typeIsCorrectJmp, isNullable, types);

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterInfo.Name}' (expected {types[0].ToString().ToLower()}, got ");
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, luauStackIndex);
			il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
			il.Emit(OpCodes.Ldstr, ").");
			il.Emit(OpCodes.Call, STRING_CONCAT_3);
			il.Emit(OpCodes.Call, ERROR_DEBUG);

			if (endOfExceptionBlock != null) {
				ArgumentNullException.ThrowIfNull(returnValueCount);
				il.Emit(OpCodes.Stloc, returnValueCount);
				il.Emit(OpCodes.Leave, endOfExceptionBlock.Value);
			} else {
				il.Emit(OpCodes.Ret);
			}

			il.MarkLabel(typeIsCorrectJmp);
		}

		/// <summary>
		/// This method emits IL that loads the value from the provided <paramref name="luauStackIndex"/>, and then tests if its Luau type is equal to (light)userdata.
		/// If it is a (light)userdata, this tests its tag to ensure that the CLR <see cref="Type"/> that the tag corresponds to is assignable to a variable or 
		/// parameter of the desired <paramref name="parameterType"/>. Appropriate error messages are emitted for the scenarios where the data is incorrect.
		/// </summary>
		/// <param name="il">The <see cref="ILGenerator"/> being used to write the method body.</param>
		/// <param name="endOfExceptionBlock">The label returned by <see cref="ILGenerator.BeginExceptionBlock"/>.</param>
		/// <param name="returnValueCount">The local variable storing the return value count from the call.</param>
		/// <param name="luauStackIndex">The index of the current parameter as it exists on the Luau stack.</param>
		/// <param name="parameterName">The name of the C# parameter associated with the Lua parameter.</param>
		/// <param name="parameterType">The <see cref="Type"/> of the C# parameter associated with the Lua parameter.</param>
		/// <param name="stateLocal">The local variable storing the <see cref="LuauState"/>.</param>
		/// <param name="luauTypeLocal">The local variable storing the <see cref="LuauType"/> that was actually passed.</param>
		/// <param name="userdataTagLocal">The local variable storing the tag integer for the userdata.</param>
		/// <param name="userdataCLRTypeLocal">The local variable storing the C# <see cref="Type"/> for the userdata.</param>
		/// <param name="isNullable">If true, nil is allowed. A special case is added for this explicitly.</param>
		[Obsolete]
		private static void EmitValidateLuaUserdataTypeSubOld(ILGenerator il, Label endOfExceptionBlock, LocalBuilder returnValueCount, int luauStackIndex, string? parameterName, Type parameterType, LocalBuilder stateLocal, LocalBuilder luauTypeLocal, LocalBuilder userdataTagLocal, LocalBuilder userdataCLRTypeLocal, bool isNullable) {
			Label luaInternalTypeIsCorrect = il.DefineLabel();
			Label processTypeTag = il.DefineLabel();
			Label correctType = il.DefineLabel();
			Label correctTypeNull = default;
			bool isExtendable = parameterType.IsClass && !parameterType.IsSealed;

			// First, see if we have a matching Lua type (userdata/userdata, or lightuserdata/lightuserdata)...
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, (int)LuauType.Userdata);
			il.Emit(OpCodes.Beq, luaInternalTypeIsCorrect);

			// WAAAAIT!
			if (isNullable) {
				correctTypeNull = il.DefineLabel();
				il.Emit(OpCodes.Ldloc, luauTypeLocal);
				il.Emit(OpCodes.Ldc_I4, (int)LuauType.Nil);
				il.Emit(OpCodes.Beq, correctTypeNull);
				// ok
			}

			// WAIT AGAIN!
			Label checkStaticAccess = il.DefineLabel();
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, (int)LuauType.LightUserdata);
			il.Emit(OpCodes.Brfalse, checkStaticAccess);

			// Okay so a LightUserdata was passed in. This should not be applicable here in the first place.
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Call, LUAU_STATE_DUMP_STACK_VALUES);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, $"Internal error: Unexpected LightUserdata passed into Userdata-loading code. LightUserdata is handled outside of this, this should not be running. Refer to stack dump above for debugging, we care about {luauStackIndex} (negative values are from the top down, with -1 being the top).");
			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);

			il.MarkLabel(checkStaticAccess);
			Label wasNotStaticAccess = il.DefineLabel();
			// WAIT A THIRD TIME!

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, luauStackIndex);
			il.Emit(OpCodes.Call, LUAU_STATE_GET_CLASS_VALUE_TYPE);
			il.Emit(OpCodes.Brfalse, wasNotStaticAccess); // Unrelated type.

			// At this point, we have a guarantee: Table = static, (light)userdata = instance.
			il.Emit(OpCodes.Ldloc, luauTypeLocal);
			il.Emit(OpCodes.Ldc_I4, (int)LuauType.Table);
			il.Emit(OpCodes.Bne_Un, wasNotStaticAccess);

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, $"Invalid attempt to statically call an instance method, or statically access an instance property, of type {parameterType.Name}. You can only do this on an instance created via .new() or acquired via other code.");
			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);

			il.MarkLabel(wasNotStaticAccess);
			il.Emit(OpCodes.Ldloc, stateLocal);
			if (isExtendable) {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName}' (expected {parameterType.Name} or a derived type, got ");
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, luauStackIndex);
				il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
				il.Emit(OpCodes.Ldstr, ").");
				il.Emit(OpCodes.Call, STRING_CONCAT_3);
			} else {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName}' (expected {parameterType.Name}, got ");
				il.Emit(OpCodes.Ldloc, stateLocal);
				il.Emit(OpCodes.Ldc_I4, luauStackIndex);
				il.Emit(OpCodes.Call, LUAU_STATE_RICH_TYPE_NAME_OF);
				il.Emit(OpCodes.Ldstr, ").");
				il.Emit(OpCodes.Call, STRING_CONCAT_3);
			}

			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);

			// At *this* point, we now need to validate the type hierarchy.
			il.MarkLabel(luaInternalTypeIsCorrect);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, luauStackIndex);
			il.Emit(OpCodes.Call, LUAU_STATE_GET_USERDATA_TAG);
			il.Emit(OpCodes.Stloc, userdataTagLocal);

			// Now try to get the Type, strictly.
			// Get the class table of the type of the value we loaded in specifically.
			// We should compare it to the metatable of the value, if equal, we know this userdata is legit
			// EDGE CASE: If we allow newproxy, this can be spoofed.
			Label hasMetatable = il.DefineLabel();
			il.MarkLabel(processTypeTag);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, luauStackIndex);
			il.Emit(OpCodes.Call, LUAU_STATE_GET_METATABLE);
			il.Emit(OpCodes.Brtrue, hasMetatable);

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, "Invalid userdata detected. It seems to have a valid type but its metatable is missing! This may be a serious problem!");
			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);

			il.MarkLabel(hasMetatable);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldloc, userdataTagLocal);
			il.Emit(OpCodes.Call, LUAU_STATE_PUSH_CLASS_TABLE_FOR_TYPE);

			Label hasCorrectClassTable = il.DefineLabel();
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, -1);
			il.Emit(OpCodes.Ldc_I4, -2);
			il.Emit(OpCodes.Call, LUAU_STATE_RAWEQUAL);
			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldc_I4, 2);
			il.Emit(OpCodes.Call, LUAU_STATE_POP);
			il.Emit(OpCodes.Brtrue, hasCorrectClassTable);

			il.Emit(OpCodes.Ldloc, stateLocal);
			il.Emit(OpCodes.Ldstr, "Invalid userdata detected. It seems to have a valid type but its class metatable mismatches! This may be a serious problem!");
			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);

			il.MarkLabel(hasCorrectClassTable);
			il.Emit(OpCodes.Ldloc, userdataTagLocal);
			il.Emit(OpCodes.Call, GET_TYPE_BY_TAG);
			il.Emit(OpCodes.Stloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Ldloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Ldtoken, parameterType);
			il.Emit(OpCodes.Call, GET_TYPE_FROM_HANDLE);
			il.Emit(OpCodes.Call, TYPE_IS_ASSIGNABLE_TO);
			il.Emit(OpCodes.Brtrue, correctType);

			// If the type is unassignable, generate the error message.
			il.Emit(OpCodes.Ldloc, stateLocal);
			if (isExtendable) {
				// Can say "or a derived type" if it's an unsealed class.
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName}' (expected {parameterType.Name} or a derived type, got ");
			} else {
				il.Emit(OpCodes.Ldstr, $"Invalid type for parameter '{parameterName}' (expected {parameterType.Name}, got ");
			}

			il.Emit(OpCodes.Ldloc, userdataCLRTypeLocal);
			il.Emit(OpCodes.Callvirt, MEMBER_INFO_GET_NAME);
			il.Emit(OpCodes.Ldstr, ")");
			il.Emit(OpCodes.Call, STRING_CONCAT_3);
			il.Emit(OpCodes.Call, ERROR_DEBUG);
			il.Emit(OpCodes.Stloc, returnValueCount);
			il.Emit(OpCodes.Leave, endOfExceptionBlock);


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
		/// <param name="conversionToType">The IL opcode that will convert a 64 bit double precision float (as returned by Lua) into the proper type to store.</param>
		/// <returns></returns>
		private static bool IsPrimitiveFloatType(Type type, out OpCode conversionToType) {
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

#endif

		/// <summary>
		/// Given member information acquired by <see cref="MetatableBuilder"/>, this will translate every member that is applicable
		/// into a C function, which can be used to build a metatable. The returned list has the names of the metatable field,
		/// and the corresponding C function.
		/// <para/>
		/// The result of this method is cached.
		/// </summary>
		/// <param name="members"></param>
		internal static ImmutableArray<(string, AdaptedMethod)> GetAllMembers(Type type, MetatableBuilder.WrappedMembersCache members) {
			if (ALL_MEMBERS.TryGetValue(type, out var result)) {
				return result;
			}
			try {
				bool hasILError = false;
				if (members.Type == typeof(void)) return [];

				List<(string, AdaptedMethod)> returnValues = [];
				if (members.Constructor != null) {
					AdaptedMethod? ctor = GenerateAdapter(members.Constructor, ref hasILError, MDTOKEN_LOOKUP_PENDING);
					if (hasILError) throw new InvalidProgramException($"Member {members.Constructor} failed to translate due to malformed IL.");
					INDEXED_LOOKUP_WIP.Add(ctor!);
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
						INDEXED_LOOKUP_WIP.Add(function!);
						returnValues.Add((function!.PrettyName, function));
					} else {
						AdaptedMethod function = new AdaptedMethod {
							Adapter = method.CFunction!,
							Original = null,
							PrettyName = method.Name
						};
						INDEXED_LOOKUP_WIP.Add(function!);
						returnValues.Add((function!.PrettyName, function));
					}
				}
				foreach (KeyValuePair<string, AdaptedMethod> binding in GenerateMetamethodsAndUtils(members.Type, members.Properties, members.Methods, ref hasILError)) {
					if (hasILError) throw new InvalidProgramException($"Metamethod for {members.Type} failed to translate due to malformed IL.");
					INDEXED_LOOKUP_WIP.Add(binding.Value);
					returnValues.Add((binding.Key, binding.Value));
				}

				if (hasILError) throw new InvalidProgramException();

				result = returnValues.ToImmutableArray();
				//return ALL_MEMBERS[type] = result;
				return result;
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
			INDEXED_LOOKUP = INDEXED_LOOKUP_WIP.ToImmutableArray();
			MDTOKEN_LOOKUP = MDTOKEN_LOOKUP_PENDING.ToFrozenDictionary();
			INDEXED_LOOKUP_WIP = null;
			MDTOKEN_LOOKUP_PENDING = null;

			_ = DYNAMIC_TYPE.CreateType();
			GenerateAssembly(true);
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
		private static AdaptedMethod? GenerateAdapter(MethodInfo method, ref bool hasILError, Dictionary<int, AdaptedMethod> cache) {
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
		private static AdaptedMethod? GenerateAdapter(ConstructorInfo constructor, ref bool hasILError, Dictionary<int, AdaptedMethod> cache) {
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
				Type? enumerableType = attribute?.EnumerableType;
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
					/*
					if (enumerableType == null) {
						foreach (Type itf in type.GetInterfaces()) {
							if (itf == typeof(IEnumerable)) {
								enumerableType = itf;
								break;
							}
						}
					}
					*/
				}
				// If there's ambiguity, don't pick.
				if (candidateCount > 1) {
					enumerableType = null;
				}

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
