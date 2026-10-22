using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Drawing;
using System.Dynamic;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Godot;

using Luau.Delegates;
using Luau.Interop;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {
	using unsafe USERDATA_DTOR = delegate* unmanaged<void*, void*, void>;

	/// <summary>
	/// Represents the Luau state in C#. A state is a representation of a running piece of code. Most of the functions of this type
	/// operate like IL instructions, in that they operate on values in the stack. Documentation is provided to assist.
	/// </summary>
	public unsafe partial class LuauState : IDisposable {

		/// <summary>
		/// Used as part of the custom type registry in <see cref="SetupForCSharpInterop"/>. This is in <see cref="LUA_REGISTRYINDEX"/>
		/// and stores every metatable.
		/// </summary>
		public const string REGISTRY_TYPE_CACHE_NAME = "LUAU_CS_BRIDGE_METATABLE_CACHE";

		/// <summary>
		/// The pointer to the C++ Lua state that this represents.
		/// </summary>
		private void* _state;

		/// <summary>
		/// Used in call/pcall and some other stuff to determine how many return values from a function should be pushed onto the stack.
		/// </summary>
		public const int LUA_MULTRET = -1;

		/// <summary>
		/// Represents a "no reference" value from <see cref="MakeRef"/>.
		/// </summary>
		public const int LUA_NOREF = -1;

		/// <summary>
		/// Represents a nil reference in <see cref="MakeRef"/>.
		/// </summary>
		public const int LUA_REFNIL = 0;

		/// <summary>
		/// Used for the pseudo-indices <see cref="LUA_REGISTRYINDEX"/>, <see cref="LUA_ENVIRONINDEX"/>, and <see cref="LUA_GLOBALSINDEX"/>.
		/// </summary>
		public const int LUA_MAXCSTACK = 8000;

		/// <summary>
		/// Pseudo-Index: Lua provides a registry, a pre-defined table that can be used by any C code to store whatever Lua value it needs to store. 
		/// This table is always located at this pseudo-index. <em>Any</em> (read: every) C library can store data into this table, but it should 
		/// take care to choose keys different from those used by other libraries, to avoid collisions. Typically, you should use as key a string 
		/// containing your library name, or a light userdata with the address of a C object in your code.
		/// <para/>
		/// The integer keys in the registry are used by the reference mechanism, implemented by the auxiliary library, and therefore should not be 
		/// used for other purposes. Use string keys.
		/// </summary>
		public const int LUA_REGISTRYINDEX = -LUA_MAXCSTACK - 2000;

		/// <summary>
		/// Pseudo-Index: When used as a a stack index, this always returns the <c>_ENV</c> of the currently running C function.
		/// </summary>
		public const int LUA_ENVIRONINDEX = -LUA_MAXCSTACK - 2001;

		/// <summary>
		/// Pseudo-Index: When used as a stack index, this always returns the globals table.
		/// </summary>
		public const int LUA_GLOBALSINDEX = -LUA_MAXCSTACK - 2002;

		/// <summary>
		/// Locks all states so that multithreaded access is possible.
		/// </summary>
		private static readonly Lock STATE_LOCK = new Lock();

		/// <summary>
		/// If this state is that of a thread, this is the parent state which is running this one.
		/// </summary>
		public LuauState? Owner { get; private set; }

		/// <summary>
		/// Determines if this state is valid, that is, not disposed, and either running or yielding.
		/// </summary>
		public bool IsLive {
			get {
				lock (STATE_LOCK) {
					if (_state == null) return false;
					LuauStatus status = (LuauStatus)NativeBindings.lua_status(_state);
					return status == LuauStatus.OK || status == LuauStatus.Yielding;
				}
			}
		}

		/// <summary>
		/// Determines if the bytecode has been loaded into this state before.
		/// </summary>
		private bool _isLoaded;

		/// <summary>
		/// Create a new, blank Luau state.
		/// </summary>
		/// <exception cref="InvalidOperationException"></exception>
		public LuauState() {
			_state = NativeBindings.luaL_newstate();
			if (_state == null) throw new InvalidOperationException("Failed to create a new Lua state.");

			NativeBindings.luaL_openlibs(_state);

			LuauCustomThreadData data = new LuauCustomThreadData();
			GCHandle handle = GCHandle.Alloc(data);
			NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, intended for use in method calls where
		/// </summary>
		/// <param name="state">The pointer to the <c>lua_State</c> this represents.</param>
		/// <exception cref="ArgumentNullException">The state is null.</exception>
		/// <exception cref="InvalidOperationException">The state is dead (not running or yielding).</exception>
		internal LuauState(void* state) {
			ArgumentNullException.ThrowIfNull(state);
			_state = state;
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, and its parent.
		/// </summary>
		/// <param name="state"></param>
		private LuauState(LuauState parent, void* thread) {
			_state = thread;
			Owner = parent;
			NativeBindings.luaL_openlibs(_state);
		}

		#region C#


		/// <summary>
		/// Sets up a bunch of stuff for C# interoperability. This should be called when making a new state.
		/// </summary>
		/// <param name="this"></param>
		public void SetupForCSharpInterop() {
			int tagCount = LuauTypeToIDBinding.GetTagCount();
			LuauType readType = RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			if (readType == LuauType.Nil) {
				NewTable();
				int storageTable = GetTop();

				for (int tag = 1; tag < tagCount; tag++) {
					// Start at 1; 0 is void
					string name = LuauTypeToIDBinding.GetTypeByTag(tag).Name;
					MetatableBuilder.CreateMetatable(this, tag);

					// Now most vitally, we need to store this metatable now so it doesn't get GCed.
					Dup();
					RawSetI(storageTable, tag);

					Dup();
					SetGlobal(name);

					SetGlobalSharedUserdataMetatable(tag);
					SetGlobalSharedUserdataDtor(tag, &SharedUserdataDestructor);
				}

				// And now that table we created:
				RawSetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			}
		}

		/// <summary>
		/// An implementation of a destructor which runs on the assumption that all userdatas are just GC handles.
		/// </summary>
		/// <param name="L">The luau state</param>
		/// <param name="userdataMemoryBlock">The pointer to userdata.</param>
		[UnmanagedCallersOnly]
		internal static void SharedUserdataDestructor(void* L, void* userdataMemoryBlock) {
			UserdataHandle* handle = (UserdataHandle*)userdataMemoryBlock;
			if (handle->type == UserdataType.UnmanagedMemory) {
				NativeMemory.AlignedFree((void*)handle->value);
			} else if (handle->type == UserdataType.GCHandle) {
				GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
				if (gcHandle.IsAllocated) {
					gcHandle.Free();
				} else {
					throw new InvalidOperationException("Unexpected scenario where GCHandle was not allocated.");
				}
				handle->type = UserdataType.None;
				handle->value = 0;
			} else if (handle->type == UserdataType.None) {
				throw new InvalidOperationException($"This {nameof(UserdataHandle)} has already been freed, or was uninitialized!");
			} else {
				throw new NotSupportedException($"Unknown {nameof(UserdataHandle)} type!");
			}

		}
		#endregion

		/// <summary>
		/// Returns the provided stack <paramref name="index"/> as an absolute index. Passing in a positive value
		/// or a pseudo-index will return the same value that was input, due to already being absolute. Passing
		/// in a negative value (which is relative to the top of the stack) will return the equivalent positive 
		/// value.
		/// <para/>
		/// An absolute stack index must be used if the stack is ever modified during a method that accepts a stack
		/// index as to not misalign the value.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public int ToAbsStackIndex(int index) {
			if (index > 0 || index < LUA_REGISTRYINDEX) {
				return index;
			}
			return GetTop() + index + 1;
		}

		#region Preparation

		/// <summary>
		/// Compiles source code in string form into a byte array. Think <c>loadstring</c>.
		/// </summary>
		/// <param name="sourceCode">The Luau source to compile.</param>
		/// <returns></returns>
		/// <exception cref="InvalidProgramException">Compilation fails due to the internal engine failing.</exception>
		public static ImmutableArray<byte> Compile(string sourceCode) {
			void* bytecode = NativeBindings.luau_compile(sourceCode, Encoding.UTF8.GetByteCount(sourceCode), null, out nint programSize);
			if (bytecode == null) {
				throw new InvalidProgramException("Failed to compile Lua source code.");
			}
			byte[] buffer = new byte[programSize];
			Buffer.MemoryCopy(bytecode, Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(buffer)), buffer.Length, programSize);
			NativeMemory.Free(bytecode);
			return buffer.ToImmutableArray();
		}

		/// <summary>
		/// Loads the provided <paramref name="bytecode"/> into this state. Can only be called once.
		/// <para/>
		/// The <paramref name="programName"/> can have a number of prefixes to its string:
		/// <list type="table">
		/// <item>
		/// <term>=</term>
		/// <description>Intended for custom chunk names. If this string is too long and gets truncated, the beginning of the string is kept, to more easily see the name of the chunk.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>@</term>
		/// <description>Intended for chunk names derived from file paths. If this string is too long and gets truncated, the end of the string is kept, to more easily see the name of the file.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>(nothing)</term>
		/// <description>Intended for scenarios where code is loaded from string, this displays as "string <paramref name="programName"/>".</description>
		/// </item>
		/// </list>
		/// </summary>
		/// <param name="programName">The name of this program, typically the source file.</param>
		/// <param name="bytecode">The bytecode of this program.</param>
		/// <returns></returns>
		/// <exception cref="InvalidOperationException">This method is called more than once.</exception>
		/// <exception cref="LuauStatusException">The bytecode failed to load.</exception>
		public LuauStatus Load(string programName, ReadOnlySpan<byte> bytecode) {
			lock (STATE_LOCK) {
				if (_isLoaded) {
					throw new InvalidOperationException("Cannot load when already loaded! Please dispose this VM and create a new one");
				}

				LuauStatus loadResult = (LuauStatus)NativeBindings.luau_load(_state, programName, bytecode, bytecode.Length, 0);
				if (loadResult != LuauStatus.OK) {
					throw new LuauStatusException(loadResult, ToString(-1));
				}
				_isLoaded = loadResult == LuauStatus.OK;
				return loadResult;
			}
		}

		/// <summary>
		/// A combination of <see cref="Compile(string)"/> and <see cref="Load(string, ReadOnlySpan{byte})"/>.
		/// <para/>
		/// The <paramref name="programName"/> can have a number of prefixes to its string:
		/// <list type="table">
		/// <item>
		/// <term>=</term>
		/// <description>Intended for custom chunk names. If this string is too long and gets truncated, the beginning of the string is kept, to more easily see the name of the chunk.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>@</term>
		/// <description>Intended for chunk names derived from file paths. If this string is too long and gets truncated, the end of the string is kept, to more easily see the name of the file.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>(nothing)</term>
		/// <description>Intended for scenarios where code is loaded from string, this displays as "string <paramref name="programName"/>".</description>
		/// </item>
		/// </list>
		/// </summary>
		/// <param name="programName">The name of the program, typically the source file. This can have a number of prefixes, see the method documentation.</param>
		/// <param name="sourceCode">The plain text Luau source code.</param>
		/// <returns></returns>
		/// <exception cref="InvalidProgramException">Compilation fails due to the internal engine failing.</exception>
		/// <exception cref="InvalidOperationException">This is called after code has been loaded already.</exception>
		public LuauStatus CompileAndLoad(string programName, string sourceCode) {
			lock (STATE_LOCK) {
				void* bytecode = NativeBindings.luau_compile(sourceCode, Encoding.UTF8.GetByteCount(sourceCode), null, out nint programSize);
				if (bytecode == null) {
					throw new InvalidProgramException("Failed to compile Lua source code.");
				}
				if (_isLoaded) {
					throw new InvalidOperationException("Cannot load when already loaded! Please dispose this VM and create a new one");
				}

				scoped ReadOnlySpan<byte> bytecodeBuffer = new ReadOnlySpan<byte>((byte*)bytecode, checked((int)programSize));
				LuauStatus loadResult = (LuauStatus)NativeBindings.luau_load(_state, programName, bytecodeBuffer, bytecodeBuffer.Length, 0);
				if (loadResult != LuauStatus.OK) {
					throw new LuauStatusException(loadResult, ToString(-1));
				}
				_isLoaded = loadResult == LuauStatus.OK;
				return loadResult;
			}
		}

		#endregion

		#region Environment Configuration

		/// <summary>
		/// This is used to inform Luau that the environment is "safe", meaning no overrides to library functions have been
		/// made at any point. This enables Luau's optimizations for referencing these functions.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="enabled"></param>
		public void SetSafeEnv(int index, bool enabled) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setsafeenv(_state, index, enabled ? 0 : 1);
			}
		}

		#endregion

		#region Creation of Data

		/// <summary>
		/// Creates a new empty table and pushes it onto the stack. It is equivalent to lua_createtable(L, 0, 0). 
		/// </summary>
		public void NewTable() {
			lock (STATE_LOCK) {
				NativeBindings.lua_createtable(_state, 0, 0);
			}
		}

		/// <summary>
		/// Creates a new thread, pushes it on the stack, and returns a pointer to a lua state that represents this new thread. 
		/// The new state returned by this function shares with the original state all global objects (such as tables), but has an independent execution stack.
		/// There is no explicit function to close or to destroy a thread. Threads are subject to garbage collection, like any Lua object. 
		/// </summary>
		/// <returns></returns>
		/// <param name="sandbox">If true, the thread is added to a sandboxed environment. Requires this state to be sandboxed.</param>
		/// <exception cref="InvalidOperationException"></exception>
		public LuauState NewThread(bool sandbox = true) {
			lock (STATE_LOCK) {
				if (NativeBindings.lua_checkstack(_state, 1) == 0) {
					throw new InvalidOperationException("Stack limit exceeded. A new thread could not be allocated.");
				}

				void* state = NativeBindings.lua_newthread(_state);
				if (sandbox) NativeBindings.luaL_sandboxthread(state);
				return new LuauState(this, state);
			}
		}

		/// <summary>
		/// This function allocates a new block of memory with the given size, pushes onto the stack a new full userdata with the block address, and returns its address.
		/// Userdata represent C values in Lua. A full userdata represents a block of memory. It is an object (like a table): you must create it, and it can have its own metatable.
		/// <para/>
		/// In Luau, it is not possible to detect it being collected with the <c>__gc</c> metamethod (which does not exist). If you require destruction logic, use <see cref="NewUserdataWithDestructor"/>,
		/// or better yet, use <see cref="NewUserdataTagged(nint, int)"/> and <see cref="SetGlobalSharedUserdataDtor(int, USERDATA_DTOR)"/>.
		/// <para/>
		/// A full userdata is only equal to itself (under raw equality).
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <returns></returns>
		[Obsolete("Userdata should always have a tag. Use NewUserdataTagged")]
		public void* NewUserdata(nint size) => NewUserdataTagged(size, 0);
		// ^ https://github.com/luau-lang/luau/blob/421cc8158a752c8933a3d73555fd79df631a90b6/VM/include/lua.h#L508

		/// <summary>
		/// This function allocates a new block of memory with the given size, pushes onto the stack a new full userdata with the block address, and returns its address.
		/// Userdata represent C values in Lua. A full userdata represents a block of memory. It is an object (like a table): you must create it, and it can have its own metatable.
		/// <para/>
		/// In Luau, it is not possible to detect it being collected with the <c>__gc</c> metamethod (which does not exist). If you require destruction logic, 
		/// use <see cref="SetGlobalSharedUserdataDtor(int, LuauUserdataDestructor?)"/> with the same tag number.
		/// <para/>
		/// A full userdata is only equal to itself (under raw equality).
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="typeTag">Intended to further identify a userdata's "type". Used to select a shared destructor, see <see cref="SetGlobalSharedUserdataDtor(int, USERDATA_DTOR)"/></param>
		/// <returns></returns>
		public void* NewUserdataTagged(nint size, int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_newuserdatatagged(_state, size, typeTag);
			}
		}

		/// <summary>
		/// This function allocates a new block of memory with the given size, pushes onto the stack a new full userdata with the block address, and returns its address.
		/// Userdata represent C values in Lua. A full userdata represents a block of memory. It is an object (like a table): you must create it, and it can have its own metatable.
		/// This userdata has a metatable created for it ahead of time; acquire it via <see cref="GetMetatable(int)"/>
		/// <para/>
		/// In Luau, it is not possible to detect it being collected with the <c>__gc</c> metamethod (which does not exist). If you require destruction logic, 
		/// use <see cref="SetGlobalSharedUserdataDtor(int, LuauUserdataDestructor?)"/> with the same tag number.
		/// <para/>
		/// A full userdata is only equal to itself (under raw equality).
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="typeTag">Intended to further identify a userdata's "type". Used to select a shared destructor, see <see cref="SetGlobalSharedUserdataDtor(int, USERDATA_DTOR)"/></param>
		/// <returns></returns>
		public void* NewUserdataTaggedWithMetatable(nint size, int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_newuserdatataggedwithmetatable(_state, size, typeTag);
			}
		}

		/// <summary>
		/// The same as <see cref="NewUserdata(nint)"/>, but this permits passing a destructor callback.
		/// <para/>
		/// <strong>Notice:</strong> You should not use this if you have a common destructor for a specific type (aka, in most cases).
		/// Use <see cref="NewUserdataTagged(nint, int)"/> and <see cref="SetGlobalSharedUserdataDtor(int, LuauUserdataDestructor?)"/>.
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="destructor"></param>
		/// <returns></returns>
		[Obsolete($"Prefer using {nameof(NewUserdataTagged)} coupled with {nameof(SetGlobalSharedUserdataDtor)}")]
		public void* NewUserdataWithDestructor(nint size, USERDATA_DTOR destructor) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_newuserdatadtor(_state, size, destructor);
			}
		}

		/// <summary>
		/// The same as <see cref="NewUserdataTagged(nint, int)"/>, but this also creates a metatable automatically.
		/// The metatable is chosen from <see cref="SetGlobalSharedUserdataMetatable(int)"/>, which makes it global across the provided <paramref name="typeTag"/>.
		/// </summary>
		/// <param name="size">The amount of memory to allocate in this userdata.</param>
		/// <param name="typeTag">The tag associated with this userdata.</param>
		/// <returns></returns>
		public void* NewUserdataWithMetatable(nint size, int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_newuserdatataggedwithmetatable(_state, size, typeTag);
			}
		}

		/// <summary>
		/// See <see cref="SetGlobalSharedUserdataMetatable(int)"/>.
		/// <para/>
		/// This pushes the metatable associated with the provided <paramref name="typeTag"/> onto the stack,
		/// or <see langword="nil"/> if no such metatable is associated.
		/// </summary>
		/// <param name="typeTag">The tag associated with this userdata.</param>
		public void GetGlobalSharedUserdataMetatable(int typeTag) {
			lock (STATE_LOCK) {
				NativeBindings.lua_getuserdatametatable(_state, typeTag);
			}
		}

		/// <summary>
		/// Associates, but does <em>not</em> assign, a metatable to all userdatas that are tagged with 
		/// the provided <paramref name="typeTag"/>. You can use <see cref="GetGlobalSharedUserdataMetatable(int)"/>
		/// to push the corresponding metatable onto the stack and use <see cref="SetMetatable(int)"/> on a newly
		/// created userdata.
		/// <para/>
		/// This assigns the metatable to the global state, which means all states use it.
		/// </summary>
		/// <param name="typeTag">The tag associated with this userdata.</param>
		public void SetGlobalSharedUserdataMetatable(int typeTag) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setuserdatametatable(_state, typeTag);
			}
		}

		/// <summary>
		/// Assigns a shared, common destructor for all userdatas created with the provided <paramref name="typeTag"/>.
		/// <para/>
		/// This assigns the destructor to the global state, which means all states use it.
		/// </summary>
		/// <param name="typeTag">Intended to further identify a userdata's "type".</param>
		/// <param name="destructor">The destructor to call for all userdatas with this type. It receives memory</param>
		public void SetGlobalSharedUserdataDtor(int typeTag, USERDATA_DTOR destructor) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setuserdatadtor(_state, typeTag, destructor);
			}
		}

		/// <summary>
		/// Returns the common destructor used across all userdata instances with the provided tag.
		/// </summary>
		/// <param name="typeTag">Intended to further identify a userdata's "type".</param>
		public USERDATA_DTOR GetGlobalSharedUserdataDtor(int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_getuserdatadtor(_state, typeTag);
			}
		}

		/// <summary>
		/// Sets the name associated with a light userdata tag. To set the name of a full userdata, set its <c>__type</c> metatable property.
		/// </summary>
		/// <param name="typeTag"></param>
		/// <param name="name"></param>
		public void SetGlobalLightUserdataName(int typeTag, string? name) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setlightuserdataname(_state, typeTag, name);
			}
		}

		/// <summary>
		/// Returns the name associated with a light userdata tag, set by <see cref="SetGlobalLightUserdataName(int, string?)"/>, or <see langword="null"/> if no name is associated.
		/// </summary>
		/// <param name="typeTag"></param>
		/// <param name="name"></param>
		public string? GetGlobalLightUserdataName(int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_getlightuserdataname(_state, typeTag);
			}
		}

		#endregion

		#region Push Values

		#region Base

		/// <summary>
		/// Pushes a <c>nil</c> value onto the stack.
		/// </summary>
		public void PushNil() {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushnil(_state);
			}
		}

		/// <summary>
		/// Pushes the integer <paramref name="value"/> onto the Luau stack.
		/// </summary>
		/// <param name="value">The value to push.</param>
		public void PushInteger(long value) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushinteger(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="double"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushNumber(double value) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushnumber(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="string"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushString(string value) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushstring(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="bool"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushBoolean(bool value) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushboolean(_state, value ? 1 : 0);
			}
		}

		/// <summary>
		/// Attempts to push a thread for this current state onto the stack. Returns <see langword="true"/> if successful.
		/// </summary>
		/// <returns></returns>
		public bool PushThread() {
			lock (STATE_LOCK) {
				return NativeBindings.lua_pushthread(_state) == 1;
			}
		}


		/// <summary>
		/// Allocates a new byte buffer, and then <strong>copies</strong> the contents of <paramref name="buffer"/> into the Luau buffer.
		/// </summary>
		/// <param name="buffer"></param>
		/// <exception cref="OutOfMemoryException"></exception>
		public void PushBuffer(ReadOnlySpan<byte> buffer) {
			lock (STATE_LOCK) {
				void* memory = NativeBindings.lua_newbuffer(_state, buffer.Length);
				if (memory == null) {
					throw new OutOfMemoryException($"Insufficient resources to allocate {buffer.Length} bytes of data.");
				}
				Buffer.MemoryCopy(memory, Unsafe.AsPointer(in buffer), buffer.Length, buffer.Length);
			}
		}

		/// <summary>
		/// Allocates a new byte buffer, and then <strong>copies</strong> the contents of <paramref name="buffer"/> into the Luau buffer.
		/// </summary>
		/// <param name="buffer"></param>
		/// <exception cref="OutOfMemoryException"></exception>
		public void PushBuffer(byte[] buffer) {
			lock (STATE_LOCK) {
				void* memory = NativeBindings.lua_newbuffer(_state, buffer.Length);
				if (memory == null) {
					throw new OutOfMemoryException($"Insufficient resources to allocate {buffer.Length} bytes of data.");
				}
				Buffer.MemoryCopy(memory, Unsafe.AsPointer(in MemoryMarshal.GetArrayDataReference(buffer)), buffer.Length, buffer.Length);
			}
		}

		/// <summary>
		/// Pushes the light userdata object described by <paramref name="ptr"/> onto the Lua stack.
		/// </summary>
		/// <param name="ptr">The pointer that will be pushed as a light userdata.</param>
		public void PushLightUserdata(void* ptr) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushlightuserdatatagged(_state, ptr, 0);
			}
		}

		/// <summary>
		/// Pushes the light userdata object described by <paramref name="ptr"/> onto the Lua stack.
		/// This can also include a type tag, which can be read back with <see cref="GetLightUserdataTag(int)"/>.
		/// </summary>
		/// <param name="ptr">The pointer that will be pushed as a light userdata.</param>
		/// <param name="typeTag">Intended to further identify a userdata's "type".</param>
		public void PushLightUserdataTagged(void* ptr, int typeTag) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushlightuserdatatagged(_state, ptr, typeTag);
			}
		}

		#endregion

		#endregion

		/// <summary>
		/// To call a function you must use the following protocol: first, the function to be called is pushed onto the stack; then, the arguments 
		/// to the function are pushed in direct order; that is, the first argument is pushed first. Finally you call <see cref="PCall"/>; 
		/// <paramref name="argumentCount"/> is the number of arguments that you pushed onto the stack. All arguments and the function value are popped from 
		/// the stack when the function is called. The function results are pushed onto the stack when the function returns. The number of results is 
		/// adjusted to <paramref name="returnValueCount"/>, unless nresults is <see cref="LUA_MULTRET"/>. In this case, all results from the function are pushed. 
		/// <para/>
		/// Lua takes care that the returned values fit into the stack space. The function results are pushed onto the stack in direct order (the first result is pushed first), 
		/// so that after the call the last result is on the top of the stack.
		/// <para/>
		/// If the function raises an error, a <see cref="LuauStatusException"/> will be raised with one of the following statuses:
		/// <list type="table">
		/// <item>
		/// <term><see cref="LuauStatus.ErrorRuntime"/></term>
		/// <description>A generic runtime error in the Luau code.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauStatus.ErrorAllocFailed"/></term>
		/// <description>A memory allocation error. For such errors, Lua does not call the error handler function.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauStatus.ErrorHandlerFailed"/></term>
		/// <description>Error while running the error handler function.</description>
		/// </item>
		/// 
		/// </list>
		/// </summary>
		/// <param name="argumentCount">The number of arguments to pop off of the stack and send to the function.</param>
		/// <param name="returnValueCount">The amount of return values to push onto the stack, or <see cref="LUA_MULTRET"/> to push all of them.</param>
		/// <exception cref="LuauStatusException">An error was raised by the Lua code.</exception>
		public void PCall(int argumentCount, int returnValueCount = LUA_MULTRET) {
			lock (STATE_LOCK) {
				LuauStatus status = (LuauStatus)NativeBindings.lua_pcall(_state, argumentCount, returnValueCount, 0);
				if (status != (int)LuauStatus.OK) {
					string? error = ToString(-1);
					Pop(1);
					throw new LuauStatusException(status, error);
				}
			}
		}


		/// <summary>
		/// Moves the top element into the given valid index, shifting up the elements above this index to open space.
		/// This cannot be called with a pseudo-index (<see cref="LUA_ENVIRONINDEX"/>, <see cref="LUA_GLOBALSINDEX"/>, 
		/// or <see cref="LUA_REGISTRYINDEX"/>).
		/// </summary>
		/// <param name="index"></param>
		/// <exception cref="NotSupportedException">This is called with a pseudo-index.</exception>
		public void Insert(int index) {
			lock (STATE_LOCK) {
				if (index is LUA_ENVIRONINDEX or LUA_GLOBALSINDEX or LUA_REGISTRYINDEX) {
					throw new NotSupportedException($"{nameof(Insert)} cannot be called with a pseudo-index ({nameof(LUA_ENVIRONINDEX)}, {nameof(LUA_GLOBALSINDEX)}, or {nameof(LUA_REGISTRYINDEX)}).");
				}
				NativeBindings.lua_insert(_state, index);
			}
		}

		#region GC Interaction

		/// <summary>
		/// Pins and returns a reference number for the object at the top of the stack, and pops it off of the stack. This is the Luau equivalent to <see cref="GCHandle.Alloc"/> 
		/// with its type set to <see cref="GCHandleType.Pinned"/>. Instead of returning a <see cref="GCHandle"/>, this returns the reference number, which functions similarly.
		/// <para/>
		/// You can retrieve an object by its reference number by calling <see cref="GetRef(int)"/>. The reference can be unpinned via <see cref="UnRef"/>. 
		/// If the object at the top of the stack is <see langword="nil"/>, this returns the constant <see cref="LUA_REFNIL"/>.
		/// </summary>
		/// <returns></returns>
		public int MakeRef() {
			lock (STATE_LOCK) {
				// Context and why this is written the way it is: https://github.com/luau-lang/luau/issues/247#issuecomment-983043114
				int refID = NativeBindings.lua_ref(_state, -1);
				NativeBindings.lua_settop(_state, -1);
				return refID;
			}
		}

		/// <summary>
		/// Using the provided reference number (acquired from <see cref="MakeRef"/>), this pushes the associated reference onto the Luau stack. If no such reference exists,
		/// this pushes a <see langword="nil"/> value. Comparable to referencing <see cref="GCHandle.Target"/>.
		/// </summary>
		/// <param name="reference">The unique reference ID returned by <see cref="MakeRef"/>.</param>
		public void GetRef(int reference) {
			// Context and why this is written the way it is: https://github.com/luau-lang/luau/issues/247#issuecomment-983043114
			RawGetI(LUA_REGISTRYINDEX, reference);
		}

		/// <summary>
		/// Unpins the value associated with the provided <paramref name="reference"/> (which was created by <see cref="MakeRef"/>). Comparable to calling <see cref="GCHandle.Free"/>.
		/// </summary>
		/// <param name="reference"></param>
		public void UnRef(int reference) {
			lock (STATE_LOCK) {
				NativeBindings.lua_unref(_state, reference);
			}
		}

		/// <summary>
		/// Issue a command to Lua's garbage collector. For documentation on the return value of this method,
		/// as well as what the <paramref name="parameter"/> does, see <see cref="LuauGCOperation"/>.
		/// </summary>
		/// <param name="command">The kind of command to issue.</param>
		/// <param name="parameter">The parameter to send.</param>
		/// <returns></returns>
		public int GCCommand(LuauGCOperation command, int parameter = 0) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_gc(_state, (int)command, parameter);
			}
		}

		#endregion

		#region Stack Manipulation

		/// <summary>
		/// Returns the index of the top element in the stack. Because indices start at 1, this result is equal to the number of elements in the stack 
		/// (and so 0 means an empty stack).
		/// </summary>
		/// <returns></returns>
		public int GetTop() {
			lock (STATE_LOCK) {
				return NativeBindings.lua_gettop(_state);
			}
		}

		/// <summary>
		/// Accepts any acceptable index, or 0, and sets the stack top to this index. If the new top is larger than the old one, then the new elements are filled with nil. 
		/// If index is 0, then all stack elements are removed. 
		/// </summary>
		/// <param name="index"></param>
		public void SetTop(int index) {
			lock (STATE_LOCK) {
				NativeBindings.lua_settop(_state, index);
			}
		}

		/// <summary>
		/// Pops <paramref name="n"/> elements from the top of the Luau stack.
		/// </summary>
		/// <param name="n">The number of elements to pop off of the stack.</param>
		/// <exception cref="ArgumentOutOfRangeException"><paramref name="n"/> is negative or zero.</exception>
		public void Pop(int n = 1) {
			ArgumentOutOfRangeException.ThrowIfNegativeOrZero(n);
			lock (STATE_LOCK) {
				NativeBindings.lua_settop(_state, -n - 1);
			}
		}

		/// <summary>
		/// Pushes a copy of the element at the given valid <paramref name="index"/> onto the stack. 
		/// </summary>
		/// <param name="index">The index of the element on the stack to copy.</param>
		public void Dup(int index = -1) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushvalue(_state, index);
			}
		}

		#endregion

		#region Table (Raw) Get/Set

		#region Standard

		/// <summary>
		/// Does the equivalent to t[k], where t is the value at the given valid <paramref name="index"/>, and k is the value at the top of the stack.
		/// This function pops the key from the stack, then pushes the value stored in the table.
		/// This also returns the type of the value that was read.
		/// <para/>
		/// This may trigger <c>__index</c> if present in the table.
		/// <para/>
		/// See also: <see cref="SetField(int, string)"/> (for <c>t["string key"]</c>)
		/// </summary>
		/// <param name="index"></param>
		public LuauType GetTable(int index) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_gettable(_state, index);
			}
		}

		/// <summary>
		/// Does the equivalent to t[k] = v, where t is the value at the given valid <paramref name="index"/>, v is the value at the top of the stack, and k is the value just below the top.
		/// This function pops both the key and the value from the stack.
		/// <para/>
		/// This may trigger <c>__newindex</c> if present in the table.
		/// <para/>
		/// See also: <see cref="SetField(int, string)"/> (for <c>t["string key"] = v</c>)
		/// </summary>
		/// <param name="index">The index of the element on the stack to add to the table.</param>
		public void SetTable(int index) {
			lock (STATE_LOCK) {
				NativeBindings.lua_settable(_state, index);
			}
		}

		/// <summary>
		/// Identical to <see cref="GetTable(int)"/>, but rather than the key being the value at the top of the stack, it is
		/// defined in <paramref name="key"/>.
		/// This also returns the type of the value that was read.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="key">The key to set in the table.</param>
		public LuauType GetField(int index, string key) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_getfield(_state, index, key);
			}
		}

		/// <summary>
		/// Identical to <see cref="SetTable(int)"/>, but rather than the key being the value at the second to top stack position, it is
		/// defined in <paramref name="key"/>. The value is still the top-most stack object.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="key">The key to set in the table.</param>
		public void SetField(int index, string key) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setfield(_state, index, key);
			}
		}

		#endregion

		#region Raw

		/// <summary>
		/// Identical to <see cref="GetTable(int)"/>, but this <em>does not</em> invoke metamethods.
		/// This also returns the type of the value that was read.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <returns></returns>
		public LuauType RawGet(int index) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_rawget(_state, index);
			}
		}

		/// <summary>
		/// Identical to <see cref="SetTable(int)"/>, but this <em>does not</em> invoke metamethods.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		public void RawSet(int index) {
			lock (STATE_LOCK) {
				NativeBindings.lua_rawset(_state, index);
			}
		}

		/// <summary>
		/// Identical to <see cref="GetField(int, string)"/>, but this <em>does not</em> invoke metamethods.
		/// This also returns the type of the value that was read.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <returns></returns>
		public LuauType RawGetField(int index, string key) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_rawgetfield(_state, index, key);
			}
		}

		/// <summary>
		/// Identical to <see cref="SetField(int, string)"/>, but this <em>does not</em> invoke metamethods.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		public void RawSetField(int index, string key) {
			lock (STATE_LOCK) {
				NativeBindings.lua_rawsetfield(_state, index, key);
			}
		}

		/// <summary>
		/// Identical to <see cref="RawGet(int)"/>, but optimized such that rather than the index in the table being the top
		/// value on the stack, it is <paramref name="n"/>. This is faster for scenarios where the index is an integer.
		/// This also returns the type of the value that was read.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="n">The integer index to get.</param>
		public LuauType RawGetI(int index, int n) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_rawgeti(_state, index, n);
			}
		}

		/// <summary>
		/// Identical to <see cref="RawSet(int)"/>, but optimized such that rather than the index in the table being the second to top
		/// value on the stack, it is <paramref name="n"/>. This is faster for scenarios where the index is an integer.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="n">The integer index to set.</param>
		public void RawSetI(int index, int n) {
			lock (STATE_LOCK) {
				NativeBindings.lua_rawseti(_state, index, n);
			}
		}

		/// <summary>
		/// Identical to <see cref="RawGet(int)"/>, but optimized such that rather than the index in the table being the top
		/// value on the stack, it is <paramref name="obj"/>. This is faster for scenarios where the index is a light userdata / pointer.
		/// This also returns the type of the value that was read.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public LuauType RawGetP(int index, void* obj) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_rawgetp(_state, index, obj);
			}
		}

		/// <summary>
		/// Identical to <see cref="RawSet(int)"/>, but optimized such that rather than the index in the table being the second to top
		/// value on the stack, it is <paramref name="obj"/>. This is faster for scenarios where the index is a light userdata / pointer.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public void RawSetP(int index, void* obj) {
			lock (STATE_LOCK) {
				NativeBindings.lua_rawsetp(_state, index, obj);
			}
		}

		#endregion

		/// <summary>
		/// Sets the table at the provided stack <paramref name="index"/> to be immutable (or not immutable).
		/// </summary>
		/// <param name="index">The index of the table to modify on the stack.</param>
		/// <param name="isReadOnly">If <see langword="true"/>, make the table read-only. Otherwise, make it mutable.</param>
		public void SetReadOnly(int index, bool isReadOnly) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setreadonly(_state, index, isReadOnly ? 1 : 0);
			}
		}

		#endregion

		#region Iteration and Size

		/// <summary>
		/// Pops a key from the stack, and pushes a key-value pair from the table at the given index 
		/// (the "next" pair after the given key). If there are no more elements in the table, then 
		/// <see cref="Next"/> returns <see langword="false"/> (and pushes nothing). 
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public bool Next(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_next(_state, index) != 0;
			}
		}

		/// <summary>
		/// Returns the "length" of the value at the given stack <paramref name="index"/>: for strings, this is the string length; 
		/// for tables, this is the result of the length operator ('#'); for userdata or buffers, this is the size of the block of 
		/// memory allocated to the value. For all other types, it is 0.
		/// <para/>
		/// See also: <see cref="ObjLenOverridable(int)"/>
		/// </summary>
		/// <param name="index">The index of the value on the stack.</param>
		/// <returns></returns>
		public int ObjLen(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_objlen(_state, index);
			}
		}

		/// <summary>
		/// The same as <see cref="ObjLen"/>, but on tables and strings, this will use the <c>__len</c> metatable value when present.
		/// <para/>
		/// <strong>This falls back to <see cref="ObjLen"/> if...</strong>
		/// <list type="bullet">
		/// <item>The value on the stack is not a table or string.</item>
		/// <item>The table on the stack has no metatable.</item>
		/// <item>The value of <c>__len</c> in the metatable is not an integer or number value, is <see cref="double.NaN"/>, or is out of range of the 32 bit integer max value.</item>
		/// </list>
		/// </summary>
		/// <param name="index">The index of the value on the stack.</param>
		/// <returns></returns>
		public int ObjLenOverridable(int index) {
			LuauType type = TypeOf(index);
			if (type is LuauType.Table or LuauType.String) {
				if (ReadMetatableField(index, "__len")) {
					bool isNumber = TryToNumber(-1, out double value); // No stack edits, this is for C#.
					Pop(2); // Pop the two values there
					if (isNumber && double.IsFinite(value)) {
						value = double.Floor(value);
						if (value >= int.MinValue && value <= int.MaxValue) {
							return (int)value;
						}
					}
				}
			}
			return ObjLen(index);
		}

		#endregion

		#region Type Checking

		/// <summary>
		/// Returns the type of the value in the given stack <paramref name="index"/>, or <see cref="LuauType.None"/> for a non-valid index (that is, an index to an "empty" stack position). 
		/// The types returned by lua_type are coded by the following constants defined in <see cref="LuauType"/>.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public LuauType TypeOf(int index) {
			lock (STATE_LOCK) {
				return (LuauType)NativeBindings.lua_type(_state, index);
			}
		}

		/// <summary>
		/// Returns the name of the type encoded by the <paramref name="type"/>.
		/// </summary>
		/// <param name="type">The type to get the name of.</param>
		/// <returns></returns>
		public string TypeNameOf(LuauType type) {
			lock (STATE_LOCK) {
				void* namePtr = NativeBindings.lua_typename(_state, (int)type);
				return Marshal.PtrToStringAnsi((nint)namePtr) ?? "<error type>";
			}
		}

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a string.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsString(int index) => TypeOf(index) == LuauType.String;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a number.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsNumber(int index) => TypeOf(index) == LuauType.Number;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a boolean.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsBoolean(int index) => TypeOf(index) == LuauType.Boolean;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsFunction(int index) => TypeOf(index) == LuauType.Function;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a nil value.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsNil(int index) => TypeOf(index) == LuauType.Nil;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a thread.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsThread(int index) => TypeOf(index) == LuauType.Thread;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a byte buffer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsBuffer(int index) => TypeOf(index) == LuauType.Buffer;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a light userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsLightUserData(int index) => TypeOf(index) == LuauType.LightUserdata;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a full userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsUserData(int index) => TypeOf(index) == LuauType.Userdata;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a table.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsTable(int index) => TypeOf(index) == LuauType.Table;

		#endregion

		#region Type Casting

		/// <summary>
		/// Converts the value at the provided stack <paramref name="index"/> to a string, optionally calling its <c>__tostring()</c> metamethod (when available).
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to a string.</param>
		/// <returns></returns>
		public string? ToString(int index) => ToString(index, false);

		/// <summary>
		/// Converts the value at the provided stack <paramref name="index"/> to a string, optionally calling its <c>__tostring()</c> metamethod (when available).
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to a string.</param>
		/// <param name="callMetamethod">If <see langword="true"/>, attempt to call the <c>__tostring</c> metamethod which allows user-defined string conversion.</param>
		/// <returns></returns>
		public string? ToString(int index, bool callMetamethod) {
			lock (STATE_LOCK) {
				if (callMetamethod && ReadMetatableField(index, "__tostring") && IsFunction(-1)) {
					PCall(1, 1);
					index = -1;
				}
				byte* utf8String = NativeBindings.lua_tolstring(_state, index, out nint length);
				return Encoding.UTF8.GetString(utf8String, checked((int)length));
			}
		}

		/// <summary>
		/// Convert or parse the stack value at the provided <paramref name="index"/> to an integer, and return it to C#. 
		/// If the value is not an integer or cannot be parsed as such, this returns 0. If this distinguishment
		/// is required, use <see cref="TryToInteger"/>.
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to an integer.</param>
		/// <returns></returns>
		public long ToInteger(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_tointegerx(_state, index, out int _);
			}
		}

		/// <summary>
		/// Try to convert or parse the stack value at the provided <paramref name="index"/> to an integer. 
		/// If the value is not an integer or cannot be parsed as such, this returns <see langword="false"/>.
		/// Otherwise, this returns <see langword="true"/> and the numeric value is stored in <paramref name="value"/>.
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to an integer.</param>
		/// <param name="value">The resulting integer value, if conversion was successful.</param>
		/// <returns></returns>
		public bool TryToInteger(int index, out long value) {
			lock (STATE_LOCK) {
				value = NativeBindings.lua_tointegerx(_state, index, out int isInteger);
				return isInteger != 0;
			}
		}

		/// <summary>
		/// Convert or parse the stack value at the provided <paramref name="index"/> to a number, and return it to C#. 
		/// If the value is not a number or cannot be parsed as such, this returns 0. If this distinguishment
		/// is required, use <see cref="TryToNumber"/>.
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to a number.</param>
		/// <param name="value">The resulting integer value, if conversion was successful.</param>
		/// <returns></returns>
		public double ToNumber(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_tonumberx(_state, index, out _);
			}
		}

		/// <summary>
		/// Try to convert or parse the stack value at the provided <paramref name="index"/> to a number. 
		/// If the value is not a number or cannot be parsed as such, this returns <see langword="false"/>.
		/// Otherwise, this returns <see langword="true"/> and the numeric value is stored in <paramref name="value"/>.
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to an number.</param>
		/// <param name="value">The resulting number value, if conversion was successful.</param>
		/// <returns></returns>
		public bool TryToNumber(int index, out double value) {
			lock (STATE_LOCK) {
				value = NativeBindings.lua_tonumberx(_state, index, out int isNumber);
				return isNumber != 0;
			}
		}

		/// <summary>
		/// Try to convert or parse the stack value at the provided <paramref name="index"/> to a boolean.
		/// This returns <see langword="false"/> iff the value is "falsy" (<see langword="nil"/> or <see langword="false"/>).
		/// <em><strong>All other values will return <see langword="true"/></strong></em>. Use <see cref="IsBoolean"/> to filter 
		/// for explicit <see cref="bool"/> values.
		/// </summary>
		/// <param name="index">The index of the value on the stack to convert to a boolean.</param>
		/// <returns></returns>
		public bool ToBoolean(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_toboolean(_state, index) != 0;
			}
		}

		/// <summary>
		/// Try to read the <see cref="LuauState"/> of the thread at the provided stack <paramref name="index"/>.
		/// If the value is not a thread, this returns <see langword="null"/>.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public LuauState? ToThread(int index) {
			void* state = NativeBindings.lua_tothread(_state, index);
			if (state == null) return null;
			if (state == _state) return this;
			return new LuauState(state);
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToUserdata(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_touserdata(_state, index);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToLightUserdata(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_tolightuserdata(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata, or if it is userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToUserdataTagged(int index, int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_touserdatatagged(_state, index, typeTag);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata, or if it is light userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToLightUserdataTagged(int index, int typeTag) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_tolightuserdatatagged(_state, index, typeTag);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata.
		/// <para/>
		/// This variation returns the pointer as <see cref="nint"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public nint ToUserdataSafe(int index) {
			lock (STATE_LOCK) {
				return (nint)NativeBindings.lua_touserdata(_state, index);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata.
		/// <para/>
		/// This variation returns the pointer as <see cref="nint"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public nint ToLightUserdataSafe(int index) {
			lock (STATE_LOCK) {
				return (nint)NativeBindings.lua_tolightuserdata(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata, or if it is userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// <para/>
		/// This variation returns the pointer as <see cref="nint"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public nint ToUserdataTaggedSafe(int index, int typeTag) {
			lock (STATE_LOCK) {
				return (nint)NativeBindings.lua_touserdatatagged(_state, index, typeTag);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata, or if it is light userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// <para/>
		/// This variation returns the pointer as <see cref="nint"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public nint ToLightUserdataTaggedSafe(int index, int typeTag) {
			lock (STATE_LOCK) {
				return (nint)NativeBindings.lua_tolightuserdatatagged(_state, index, typeTag);
			}
		}

		/// <summary>
		/// Tries to read the stack value at the provided <paramref name="index"/> as a userdata. If it is a userdata,
		/// this returns the tag value it has associated with it, or -1 otherwise.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public int GetUserdataTag(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_userdatatag(_state, index);
			}
		}

		/// <summary>
		/// Tries to read the stack value at the provided <paramref name="index"/> as a light userdata. If it is a light userdata,
		/// this returns the tag value it has associated with it, or -1 otherwise.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public int GetLightUserdataTag(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_lightuserdatatag(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a pointer. 
		/// The value can be a userdata, a table, a thread, or a function; otherwise, <see cref="ToPointer"/> returns <see langword="null"/>. 
		/// Different objects will give different pointers. There is no way to convert the pointer back to its original value.
		/// <para/>
		/// This is typically used for debug information.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToPointer(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_topointer(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a byte buffer.
		/// Returns <see langword="null"/> if the value is not a buffer.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public byte[]? ToBuffer(int index) {
			lock (STATE_LOCK) {
				void* memory = NativeBindings.lua_tobuffer(_state, index, out nint length);
				if (memory == null) return null;
				if (length == 0) return [];

				byte[] buffer = new byte[length];
				Buffer.MemoryCopy(memory, Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(buffer)), buffer.Length, length);
				return buffer;
			}
		}

		#endregion

		#region Metatables

		/// <summary>
		/// Helper method which tries to read a named field from the metatable of the table at the provided <paramref name="index"/> in the stack.
		/// <para/>
		/// Returns <see langword="true"/> if the field was read and was not <see langword="nil"/>. In this scenario, the table at <paramref name="index"/> is pushed onto the stack, 
		/// and then the value of the metatable field is pushed onto the stack (this makes it convenient to call metamethods). To return the stack to its original state,
		/// use <c>Pop(2)</c>.
		/// <para/>
		/// Returns <see langword="false"/> if there was no metatable, or no such field. The stack is not modified in this scenario.
		/// </summary>
		/// <param name="index">The index of the table which contains the metatable to read from.</param>
		/// <param name="name">The name of the field in the metatable.</param>
		/// <returns></returns>
		public bool ReadMetatableField(int index, string name) {
			lock (STATE_LOCK) {
				index = ToAbsStackIndex(index);

				if (!GetMetatable(index)) {
					return false;
				}

				LuauType field = RawGetField(-2, name);
				if (field == LuauType.Nil) {
					Pop(2);
					return false;
				}

				// So now the stack is, top to bottom:
				// Field
				// Metatable

				Dup(index); // Push the table itself onto the stack:
							// Table
							// Field
							// Metatable

				Replace(-3); // Replace the metatable on the stack with this table:
							 // Field
							 // Table

				return true;
			}
		}

		/// <summary>
		/// The value at the top of the stack is expected to be a metatable. Using this value, the table
		/// or userdata that exists at the provided <paramref name="index"/> on the stack will be assigned
		/// this metatable. This pops the top object off of the stack.
		/// </summary>
		/// <param name="index">The index of the table to set the metatable on.</param>
		public void SetMetatable(int index) {
			lock (STATE_LOCK) {
				_ = NativeBindings.lua_setmetatable(_state, index);
				// ^ In Luau source right now it always returns 1.
			}
		}

		/// <summary>
		/// Reads the metatable of the table at the provided <paramref name="index"/> on the stack.
		/// If that table has a metatable, this method returns <see langword="true"/>, and the metatable is pushed onto the Lua stack.
		/// Otherwise, this method returns <see langword="false"/> and the stack remains unchanged.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public bool GetMetatable(int index) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_getmetatable(_state, index) != 0;
			}
		}

		#endregion

		#region Globals

		/// <summary>
		/// Takes the value off of the top of the stack, and stores it in a global variable of the provided name.
		/// A bit like <c>_ENV[<paramref name="name"/>] = (whatever is at the top of the Luau stack)</c>
		/// </summary>
		/// <param name="name">The name to assign to the global.</param>
		public void SetGlobal(string name) {
			SetField(LUA_GLOBALSINDEX, name);
		}

		/// <summary>
		/// Reads a value from the global scope and pushes it onto the stack.
		/// This is the same as using <c>_ENV[<paramref name="name"/>]</c>
		/// </summary>
		/// <param name="name">The key to read.</param>
		public void GetGlobal(string name) {
			GetField(LUA_GLOBALSINDEX, name);
		}

		#endregion

		#region Other Stuff

		/// <summary>
		/// Enters a scope by remembering the top of the stack. The returned <see cref="StackState"/> <strong>must</strong> be used
		/// in a <see langword="using"/> statement. When disposed, the top of the stack is set back to what it was when this method
		/// was called.
		/// </summary>
		/// <returns></returns>
		[Pure]
		public StackState EnterScope() {
			return new StackState(this);
		}

		/// <summary>
		/// To be called after every global has been set up, this sandboxes the globals and engages Lua's sandbox mode,
		/// which makes the global table immutable.
		/// </summary>
		public void SandboxGlobals() {
			lock (STATE_LOCK) {
				NewTable();
				NewTable();
				Dup(LUA_GLOBALSINDEX);
				SetField(-2, "__index");
				SetReadOnly(-1, true);
				SetMetatable(-2);
				Replace(LUA_GLOBALSINDEX);
				if (Owner != null) {
					NativeBindings.luaL_sandboxthread(_state);
				} else {
					NativeBindings.luaL_sandbox(_state);
				}
			}
		}

		/// <summary>
		/// Exchange values between different threads <em>of the same global state</em>. 
		/// This function pops <paramref name="numberOfStackElements"/> values from this state's stack, 
		/// and pushes them onto the stack of the <paramref name="destination"/> state.
		/// </summary>
		/// <param name="destination">The state which will receive values from this state's stack.</param>
		/// <param name="numberOfStackElements">The amount of stack elements to pop from this state and push onto the other state.</param>
		public void XMove(LuauState destination, int numberOfStackElements) {
			lock (STATE_LOCK) {
				NativeBindings.lua_xmove(_state, destination._state, numberOfStackElements);
			}
		}

		/// <summary>
		/// Push a reference to a C Function onto the Luau stack.
		/// <para/>
		/// Consider using <see cref="LuauStateExtensions.PushCSFunction"/>
		/// </summary>
		/// <param name="function"></param>
		/// <param name="name"></param>
		/// <param name="upvalueCount"></param>
		public void PushCFunction(LuauFunction function, string name, int upvalueCount) {
			lock (STATE_LOCK) {
				NativeBindings.lua_pushcclosurek(_state, function, name, upvalueCount, null);
			}
		}

		#endregion

		#region Threading

		/// <summary>
		/// Starts and resumes a coroutine.
		/// <para/>
		/// To start a coroutine, you first create a new thread (see <see cref="NewThread"/>). Then, you push onto its stack the main function plus any arguments,
		/// then you call <see cref="Resume"/>, with <paramref name="narg"/> being the number of arguments that were pushed. 
		/// <para/>
		/// This call returns when the coroutine suspends or finishes its execution. When it returns, the stack contains all values passed to <see cref="Yield(int)"/>, 
		/// or all values returned by the body function. <see cref="Resume"/> returns <see cref="LuauStatus.Yielding"/> if the coroutine yields, <see cref="LuauStatus.OK"/> 
		/// if the coroutine finishes its execution without errors, or raises <see cref="LuauStatusException"/> (like <see cref="PCall(int, int)"/>).
		/// <para/>
		/// In case of errors, the stack is not unwound, so you can use the debug API over it.
		/// <para/>
		/// To restart a coroutine, you put on its stack only the values to be passed as results from yield, and then call <see cref="Resume"/> with <paramref name="narg"/> 
		/// set to the quantity of those values.
		/// </summary>
		/// <param name="from">The state that is starting this one.</param>
		/// <param name="narg">The number of arguments passed. When starting a coroutine, this is the number of arguments to pass to its main function. When resuming, this is the number of values that should be returned by the coroutine.yield() call.</param>
		/// <returns></returns>
		public LuauStatus Resume(LuauState? from = null, int narg = 0) {
			lock (STATE_LOCK) {
				LuauStatus status = (LuauStatus)NativeBindings.lua_resume(_state, from?._state, narg);
				if (status != (int)LuauStatus.OK) {
					string? error = ToString(-1);
					Pop(1);
					throw new LuauStatusException(status, error);
				}
				return status;
			}
		}

		/// <summary>
		/// Returns the status of this state.
		/// </summary>
		/// <returns></returns>
		public LuauStatus Status() {
			lock (STATE_LOCK) {
				return (LuauStatus)NativeBindings.lua_status(_state);
			}
		}

		/// <summary>
		/// When called, the running coroutine suspends its execution, and the call to <see cref="Resume"/> that started this coroutine returns. 
		/// The parameter <paramref name="nresults"/> is the number of values from the stack that are passed as results to <see cref="Resume(LuauState?, int)"/>.
		/// </summary>
		/// <param name="nresults"></param>
		/// <returns></returns>
		public int Yield(int nresults) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_yield(_state, nresults);
			}
		}

		/*

		/// <summary>
		/// Stores an arbitrary pointer of data with the current thread.
		/// </summary>
		/// <param name="data"></param>
		public void SetThreadData(void* data) {
			lock (STATE_LOCK) {
				NativeBindings.lua_setthreaddata(_state, data);
			}
		}

		/// <summary>
		/// Returns the pointer last set by <see cref="SetThreadData"/>, or <see langword="null"/> if no data was set.
		/// </summary>
		/// <returns></returns>
		public void* GetThreadData() {
			lock (STATE_LOCK) {
				return NativeBindings.lua_getthreaddata(_state);
			}
		}

		*/

		/// <summary>
		/// Returns the <see cref="LuauCustomThreadData"/> that was made for this <see cref="LuauState"/>.
		/// </summary>
		/// <returns></returns>
		public LuauCustomThreadData GetThreadData() {
			lock (STATE_LOCK) {
				void* existing = NativeBindings.lua_getthreaddata(_state);
				if (existing != null) {
					GCHandle existingHandle = GCHandle.FromIntPtr((nint)existing);
					if (existingHandle.IsAllocated) {
						if (existingHandle.Target is LuauCustomThreadData customData) {
							return customData;
						} else {
							existingHandle.Free();
						}
					}
				}
				LuauCustomThreadData data = new LuauCustomThreadData();
				GCHandle handle = GCHandle.Alloc(data);
				NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));
				return data;
			}
		}

		private void EraseThreadData() {
			void* existing = NativeBindings.lua_getthreaddata(_state);
			if (existing != null) {
				GCHandle existingHandle = GCHandle.FromIntPtr((nint)existing);
				if (existingHandle.IsAllocated) {
					existingHandle.Free();
				}
			}
		}

		#endregion

		/// <summary>
		/// Raise an error with the provided message. Note that this function doesn't actually return.
		/// </summary>
		/// <param name="message">The message to send to Lua.</param>
		/// <returns></returns>
		public int Error(string message) {
			lock (STATE_LOCK) {
				return NativeBindings.luaL_errorL(_state, message);
			}
		}

		/// <summary>
		/// Returns the current debug traceback as a string.
		/// </summary>
		/// <returns></returns>
		public string? DebugTrace() {
			lock (STATE_LOCK) {
				void* ptr = NativeBindings.lua_debugtrace(_state);
				return ptr != null ? Marshal.PtrToStringUTF8((nint)ptr) : null;
			}
		}

		public void Getfenv(int idx) {
			lock (STATE_LOCK) {
				NativeBindings.lua_getfenv(_state, idx);
			}
		}

		public int Setfenv(int idx) {
			lock (STATE_LOCK) {
				return NativeBindings.lua_setfenv(_state, idx);
			}
		}

		/// <summary>
		/// Replaces the stack value at the provided <paramref name="index"/> with the value that is currently at the top of the stack,
		/// then pops the top of the stack.
		/// </summary>
		/// <param name="index"></param>
		public void Replace(int index) {
			lock (STATE_LOCK) {
				NativeBindings.lua_replace(_state, index);
			}
		}

		/// <summary>
		/// Removes the element of the stack at <paramref name="index"/>, and shifts all elements after it down by one index.
		/// </summary>
		/// <param name="index"></param>
		public void Remove(int index) {
			lock (STATE_LOCK) {
				NativeBindings.lua_remove(_state, index);
			}
		}

		/// <summary>
		/// Pushes a trace string for the line of code in a file at the given stack depth, onto the top of the Luau stack.
		/// </summary>
		/// <param name="index"></param>
		public void Where(int index) {
			lock (STATE_LOCK) {
				NativeBindings.luaL_where(_state, index);
			}
		}

		~LuauState() {
			// TODO: Crash the program when this happens.
		}

		public void Dispose() {
			lock (STATE_LOCK) {
				if (_state != null) {
					EraseThreadData();
					NativeBindings.lua_close(_state);
					_state = null;
				}
			}
			GC.SuppressFinalize(this);
		}

		/// <summary>
		/// This is a helper struct which must be used in a <see langword="using"/> statement.
		/// When the statement exits (or more, when this is disposed), the top of the Lua stack is reverted to whatever it was when this instance was created.
		/// <para/>
		/// Use with <see cref="EnterScope"/>
		/// </summary>
		public readonly ref struct StackState : IDisposable {

			private readonly int _top;

			private readonly LuauState _state;

			internal StackState(LuauState currentState) {
				_state = currentState;
				_top = currentState.GetTop();
			}

			public readonly void Dispose() {
				_state.SetTop(_top);
			}
		}
	}
}