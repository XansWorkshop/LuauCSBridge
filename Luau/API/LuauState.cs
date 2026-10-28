using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.Contracts;
using System.Drawing;
using System.Dynamic;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Text;
using System.Threading;

using Godot;

using Luau.API;
using Luau.API.Types;
using Luau.Delegates;
using Luau.Interop;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {

	using unsafe USERDATA_DTOR = delegate* unmanaged<void*, void*, void>;

	/// <summary>
	/// A wrapper around the C++ <c>lua_State</c> object, with several utilities designed to assist in the function of this state with
	/// managed code, as well as tracking the existence of this state and its held references for disposal.
	/// <para/>
	/// <strong>This object MUST BE EXPLICITLY DISPOSED.</strong> This object getting garbage collected is considered an error case!
	/// </summary>
	public unsafe sealed partial class LuauState : IDisposable, IEquatable<LuauState> {

		/// <summary>
		/// Used as part of the custom type registry in <see cref="SetupForCSharpInterop"/>. This is in <see cref="LUA_REGISTRYINDEX"/>
		/// and stores every metatable.
		/// </summary>
		public const string REGISTRY_TYPE_CACHE_NAME = "LUAU_CS_BRIDGE_METATABLE_CACHE";

		/// <summary>
		/// This is set when Luau is invoking a function in C#. It can be used to acquire the current state invoking the function. Note that the
		/// stack should be considered read-only (writing to it will wreak havoc on a lot of things).
		/// </summary>
		public static LuauState? Current => _current;

		/// <summary>
		/// The underlying value for <see cref="Current"/>. Should only be set by code generated in <see cref="MethodCallAdapter"/>.
		/// </summary>
		[ThreadStatic]
		internal static LuauState? _current;

		/// <summary>
		/// The maximum amount of type tags that can be uniquely made for userdatas.
		/// </summary>
		public static readonly int MAX_USERDATA_TAGS;

		/// <summary>
		/// The maximum amount of type tags that can be uniquely made for light userdatas.
		/// </summary>
		public static readonly int MAX_LIGHT_USERDATA_TAGS;

		/// <summary>
		/// If <see langword="true"/>, Luau supports <see cref="Vector4"/>. Otherwise, it supports only <see cref="Vector3"/>.
		/// </summary>
		public static readonly bool SUPPORTS_4D_VECTORS;

		/// <summary>
		/// If <see langword="true"/>, Luau is using double precision storage for its vector type.
		/// </summary>
		public static readonly bool LUAU_VECTORS_DOUBLE_PRECISION;

		static LuauState() {
			int maxUserdataTags = 0;
			int maxLightUserdataTags = 0;
			int vectorComponentCount = 0;
			int isDoublePrecision = 0;
			NativeBindings.xan_getLuauConfig(&maxUserdataTags, &maxLightUserdataTags, &vectorComponentCount, &isDoublePrecision);

			MAX_USERDATA_TAGS = maxUserdataTags;
			MAX_LIGHT_USERDATA_TAGS = maxLightUserdataTags;
			SUPPORTS_4D_VECTORS = vectorComponentCount == 4; // Only ever 3 or 4.
			LUAU_VECTORS_DOUBLE_PRECISION = isDoublePrecision != 0;

			bool godotIsDouble = OS.HasFeature("double");
			if (godotIsDouble && !LUAU_VECTORS_DOUBLE_PRECISION) {
				GD.PrintErr("CRITICAL: Luau was compiled to use single precision vector values, but Godot has been compiled with precision=double!");
			} else if (!godotIsDouble && LUAU_VECTORS_DOUBLE_PRECISION) {
				GD.PrintRich("[color=yellow]WARNING: Luau was compiled to use double precision vector values, but Godot is only using single precision![/color]");
			}
		}

		/// <summary>
		/// The pointer to the C++ Lua state that this represents.
		/// </summary>
		private void* _state;

		/// <summary>
		/// Used in call/pcall and some other stuff to determine how many return values from a function should be pushed onto the stack.
		/// </summary>
		public const int LUA_MULTRET = -1;

		/// <summary>
		/// Represents a "no reference" value from <see cref="Ref"/>.
		/// </summary>
		public const int LUA_NOREF = -1;

		/// <summary>
		/// Represents a nil reference in <see cref="Ref"/>.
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
		/// Locks all states so that multithreaded access is possible. This lock may be a shared instance,
		/// see <see cref="SHARED_LOCK_REFS"/>.
		/// </summary>
		private readonly Lock _stateLock;

		/// <summary>
		/// If this state is that of a thread, this is the parent state which is running this one.
		/// </summary>
		public LuauState? ParentThread { get; private set; }

		/// <summary>
		/// Determines if this state is valid, that is, not disposed, and either running or yielding.
		/// </summary>
		public bool IsLive {
			get {
				lock (_stateLock) {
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
			LuauCompliance.NewObjectCallback?.Invoke(this);
			_state = NativeBindings.luaL_newstate();
			if (_state == null) throw new InvalidOperationException("Failed to create a new Lua state.");

			LuauCustomThreadData data = new LuauCustomThreadData();
			GCHandle handle = GCHandle.Alloc(data);
			NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));

			data.Initialize();
			_stateLock = data.StateLock;

			NativeBindings.luaL_openlibs(_state);
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, intended for use in method calls where
		/// </summary>
		/// <param name="state">The pointer to the <c>lua_State</c> this represents.</param>
		/// <exception cref="ArgumentNullException">The state is null.</exception>
		/// <exception cref="InvalidOperationException">The state is dead (not running or yielding).</exception>
		internal LuauState(void* state) {
			LuauCompliance.NewObjectCallback?.Invoke(this);
			ArgumentNullException.ThrowIfNull(state);
			_state = state;

			LuauCustomThreadData data = GetThreadData_NoLock();
			data.Initialize();
			_stateLock = data.StateLock;
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, intended for use in method calls where
		/// </summary>
		/// <param name="state">The pointer to the <c>lua_State</c> this represents.</param>
		/// <exception cref="ArgumentNullException">The state is null.</exception>
		/// <exception cref="InvalidOperationException">The state is dead (not running or yielding).</exception>
		internal LuauState(size_t state) : this((void*)state) { }

		/// <summary>
		/// Create a Luau state from an existing pointer, and its parent.
		/// </summary>
		/// <param name="state"></param>
		private LuauState(LuauState parent, void* thread) {
			LuauCompliance.NewObjectCallback?.Invoke(this);
			_state = thread;
			ParentThread = parent;

			LuauCustomThreadData data = GetThreadData_NoLock();
			data.Initialize();
			_stateLock = data.StateLock;

			NativeBindings.luaL_openlibs(_state);
		}

		~LuauState() {
			LuauCompliance.DestructorInvokedCallback?.Invoke(this);
			Dispose(false);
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
				NewArray(tagCount);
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
		/// Pushes the class-table for the type associated with the provided <paramref name="tag"/> onto the Luau stack,
		/// or <see langword="nil"/> if the tag is not valid (an invalid tag is greater than the number of known tags, or 0 for <see cref="void"/>).
		/// <para/>
		/// <see cref="SetupForCSharpInterop"/> must have been called before this can be used. Otherwise, an <see cref="InvalidOperationException"/> is raised.
		/// </summary>
		/// <param name="tag">The tag of the type, same as the userdata tag.</param>
		public void GetClassTableForType(int tag) {
			LuauType readType = RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			if (readType == LuauType.Nil) {
				Pop(); // Get the nil off of the stack
				throw new InvalidOperationException($"You must call {nameof(SetupForCSharpInterop)} before this can be used.");
			}
			int tagCount = LuauTypeToIDBinding.GetTagCount();
			if (tag >= tagCount || tag == 0) {
				// Pop registry cache array off of the stack and push nil for the result.
				Pop();
				PushNil();
			} else {
				// Read tag from registry cache array...
				RawGetI(-1, tag);
				Replace(-2); // Replace registry cache array with read tag value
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

		#region Preparation

		/// <summary>
		/// Compiles source code in string form into a byte array. Think <c>loadstring</c>.
		/// </summary>
		/// <param name="sourceCode">The Luau source to compile.</param>
		/// <returns></returns>
		/// <exception cref="InvalidProgramException">Compilation fails due to the internal engine failing.</exception>
		public static ImmutableArray<byte> Compile(string sourceCode) {
			void* bytecode = NativeBindings.luau_compile(sourceCode, (size_t)Encoding.UTF8.GetByteCount(sourceCode), null, out size_t programSize);
			if (bytecode == null) {
				throw new InvalidProgramException("Failed to compile Lua source code.");
			}
			byte[] buffer = new byte[programSize];
			Buffer.MemoryCopy(bytecode, Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(buffer)), buffer.Length, checked((long)programSize));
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
			lock (_stateLock) {
				if (_isLoaded) {
					throw new InvalidOperationException("Cannot load when already loaded! Please dispose this VM and create a new one");
				}

				LuauStatus loadResult = (LuauStatus)NativeBindings.luau_load(_state, programName, bytecode, (size_t)bytecode.Length, 0);
				if (loadResult != LuauStatus.OK) {
					throw new LuauStatusException(loadResult, ToString(-1), null);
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
			lock (_stateLock) {
				void* bytecode = NativeBindings.luau_compile(sourceCode, (size_t)Encoding.UTF8.GetByteCount(sourceCode), null, out size_t programSize);
				if (bytecode == null) {
					throw new InvalidProgramException("Failed to compile Lua source code.");
				}
				if (_isLoaded) {
					throw new InvalidOperationException("Cannot load when already loaded! Please dispose this VM and create a new one");
				}

				scoped ReadOnlySpan<byte> bytecodeBuffer = new ReadOnlySpan<byte>((byte*)bytecode, checked((int)programSize));
				LuauStatus loadResult = (LuauStatus)NativeBindings.luau_load(_state, programName, bytecodeBuffer, (size_t)bytecodeBuffer.Length, 0);
				if (loadResult != LuauStatus.OK) {
					throw new LuauStatusException(loadResult, ToString(-1), null);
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
			lock (_stateLock) {
				NativeBindings.lua_setsafeenv(_state, index, enabled ? 0 : 1);
			}
		}

		/// <summary>
		/// To be called after every global has been set up, this sandboxes the globals and engages Lua's sandbox mode,
		/// which makes the global table immutable.
		/// </summary>
		public void SandboxGlobals() {
			lock (_stateLock) {
				NewTable();
				NewTable();
				PushValue(LUA_GLOBALSINDEX);
				SetField(-2, "__index");
				SetReadOnly(-1, true);
				SetMetatable(-2);
				Replace(LUA_GLOBALSINDEX);
				if (ParentThread != null) {
					NativeBindings.luaL_sandboxthread(_state);
				} else {
					NativeBindings.luaL_sandbox(_state);
				}
				SetSafeEnv(LUA_ENVIRONINDEX, true);
			}
		}

		#endregion

		#region Invocation

		/// <summary>
		/// To call a function you must use the following protocol: first, the function to be called is pushed onto the stack; then, the arguments 
		/// to the function are pushed in direct order; that is, the first argument is pushed first. Finally you call <see cref="PCall"/>; 
		/// <paramref name="argumentCount"/> is the number of arguments that you pushed onto the stack. All arguments and the function value are popped from 
		/// the stack when the function is called. The function results are pushed onto the stack when the function returns. The number of results is 
		/// adjusted to <paramref name="returnValueCount"/>, unless it is <see cref="LUA_MULTRET"/>. In this case, all results from the function are pushed,
		/// and you should use <see cref="GetTop"/> to determine the number of results that are available (cache the value from before the function and its 
		/// arguments were originally pushed, and compare with the value after invocation).
		/// <para/>
		/// Lua takes care that the returned values fit into the stack space. The function results are pushed onto the stack in direct order (the first result
		/// is pushed first), so that after the call the last result is on the top of the stack.
		/// <para/>
		/// See also: <see cref="PCall(int, int, Action{LuauState}?)"/> and <see cref="PCallRich"/>
		/// <list type="table">
		/// <item>
		/// <term><see cref="LuauStatus.ErrorRuntime"/></term>
		/// <description>A generic runtime error in the Luau code.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauStatus.ErrorAllocFailed"/></term>
		/// <description>A memory allocation error. For such errors, Lua does not call the global error handler function, if it was defined.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauStatus.ErrorHandlerFailed"/></term>
		/// <description>An error occurred while running the error handler function.</description>
		/// </item>
		/// 
		/// </list>
		/// </summary>
		/// <param name="argumentCount">The number of arguments to pop off of the stack and send to the function.</param>
		/// <param name="returnValueCount">The amount of return values to push onto the stack, or <see cref="LUA_MULTRET"/> to push all of them.</param>
		public LuauStatus PCall(int argumentCount, int returnValueCount = LUA_MULTRET) {
			lock (_stateLock) {
				LuauStatus result = (LuauStatus)NativeBindings.lua_pcall(_state, argumentCount, returnValueCount, 0);
				return result;
			}
		}

		/// <inheritdoc cref="PCall(int, int)"/>
		/// <param name="finallyCallback">This callback is invoked in the context of the method that raised the error, such that the stack is still in-tact (meaning you can use <see cref="DebugTrace"/> to get the real trace of the error itself). The error message is still at the top of the stack like usual.</param>
		public LuauStatus PCall(int argumentCount, int returnValueCount, Action<LuauState>? finallyCallback) {
			lock (_stateLock) {
				int errfuncSlot = ToAbsStackIndex(-(argumentCount + 2));
				if (finallyCallback != null) {
					NativeBindings.lua_pushcclosurek(
						_state,
						delegate (void* L) {
							using LuauState state = new LuauState(L);
							finallyCallback(state);
							return 0;
						},
						"errfunc",
						0,
						null
					);
					NativeBindings.lua_insert(_state, errfuncSlot); // Below the function
				}
				LuauStatus result = (LuauStatus)NativeBindings.lua_pcall(_state, argumentCount, returnValueCount, finallyCallback != null ? errfuncSlot : 0);
				if (finallyCallback != null) {
					NativeBindings.lua_remove(_state, errfuncSlot);
				}
				return result;
			}
		}

		/// <inheritdoc cref="PCall(int, int)"/>
		/// <remarks>
		/// This variation of <see cref="PCall(int, int)"/> outputs the error message and a debug trace as strings, rather than requiring
		/// access to the state. These strings can be passed to a <see cref="LuauStatusException"/>, if so desired.
		/// </remarks>
		public LuauStatus PCallRich(int argumentCount, int returnValueCount, out string? errorMessage, out string? debugTrace) {
			lock (_stateLock) {
				int errfuncSlot = ToAbsStackIndex(-(argumentCount + 2));
				string? errorMessageL = null;
				string? debugTraceL = null;
				NativeBindings.lua_pushcclosurek(
					_state,
					delegate (void* L) {
						using LuauState state = new LuauState(L);
						errorMessageL = state.ToString(-1);
						debugTraceL = state.DebugTrace();
						if (errorMessageL != null) {
							errorMessageL = errorMessageL.Trim();
						}
						if (debugTraceL != null && debugTraceL.Length >= 39) {
							// Rid of: [C] function throw_LuauStatusException
							debugTraceL = debugTraceL[39..].Trim();
						}
						state.Pop();
						return 0;
					},
					"throw_LuauStatusException",
					0,
					null
				);
				NativeBindings.lua_insert(_state, errfuncSlot); // Below the function
				LuauStatus result = (LuauStatus)NativeBindings.lua_pcall(_state, argumentCount, returnValueCount, errfuncSlot);
				NativeBindings.lua_remove(_state, errfuncSlot);
				errorMessage = errorMessageL;
				debugTrace = debugTraceL;
				return result;
			}
		}

		#endregion

		#region Creation of Data

		/// <summary>
		/// Creates a new empty table and pushes it onto the stack. It is equivalent to <c>lua_createtable(L, 0, 0)</c>. 
		/// <para/>
		/// <strong>For performance:</strong> Consider <see cref="NewArray"/>, <see cref="NewDictionary"/>, or <see cref="CreateTable"/>.
		/// </summary>
		public void NewTable() {
			lock (_stateLock) {
				NativeBindings.lua_createtable(_state, 0, 0);
			}
		}

		/// <summary>
		/// An alias for creating a new array-like table, identical to <c>lua_createtable(L, <paramref name="size"/>, 0)</c>. 
		/// This new table is optimized such that adding values into the integer indices in the range of <c>[1, <paramref name="size"/>]</c> 
		/// is noticably faster than doing so on a blank or empty table, and can make a significant difference to the performance of 
		/// initializing large arrays.
		/// <para/>
		/// Otherwise, this is just a table, and so adding more items afterwards is still possible.
		/// </summary>
		public void NewArray(int size) {
			lock (_stateLock) {
				NativeBindings.lua_createtable(_state, size, 0);
			}
		}

		/// <summary>
		/// An alias for creating a new dictionary-like table, with non-integer keys. This is identical to 
		/// <c>lua_createtable(L, 0, <paramref name="size"/>)</c>. This new table is optimized such that adding the first
		/// <paramref name="size"/> fields is requires no additional allocations.
		/// <para/>
		/// Otherwise, this is just a table, and so adding more items afterwards is still possible.
		/// </summary>
		public void NewDictionary(int size) {
			lock (_stateLock) {
				NativeBindings.lua_createtable(_state, 0, size);
			}
		}

		/// <summary>
		/// Creates a new table, with the option to pre-allocate space for data ahead of time.
		/// </summary>
		/// <param name="preallocateArraySlots">The number of "array slots" that this will start with. This is optimal for when indices are sequential from <c>[1]</c>, and makes the creation of array-like tables significantly faster.</param>
		/// <param name="preallocateHashSlots">The number of "hash slots" that this will start with. This is optimal for when you know ahead of time how many non-integer keys the table will have set, such as for fields, and makes their allocation significantly faster.</param>
		public void CreateTable(int preallocateArraySlots, int preallocateHashSlots) {
			lock (_stateLock) {
				NativeBindings.lua_createtable(_state, preallocateArraySlots, preallocateHashSlots);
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
			lock (_stateLock) {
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
		/// or better yet, use <see cref="NewUserdataTagged(ssize_t, int)"/> and <see cref="SetGlobalSharedUserdataDtor(int, USERDATA_DTOR)"/>.
		/// <para/>
		/// A full userdata is only equal to itself (under raw equality).
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <returns></returns>
		[Obsolete("Userdata should always have a tag. Use NewUserdataTagged")]
		public void* NewUserdata(size_t size) => NewUserdataTagged(size, 0);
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
		public void* NewUserdataTagged(size_t size, int typeTag) {
			lock (_stateLock) {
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
		public void* NewUserdataTaggedWithMetatable(size_t size, int typeTag) {
			lock (_stateLock) {
				return NativeBindings.lua_newuserdatataggedwithmetatable(_state, size, typeTag);
			}
		}

		/// <summary>
		/// The same as <see cref="NewUserdata(size_t)"/>, but this permits passing a destructor callback.
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="destructor"></param>
		/// <returns></returns>
		[Obsolete($"Prefer using {nameof(NewUserdataTagged)} coupled with {nameof(SetGlobalSharedUserdataDtor)}")]
		public void* NewUserdataWithDestructor(size_t size, USERDATA_DTOR destructor) {
			lock (_stateLock) {
				return NativeBindings.lua_newuserdatadtor(_state, size, destructor);
			}
		}

		/// <summary>
		/// The same as <see cref="NewUserdataTagged(size_t, int)"/>, but this also creates a metatable automatically.
		/// The metatable is chosen from <see cref="SetGlobalSharedUserdataMetatable(int)"/>, which makes it global across the provided <paramref name="typeTag"/>.
		/// </summary>
		/// <param name="size">The amount of memory to allocate in this userdata.</param>
		/// <param name="typeTag">The tag associated with this userdata.</param>
		/// <returns></returns>
		public void* NewUserdataWithMetatable(size_t size, int typeTag) {
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
				NativeBindings.lua_setuserdatadtor(_state, typeTag, destructor);
			}
		}

		/// <summary>
		/// Returns the common destructor used across all userdata instances with the provided tag.
		/// </summary>
		/// <param name="typeTag">Intended to further identify a userdata's "type".</param>
		public USERDATA_DTOR GetGlobalSharedUserdataDtor(int typeTag) {
			lock (_stateLock) {
				return NativeBindings.lua_getuserdatadtor(_state, typeTag);
			}
		}

		/// <summary>
		/// Sets the name associated with a light userdata tag. To set the name of a full userdata, set its <c>__type</c> metatable property.
		/// </summary>
		/// <param name="typeTag"></param>
		/// <param name="name"></param>
		public void SetGlobalLightUserdataName(int typeTag, string? name) {
			lock (_stateLock) {
				NativeBindings.lua_setlightuserdataname(_state, typeTag, name);
			}
		}

		/// <summary>
		/// Returns the name associated with a light userdata tag, set by <see cref="SetGlobalLightUserdataName(int, string?)"/>, or <see langword="null"/> if no name is associated.
		/// </summary>
		/// <param name="typeTag"></param>
		/// <param name="name"></param>
		public string? GetGlobalLightUserdataName(int typeTag) {
			lock (_stateLock) {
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
			lock (_stateLock) {
				NativeBindings.lua_pushnil(_state);
			}
		}

		/// <summary>
		/// Pushes the integer <paramref name="value"/> onto the Luau stack.
		/// </summary>
		/// <param name="value">The value to push.</param>
		public void PushInteger(long value) {
			lock (_stateLock) {
				NativeBindings.lua_pushinteger(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="double"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushNumber(double value) {
			lock (_stateLock) {
				NativeBindings.lua_pushnumber(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="string"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushString(string value) {
			lock (_stateLock) {
				NativeBindings.lua_pushstring(_state, value);
			}
		}

		/// <summary>
		/// Pushes a <see cref="bool"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushBoolean(bool value) {
			lock (_stateLock) {
				NativeBindings.lua_pushboolean(_state, value ? 1 : 0);
			}
		}

		/// <summary>
		/// Attempts to push a thread for this current state onto the stack. Returns <see langword="true"/> if successful.
		/// </summary>
		/// <returns></returns>
		public bool PushThread() {
			lock (_stateLock) {
				return NativeBindings.lua_pushthread(_state) == 1;
			}
		}


		/// <summary>
		/// Allocates a new byte buffer, and then <strong>copies</strong> the contents of <paramref name="buffer"/> into the Luau buffer.
		/// </summary>
		/// <param name="buffer"></param>
		/// <exception cref="OutOfMemoryException"></exception>
		public void PushBuffer(ReadOnlySpan<byte> buffer) {
			lock (_stateLock) {
				void* memory = NativeBindings.lua_newbuffer(_state, (size_t)buffer.Length);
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
			lock (_stateLock) {
				void* memory = NativeBindings.lua_newbuffer(_state, (size_t)buffer.Length);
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
			lock (_stateLock) {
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
			lock (_stateLock) {
				NativeBindings.lua_pushlightuserdatatagged(_state, ptr, typeTag);
			}
		}

		/// <summary>
		/// Pushes the provided <see cref="Vector2"/> value onto the Luau stack.
		/// It is extended to <see cref="Vector4"/> by filling with <c>0.0</c>.
		/// </summary>
		/// <param name="vector">The vector to push onto the stack.</param>
		public void PushVector(Vector2 vector) => PushVector(vector.AsVector4());

		/// <summary>
		/// Pushes the provided <see cref="Vector3"/> value onto the Luau stack.
		/// It is extended to <see cref="Vector4"/> by filling with <c>0.0</c>.
		/// </summary>
		/// <param name="vector">The vector to push onto the stack.</param>
		public void PushVector(Vector3 vector) => PushVector(vector.AsVector4());

		/// <summary>
		/// Pushes the provided <see cref="Vector4"/> value onto the Luau stack.
		/// </summary>
		/// <param name="vector">The vector to push onto the stack.</param>
		public void PushVector(Vector4 vector) {
			lock (_stateLock) {
				NativeBindings.lua_pushvector(_state, vector.X, vector.Y, vector.Z, vector.W);
			}
		}

		/// <summary>
		/// Pushes the provided <see cref="Vector128{T}"/> value onto the Luau stack.
		/// </summary>
		/// <param name="vector">The vector to push onto the stack.</param>
		public void PushVector(Vector128<float> vector) {
			lock (_stateLock) {
				float* components = stackalloc float[4];
				vector.Store(components);
				NativeBindings.lua_pushvector(_state, components[0], components[1], components[2], components[3]);
			}
		}

		/// <summary>
		/// Pushes the provided <see cref="LuauFunctionHandle"/>'s represented function onto this stack.
		/// This is the same as calling <see cref="LuauFunctionHandle.PushToStack(LuauState?)"/> with this state
		/// as its argument.
		/// </summary>
		/// <param name="function">The function to push to the stack.</param>
		public void PushFunction(LuauFunctionHandle function) => function.PushToStack(this);

		#endregion

		#region C#

		/// <summary>
		/// Push an unmanaged C# struct to the Luau stack. Luau is given a copy of the memory of the struct, so modifications
		/// made in Lua or in C# will not be shared.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="structure">The structure to push.</param>
		public void PushUnmanaged<T>(in T structure) where T : unmanaged {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			void* userdata = NewUserdataTagged((size_t)sizeof(UserdataHandle), tag);
			void* structureCopy = NativeMemory.AlignedAlloc((size_t)sizeof(T), 4);
			UserdataHandle handle = new UserdataHandle(structureCopy);
			Unsafe.Write(structureCopy, structure);
			Unsafe.WriteUnaligned(userdata, handle);
		}

		/// <summary>
		/// Push a managed C# object or struct to the stack.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="instance">The instance of an object to push.</param>
		public void PushManaged<T>(T instance) {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			void* userdata = NewUserdataTagged((size_t)sizeof(UserdataHandle), tag);

			// Now we need to grab the metatable from the registry.
			if (RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME) != LuauType.Table) {
				throw new InvalidOperationException("Unexpected state: The registry cache was not a table?");
			}
			if (RawGetI(-1, tag) != LuauType.Table) {
				throw new InvalidOperationException($"Unexpected state: The cached datablock for custom class {typeof(T)} (tag {tag}) was not a table?");
			}
			Replace(-2);
			// ^ The stack before this is (registry thing, metatable) and I just want it to be (metatable), so we replace the registry thing with this.
			// Replace pops the top off of the stack, but that's fine, it's still the metatable here now because I replaced registry thing with metatable.
			SetMetatable(-2);

			// Now the userdata is the last thing on the stack. Cool and good.
			UserdataHandle handle = new UserdataHandle(GCHandle.Alloc(instance));
			Unsafe.WriteUnaligned(userdata, handle);
		}

		#endregion

		#endregion

		#region GC Interaction

		/// <summary>
		/// Pins and returns a reference number for the object at the top of the stack, and pops it off of the stack. This is the Luau equivalent to <see cref="GCHandle.Alloc"/> 
		/// with its type set to <see cref="GCHandleType.Pinned"/>. Instead of returning a <see cref="GCHandle"/>, this returns the reference number, which functions similarly.
		/// <para/>
		/// You can retrieve an object by its reference number by calling <see cref="GetRef(int)"/>. The reference can be unpinned via <see cref="Unref"/>. 
		/// If the object at the top of the stack is <see langword="nil"/>, this returns the constant <see cref="LUA_REFNIL"/>.
		/// </summary>
		/// <returns></returns>
		public int Ref() {
			lock (_stateLock) {
				// Context and why this is written the way it is: https://github.com/luau-lang/luau/issues/247#issuecomment-983043114
				int refID = NativeBindings.lua_ref(_state, -1);
				NativeBindings.lua_settop(_state, -2);
				return refID;
			}
		}

		/// <summary>
		/// Using the provided reference number (acquired from <see cref="Ref"/>), this pushes the associated reference onto the Luau stack. If no such reference exists,
		/// this pushes a <see langword="nil"/> value. Comparable to referencing <see cref="GCHandle.Target"/>.
		/// </summary>
		/// <param name="reference">The unique reference ID returned by <see cref="Ref"/>.</param>
		public void GetRef(int reference) {
			// Context and why this is written the way it is: https://github.com/luau-lang/luau/issues/247#issuecomment-983043114
			RawGetI(LUA_REGISTRYINDEX, reference);
		}

		/// <summary>
		/// Unpins the value associated with the provided <paramref name="reference"/> (which was created by <see cref="Ref"/>). Comparable to calling <see cref="GCHandle.Free"/>.
		/// </summary>
		/// <param name="reference"></param>
		public void Unref(int reference) {
			lock (_stateLock) {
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
			lock (_stateLock) {
				return NativeBindings.lua_gc(_state, (int)command, parameter);
			}
		}

		#endregion

		#region Stack Manipulation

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

		/// <summary>
		/// Returns the index of the top element in the stack. Because indices start at 1, this result is equal to the number of elements in the stack 
		/// (and so 0 means an empty stack).
		/// </summary>
		/// <returns></returns>
		public int GetTop() {
			lock (_stateLock) {
				return NativeBindings.lua_gettop(_state);
			}
		}

		/// <summary>
		/// Accepts any acceptable index, or 0, and sets the stack top to this index. If the new top is larger than the old one, then the new elements are filled with nil. 
		/// If index is 0, then all stack elements are removed. 
		/// </summary>
		/// <param name="index"></param>
		public void SetTop(int index) {
			lock (_stateLock) {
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
			lock (_stateLock) {
				NativeBindings.lua_settop(_state, -n - 1);
			}
		}

		/// <summary>
		/// The same as <see cref="PushValue(int)"/> with an argument of <c>-1</c>, which duplicates the value at
		/// the top of the stack, just like the <c>dup</c> opcode in x86 or IL.
		/// </summary>
		/// <param name="index">The index of the element on the stack to copy.</param>
		public void Dup() => PushValue(-1);

		/// <summary>
		/// Reads the value from the stack at the given <paramref name="index"/>, and the duplicates it by
		/// pushing it to the top of the stack. For semantic reasons, it is suggested to use <see cref="Dup"/>
		/// when the item being copied is at the top of the stack.
		/// </summary>
		/// <param name="index">The index of the element on the stack to copy.</param>
		public void PushValue(int index) {
			lock (_stateLock) {
				NativeBindings.lua_pushvalue(_state, index);
			}
		}

		/// <summary>
		/// <em>Moves</em> the element at the top of the stack into the position at <paramref name="index"/>.
		/// All values from <paramref name="index"/> and upward will be pushed forward, making this function
		/// identically to <see cref="List{T}.Insert(int, T)"/>.
		/// </summary>
		/// <param name="index"></param>
		/// <exception cref="NotSupportedException">This is called with a pseudo-index.</exception>
		public void Insert(int index) {
			lock (_stateLock) {
				if (index is LUA_ENVIRONINDEX or LUA_GLOBALSINDEX or LUA_REGISTRYINDEX) {
					throw new NotSupportedException($"{nameof(Insert)} cannot be called with a pseudo-index ({nameof(LUA_ENVIRONINDEX)}, {nameof(LUA_GLOBALSINDEX)}, or {nameof(LUA_REGISTRYINDEX)}).");
				}
				NativeBindings.lua_insert(_state, index);
			}
		}

		/// <summary>
		/// Replaces the stack value at the provided <paramref name="index"/> with the value that is currently at the top of the stack,
		/// then pops the top of the stack.
		/// </summary>
		/// <param name="index"></param>
		public void Replace(int index) {
			lock (_stateLock) {
				NativeBindings.lua_replace(_state, index);
			}
		}

		/// <summary>
		/// Removes the element of the stack at <paramref name="index"/>, and shifts all elements after it down by one index.
		/// </summary>
		/// <param name="index"></param>
		public void Remove(int index) {
			lock (_stateLock) {
				NativeBindings.lua_remove(_state, index);
			}
		}

		/// <summary>
		/// Swaps the values at <paramref name="indexA"/> and <paramref name="indexB"/> on the stack with each other, such that whatever
		/// was at <paramref name="indexA"/> will be moved to <paramref name="indexB"/>, and whatever was at <paramref name="indexB"/> will
		/// be moved to <paramref name="indexA"/>.
		/// <para/>
		/// This is short circuited to be a no-op (does nothing) if <paramref name="indexA"/> and <paramref name="indexB"/> are equal.
		/// </summary>
		/// <param name="indexA">The index of the element on the stack to swap with the item on the top.</param>
		/// <exception cref="LuauStatusException">The stack has overflowed attempting to perform the swap.</exception>
		public void Swap(int indexA, int indexB) {
			if (indexA == indexB) return; // No-op.
			lock (_stateLock) {
				if (!CheckStack(2)) {
					throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary number of stack slots for the swap operation.", null);
				}
				int a = ToAbsStackIndex(indexA);
				int b = ToAbsStackIndex(indexB);

				// n.b. using Insert is not a fast path because it requires shifting the stack. This does not.
				PushValue(a);
				PushValue(b);
				Replace(a);
				Replace(b);
			}
		}

		/// <summary>
		/// Checks if it's possible to push the provided amount of values onto the stack. If this returns
		/// <see langword="false"/>, doing so would cause a stack overflow.
		/// </summary>
		/// <param name="desiredAllocationSize">The amount of items that must be pushed to the stack.</param>
		public bool CheckStack(int desiredAllocationSize) {
			lock (_stateLock) {
				return NativeBindings.lua_checkstack(_state, desiredAllocationSize) != 0;
			}
		}

		#endregion

		#region Table (Raw) Get/Set

		#region Standard

		/// <summary>
		/// Does the equivalent to <c>t[k]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>k</c> is the value at the top of the stack. This function pops the key from the stack, then pushes the value 
		/// stored in the table. This also returns the type of the value that was read.
		/// <para/>
		/// This may trigger <c>__index</c> if present in the metatable.
		/// <para/>
		/// See also: <see cref="SetField(int, string)"/> (for <c>t["string key"]</c>)
		/// </summary>
		/// <param name="index"></param>
		public LuauType GetTable(int index) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_gettable(_state, index);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[k] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// <c>v</c> is the value at the top of the stack, and <c>k</c> is the value just below the top.
		/// This function pops both the key and the value from the stack.
		/// <para/>
		/// This may trigger <c>__newindex</c> if present in the metatable.
		/// <para/>
		/// See also: <see cref="SetField(int, string)"/> (for <c>t["string key"] = v</c>)
		/// </summary>
		/// <param name="index">The index of the element on the stack to add to the table.</param>
		public void SetTable(int index) {
			lock (_stateLock) {
				NativeBindings.lua_settable(_state, index);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="key"/>]</c>, where t is the value at the given valid <paramref name="index"/>.
		/// This function pushes the value stored in the table.
		/// This also returns the type of the value that was read.
		/// <para/>
		/// This may trigger <c>__index</c> if present in the metatable.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="key">The key to set in the table.</param>
		public LuauType GetField(int index, string key) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_getfield(_state, index, key);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="key"/>] = v</c>, where t is the value at the given <paramref name="index"/>,
		/// and v is the value at the top of the stack.
		/// <para/>
		/// This may trigger <c>__newindex</c> if present in the metatable.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="key">The key to set in the table.</param>
		public void SetField(int index, string key) {
			lock (_stateLock) {
				NativeBindings.lua_setfield(_state, index, key);
			}
		}

		#endregion

		#region Raw

		/// <summary>
		/// Does the equivalent to <c>t[k]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>k</c> is the value at the top of the stack. This function pops the key from the stack, then pushes the value 
		/// stored in the table. This also returns the type of the value that was read.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <returns></returns>
		public LuauType RawGet(int index) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawget(_state, index);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[k] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// <c>v</c> is the value at the top of the stack, and <c>k</c> is the value just below the top.
		/// This function pops both the key and the value from the stack.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		public void RawSet(int index) {
			lock (_stateLock) {
				NativeBindings.lua_rawset(_state, index);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="key"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for string keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <returns></returns>
		public LuauType RawGetField(int index, string key) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetfield(_state, index, key);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="key"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for string keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		public void RawSetField(int index, string key) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetfield(_state, index, key);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="n"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for integer keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="n">The integer index to get.</param>
		public LuauType RawGetI(int index, int n) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgeti(_state, index, n);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="n"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for integer keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="n">The integer index to set.</param>
		public void RawSetI(int index, int n) {
			lock (_stateLock) {
				NativeBindings.lua_rawseti(_state, index, n);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for object keys; see <see cref="ToPointer(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public LuauType RawGetP(int index, void* obj) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetp(_state, index, obj);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for object keys; see <see cref="ToPointer(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public void RawSetP(int index, void* obj) {
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
				if (GetMetatableField(index, "__len")) {
					bool isNumber = TryToNumber(-1, out double value); // No stack edits, this is for C#.
					Pop(); // Pop metatable field.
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
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_type(_state, index);
			}
		}

		/// <summary>
		/// Returns the name of the type encoded by the <paramref name="type"/>. This only works with primitive Luau types,
		/// so for instance a managed object will just return "userdata". See also: <see cref="RichTypeNameOf(int)"/>
		/// </summary>
		/// <param name="type">The type to get the name of.</param>
		/// <returns></returns>
		public string TypeNameOf(LuauType type) {
			lock (_stateLock) {
				void* namePtr = NativeBindings.lua_typename(_state, (int)type);
				return Marshal.PtrToStringAnsi((ssize_t)namePtr) ?? "<error type>";
			}
		}

		/// <summary>
		/// Analyzes the data of the stack value at the provided <paramref name="index"/> and returns a complete
		/// type name, including custom types.
		/// </summary>
		/// <param name="type">The type to get the name of.</param>
		/// <returns></returns>
		public string RichTypeNameOf(int index) {
			lock (_stateLock) {
				index = ToAbsStackIndex(index);
				if (IsNil(index)) {
					return "nil";
				}

				LuauType type = TypeOf(index);
				string typeName = TypeNameOf(type);
				if (GetMetatableField(index, "__type")) {
					typeName = ToString(-1) ?? typeName;
					Pop();
				}
				return typeName;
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
		/// Returns true if the type at the provided stack <paramref name="index"/> is specifically a C function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsCFunction(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_iscfunction(_state, index) != 0;
			}
		}

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is specifically a Lua function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsLFunction(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_isLfunction(_state, index) != 0;
			}
		}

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
		/// Returns true if the type at the provided stack <paramref name="index"/> is a 4D vector.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsVector(int index) => TypeOf(index) == LuauType.Vector;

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

		#region Type Assertions

		private const string INVALID_TYPE_FORMAT = "Invalid type for parameter '{0}' (expected {1}{2}, got {3}).";
		private const string OR_NIL = " or nil";
		private const string EMPTY = "";

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a string, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsString(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsString(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.String), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a number, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsNumber(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (TypeOf(index) is not LuauType.Number and not LuauType.Integer) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Number), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a boolean, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsBoolean(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsBoolean(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Boolean), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a function, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsFunction(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsFunction(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Function), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a C function, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsCFunction(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsCFunction(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, "C function", nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a Luau function, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsLFunction(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsLFunction(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, "Luau function", nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a thread, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsThread(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsThread(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Thread), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a byte buffer, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsBuffer(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsBuffer(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Buffer), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a vector, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsVector(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsVector(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Vector), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a light userdata, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// <para/>
		/// <strong>Not suggested:</strong> Use <see cref="AssertIsManaged{T}(i)"/> or <see cref="AssertIsUnmanaged"/> if you can.
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsLightUserData(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsLightUserData(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.LightUserdata), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a userdata, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsUserData(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsUserData(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Userdata), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not a table, using the
		/// standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsTable(string argumentName, int index, bool nullable) {
			lock (_stateLock) {
				if (!IsTable(index)) {
					if (nullable && IsNil(index)) return;
					throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, TypeNameOf(LuauType.Table), nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
				}
			}
		}


		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not assignable to <typeparamref name="T"/> (or an exact match,
		/// in the case of <see langword="struct"/>s), using the standard message format of 
		/// <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <param name="exactMatchAlways">If <see langword="true"/>, class types must be an exact match, and even derived/inherited types are invalid. This is basically never useful, and is just here for the sake of completeness.</param>
		/// <returns></returns>
		public void AssertIsManaged<T>(string argumentName, int index, bool nullable, bool exactMatchAlways = false) {
			lock (_stateLock) {
				if (nullable && IsNil(index)) return;

				Type? actual = null;
				if (IsUserData(index)) {
					int tag = GetUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				} else if (IsLightUserData(index)) {
					int tag = GetLightUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				}
				if (actual != null) {
					if (exactMatchAlways) {
						if (actual == typeof(T)) return;
					} else {
						if (actual.IsAssignableTo(typeof(T))) return;
					}
				}
				throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, typeof(T).Name, nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
			}
		}

		/// <summary>
		/// Raises an <see cref="ArgumentException"/> if the type of the value on the stack is not <typeparamref name="T"/>,
		/// using the standard message format of <c>Invalid type for parameter '<paramref name="argumentName"/>' (expected type, got othertype).</c>
		/// </summary>
		/// <param name="argumentName">The name of the argument to show in the error.</param>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <param name="nullable">If <see langword="true"/>, <see langword="nil"/> is allowed.</param>
		/// <returns></returns>
		public void AssertIsUnmanaged<T>(string argumentName, int index, bool nullable) where T : unmanaged {
			lock (_stateLock) {
				if (nullable && IsNil(index)) return;

				Type? actual = null;
				if (IsUserData(index)) {
					int tag = GetUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				} else if (IsLightUserData(index)) {
					int tag = GetLightUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				}
				if (actual == typeof(T)) return;
				throw new ArgumentException(string.Format(INVALID_TYPE_FORMAT, argumentName, typeof(T).Name, nullable ? OR_NIL : EMPTY, RichTypeNameOf(index)));
			}
		}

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
			lock (_stateLock) {
				if (callMetamethod && GetMetatableField(index, "__tostring") && IsFunction(-1)) {
					PushValue(index);
					LuauStatus status = PCall(1, 1);
					if (status == LuauStatus.OK) {
						index = -1;
					} else {
						//Pop(); // Get the error off of the stack.
						string? message = ToString(-1);
						Pop();
						string? trace = DebugTrace();
						GD.Print($"[DEBUG]: __tostring raised an exception: {message}\n{trace}");
					}
				}
				byte* utf8String = NativeBindings.lua_tolstring(_state, index, out size_t length);
				if (utf8String == null) return null;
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
				return NativeBindings.lua_tolightuserdatatagged(_state, index, typeTag);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata.
		/// <para/>
		/// This variation returns the pointer as <see cref="ssize_t"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public ssize_t ToUserdataSafe(int index) {
			lock (_stateLock) {
				return (ssize_t)NativeBindings.lua_touserdata(_state, index);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata.
		/// <para/>
		/// This variation returns the pointer as <see cref="ssize_t"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public ssize_t ToLightUserdataSafe(int index) {
			lock (_stateLock) {
				return (ssize_t)NativeBindings.lua_tolightuserdata(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a userdata. Returns the pointer
		/// to the memory, or <see langword="null"/> if the value is not userdata, or if it is userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// <para/>
		/// This variation returns the pointer as <see cref="ssize_t"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public ssize_t ToUserdataTaggedSafe(int index, int typeTag) {
			lock (_stateLock) {
				return (ssize_t)NativeBindings.lua_touserdatatagged(_state, index, typeTag);
			}
		}


		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a light userdata. Returns the pointer 
		/// it represents, or <see langword="null"/> if the value is not light userdata, or if it is light userdata, but the
		/// tag of that userdata is not equal to the provided <paramref name="typeTag"/>.
		/// <para/>
		/// This variation returns the pointer as <see cref="ssize_t"/> instead of <see langword="void"/>*.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public ssize_t ToLightUserdataTaggedSafe(int index, int typeTag) {
			lock (_stateLock) {
				return (ssize_t)NativeBindings.lua_tolightuserdatatagged(_state, index, typeTag);
			}
		}

		/// <summary>
		/// Tries to read the stack value at the provided <paramref name="index"/> as a userdata. If it is a userdata,
		/// this returns the tag value it has associated with it, or -1 otherwise.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public int GetUserdataTag(int index) {
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
				void* memory = NativeBindings.lua_tobuffer(_state, index, out size_t length);
				if (memory == null) return null;
				if (length == 0) return [];

				byte[] buffer = new byte[length];
				Buffer.MemoryCopy(memory, Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(buffer)), buffer.Length, checked((long)length));
				return buffer;
			}
		}

		/// <summary>
		/// Try to read the the stack value at the provided <paramref name="index"/> as a <see cref="Vector4"/>.
		/// Returns <see langword="default"/> if the value is not a vector.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public Vector4 ToVector(int index) {
			lock (_stateLock) {
				real_t* memory = NativeBindings.lua_tovector(_state, index);
				if (memory != null) {
					if (SUPPORTS_4D_VECTORS) {
						return Vector4.LoadUnsafe(ref Unsafe.AsRef<float>(memory));
					} else {
						return Vector3.LoadUnsafe(ref Unsafe.AsRef<float>(memory)).AsVector4();
					}
				}
				return default;
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a Lua function.
		/// Returns <see langword="null"/> if the value is not a function.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public LuauFunctionHandle? ToFunction(int index) {
			lock (_stateLock) {
				if (!IsFunction(index)) return null;
				return new LuauFunctionHandle(this, index);
			}
		}

		#endregion

		#region Metatables

		/// <summary>
		/// Attempts to read a metatable from the value on the stack at <paramref name="index"/>. If successful, it will attempt to
		/// find a field in that metatable with the provided <paramref name="name"/>. If found, the value of that field is pushed 
		/// onto the stack, and this method returns <see langword="true"/>. Otherwise, this method returns <see langword="false"/> 
		/// and the stack is unaffected.
		/// </summary>
		/// <param name="index">The index of the object which contains the metatable to read from.</param>
		/// <param name="name">The name of the metatable field to find, like "__index" or "__tostring".</param>
		/// <returns></returns>
		public bool GetMetatableField(int index, string name) {
			lock (_stateLock) {
				return NativeBindings.luaL_getmetafield(_state, index, name) != 0;
			}
		}

		/// <summary>
		/// Helper method which tries to read a named field from the metatable of the table or userdata at the provided <paramref name="tableIndex"/> in the stack.
		/// Its primary purpose is to directly access things like <c>__tostring()</c>
		/// <para/>
		/// Returns <see langword="true"/> if the field was read and was not <see langword="nil"/>. In this scenario, the table or userdata at <paramref name="tableIndex"/>
		/// is pushed onto the stack, and then the value of the field is pushed onto the stack. For meta-function calls like <c>__tostring</c>, following this method up 
		/// with a call to <see cref="Insert"/> with an argument of <c>-2</c> is required so that the value of the field (a function) is first, and then the instance is next
		/// for the <c>self</c> parameter of the metamethod.
		/// <para/>
		/// Returns <see langword="false"/> if there was no metatable, or no such field. The stack is not modified in this scenario.
		/// </summary>
		/// <param name="tableIndex">The index of the table which contains the metatable to read from.</param>
		/// <param name="name">The name of the field in the metatable.</param>
		/// <returns></returns>
		public bool GetMetatableFieldWithInstance(int tableIndex, string name) {
			lock (_stateLock) {
				tableIndex = ToAbsStackIndex(tableIndex);
				if (TypeOf(tableIndex) is not LuauType.Table and not LuauType.Userdata and not LuauType.LightUserdata) {
					return false;
				}

				// Read the metatable itself:
				if (!GetMetatable(tableIndex)) {
					return false;
				}

				// Now read the field from the metatable:
				LuauType field = RawGetField(-1, name);
				if (field == LuauType.Nil) {
					// No such field.
					Pop(2);
					return false;
				}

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
			lock (_stateLock) {
				_ = NativeBindings.lua_setmetatable(_state, index);
				// ^ In Luau source right now it always returns 1.
			}
		}

		/// <summary>
		/// Reads the metatable of the table at the provided <paramref name="index"/> on the stack.
		/// If that table has a metatable, this method returns <see langword="true"/>, and the metatable is pushed onto the Lua stack.
		/// Otherwise, this method returns <see langword="false"/> and the stack remains unchanged.
		/// </summary>
		/// <remarks>
		/// This bypasses <c>__metatable</c>.
		/// </remarks>
		/// <param name="index"></param>
		/// <returns></returns>
		public bool GetMetatable(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_getmetatable(_state, index) != 0;
			}
		}

		#endregion
		
		#region Globals and Locals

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

		#region Comparisons

		/// <summary>
		/// Returns <see langword="true"/> if the two stack values at <paramref name="a"/> and <paramref name="b"/> are equal.
		/// If the two values have the same metatable, the <c>__eq</c> metamethod will be invoked. This may have a different
		/// result than <see cref="RawEqual"/>, which bypasses the metamethod.
		/// <para/>
		/// <strong>Lua/Luau Notice:</strong> In Luau, <c>__eq</c> is <em>always</em> invoked. Even if the two are rawequal!
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		/// <returns></returns>
		public bool Equal(int a, int b) {
			lock (_stateLock) {
				return NativeBindings.lua_equal(_state, a, b) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the two stack values at <paramref name="a"/> and <paramref name="b"/> are raw-equal.
		/// Raw equality simply indicates the two values are equal by reference or by value, bypassing the <c>__eq</c> metamethod.
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		public bool RawEqual(int a, int b) {
			lock (_stateLock) {
				return NativeBindings.lua_rawequal(_state, a, b) != 0;
			}
		}


		/// <summary>
		/// Returns <see langword="true"/> if the stack value at <paramref name="a"/> is less than the stack value at <paramref name="b"/>.
		/// This only functions for numeric types, and tables/userdatas which share a metatable that has the <c>__lt</c> metamethod defined.
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		public bool LessThan(int a, int b) {
			lock (_stateLock) {
				return NativeBindings.lua_lessthan(_state, a, b) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the stack value at <paramref name="a"/> is less than or equal to the stack value at <paramref name="b"/>.
		/// This only functions for numeric types, and tables/userdatas which share a metatable that has the <c>__le</c> metamethod defined.
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		public bool LessThanOrEqual(int a, int b) {
			lock (_stateLock) {
				return NativeBindings.xan_lessequal(_state, a, b) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the stack value at <paramref name="a"/> is greater than the stack value at <paramref name="b"/>.
		/// This only functions for numeric types, and tables/userdatas which share a metatable that has the <c>__lt</c> metamethod defined.
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		public bool GreaterThan(int a, int b) {
			lock (_stateLock) {
				// VITAL VITAL VITAL: Do NOT IMPLEMENT THIS AS "NOT LESS EQUAL"!!
				// This will break NaN comparisons among other things. Instead, swap a and b!
				return NativeBindings.xan_lessequal(_state, b, a) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the stack value at <paramref name="a"/> is greater than or equal to the stack value at <paramref name="b"/>.
		/// This only functions for numeric types, and tables/userdatas which share a metatable that has the <c>__lt</c> metamethod defined.
		/// </summary>
		/// <param name="a">The location of the left hand operand on the stack.</param>
		/// <param name="b">The location of the right hand operand on the stack.</param>
		public bool GreaterThanOrEqual(int a, int b) {
			lock (_stateLock) {
				// VITAL VITAL VITAL: Do NOT IMPLEMENT THIS AS "NOT LESS THAN"!!
				// This will break NaN comparisons among other things. Instead, swap a and b!
				return NativeBindings.lua_lessthan(_state, b, a) != 0;
			}
		}

		#endregion

		#region Other Stuff

		/// <summary>
		/// Exchange values between different threads <em>of the same global state</em>. 
		/// This function pops <paramref name="numberOfStackElements"/> values from this state's stack, 
		/// and pushes them onto the stack of the <paramref name="destination"/> state.
		/// <para/>
		/// This locks both this state and the destination state.
		/// </summary>
		/// <param name="destination">The state which will receive values from this state's stack.</param>
		/// <param name="numberOfStackElements">The amount of stack elements to pop from this state and push onto the other state.</param>
		public void XMove(LuauState destination, int numberOfStackElements) {
			if (destination == this) return;

			lock (_stateLock) {
				destination.EnterLock();
				try {
					NativeBindings.lua_xmove(_state, destination._state, numberOfStackElements);
				} finally {
					destination.ExitLock();
				}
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
		public void PushCFunction(SafeLuauCFunction function, string name, int upvalueCount) {
			lock (_stateLock) {
#if USE_SAFE_ALTERNATIVES_FOR_ILVERIFY
				NativeBindings.lua_pushcclosurek_safe(_state, function, name, upvalueCount, null);
#else
				NativeBindings.lua_pushcclosurek(_state, function, name, upvalueCount, null);
#endif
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
		/// if the coroutine finishes its execution without errors, or raises <see cref="LuauStatusException"/> (like <see cref="PCallManaged(int, int)"/>).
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
			lock (_stateLock) {
				LuauStatus status = (LuauStatus)NativeBindings.lua_resume(_state, from?._state, narg);
				if (status != (int)LuauStatus.OK) {
					string? error = ToString(-1);
					Pop();

					string? trace = DebugTrace();
					throw new LuauStatusException(status, error, trace);
				}
				return status;
			}
		}

		/// <summary>
		/// Returns the status of this state.
		/// </summary>
		/// <returns></returns>
		public LuauStatus Status() {
			lock (_stateLock) {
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
			lock (_stateLock) {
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
			lock (_stateLock) {
				return GetThreadData_NoLock();
			}
		}

		private LuauCustomThreadData GetThreadData_NoLock() {
			void* existing = NativeBindings.lua_getthreaddata(_state);
			if (existing != null) {
				GCHandle existingHandle = GCHandle.FromIntPtr((ssize_t)existing);
				if (existingHandle.IsAllocated) {
					if (existingHandle.Target is LuauCustomThreadData customData) {
						return customData;
					}
				}
			}
			throw new InvalidOperationException($"Unexpected reference for this state's thread data. The thread data should never be tampered with; use {nameof(LuauCustomThreadData)}.{nameof(LuauCustomThreadData.StoreCustomData)} to store your own stuff.");
		}

		#endregion

		#region Metadata

		/// <summary>
		/// Returns the name of the function at the provided <paramref name="index"/>, or returns <see langword="null"/> if it has no name or the value
		/// is not a function.
		/// <para/>
		/// The maximum function name length is 512 bytes. Lengths beyond this are truncated. This isn't a limitation of Luau, it's one imposed by this API.
		/// </summary>
		/// <param name="index">The index of the function on the stack.</param>
		/// <returns></returns>
		public string? GetFunctionName(int index) {
			if (IsFunction(index)) {
				const int ALLOCATION_SIZE = 512;
				byte* data = stackalloc byte[ALLOCATION_SIZE];
				int realLength = NativeBindings.xan_getFunctionName(_state, index, data, ALLOCATION_SIZE);
				if (realLength > 0) {
					return Marshal.PtrToStringUTF8((ssize_t)data, realLength);
				}
			}
			return null;
		}

		/// <summary>
		/// Used to compare two values on the Luau stack. These values can either be a table, which is the declaration of a C# type,
		/// or a userdata, which is an <em>instance</em> of a C# type. This is not value or reference equality checking; this is type
		/// checking, so two completely separate instances of the same type are considered equal, as is an instance of a type considered
		/// equal to the static type declaration itself.
		/// <para/>
		/// The primary use case of this method is for the custom (new)index metamethods, which are used for both static and instance
		/// invocation/property access. Interoperability between two datatypes is important. This could be written in IL, but I'm crazy,
		/// not a psycho.
		/// </summary>
		/// <param name="a">The index of the first thing to check on the stack.</param>
		/// <param name="b">The index of the second thing to check on the stack.</param>
		/// <returns></returns>
		public bool RepresentsSameCSType(int a, int b) {
			GetTypeDeclarationOf(a);
			GetTypeDeclarationOf(b);
			if (IsNil(-1) || IsNil(-2)) {
				Pop(2);
				return false;
			}
			bool retVal = RawEqual(-1, -2);
			Pop(2);
			return retVal;
		}

		/// <summary>
		/// Provided with the index of a table or userdata on the stack, this will try to discern if it represents either the
		/// type declaration of, or is an instance of, a C# type. For the former, it will verify the table is legitimate, and if so,
		/// will push that table onto the top of the stack. For the latter, it will verify that the userdata is an authentic instance
		/// of its corresponding type, and if so, will push the type table onto the top of the stack.
		/// <para/>
		/// In both success cases, the type declaration table (like that from <see cref="GetClassTableForType(int)"/>) is pushed onto
		/// the stack. If neither of the two cases are satisfied, <see langword="nil"/> is pushed onto the stack instead.
		/// </summary>
		/// <param name="index"></param>
		private void GetTypeDeclarationOf(int index) {
			LuauType type = TypeOf(index);
			if (type == LuauType.Table) {
				// The table represents the static type.
				// We need to verify that the table is *actually* a static type.
				// Not some dude's attempt at setmetatable({}, SomeCSType)

				// There are two checks. First is the __typetag meta-field.
				// The second is that the table here is raw equal to the class table.
				// The second check is what prevents someone from chaining metatables
				// together and shimming __typetag into their own instance, because 
				// we control what __typetag corresponds to and it will always be the real deal.
				if (GetMetatableField(index, "__typetag")) {
					int typeTag = (int)ToInteger(-1);
					Pop();

					GetClassTableForType(typeTag);
					bool isStaticClassTable = RawEqual(-1, index);
					if (!isStaticClassTable) {
						// If the class table from the type tag is not equal to the table on the stack, it's bogus.
						// Or just not a type.
						// Push nil onto the stack, and of course get rid of the class table first.
						Pop();
						PushNil();
					}

					return;
				}
			} else if (type == LuauType.Userdata) {
				// If it's a userdata, we have a bit more to do.
				// So first, in the chance that we allow it, check for newproxy(true) uses.
				if (ObjLen(index) != Unsafe.SizeOf<UserdataHandle>()) {
					// The data stored in the userdata is not a UserdataHandle. It's not one of ours.
					PushNil();
					return;
				}

				UserdataHandle* handle = (UserdataHandle*)ToUserdata(index);
				if (handle->type != UserdataType.GCHandle) {
					// Currently unmanaged memory is not supported.
					PushNil();
					return;
				}

				GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
				if (!gcHandle.IsAllocated) {
					// Should not be possible.
					PushNil();
					return;
				}

				object? reference = gcHandle.Target;
				if (reference == null) {
					// Also should not be possible.
					PushNil();
					return;
				}

				Type referenceType = reference.GetType();
				int expectedTag = LuauTypeToIDBinding.GetTagByType(referenceType);

				if (GetMetatableField(index, "__typetag")) {
					int typeTag = (int)ToInteger(-1);
					Pop();

					if (typeTag != expectedTag) {
						// Garbage object. Should not be possible.
						PushNil();
						return;
					}

					// At this point, the userdata represented a real C# object, and its type tag matched.
					// Technically the last test would be if the metatables are the same.
					if (!GetMetatable(index)) {
						// I don't know how this would be possible even with malicious code.
						PushNil();
						return;
					}

					// Now compare equality.
					GetClassTableForType(typeTag);
					bool isStaticClassTable = RawEqual(-1, -2);
					if (!isStaticClassTable) {
						// how.
						// Anyway, rid of the class table and whatever the fuck we got, and push nil.
						Pop(2);
						PushNil();
					} else {
						// The two tables on the stack are identical so just pop one of them and let the other be the return value.
						Pop();
					}

					return;
				}
			}

			// No metatable/__typetag field? Nil.
			PushNil();
		}

		#endregion

		/// <summary>
		/// A custom version of <see cref="ToString(int)"/> that has unique behavior for non-string types,
		/// like functions and C# type references.
		/// </summary>
		/// <param name="index">The index of the value on the stack to print.</param>
		/// <param name="useMetamethod">If true, the <c>__tostring</c> metamethod is used.</param>
		/// <returns></returns>
		public string ToStringRich(int index, bool useMetamethod) {
			lock (_stateLock) {
				int top = GetTop();
				try {
					index = ToAbsStackIndex(index);
					if (IsNil(index)) {
						return "nil";
					}

					LuauType type = TypeOf(index);
					string typeName = TypeNameOf(type);
					if (GetMetatableField(index, "__type")) {
						typeName = ToString(-1) ?? typeName;
						Pop();
					}

					string? stringRepresentation = null;
					if (GetMetatableField(index, "__typetag")) {
						// C# Type:
						int typeID = (int)ToInteger(-1);
						Pop();

						GetClassTableForType(typeID);
						GetTypeDeclarationOf(index);

						if (RawEqual(-1, -2)) {
							stringRepresentation = typeName ?? "<? ERROR ?>";
							typeName = "C# Type";
						} else {
							stringRepresentation = "<? CRITICAL ERROR; TYPE TAG MISMATCH ?>";
							typeName = "<? CRITICAL ERROR; TYPE TAG MISMATCH ?>";
						}
						Pop(2);

					} else {
						if (type == LuauType.Function) {
							void* ptr = ToPointer(index);
							string? functionName = GetFunctionName(index);
							if (functionName != null && MethodCallAdapter.TryGetCSFunctionFromName(functionName, out (MethodBase? originalCSharp, SafeLuauCFunction adapter) result)) {
								if (result.originalCSharp != null) {
									stringRepresentation = $"C# Method :: {result.originalCSharp.DeclaringType?.Name ?? "<?>"}::{result.originalCSharp.Name} @ 0x{((nint)ptr):X16}";
								} else {
									stringRepresentation = $"Synthetic Method :: {result.adapter.Method.Name} @ 0x{((nint)ptr):X16}";
								}
							} else {
								if (ptr == null) {
									stringRepresentation = $"Lua Function :: {functionName ?? "<nil, somehow?>"} @  <? ERROR NO ADDRESS ?>";
								} else {
									if (string.IsNullOrWhiteSpace(functionName)) {
										functionName = "<anonymous function>";
									}
									stringRepresentation = $"Lua Function :: {functionName} @ 0x{(nint)ptr:X16}";
								}
							}
						} else {
							void* ptr = ToPointer(index);
							if (type == LuauType.Userdata || type == LuauType.LightUserdata || type == LuauType.Thread || type == LuauType.Buffer || type == LuauType.Table) {
								stringRepresentation = $"{type} at 0x{((nint)ptr):X16}";
							}
						}
					}
					stringRepresentation ??= ToString(index, useMetamethod);
					return $"{typeName} :: {stringRepresentation ?? "<?>"}";
				} finally {
					SetTop(top); // Reset the stack state in case something shits the bed mid-edit.
				}
			}
		}

		public void DumpStackValues() {
			lock (_stateLock) {
				StringBuilder result = new StringBuilder("DUMPING STACK VALUES:");
				result.AppendLine();
				int top = GetTop();
				for (int i = top; i >= 1; i--) {
					result.Append($"[{i:D4}] ");
					result.AppendLine(ToStringRich(i, false));
				}
				GD.Print(result.ToString());
			}
		}

		/// <summary>
		/// Raise an error with the provided message. Note that this function doesn't actually return, as it is fatal.
		/// If run within a pcall, the error is not fatal.
		/// <para/>
		/// In general, you should prefer <see cref="RichError"/>.
		/// </summary>
		/// <param name="message">The message to send to Lua.</param>
		/// <returns></returns>
		public int Error(string message) {
			// No locking necessary here (it may deadlock other threads)
			return NativeBindings.luaL_errorL(_state, message);
		}

		/// <summary>
		/// The same as <see cref="Error"/> but this logs to Godot as well.
		/// </summary>
		/// <param name="message"></param>
		/// <returns></returns>
		public int RichError(string message) {
			// No locking necessary here (it may deadlock other threads)
			string? trace = DebugTrace();
			if (trace != null) {
				GD.PrintErr($"[ERROR]: {message}\n{trace}");
			}
			return Error(message);
		}

		/// <summary>
		/// Returns the current debug traceback as a string.
		/// </summary>
		/// <returns></returns>
		public string? DebugTrace() {
			lock (_stateLock) {
				void* ptr = NativeBindings.lua_debugtrace(_state);
				return ptr != null ? Marshal.PtrToStringUTF8((ssize_t)ptr) : null;
			}
		}

		public void Getfenv(int idx) {
			lock (_stateLock) {
				NativeBindings.lua_getfenv(_state, idx);
			}
		}

		public int Setfenv(int idx) {
			lock (_stateLock) {
				return NativeBindings.lua_setfenv(_state, idx);
			}
		}

		/// <summary>
		/// Pushes a trace string for the line of code in a file at the given stack depth, onto the top of the Luau stack.
		/// </summary>
		/// <param name="index"></param>
		public void Where(int index) {
			lock (_stateLock) {
				NativeBindings.luaL_where(_state, index);
			}
		}

		/// <summary>
		/// Enters the state lock, preventing other threads from running any operations.
		/// </summary>
		internal void EnterLock() {
			_stateLock.Enter();
		}

		/// <summary>
		/// Exits the state lock, allowing other threads to run operations.
		/// </summary>
		internal void ExitLock() {
			_stateLock.Exit();
		}

		#region C#

		#region Methods

		/// <summary>
		/// A smarter variant of <see cref="PushCFunction(SafeLuauCFunction, string, int)"/> which automatically processes and wraps
		/// an entire C# Delegate. Returns the wrapped function.
		/// <para/>
		/// This method is cached, so if the same delegate reference is passed in, a new C method will not be generated.
		/// </summary>
		/// <param name="method"></param>
		public SafeLuauCFunction PushCSFunction(Delegate method) {
			SafeLuauCFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}


		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public SafeLuauCFunction PushCSFunction(MethodInfo method) {
			SafeLuauCFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public SafeLuauCFunction PushCSFunction(ConstructorInfo method) {
			SafeLuauCFunction cfunc = MethodCallAdapter.GetLuaCallable(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		#endregion

		#region Read Objects

		/// <summary>
		/// Reads an unmanaged C# struct from a userdata in Luau. If the value is nil, <see langword="default"/> is returned.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public T ToUnmanaged<T>(int index) where T : unmanaged {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			LuauType type = TypeOf(index);
			if (type != LuauType.Userdata) {
				if (type == LuauType.Nil) {
					return default;
				}
				throw new InvalidOperationException("The type of the value on the stack at the provided index is not userdata.");
			}

			int storedTag = GetUserdataTag(index);
			if (storedTag != tag) {
				throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)ToUserdataTagged(index, tag);
				if (handle->type == UserdataType.None) {
					throw new InvalidOperationException("Invalid object reference.");
				} else if (handle->type == UserdataType.UnmanagedMemory) {
					scoped ReadOnlySpan<byte> memory = new ReadOnlySpan<byte>((void*)handle->value, sizeof(T));
					return MemoryMarshal.Read<T>(memory);
				} else if (handle->type == UserdataType.GCHandle) {
					throw new InvalidOperationException("Unexpected mismatch in type (unmanaged memory block was assigned managed GCHandle?)");
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		/// <summary>
		/// Reads a managed C# object from a userdata in Luau. If the value is read as nil, this returns <see langword="default"/>.
		/// It is not possible to store a null reference in userdata, so any null reference will be nil instead.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public T? ToManaged<T>(int index) {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T));
			LuauType type = TypeOf(index);
			if (type != LuauType.Userdata) {
				if (type == LuauType.Nil) {
					return default;
				}
				throw new InvalidOperationException("The type of the value on the stack at the provided index is not userdata.");
			}

			int storedTag = GetUserdataTag(index);
			if (storedTag != tag) {
				throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)ToUserdataTagged(index, tag);
				if (handle->type == UserdataType.None) {
					throw new InvalidOperationException("Invalid object reference.");
				} else if (handle->type == UserdataType.UnmanagedMemory) {
					throw new InvalidOperationException("Unexpected mismatch in type (object type was assigned unmanaged memory?)");
				} else if (handle->type == UserdataType.GCHandle) {
					GCHandle gchandle = GCHandle.FromIntPtr(handle->value);
					if (gchandle.IsAllocated) {
						if (gchandle.Target is not T properInstance) {
							throw new InvalidOperationException($"Unexpected class mismatch? {gchandle.Target!.GetType()} was stored but {typeof(T)} was extracted.");
						}
						return properInstance;
					} else {
						throw new InvalidOperationException("A GCHandle was not allocated?");
					}
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		#endregion


		#endregion

		/// <summary>
		/// Used to increment the reference count of this state, preventing it from being destroyed. Use <see cref="DecrementRefCount"/>
		/// when you are done with it.
		/// <para/>
		/// Only use this if you know exactly what you are doing and know that you need to use it (you probably don't).
		/// </summary>
		public void IncreaseRefCount() {
			lock (_stateLock) {
				GetThreadData_NoLock().Initialize();
			}
		}

		/// <summary>
		/// Used to decrement the reference count of this state, destroying it if no more references exist to it.
		/// <para/>
		/// Only use this if you know exactly what you are doing and know that you need to use it (you probably don't).
		/// </summary>
		public void DecrementRefCount() => Dispose(true);

		private void Dispose(bool disposing) {
			lock (_stateLock) {
				LuauCustomThreadData data = GetThreadData();
				if (data.Destroy()) {
					GC.SuppressFinalize(this);
					NativeBindings.lua_close(_state);
					_state = null;
				}
			}
		}

		/// <summary>
		/// Decrements the reference count on this this <see cref="LuauState"/>. If this is the last known reference to the state, the underlying
		/// C++ object will be freed from memory as well.
		/// </summary>
		void IDisposable.Dispose() {
			Dispose(true);
		}

		private void DisposeExtern() => Dispose(true);

		/// <inheritdoc/>
		public override bool Equals(object? obj) => obj is LuauState other && Equals(other);

		/// <summary>
		/// Determines if this <see cref="LuauState"/> and the <paramref name="other"/> <see cref="LuauState"/> both reference the same
		/// object in C++.
		/// </summary>
		/// <param name="other"></param>
		/// <returns></returns>
		public bool Equals(LuauState? other) {
			if (other is null) return false;
			return other._state == _state;
		}

		/// <inheritdoc/>
		public override int GetHashCode() {
			return HashCode.Combine((ssize_t)_state);
		}

		/// <nodoc/>
		public static bool operator ==(LuauState? left, LuauState? right) {
			if (ReferenceEquals(left, right)) return true;
			if (left is null || right is null) return false;
			return left.Equals(right);
		}

		/// <nodoc/>
		public static bool operator !=(LuauState? left, LuauState? right) => !(left == right);

	}
}