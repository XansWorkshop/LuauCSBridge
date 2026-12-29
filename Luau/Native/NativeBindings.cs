using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Luau.API;
using Luau.API.Delegates;

namespace Luau.Native {
	using unsafe lua_CompileConstant = void*;
	using unsafe USERDATA_DTOR = delegate* unmanaged<lua_State*, void*, void>;

	internal unsafe partial class NativeBindings {
		private const string LUAU_COMBINED = "Include/LuauNative";

		#region Compiler

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial byte* luau_compile(string source, size_t size, LuaCompileOptions* options, out size_t outsize);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial byte* luau_compile(ReadOnlySpan<byte> sourceUTF8, size_t size, void* options, out size_t outsize);


		// when libraryMemberConstantCb is called, these methods can be used to set a value of the opaque lua_CompileConstant struct
		// vector component 'w' is not visible to VM runtime configured with LUA_VECTOR_SIZE == 3, but can affect constant folding during compilation
		// string storage must outlive the invocation of 'luau_compile' which used the callback

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_nil(lua_CompileConstant* constant);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_boolean(lua_CompileConstant* constant, int boolean);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_number(lua_CompileConstant* constant, double number);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_integer64(lua_CompileConstant* constant, long integer);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_vector(lua_CompileConstant* constant, float x, float y, float z, float w);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_vectord(lua_CompileConstant* constant, double x, double y, double z, double w);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luau_set_compile_constant_string(lua_CompileConstant* constant, byte* text, size_t length);

		#endregion

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luau_load(lua_State* L, string name, ReadOnlySpan<byte> bytecode, size_t size, int env);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* luaL_newstate();

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setsafeenv(lua_State* L, int index, int value);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_close(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void luaL_openlibs(lua_State* L);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int luaL_loadstring(lua_State* L, string code);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_pcall(lua_State* L, int nargs, int nresults, int errfunc);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_call(lua_State* L, int nargs, int nresults);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial byte* lua_tolstring(lua_State* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_rawgeti(lua_State* L, int index, int i);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawseti(lua_State* L, int index, int i);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_gettop(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_settop(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushvalue(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_pushlstring(lua_State* L, [In] byte[] charsUTF8, size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_insert(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_type(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_typename(lua_State* L, int tp);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_iscfunction(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_isLfunction(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial double lua_tonumber(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_toboolean(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_touserdata(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_tolightuserdata(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_touserdatatagged(lua_State* L, int index, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_tolightuserdatatagged(lua_State* L, int index, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_userdatatag(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_lightuserdatatag(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushnil(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushnumber(lua_State* L, double n);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushstring(lua_State* L, string str);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushstring(lua_State* L, ReadOnlySpan<byte> strUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushboolean(lua_State* L, int b);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek(lua_State* L, LuauCFunction function, string debugname, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, EntryPoint = "lua_pushcclosurek", StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek_unmanaged(lua_State* L, delegate* unmanaged<PLuaState, int> function, string debugname, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek(lua_State* L, LuauCFunction function, ReadOnlySpan<byte> debugnameUTF8, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, EntryPoint = "lua_pushcclosurek", StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek_unmanaged(lua_State* L, delegate* unmanaged<PLuaState, int> function, ReadOnlySpan<byte> debugnameUTF8, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushlightuserdatatagged(lua_State* L, void* p, int tag);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setlightuserdataname(lua_State* L, int tag, string? name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial string? lua_getlightuserdataname(lua_State* L, int tag);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setlightuserdataname(lua_State* L, int tag, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_newuserdatatagged(lua_State* L, size_t size, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_newuserdatataggedwithmetatable(lua_State* L, size_t size, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_getuserdatametatable(lua_State* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_setuserdatametatable(lua_State* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_newuserdatadtor(lua_State* L, size_t size, USERDATA_DTOR dtor);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_setuserdatadtor(lua_State* L, int tag, USERDATA_DTOR dtor);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial USERDATA_DTOR lua_getuserdatadtor(lua_State* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_newuserdata(lua_State* L, size_t size);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_setfield(lua_State* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_getfield(lua_State* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_setfield(lua_State* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_getfield(lua_State* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_createtable(lua_State* L, int narr, int nrec);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_settable(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_gettable(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getmetatable(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial lua_State* lua_newthread(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_xmove(void* from, void* to, int n);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_xpush(void* from, void* to, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_resume(lua_State* L, int narg);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_resume(lua_State* L, void* from, int narg);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_yield(lua_State* L, int nresults);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_status(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_setmetatable(lua_State* L, int objIndex);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_ref(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_unref(lua_State* L, int reference);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		[DoesNotReturn]
		internal static partial int luaL_errorL(lua_State* L, string message);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		[DoesNotReturn]
		internal static partial int luaL_errorL(lua_State* L, ReadOnlySpan<byte> messageUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_getmetafield(lua_State* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_callmeta(lua_State* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_newmetatable(lua_State* L, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_getmetafield(lua_State* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_callmeta(lua_State* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* luaL_tolstring(lua_State* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawset(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawget(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetfield(lua_State* L, int index, string key);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetfield(lua_State* L, int index, string key);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetfield(lua_State* L, int index, ReadOnlySpan<byte> keyUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetfield(lua_State* L, int index, ReadOnlySpan<byte> keyUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_topointer(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_objlen(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_next(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushinteger64(lua_State* L, long n);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial long lua_tointeger64(lua_State* L, int index, out int isNum);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial double lua_tonumberx(lua_State* L, int index, out int isnum);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_gc(lua_State* L, int what, int data);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_tothread(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetptagged(lua_State* L, int index, void* p, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetptagged(lua_State* L, int index, void* p, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_setfenv(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_getfenv(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_pushthread(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_debugtrace(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_sandbox(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_sandboxthread(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_replace(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_remove(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_getthreaddata(lua_State* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setthreaddata(lua_State* L, void* data);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_newbuffer(lua_State* L, size_t size);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial lua_State* lua_tobuffer(lua_State* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_checkstack(lua_State* L, int size);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setreadonly(lua_State* L, int index, int isReadOnly);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getreadonly(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_where(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushvector(lua_State* L, real_t x, real_t y, real_t z, real_t w);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial real_t* lua_tovector(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawequal(lua_State* L, int a, int b);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_equal(lua_State* L, int a, int b);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_lessthan(lua_State* L, int a, int b);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getinfo(lua_State* L, int level, string what, LuauNativeDebugStruct* ar);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getinfo(lua_State* L, int level, ReadOnlySpan<byte> what, LuauNativeDebugStruct* ar);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_clonetable(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_cleartable(lua_State* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_clonefunction(lua_State* L, int index);

		// Xan's API

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_getFunctionName(lua_State* L, int index, byte* result, int maxLength);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void xan_getLuauConfig(int* maxUserdataTags, int* maxLightUserdataTags, int* vectorComponentCount, int* isDoublePrecision, int* idSize);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_lessequal(lua_State* L, int a, int b);

	}

}