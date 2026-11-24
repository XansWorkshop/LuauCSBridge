using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using Luau.API.Delegates;

namespace Luau.Native {
	using unsafe USERDATA_DTOR = delegate* unmanaged<void*, void*, void>;

	using unsafe lua_CompileConstant = void*;

	internal unsafe partial class NativeBindings {
		private const string LUAU_COMBINED = "Include/LuauNative";

		#region Compiler

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* luau_compile(string source, size_t size, LuaCompileOptions* options, out size_t outsize);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* luau_compile(ReadOnlySpan<byte> sourceUTF8, size_t size, void* options, out size_t outsize);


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
		internal static partial int luau_load(void* L, string name, ReadOnlySpan<byte> bytecode, size_t size, int env);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luau_load(void* L, ReadOnlySpan<byte> nameUTF8, ReadOnlySpan<byte> bytecode, size_t size, int env);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* luaL_newstate();

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setsafeenv(void* L, int index, int value);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_close(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void luaL_openlibs(void* L);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int luaL_loadstring(void* L, string code);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int luaL_loadfile(void* L, string filename);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int luaL_loadstring(void* L, ReadOnlySpan<byte> codeUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int luaL_loadfile(void* L, ReadOnlySpan<byte> filenameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_pcall(void* L, int nargs, int nresults, int errfunc);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_call(void* L, int nargs, int nresults);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial byte* lua_tolstring(void* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_rawgeti(void* L, int index, int i);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawseti(void* L, int index, int i);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_gettop(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_settop(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushvalue(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_pushlstring(void* L, [In] byte[] charsUTF8, size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_insert(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_type(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_typename(void* L, int tp);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_isstring(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_isnumber(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_isboolean(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_iscfunction(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_isLfunction(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial double lua_tonumber(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_toboolean(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_touserdata(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_tolightuserdata(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_touserdatatagged(void* L, int index, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_tolightuserdatatagged(void* L, int index, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_userdatatag(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_lightuserdatatag(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushnil(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushnumber(void* L, double n);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushstring(void* L, string str);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushstring(void* L, ReadOnlySpan<byte> strUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_pushboolean(void* L, int b);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek(void* L, LuauCFunction function, string debugname, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, EntryPoint = "lua_pushcclosurek", StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek_unmanaged(void* L, delegate* unmanaged<PLuaState, int> function, string debugname, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek(void* L, LuauCFunction function, ReadOnlySpan<byte> debugnameUTF8, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED, EntryPoint = "lua_pushcclosurek", StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushcclosurek_unmanaged(void* L, delegate* unmanaged<PLuaState, int> function, ReadOnlySpan<byte> debugnameUTF8, int parameterCount, LuauContinuation? continuation);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushlightuserdatatagged(void* L, void* p, int tag);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setlightuserdataname(void* L, int tag, string? name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial string? lua_getlightuserdataname(void* L, int tag);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setlightuserdataname(void* L, int tag, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_newuserdatatagged(void* L, size_t size, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_newuserdatataggedwithmetatable(void* L, size_t size, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_getuserdatametatable(void* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_setuserdatametatable(void* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_newuserdatadtor(void* L, size_t size, USERDATA_DTOR dtor);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_setuserdatadtor(void* L, int tag, USERDATA_DTOR dtor);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial USERDATA_DTOR lua_getuserdatadtor(void* L, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_newuserdata(void* L, size_t size);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_setfield(void* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_getfield(void* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_setfield(void* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_getfield(void* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_createtable(void* L, int narr, int nrec);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_settable(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_gettable(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getmetatable(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void* lua_newthread(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial void lua_xmove(void* from, void* to, int n);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_resume(void* L, int narg);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_resume(void* L, void* from, int narg);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_yield(void* L, int nresults);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
		internal static partial int lua_status(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_setmetatable(void* L, int objIndex);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_ref(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_unref(void* L, int reference);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		[DoesNotReturn]
		internal static partial int luaL_errorL(void* L, string message);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		[DoesNotReturn]
		internal static partial int luaL_errorL(void* L, ReadOnlySpan<byte> messageUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		[DoesNotReturn]
		internal static partial int lua_error(void* L);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_getmetafield(void* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_callmeta(void* L, int index, string name);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_newmetatable(void* L, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_getmetafield(void* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaL_callmeta(void* L, int index, ReadOnlySpan<byte> nameUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* luaL_tolstring(void* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawset(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawget(void* L, int index);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetfield(void* L, int index, string key);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetfield(void* L, int index, string key);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetfield(void* L, int index, ReadOnlySpan<byte> keyUTF8);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetfield(void* L, int index, ReadOnlySpan<byte> keyUTF8);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_topointer(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_objlen(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int luaB_rawlen(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_next(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushinteger64(void* L, long n);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial long lua_tointeger64(void* L, int index, out int isNum);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial double lua_tonumberx(void* L, int index, out int isnum);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_gc(void* L, int what, int data);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_tothread(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_rawsetptagged(void* L, int index, void* p, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawgetptagged(void* L, int index, void* p, int tag);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_setfenv(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_getfenv(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_pushthread(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_debugtrace(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_sandbox(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_sandboxthread(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_replace(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_remove(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_getthreaddata(void* L);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setthreaddata(void* L, void* data);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_namecallatom(void* L, ref int len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_newbuffer(void* L, size_t size);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* lua_tobuffer(void* L, int index, out size_t len);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_checkstack(void* L, int size);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_setreadonly(void* L, int index, int isReadOnly);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getreadonly(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void luaL_where(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_pushvector(void* L, real_t x, real_t y, real_t z, real_t w);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial real_t* lua_tovector(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_rawequal(void* L, int a, int b);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_equal(void* L, int a, int b);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_lessthan(void* L, int a, int b);

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getinfo(void* L, int level, string what, LuauNativeDebugStruct* ar);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int lua_getinfo(void* L, int level, ReadOnlySpan<byte> what, LuauNativeDebugStruct* ar);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_clonetable(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_cleartable(void* L, int index);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void lua_clonefunction(void* L, int index);

		// Xan's API

		[LibraryImport(LUAU_COMBINED, StringMarshalling = StringMarshalling.Utf8)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_getFunctionName(void* L, int index, byte* result, int maxLength);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void xan_setCustomDebugPushError(delegate* unmanaged<PLuaState, byte*, int> callback);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void xan_getLuauConfig(int* maxUserdataTags, int* maxLightUserdataTags, int* vectorComponentCount, int* isDoublePrecision, int* idSize);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* xan_getLocal(void* L, int localNumber);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void* xan_findLocal(void* L, int localReg);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_lessequal(void* L, int a, int b);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_getLineNumber(void* L, int level);

		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial int xan_isRunningTopLevelFunction(void* L);

		/// <summary>
		/// Receives the lua state and the userdata tag. Returns a byte* for a UTF-8 encoded string, or null to use "userdata".
		/// </summary>
		/// <param name="callback"></param>
		[LibraryImport(LUAU_COMBINED)]
		[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
		internal static partial void xan_setTypeMetamethodShim(delegate* unmanaged<PLuaState, int, byte*> callback);
	}

}