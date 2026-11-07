using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using Luau.API.Types;
using Luau.Delegates;
using Luau.Interop;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau.API {
	using Range = System.Range;
	using unsafe USERDATA_DTOR = delegate* unmanaged<void*, void*, void>;

	/// <summary>
	/// A wrapper around the C++ <c>lua_State</c> object, with several utilities designed to assist in the function of this state with
	/// managed code, as well as tracking the existence of this state and its held references for disposal.
	/// <para/>
	/// <strong>This object MUST BE EXPLICITLY DISPOSED.</strong> This object getting garbage collected is considered an error case!
	/// <para/>
	/// For a dedicated instance, consider using <see cref="LuauScript"/>
	/// </summary>
	public unsafe sealed partial class LuauState : IDisposable, IEquatable<LuauState> {

		/// <summary>
		/// Used as part of the custom type registry for C#. This is in <see cref="LUA_REGISTRYINDEX"/>
		/// and stores every metatable.
		/// </summary>
		public const string REGISTRY_TYPE_CACHE_NAME = "LUAU_CS_BRIDGE_METATABLE_CACHE";

		/// <summary>
		/// Used as part of the custom type registry for C#. This is in <see cref="LUA_REGISTRYINDEX"/>
		/// and stores a dictionary from type IDs to a pair of arrays, the first of which stores every enum value name, and the second
		/// of which stores every enum value itself.
		/// </summary>
		public const string REGISTRY_ENUM_CACHE_NAME = "LUAU_CS_BRIDGE_ENUM_VALUE_CACHE";

		/// <summary>
		/// Used as part of the custom type registry for C#. This is in <see cref="LUA_REGISTRYINDEX"/>
		/// and stores the names of every valid root namespace, for the using() function.
		/// </summary>
		public const string REGISTRY_VALID_ROOT_NS_NAME = "LUAU_CS_BRIDGE_ENUM_VALUE_CACHE";

		/// <summary>
		/// This is set when Luau is invoking a function in C#. It can be used to acquire the current state invoking the function. Note that the
		/// stack should be considered read-only (writing to it will wreak havoc on a lot of things).
		/// </summary>
		public static LuauState? Current => _current;

#pragma warning disable CS0649 // It is modified in generated code.
		/// <summary>
		/// The underlying value for <see cref="Current"/>. Should only be set by code generated in <see cref="MethodCallAdapter"/>.
		/// </summary>
		[ThreadStatic]
		internal static LuauState? _current;
#pragma warning restore CS0649

		/// <summary>
		/// This is the main or "global" Luau state wherein the environment is configured.
		/// </summary>
		[AllowNull]
		private static LuauState CORE_STATE {
			get {
				if (field == null) {
					if (_quietlyReturnNullCoreState) return null!;
					_quietlyReturnNullCoreState = true;
					field = new LuauState();
					_quietlyReturnNullCoreState = false;
					NativeBindings.luaL_openlibs(field._state);

					EarlyEnvironmentSetup(field);
				}
				return field;
			}
		}
		private static bool _quietlyReturnNullCoreState = false;

		private static int _originalGlobalsTableRef = 0;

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
			int idSize = 0;
			NativeBindings.xan_getLuauConfig(&maxUserdataTags, &maxLightUserdataTags, &vectorComponentCount, &isDoublePrecision, &idSize);

			MAX_USERDATA_TAGS = maxUserdataTags;
			MAX_LIGHT_USERDATA_TAGS = maxLightUserdataTags;
			SUPPORTS_4D_VECTORS = vectorComponentCount == 4; // Only ever 3 or 4.
			LUAU_VECTORS_DOUBLE_PRECISION = isDoublePrecision != 0;

			/*
			bool godotIsDouble = OS.HasFeature("double");
			if (godotIsDouble && !LUAU_VECTORS_DOUBLE_PRECISION) {
				GD.PrintErr("CRITICAL: Luau was compiled to use single precision vector values, but Godot has been compiled with precision=double!");
			} else if (!godotIsDouble && LUAU_VECTORS_DOUBLE_PRECISION) {
				GD.PrintRich("[color=yellow]WARNING: Luau was compiled to use double precision vector values, but Godot is only using single precision![/color]");
			}
			*/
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
		/// Pseudo-Index: Reading this value returns a table that functions as the environment for the current running <strong>C(#) method</strong>.
		/// In a way, it's like <c>getfenv()</c> for C.
		/// </summary>
		public const int LUA_ENVIRONINDEX = -LUA_MAXCSTACK - 2001;

		/// <summary>
		/// Pseudo-Index: When used as a a stack index, this references the global table <c>_G</c>. Note that due to sandboxing this table is actually
		/// unique per <see cref="LuauState"/>. Use <see cref="LUA_REGISTRYINDEX"/> if shared data is required from the C side.
		/// </summary>
		public const int LUA_GLOBALSINDEX = -LUA_MAXCSTACK - 2002;

		/// <summary>
		/// Locks all states so that multithreaded access is possible. This lock may be a shared instance,
		/// see <see cref="SHARED_LOCK_REFS"/>.
		/// </summary>
		private readonly Lock _stateLock;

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
		/// This event is fired when logging a print/info statement.
		/// </summary>
		public static event Action<LuauState, string>? OnLogPrint;

		/// <summary>
		/// This event is fired when logging a warning.
		/// </summary>
		public static event Action<LuauState, string>? OnLogWarning;

		/// <summary>
		/// This event is fired when logging an error.
		/// </summary>
		public static event Action<LuauState, string>? OnLogError;

		/// <summary>
		/// Determines if the bytecode has been loaded into this state before.
		/// </summary>
		private bool _isLoaded;

		/// <summary>
		/// Used by <see cref="SetupForCSharpInterop"/>.
		/// </summary>
		private static bool _isRegistryPrepared = false;

		/// <summary>
		/// Create a new, blank Luau state.
		/// </summary>
		/// <exception cref="InvalidOperationException"></exception>
		public LuauState() {
			LuauCompliance.NewObjectCallback?.Invoke(this);
			if (CORE_STATE == null) {
				_state = NativeBindings.luaL_newstate();
			} else {
				_state = NativeBindings.lua_newthread(CORE_STATE._state);
			}
			if (_state == null) throw new InvalidOperationException("Failed to create a new Lua state.");

			LuauCustomThreadData data = new LuauCustomThreadData();
			GCHandle handle = GCHandle.Alloc(data);
			NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));

			data.InitializeReference();
			_stateLock = data.StateLock;

			if (CORE_STATE != null) {
				SandboxThread();
			}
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
			data.InitializeReference();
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

			LuauCustomThreadData data = new LuauCustomThreadData {
				Parent = parent
			};
			GCHandle handle = GCHandle.Alloc(data);
			NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));

			data.InitializeReference();
			_stateLock = data.StateLock;

			SandboxThread();
		}

		~LuauState() {
			LuauCompliance.DestructorInvokedCallback?.Invoke(this);
			Dispose(false);
		}

		#region C#

		/// <summary>
		/// Called when initializing <see cref="CORE_STATE"/>.
		/// </summary>
		/// <param name="state"></param>
		private static void EarlyEnvironmentSetup(LuauState state) {
			state.PushValue(LUA_GLOBALSINDEX);
			_originalGlobalsTableRef = state.Ref();

			state.PushNil();
			state.SetGlobal("getfenv");

			state.PushNil();
			state.SetGlobal("setfenv");

			state.PushString("Luau: Conservatory Edition");
			state.SetGlobal("_VERSION");

			state.PushCFunction(static delegate (lua_State L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					int top = state.GetTop();
					LuauCustomThreadData threadData = state.GetThreadData();
					int lineNumber = state.GetCurrentLineNumber(1);
					StringBuilder sb = new StringBuilder(128);
					sb.Append("[INFO] (");
					sb.Append(threadData.Name);
					sb.Append(':');
					sb.Append(lineNumber);
					sb.Append("): ");
					for (int i = 1; i <= top; i++) {
						sb.Append(state.ToStringRich(i, true));
						if (i < top) {
							sb.Append('\t');
						}
					}
					OnLogPrint?.Invoke(state, sb.ToString());
					return 0;
				} finally {
					state.ExitLock();
				}
			}, "print", 0);
			state.SetGlobal("print");

			state.PushCFunction(static delegate (lua_State L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					int top = state.GetTop();
					LuauCustomThreadData threadData = state.GetThreadData();
					int lineNumber = state.GetCurrentLineNumber(1);
					StringBuilder sb = new StringBuilder(128);
					sb.Append("[WARN] (");
					sb.Append(threadData.Name);
					sb.Append(':');
					sb.Append(lineNumber);
					sb.Append("): ");
					for (int i = 1; i <= top; i++) {
						sb.Append(state.ToStringRich(i, true));
						if (i < top) {
							sb.Append('\t');
						}
					}
					OnLogWarning?.Invoke(state, sb.ToString());
					return 0;
				} finally {
					state.ExitLock();
				}
			}, "warn", 0);
			state.SetGlobal("warn");

			state.GetGlobal("tostring");
			state.SetGlobal("tostringbase");

			state.PushCFunction(static delegate (lua_State L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					state.PushString(state.ToStringRich(1, true) ?? state.ToString(1) ?? "<error!>");
					return 1;
				} finally {
					state.ExitLock();
				}
			}, "tostringrich", 0);
			state.SetGlobal("tostring");

			state.PushCFunction(static delegate (lua_State L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					if (state.IsTable(1)) {
						state.PushNil();
						while (state.Next(1)) {
							int key = state.ToAbsStackIndex(-2);
							int value = state.ToAbsStackIndex(-1);
							state.PushValue(key); // Push key copy.
							state.PushValue(value); // Push value copy.
							state.RawSet(LUA_GLOBALSINDEX); // Set _G["TypeNameHere"] = TypeNameHere. Pops the above two off of the stack.
							// ^ n.b. yes this is doing it with an arbitrary table. We sandboxed _G. It's fine. If someone wants to shoot themselves
							// in the foot then they can go do it. 
							state.Pop(); // Pop the original value off of the stack. Now only the original key remains, for the next iteration.
						}
						return 0;
					}
					if (!state.IsString(1)) return state.Error($"Invalid type for parameter 'namespace' (expected (table | string), got {state.RichTypeNameOf(1)}).");

					string real = state.ToString(1)!;
					state.Pop();
					ReadOnlySpan<char> realSpan = real;
					Span<Range> ranges = stackalloc Range[64];
					int count = real.Split(ranges, '.');
					if (count == 64) return state.Error($"The provided namespace exceeds the maximum supported depth.");

					state.RawGetField(LUA_REGISTRYINDEX, REGISTRY_VALID_ROOT_NS_NAME);
					int validNames = state.GetTop();

					state.GetRef(_originalGlobalsTableRef);
					int currentNamespace = state.GetTop();

					for (int i = 0; i < count; i++) {
						Range range = ranges[i];
						ReadOnlySpan<char> segment = realSpan[range];
						if (i == 0) {
							LuauType read = state.RawGetField(validNames, segment);
							if (read == LuauType.Nil) {
								return state.Error($"There is no root namespace called '{segment}'.");
							}

							read = state.RawGetField(currentNamespace, segment);
							if (read == LuauType.Nil) {
								return state.Error($"There is no root namespace called '{segment}'.");
							} else if (read != LuauType.Table) {
								return state.Error("Possibly corrupted state? Not a table?");
							} else {
								if (state.GetMetatable(currentNamespace)) {
									state.Pop();
									return state.Error("This function requires a namespace, not a specific type within that namespace.");
								}
								state.Replace(currentNamespace);
							}
						} else {
							LuauType read = state.RawGetField(currentNamespace, segment);
							if (read == LuauType.Nil) {
								string thusFar = real[..range.End.GetOffset(real.Length)];
								return state.Error($"There is no namespace called '{segment}' in '{thusFar}'.");
							} else if (read != LuauType.Table) {
								return state.Error("Possibly corrupted state? Not a table?");
							} else {
								if (state.GetMetatable(currentNamespace)) {
									state.Pop();
									return state.Error("This function requires a namespace, not a specific type within that namespace.");
								}
								state.Replace(currentNamespace);
							}
						}
					}

					state.PushNil();
					while (state.Next(currentNamespace)) {
						int key = state.ToAbsStackIndex(-2);
						int value = state.ToAbsStackIndex(-1);
						state.PushValue(key); // Push key copy.
						state.PushValue(value); // Push value copy.
						state.RawSet(LUA_GLOBALSINDEX); // Set _G["TypeNameHere"] = TypeNameHere. Pops the above two off of the stack.
						state.Pop(); // Pop the original value off of the stack. Now only the original key remains, for the next iteration.
					}

					return 0;
				} finally {
					state.ExitLock();
				}
			}, "using", 0);
			state.SetGlobal("using");
		}

		/// <summary>
		/// This method is responsible for ensuring the registry values exist for C# type interoperability.
		/// It must be called by the <see cref="LuauCSBridge"/>.
		/// </summary>
		internal static void InitializeCSharpInterop() {
			if (_isRegistryPrepared) throw new InvalidOperationException($"Attempt to call {nameof(InitializeCSharpInterop)} twice.");
			_isRegistryPrepared = true;

			int tagCount = LuauTypeToIDBinding.GetTagCount();

			// PHASE 1: REGISTER ALL EXPOSED C# TYPES:
			LuauType readType = CORE_STATE.RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			if (readType == LuauType.Nil) {
				CORE_STATE.Pop();
				CORE_STATE.NewArray(tagCount);
				int storageTable = CORE_STATE.GetTop();

				// Do this with multiple threads. It makes a huge difference in performance to build them like this.
				List<(string, MethodCallAdapter.AdaptedMethod)>[] pendingMethods = new List<(string, MethodCallAdapter.AdaptedMethod)>[tagCount];
				Parallel.For(1, tagCount, delegate (int tag) {
					Type owner = LuauTypeToIDBinding.GetTypeByTag(tag);
					pendingMethods[tag] = MethodCallAdapter.GetAllMembers(owner, MetatableBuilder.LOOKUP[tag]);
				});

				// Set up the namespaces. We expose all of the C# types through their namespace literals,
				// i.e. that way I can do this:
				// local Vector4 = System.Numerics.Vector4
				CSharpNamespaceHierarchy globalNS = new CSharpNamespaceHierarchy {
					name = "global::"
				};

				for (int tag = 1; tag < tagCount; tag++) {
					// Start at 1; 0 is void
					Type owner = LuauTypeToIDBinding.GetTypeByTag(tag);
					string name = owner.Name;

					// Make the metatable using the generated data from before.
					MetatableBuilder.CreateMetatable(CORE_STATE, owner, tag, pendingMethods[tag]);

					// Put the metatable into the storage registry that contains all metatables.
					CORE_STATE.Dup();
					CORE_STATE.RawSetI(storageTable, tag);

					// Below: Makes no stack difference. This basically finds (or creates) "Type.Full.Namespace" in the globalNS
					// and registers the type we are currently generating into its pending types buffer.
					globalNS.AddClassAtNamespace(CORE_STATE, -1, owner.FullName!);

					if (CORE_STATE.GetMetatable(-1)) {
						// And now set the metatable.
						CORE_STATE.SetGlobalSharedUserdataMetatable(tag); // Pops
						CORE_STATE.SetGlobalSharedUserdataDtor(tag, &SharedUserdataDestructor);
						CORE_STATE.Pop();
					} else {
						throw new InvalidOperationException("Unexpectedly missing metatable from global type?");
					}
				}

				// Now that every type has been generated and is ready, we need to actually put the namespace hierarchy into the global scope.
				// Also assemble a list of valid names, which is used by the using() built-in method added up above in EarlyEnvironmentSetup
				CORE_STATE.NewTable();
				foreach (CSharpNamespaceHierarchy topLevelNamespace in globalNS.Children) {
					CORE_STATE.PushBoolean(true);
					CORE_STATE.RawSetField(-2, topLevelNamespace.name); // ++first, since we start at 1.
				}
				CORE_STATE.SetReadOnly(-1, true);
				CORE_STATE.RawSetField(LUA_REGISTRYINDEX, REGISTRY_VALID_ROOT_NS_NAME);

				// Write the namespace hierarchy:
				globalNS.WriteToTable(CORE_STATE, LUA_GLOBALSINDEX);

				// Nullify this array so it can be collected.
				pendingMethods = null!;

				// And commit it.
				CORE_STATE.SetReadOnly(storageTable, true);
				if (CORE_STATE.GetTop() != storageTable) {
					;
				}
				CORE_STATE.RawSetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			}

			// PHASE 2: REGISTER ALL EXPOSED C# ENUM CONSTANTS:
			readType = CORE_STATE.RawGetField(LUA_REGISTRYINDEX, REGISTRY_ENUM_CACHE_NAME);
			if (readType == LuauType.Nil) {
				CORE_STATE.Pop();
				CORE_STATE.NewArray(128); // Kind of arbitrary.
				int storageTable = CORE_STATE.GetTop();

				for (int tag = 1; tag < tagCount; tag++) {
					Type type = LuauTypeToIDBinding.GetTypeByTag(tag);
					if (!type.IsEnum) continue;

					string[] names = Enum.GetNames(type);
					Array values = Enum.GetValues(type);
					bool doUnsignedFirst = type.GetEnumUnderlyingType() == typeof(ulong);
					// ^ Because every integer type can be cast checked to long, except ulong.
					// Since values Array contains boxed Enum values, we can't unbox unless its to the correct integral type.
					// Convert.ChangeType helps with that, and this bool determines if we try to convert to long or ulong.

					// While it's here, name the type.
					CORE_STATE.SetGlobalLightUserdataName(tag, type.Name);

					// Make a container array of length 2. [1] will be the names, and [2] will be the values
					CORE_STATE.NewArray(2);
					int thisEnumStorage = CORE_STATE.GetTop();

					// Make names array.
					CORE_STATE.NewArray(names.Length);
					int valuesStorage = CORE_STATE.GetTop();

					// Make values array (names.Length is values.Length).
					CORE_STATE.NewArray(names.Length);
					int namesStorage = CORE_STATE.GetTop();

					for (int i = 0; i < names.Length; i++) {
						CORE_STATE.PushString(names[i]);
						CORE_STATE.RawSetI(namesStorage, i + 1);

						object value = values.GetValue(i)!;
						long value64;
						if (doUnsignedFirst) {
							// If we don't unbox as ulong, it defaults to a checked cast which fails, even if unchecked (???)
							value64 = unchecked((long)(ulong)Convert.ChangeType(value, typeof(ulong))!);
						} else {
							value64 = unchecked((long)Convert.ChangeType(value, typeof(long))!);
						}

						CORE_STATE.PushLightUserdataTagged((void*)value64, tag);
						CORE_STATE.GetGlobalSharedUserdataMetatable(tag);
						CORE_STATE.SetMetatable(-2);
						CORE_STATE.RawSetI(valuesStorage, i + 1);
					}

					CORE_STATE.SetReadOnly(namesStorage, true);
					CORE_STATE.RawSetI(thisEnumStorage, 1); // pops namesStorage

					CORE_STATE.SetReadOnly(valuesStorage, true);
					CORE_STATE.RawSetI(thisEnumStorage, 2); // pops valuesStorage

					CORE_STATE.SetReadOnly(thisEnumStorage, true);
					CORE_STATE.RawSetI(storageTable, tag); // pops thisEnumStorage
				}

				CORE_STATE.SetReadOnly(storageTable, true);
				CORE_STATE.RawSetField(LUA_REGISTRYINDEX, REGISTRY_ENUM_CACHE_NAME);
			}

			CORE_STATE.SandboxCore();
		}

		/// <summary>
		/// Pushes the class-metatable for the type associated with the provided <paramref name="tag"/> onto the Luau stack,
		/// or <see langword="nil"/> if the tag is not valid (an invalid tag is greater than the number of known tags, or 0 for <see cref="void"/>).
		/// <para/>
		/// <strong>Not to be confused with <see cref="PushClassTableForType(int)"/></strong>. This pushes the metatable associated with a dummy empty
		/// table.
		/// </summary>
		/// <param name="tag">The tag of the type, same as the userdata tag.</param>
		public void PushClassMetatableForType(int tag) {
			lock (_stateLock) {
				RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
				int tagCount = LuauTypeToIDBinding.GetTagCount();
				if (tag >= tagCount || tag == 0) {
					// Pop registry cache array off of the stack and push nil for the result.
					Pop();
					PushNil();
				} else {
					// Read tag from registry cache array...
					RawGetI(-1, tag);
					// Read its metatable
					if (GetMetatable(-1)) {
						// Replace registry cache array
						Replace(-3);
						// Pop tag array (kind of like a leapfrog motion we just did here)
						Pop();
					} else {
						Pop(2);
						PushNil();
					}
				}
			}
		}

		/// <summary>
		/// Pushes the class-table for the type associated with the provided <paramref name="tag"/> onto the Luau stack,
		/// or <see langword="nil"/> if the tag is not valid (an invalid tag is greater than the number of known tags, or 0 for <see cref="void"/>).
		/// <para/>
		/// <strong>Not to be confused with <see cref="PushClassMetatableForType(int)"/></strong>. This pushes the literal table itself, which is an
		/// empty read-only dummy table used to prevent rawgetting the metatable members.
		/// </summary>
		/// <param name="tag">The tag of the type, same as the userdata tag.</param>
		public void PushClassTableForType(int tag) {
			lock (_stateLock) {
				RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
				int tagCount = LuauTypeToIDBinding.GetTagCount();
				if (tag >= tagCount || tag == 0) {
					// Pop registry cache array off of the stack and push nil for the result.
					Pop();
					PushNil();
				} else {
					// Read tag from registry cache array...
					RawGetI(-1, tag);
					// Pop it and replace the registry array so its the only thing on the stack.
					Replace(-2);
				}
			}
		}

		/// <summary>
		/// Pushes an array representing the names and values of the enum associated with the provided <paramref name="tag"/>.
		/// This array is nested, such that <c>this[1]</c> is an array of every name in order, and <c>this[2]</c> is an array
		/// of every corresponding value in order. The two are in sync, so <c>this[1][n]</c> stores the name of the value stored in <c>this[2][n]</c>.
		/// <para/>
		/// Pushes nil if the tag is not valid, or is not an enum.
		/// <para/>
		/// <see cref="SetupForCSharpInterop"/> must have been called before this can be used. Otherwise, an <see cref="InvalidOperationException"/> is raised.
		/// </summary>
		/// <param name="tag"></param>
		public void PushArrayForEnumNames(int tag) {
			lock (_stateLock) {
				RawGetField(LUA_REGISTRYINDEX, REGISTRY_ENUM_CACHE_NAME);
				int tagCount = LuauTypeToIDBinding.GetTagCount();
				if (tag >= tagCount || tag == 0) {
					// Pop registry cache array off of the stack and push nil for the result.
					Pop();
					PushNil();
				} else {
					// Read tag from registry cache array...
					RawGetI(-1, tag);
					Replace(-2); // Replace registry cache array with read tag value
								 // ^ Might be nil. That's okay.
				}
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
				// Free the unmanaged memory block.
				NativeMemory.AlignedFree((void*)handle->value);

			} else if (handle->type == UserdataType.TinyUnmanagedMemory) {
				// Nothing here. The userdata itself *is* the value.

			} else if (handle->type == UserdataType.GCHandle) {
				// Free the GCHandle
				GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
				if (gcHandle.IsAllocated) {
					gcHandle.Free();
				} else {
					throw new InvalidOperationException("Unexpected scenario where GCHandle was not allocated.");
				}
			} else if (handle->type == UserdataType.None) {
				throw new InvalidOperationException($"This {nameof(UserdataHandle)} has already been freed, or was uninitialized!");

			} else {
				throw new NotSupportedException($"Unknown {nameof(UserdataHandle)} type!");
			}

			handle->type = UserdataType.None;
			handle->value = 0;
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

		#region Environment Configuration and Sandboxing

		/// <summary>
		/// When set to true, this declares to Luau that the provided table at <paramref name="index"/> is "safe", in that
		/// it is recursively immutable. Typically, the index should be <see cref="LUA_GLOBALSINDEX"/> or <see cref="LUA_ENVIRONINDEX"/>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="enabled"></param>
		public void SetSafeEnv(int index, bool enabled) {
			lock (_stateLock) {
				NativeBindings.lua_setsafeenv(_state, index, enabled ? 0 : 1);
			}
		}

		/// <summary>
		/// This function will freeze all tables present in the global state (<see cref="LUA_GLOBALSINDEX"/>), lock all metatables,
		/// lock the globals table itself, and then inform Luau that the environment is safe.
		/// <para/>
		/// This should only really be used on <see cref="CORE_STATE"/>.
		/// <para/>
		/// <strong>Once called, all child state are required to use <see cref="SandboxThread"/>, otherwise it is impossible to set globals in them.</strong>
		/// </summary>
		private void SandboxCore() {
			// Future Xan: This is luaL_sandbox manually implemented.
			// The only difference is your custom metatable hider, and newindex.
			lock (_stateLock) {
				PushNil();
				while (Next(LUA_GLOBALSINDEX)) {
					if (IsTable(-1)) {
						SetReadOnly(-1, true);
					}
					Pop(1);
				}

				// Prevent string smuggling
				// This is a common trick used as a workaround to global states being sandboxed.
				// Since string can have a metatable, people found out you can just shove data into that metatable and bam, free globals table
				// since there's only one string metatable in existence.
				PushString(string.Empty);
				if (GetMetatable(-1)) {
					SetReadOnly(-1, true);
					Pop(2);
				} else {
					Pop();
				}

				// This is under fflag but I'll do it anyway. Same thing as string up above.
				PushVector(Vector4.Zero);
				if (GetMetatable(-1)) {
					SetReadOnly(-1, true);
					Pop(2);
				} else {
					Pop();
				}

				// And finally, hardlock globals and tell Luau it's safe to make assumptions about it.
				SetReadOnly(LUA_GLOBALSINDEX, true);
				SetSafeEnv(LUA_GLOBALSINDEX, true);
			}
		}

		/// <summary>
		/// This function isolates <see cref="LUA_GLOBALSINDEX"/> by creating a proxy metatable. Once performed,
		/// all changes to the globals array are unique to just this <see cref="LuauState"/> rather than being
		/// spread across the entire program.
		/// </summary>
		private void SandboxThread() {
			// Future Xan: This is luaL_sandboxthread manually implemented.
			// The only difference is your custom metatable hider, and newindex.
			lock (_stateLock) {
				if (!GetReadOnly(LUA_GLOBALSINDEX)) {
					throw new NotSupportedException("It is not possible to sandbox a LuauState unless its top-most parent has also been sandboxed.");
				}

				NewTable();
				int privateGlobals = GetTop();

				NewTable();
				int metatable = GetTop();

				PushValue(LUA_GLOBALSINDEX);
				SetField(metatable, "__index");

				PushBoolean(false);
				SetField(metatable, "__metatable");

				PushBoolean(true);
				RawSetField(metatable, "__xan_metatable_hidden");

				SetReadOnly(metatable, true);
				SetMetatable(privateGlobals); // Pops metatable

				Replace(LUA_GLOBALSINDEX);
				SetSafeEnv(LUA_GLOBALSINDEX, true);
			}
		}

		#endregion

		#region Invocation

		/// <summary>
		/// To call a function you must use the following protocol: first, the function to be called is pushed onto the stack; then, the arguments 
		/// to the function are pushed in direct order; that is, the first argument is pushed first. Finally you call <see cref="Call"/>; 
		/// <paramref name="argumentCount"/> is the number of arguments that you pushed onto the stack. All arguments and the function value are popped from 
		/// the stack when the function is called. The function results are pushed onto the stack when the function returns. The number of results is 
		/// adjusted to <paramref name="returnValueCount"/>, unless it is <see cref="LUA_MULTRET"/>. In this case, all results from the function are pushed,
		/// and you should use <see cref="GetTop"/> to determine the number of results that are available (cache the value from before the function and its 
		/// arguments were originally pushed, and compare with the value after invocation).
		/// <para/>
		/// Lua takes care that the returned values fit into the stack space. The function results are pushed onto the stack in direct order (the first result
		/// is pushed first), so that after the call the last result is on the top of the stack.
		/// <para/>
		/// In the event of an error, this function is fatal, unless within a pcall of its own.
		/// </summary>
		/// <param name="argumentCount">The number of arguments to pop off of the stack and send to the function.</param>
		/// <param name="returnValueCount">The amount of return values to push onto the stack, or <see cref="LUA_MULTRET"/> to push all of them.</param>
		public LuauStatus Call(int argumentCount, int returnValueCount = LUA_MULTRET) {
			lock (_stateLock) {
				LuauStatus result = (LuauStatus)NativeBindings.lua_call(_state, argumentCount, returnValueCount);
				return result;
			}
		}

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
						delegate (lua_State L) {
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
					delegate (lua_State L) {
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
		public void NewTable(int preallocateArraySlots, int preallocateHashSlots) {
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
		/// This function allocates a new userdata (a Lua object representing a C object of <paramref name="size"/> bytes in memory). Userdatas are managed by the
		/// Lua garbage collector. They function similarly to tables in that they can have metatables, which allows querying and calling methods and properties
		/// wherever desired. They are the backbone of exposing custom data to Lua in a safe and secure way.
		/// <para/>
		/// Luau implements a type tag system, wherein userdata can have a tag associated with it. This tag is arbitrary, but is intended to be used to identify
		/// the corresponding C class without having to store that information manually in the allocated memory.
		/// <para/>
		/// In Luau, it is not possible to detect it being collected with the <c>__gc</c> metamethod (which does not exist). If you require destruction logic, 
		/// use <see cref="SetGlobalSharedUserdataDtor"/> with the same tag number.
		/// <para/>
		/// Unless overridden by <c>__eq</c>, a userdata is only equal to itself by reference.
		/// <para/>
		/// It is suggested that you use <see cref="NewUserdataTaggedWithMetatable(nuint, int)"/> if you are using C# objects.
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="typeTag">Intended to further identify a userdata's "type". A tag value of 0 indicates no particular type.</param>
		/// <returns></returns>
		public void* NewUserdataTagged(size_t size, int typeTag) {
			lock (_stateLock) {
				return NativeBindings.lua_newuserdatatagged(_state, size, typeTag);
			}
		}

		/// <summary>
		/// This function allocates a new userdata (a Lua object representing a C object of <paramref name="size"/> bytes in memory). Userdatas are managed by the
		/// Lua garbage collector. They function similarly to tables in that they can have metatables, which allows querying and calling methods and properties
		/// wherever desired. They are the backbone of exposing custom data to Lua in a safe and secure way.
		/// <para/>
		/// Luau implements a type tag system, wherein userdata can have a tag associated with it. This tag is arbitrary, but is intended to be used to identify
		/// the corresponding C class without having to store that information manually in the allocated memory.
		/// <para/>
		/// In Luau, it is not possible to detect it being collected with the <c>__gc</c> metamethod (which does not exist). If you require destruction logic, 
		/// use <see cref="SetGlobalSharedUserdataDtor"/> with the same tag number.
		/// <para/>
		/// Unless overridden by <c>__eq</c>, a userdata is only equal to itself by reference.
		/// <para/>
		/// <strong>Special method variation:</strong> This version of the method will automatically find the global metatable (as set by
		/// <see cref="SetGlobalSharedUserdataMetatable(int)"/>) and assign it to the newly created userdata. This is an optimization.
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="typeTag">Intended to further identify a userdata's "type". A tag value of 0 indicates no particular type.</param>
		/// <returns></returns>
		public void* NewUserdataTaggedWithMetatable(size_t size, int typeTag) {
			lock (_stateLock) {
				return NativeBindings.lua_newuserdatataggedwithmetatable(_state, size, typeTag);
			}
		}

		/// <summary>
		/// The same as <see cref="NewUserdata(size_t)"/>, but this permits passing a destructor callback.
		/// <para/>
		/// <strong>NOTICE:</strong> You should use <see cref="NewUserdataTagged(nuint, int)"/> if possible,
		/// because of <see cref="SetGlobalSharedUserdataDtor"/>.
		/// <para/>
		/// Due to how this works, this userdata cannot be tagged.
		/// </summary>
		/// <param name="size">The amount of bytes to allocate.</param>
		/// <param name="destructor"></param>
		/// <returns></returns>
		public void* NewUserdataWithDestructor(size_t size, USERDATA_DTOR destructor) {
			lock (_stateLock) {
				return NativeBindings.lua_newuserdatadtor(_state, size, destructor);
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
		/// Assuming the item at the top of the stack is a metatable, this pops it off of the stack and stores it as the metatable
		/// for the provided <paramref name="typeTag"/>.
		/// <para/>
		/// Any <strong>new</strong> userdatas created with this tag via the <see cref="NewUserdataTaggedWithMetatable(nuint, int)"/> 
		/// method will automatically be set up to use the metatable assigned by this method. This <strong>does not</strong> apply
		/// retroactively to existing userdatas.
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
		/// Unlike <see cref="SetGlobalSharedUserdataMetatable(int)"/>, this <strong>does</strong> apply retroactively,
		/// as its value is queried during userdata destruction, <em>not</em> when the data is created.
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
		/// Returns the destructor that has been associated with the provided <paramref name="typeTag"/>.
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
		/// Pushes a <see cref="string"/> value onto the stack. If the string is <see langword="null"/>,
		/// this is the same as <see cref="PushNil"/>.
		/// </summary>
		/// <param name="value"></param>
		public void PushString(string? value) {
			lock (_stateLock) {
				if (value != null) {
					NativeBindings.lua_pushstring(_state, value);
				} else {
					NativeBindings.lua_pushnil(_state);
				}
			}
		}

		/// <summary>
		/// Pushes a <see cref="string"/> value onto the stack.
		/// </summary>
		/// <param name="value"></param>
		public void PushString(ReadOnlySpan<char> value) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(value);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(value, dest);
				NativeBindings.lua_pushstring(_state, dest);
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

		/// <summary>
		/// Pushes the provided <see cref="LuauTableHandle"/>'s represented table onto this stack.
		/// This is the same as calling <see cref="LuauTableHandle.PushToStack(LuauState?)"/> with this state
		/// as its argument.
		/// </summary>
		/// <param name="table">The table to push to the stack.</param>
		public void PushTable(LuauTableHandle table) => table.PushToStack(this);

		#endregion

		#region C#

		/// <summary>
		/// Push an unmanaged C# struct to the Luau stack. Luau is given a copy of the memory of the struct, so modifications
		/// made in Lua or in C# will not be shared.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="structure">The structure to push.</param>
		public void PushUnmanaged<T>(in T structure) where T : unmanaged {
			if (typeof(T).IsEnum) throw new NotSupportedException("To push enum values, use PushEnum, not PushUnmanaged.");

			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T), true);
			void* userdata = NewUserdataTaggedWithMetatable((size_t)sizeof(UserdataHandle), tag);
			if (sizeof(T) <= sizeof(size_t)) {
				Span<byte> dst = stackalloc byte[sizeof(T)];
				MemoryMarshal.Write(dst, in structure);
				UserdataHandle handle = new UserdataHandle(dst);
				Unsafe.WriteUnaligned(userdata, handle);
			} else {
				void* structureCopy = NativeMemory.AlignedAlloc((size_t)sizeof(T), (size_t)sizeof(size_t));
				UserdataHandle handle = new UserdataHandle(structureCopy);
				Unsafe.Write(structureCopy, structure);
				Unsafe.WriteUnaligned(userdata, handle);
			}
		}

		/// <summary>
		/// Push a managed C# object or boxed struct to the stack. If the <paramref name="instance"/> is <see langword="null"/>, this is the same as
		/// <see cref="PushNil"/>. Unlike <see cref="PushManaged(object?, bool)"/>, this handles all types that are supported by the Luau bridge
		/// (see <see cref="LuauCompliance.IsLuauCompatibleType(Type, bool)"/>).
		/// <para/>
		/// While likely more convenient, you should still prefer using explicit methods (i.e. use <see cref="PushString(string?)"/> if you know
		/// for a fact that you have a string value).
		/// <para/>
		/// <strong>Notice:</strong> Uniquely, this allows <see cref="LuauUnknownUserdataHandle"/> to be used as well.
		/// </summary>
		/// <param name="instance">The instance of an object to push.</param>
		/// <param name="strict">See <see cref="LuauTypeToIDBinding.GetTagByType(Type, bool)"/>.</param>
		public void PushObject(object? instance, bool strict) {
			lock (_stateLock) {
				if (instance is null) {
					PushNil();
					return;
				} else if (instance is string str) {
					PushString(str);
					return;
#if ENABLE_GODOT_STRINGNAME
				} else if (instance is Godot.StringName strName) {
					PushString(strName);
					return;
#endif
				} else if (instance is sbyte s8) {
					PushInteger(s8);
					return;
				} else if (instance is byte u8) {
					PushInteger(u8);
					return;
				} else if (instance is short s16) {
					PushInteger(s16);
					return;
				} else if (instance is ushort u16) {
					PushInteger(u16);
					return;
				} else if (instance is int s32) {
					PushInteger(s32);
					return;
				} else if (instance is uint u32) {
					PushInteger(u32);
					return;
				} else if (instance is long s64) {
					PushInteger(s64);
					return;
				} else if (instance is ulong u64) {
					PushInteger(unchecked((long)u64));
					return;
				} else if (instance is float f32) {
					PushNumber(f32);
					return;
				} else if (instance is double f64) {
					PushNumber(f64);
					return;
				} else if (instance is bool b) {
					PushBoolean(b);
					return;
				} else if (instance is Vector2 v2) {
					PushVector(v2);
					return;
				} else if (instance is Vector3 v3) {
					PushVector(v3);
					return;
				} else if (instance is Vector4 v4) {
					PushVector(v4);
					return;
				} else if (instance is Vector128<float> xmm) {
					PushVector(xmm);
					return;
				} else if (instance is LuauFunctionHandle function) {
					PushFunction(function);
					return;
				} else if (instance is LuauTableHandle table) {
					PushTable(table);
					return;
				} else if (instance is LuauUnknownUserdataHandle userdataHandle) {
					userdataHandle.PushToStack(this);
					return;
				} else {
					Type instanceType = instance.GetType();
					int tag = LuauTypeToIDBinding.GetTagByType(instanceType, strict);
					void* userdata = NewUserdataTaggedWithMetatable((size_t)sizeof(UserdataHandle), tag);

					// Now the userdata is the last thing on the stack. Cool and good.
					UserdataHandle handle = new UserdataHandle(GCHandle.Alloc(instance));
					Unsafe.WriteUnaligned(userdata, handle);
				}
			}
		}

		/// <summary>
		/// Push a managed C# object or boxed struct to the stack. If the <paramref name="instance"/> is <see langword="null"/>, this is the same as
		/// <see cref="PushNil"/>. 
		/// </summary>
		/// <param name="instance">The instance of an object to push.</param>
		/// <param name="strict">See <see cref="LuauTypeToIDBinding.GetTagByType(Type, bool)"/>.</param>
		public void PushManaged(object? instance, bool strict) {
			lock (_stateLock) {
				if (instance is null) {
					PushNil();
					return;
				}

				Type instanceType = instance.GetType();
				int tag = LuauTypeToIDBinding.GetTagByType(instanceType, strict);
				void* userdata = NewUserdataTaggedWithMetatable((size_t)sizeof(UserdataHandle), tag);

				// Now the userdata is the last thing on the stack. Cool and good.
				UserdataHandle handle = new UserdataHandle(GCHandle.Alloc(instance));
				Unsafe.WriteUnaligned(userdata, handle);
			}
		}

		/// <summary>
		/// Pushes a C# <see langword="enum"/> value onto the stack. This is basically a checked call to <see cref="PushLightUserdataTagged(void*, int)"/>
		/// which casts the <paramref name="value"/> to <see cref="ulong"/> and uses it as the value for the pointer (since that's just <see cref="size_t"/>).
		/// </summary>
		/// <typeparam name="TEnum"></typeparam>
		/// <param name="value"></param>
		public void PushEnum<TEnum>(TEnum value) where TEnum : unmanaged, Enum {
			lock (_stateLock) {
				int tag = LuauTypeToIDBinding.GetTagByType(typeof(TEnum), true);
				ulong value64 = EnumIntConverter.EnumAsUInt64(value);
				PushLightUserdataTagged(checked((void*)value64), tag);
				GetGlobalSharedUserdataMetatable(tag);
				SetMetatable(-2);
			}
		}

		/// <summary>
		/// Pushes a C# <see langword="enum"/> value onto the stack. This is basically a checked call to <see cref="PushLightUserdataTagged(void*, int)"/>
		/// which casts the <paramref name="value"/> to <see cref="ulong"/> and uses it as the value for the pointer (since that's just <see cref="size_t"/>).
		/// </summary>
		/// <typeparam name="TEnum"></typeparam>
		/// <param name="value"></param>
		public void PushEnum<TEnum>(long value64) where TEnum : unmanaged, Enum {
			lock (_stateLock) {
				int tag = LuauTypeToIDBinding.GetTagByType(typeof(TEnum), true);
				PushLightUserdataTagged(checked((void*)value64), tag);
				GetGlobalSharedUserdataMetatable(tag);
				SetMetatable(-2);
			}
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
		/// Does the equivalent to <c>t[<paramref name="name"/>]</c>, where t is the value at the given valid <paramref name="index"/>.
		/// This function pushes the value stored in the table.
		/// This also returns the type of the value that was read.
		/// <para/>
		/// This may trigger <c>__index</c> if present in the metatable.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <param name="name">The key to set in the table.</param>
		public LuauType GetField(int index, string name) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_getfield(_state, index, name);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="key"/>] = v</c>, where t is the value at the given <paramref name="index"/>,
		/// and v is the value at the top of the stack. This pops the value off of the top of the stack.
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

		/// <inheritdoc cref="GetField(int, string)"/>
		public LuauType GetField(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				return (LuauType)NativeBindings.lua_getfield(_state, index, dest);
			}
		}

		/// <inheritdoc cref="SetField(int, string)"/>
		public void SetField(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				NativeBindings.lua_setfield(_state, index, dest);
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
		/// Does the equivalent to <c>t[<paramref name="name"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for string keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		/// <returns></returns>
		public LuauType RawGetField(int index, string name) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetfield(_state, index, name);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="name"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for string keys; use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index">The index of the table on the stack.</param>
		public void RawSetField(int index, string name) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetfield(_state, index, name);
			}
		}

		/// <inheritdoc cref="RawGetField(int, string)"/>
		public LuauType RawGetField(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				return (LuauType)NativeBindings.lua_rawgetfield(_state, index, dest);
			}
		}

		/// <inheritdoc cref="RawSetField(int, string)"/>
		public void RawSetField(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				NativeBindings.lua_rawsetfield(_state, index, dest);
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

		/// <summary>
		/// Returns whether the table at the provided <paramref name="index"/> on the stack is readonly.
		/// </summary>
		/// <param name="index">The index of the table to read on the stack.</param>
		public bool GetReadOnly(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_getreadonly(_state, index) != 0;
			}
		}

		#endregion

		#region Iteration and Size

		/// <summary>
		/// Provided with the <paramref name="index"/> to a table on the stack, this will pop the value off of the top of the stack
		/// (which is considered the "key"). To start iteration, use <see cref="PushNil"/> for the first key. This method returns 
		/// whether or not an element is available. If so, the key and value are pushed onto the stack in that order. Otherwise,
		/// nothing is pushed onto the stack. In both cases, the key provided originally is <em>always</em> popped from the stack.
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
		/// Returns the name of the type encoded by the <paramref name="type"/>. This only works with primitive Luau types,
		/// so for instance a managed object will just return "userdata". See also: <see cref="RichTypeNameOf(int)"/>
		/// </summary>
		/// <remarks>
		/// This is static because at present, Luau does not require access to the state to use this method. This may change
		/// in the future, so this is considered unsafe.
		/// </remarks>
		/// <param name="type">The type to get the name of.</param>
		/// <returns></returns>
		public static string TypeNameOfStatic(LuauType type) {
			void* namePtr = NativeBindings.lua_typename(null, (int)type);
			return Marshal.PtrToStringAnsi((ssize_t)namePtr) ?? "<error type>";
		}

		/// <summary>
		/// A more complete variation of <see cref="TypeNameOf"/> which, on userdatas and tables,
		/// will try to access the <c>__type</c> meta-field. On light userdatas, it will instead
		/// use the global type name.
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
				if (type == LuauType.LightUserdata) {
					int tag = GetLightUserdataTag(index);
					return GetGlobalLightUserdataName(tag) ?? "<unnamed light userdata?>";
				}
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
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsString(int index) => TypeOf(index) == LuauType.String;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a number.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNumber(int index) => TypeOf(index) == LuauType.Number;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> an integer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsInteger(int index) => TypeOf(index) == LuauType.Integer;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a number or integer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNumberOrInteger(int index) => TypeOf(index) is LuauType.Number or LuauType.Integer;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a boolean.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsBoolean(int index) => TypeOf(index) == LuauType.Boolean;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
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
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNil(int index) => TypeOf(index) == LuauType.Nil;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a thread.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsThread(int index) => TypeOf(index) == LuauType.Thread;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a byte buffer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsBuffer(int index) => TypeOf(index) == LuauType.Buffer;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a 4D vector.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsVector(int index) => TypeOf(index) == LuauType.Vector;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a light userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsLightUserdata(int index) => TypeOf(index) == LuauType.LightUserdata;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a full userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsUserdata(int index) => TypeOf(index) == LuauType.Userdata;

		/// <summary>
		/// Returns true if the type at the provided stack <paramref name="index"/> is a table.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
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
				if (!IsLightUserdata(index)) {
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
				if (!IsUserdata(index)) {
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
				if (IsUserdata(index)) {
					int tag = GetUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				} else if (IsLightUserdata(index)) {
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
				if (IsUserdata(index)) {
					int tag = GetUserdataTag(index);
					actual = LuauTypeToIDBinding.GetTypeByTag(tag);
				} else if (IsLightUserdata(index)) {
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
						OnLogError?.Invoke(this, $"(DEBUG) __tostring raised an exception: {message}\n{trace}");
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
		/// <param name="index">The location of the function on the stack.</param>
		/// <returns></returns>
		public LuauFunctionHandle? ToFunction(int index) {
			lock (_stateLock) {
				if (!IsFunction(index)) return null;
				return new LuauFunctionHandle(this, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a Lua table.
		/// Returns <see langword="null"/> if the value is not a table.
		/// </summary>
		/// <param name="index">The location of the table on the stack.</param>
		/// <returns></returns>
		public LuauTableHandle? ToTable(int index) {
			lock (_stateLock) {
				if (!IsTable(index)) return null;
				return new LuauTableHandle(this, index);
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

		/// <inheritdoc cref="GetMetatableField(int, string)"/>
		public bool GetMetatableField(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				return NativeBindings.luaL_getmetafield(_state, index, dest) != 0;
			}
		}

		/// <summary>
		/// Attempts to read a metatable from the value on the stack at <paramref name="index"/>. If successful, it will attempt to
		/// find a field in that metatable with the provided <paramref name="name"/>. If found, this will push the value at <paramref name="index"/>,
		/// then invoke <see cref="Call"/> with arguments <c>(1, 1)</c>, leaving one result on the stack. This is most useful for <c>__tostring</c>.
		/// <para/>
		/// Returns <see langword="true"/> if the metamethod was located and was able to be called, and one result is pushed onto the stack.
		/// Otherwise, <see langword="false"/> is returned and the stack is unchanged.
		/// </summary>
		/// <param name="index">The index of the object which contains the metatable to read from.</param>
		/// <param name="name">The name of the metatable field to find, like "__index" or "__tostring".</param>
		/// <returns></returns>
		public bool CallMetamethod(int index, string name) {
			lock (_stateLock) {
				return NativeBindings.luaL_callmeta(_state, index, name) != 0;
			}
		}

		/// <summary>
		/// Attempts to read a metatable from the value on the stack at <paramref name="index"/>. If successful, it will attempt to
		/// find a field in that metatable with the provided <paramref name="name"/>. If found, this will push the value at <paramref name="index"/>,
		/// then invoke <see cref="PCall"/> with arguments <c>(1, 1)</c>, leaving one result on the stack. This is most useful for <c>__tostring</c>.
		/// <para/>
		/// Returns <see langword="true"/> if the metamethod was located and was able to be called, and one result is pushed onto the stack.
		/// Otherwise, <see langword="false"/> is returned and the stack is unchanged.
		/// </summary>
		/// <param name="index">The index of the object which contains the metatable to read from.</param>
		/// <param name="name">The name of the metatable field to find, like "__index" or "__tostring".</param>
		/// <returns></returns>
		public bool PCallMetamethod(int index, string name) {
			lock (_stateLock) {
				index = ToAbsStackIndex(index);
				if (GetMetatableField(index, name)) {
					PushValue(index);
					PCall(1, 1);
					return true;
				}
				return false;
			}
		}

		/// <inheritdoc cref="CallMetamethod(int, string)"/>
		public bool CallMetamethod(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				return NativeBindings.luaL_callmeta(_state, index, dest) != 0;
			}
		}

		/// <inheritdoc cref="PCallMetamethod(int, string)"/>
		public bool PCallMetamethod(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				index = ToAbsStackIndex(index);
				if (GetMetatableField(index, name)) {
					PushValue(index);
					PCall(1, 1);
					return true;
				}
				return false;
			}
		}

		/// <summary>
		/// The value at the top of the stack is expected to be a metatable. Using this value, the table
		/// or userdata that exists at the provided <paramref name="index"/> on the stack will be assigned
		/// this metatable. This pops the top object (the metatable) off of the stack.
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
		/// An alias to using <see cref="SetField(int, string)"/> on <see cref="LUA_GLOBALSINDEX"/>, to set a global.
		/// <para/>
		/// Does the equivalent to <c>_G[<paramref name="key"/>] = v</c>, where v is the value at the top of the stack.
		/// This pops the value off of the top of the stack.
		/// <para/>
		/// This may trigger <c>__newindex</c> if present in the metatable.
		/// </summary>
		/// <param name="name">The name to assign to the global.</param>
		public void SetGlobal(string name) {
			SetField(LUA_GLOBALSINDEX, name);
		}

		/// <summary>
		/// An alias to using <see cref="GetField(int, string)"/> on <see cref="LUA_GLOBALSINDEX"/>, to set a global.
		/// <para/>
		/// Does the equivalent to <c>_G[<paramref name="key"/>]</c>. This function pushes the value stored in the table.
		/// This also returns the type of the value that was read.
		/// <para/>
		/// This may trigger <c>__index</c> if present in the metatable.
		/// </summary>
		/// <param name="name">The key to read.</param>
		public LuauType GetGlobal(string name) {
			return GetField(LUA_GLOBALSINDEX, name);
		}

		/// <inheritdoc cref="SetGlobal(string)"/>
		public void SetGlobal(ReadOnlySpan<char> name) {
			SetField(LUA_GLOBALSINDEX, name);
		}

		/// <inheritdoc cref="GetGlobal(string)"/>
		public LuauType GetGlobal(ReadOnlySpan<char> name) {
			return GetField(LUA_GLOBALSINDEX, name);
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
		public void PushCFunction(LuauCFunction function, string name, int upvalueCount) {
			lock (_stateLock) {
				NativeBindings.lua_pushcclosurek(_state, function, name, upvalueCount, null);
			}
		}

		/// <summary>
		/// Push a reference to a C Function onto the Luau stack. This variation accepts an unmanaged function pointer.
		/// <para/>
		/// Consider using <see cref="LuauStateExtensions.PushCSFunction"/>
		/// </summary>
		/// <param name="function"></param>
		/// <param name="name"></param>
		/// <param name="upvalueCount"></param>
		public void PushCFunctionPtr(delegate* unmanaged<lua_State, int> functionPtr, string name, int upvalueCount) {
			lock (_stateLock) {
				NativeBindings.lua_pushcclosurek_unmanaged(_state, functionPtr, name, upvalueCount, null);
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
		/// Returns the name of the function at the provided <paramref name="index"/>, or returns <see langword="null"/> if it has no name (i.e. by being
		/// an anonymous function) or the value is not a function. This returns the "raw name" of the function, so C# interop layer method names will have 
		/// their mangled name like <c>&lt;LUAU_BRIDGE&gt;_0x01234567_SomeNamespace.SomeType::SomeMethod</c>. If you want the clean name, use 
		/// <see cref="ToStringRich(int, bool)"/>.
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
		/// This method observes the table or (light)userdata on the stack at the provided <paramref name="index"/>. For (light)userdatas,
		/// this reads its metatable and other associated data to ensure that it is an authentic instance created by the corresponding C# type's
		/// constructor. For tables, this assumes it is the static type, and verifies that the table reference is exactly identical to the
		/// registered type.
		/// <para/>
		/// This returns a <see cref="LuauType"/> reflecting on the data type, such that a return value of...
		/// <list type="table">
		/// <item>
		/// <term><see cref="LuauType.None"/></term>
		/// <description>Indicates the value is not applicable; it is a table or (light)userdata, but doesn't correspond to a C# type.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Table"/></term>
		/// <description>The value is the static class table for a type.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Userdata"/> or <see cref="LuauType.LightUserdata"/></term>
		/// <description>The value is an instance of a specific type. Light userdata is used for enums, and userdata is used for all other C# types.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>Other</term>
		/// <description>Returns the <see cref="LuauType"/> of the value that was on the stack if it wasn't a table or (light)userdata.</description>
		/// </item>
		/// 
		/// </list>
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public LuauType GetClassValueType(int index) {
			lock (_stateLock) {
				index = ToAbsStackIndex(index);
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

						/*
						PushClassTableForType(typeTag);
						bool isStaticClassTableMatch = RawEqual(-1, index);
						Pop();
						*/

						// Above: Correct, but useless. It basically made sure that the table being passed was the
						// exact empty table used as the proxy when generating C# types.
						// This test is not useful because the metatable is no longer accessible to Luau scripts in any way,
						// so only checking the metatable (as done below) is sufficient to verify the type is valid.

						PushClassMetatableForType(typeTag);
						if (GetMetatable(index)) {
							bool isStaticClassTableMatch = RawEqual(-1, -2);
							Pop(2);

							return isStaticClassTableMatch ? LuauType.Table : LuauType.None;
						} else {
							return LuauType.None;
						}
					}
				} else if (type == LuauType.Userdata) {
					int mtTypeTag = 0;

					if (GetMetatableField(index, "__typetag")) {
						mtTypeTag = (int)ToInteger(-1);
						Pop();

						// Now compare equality.
						GetMetatable(index);
						PushClassMetatableForType(mtTypeTag);
						bool isStaticClassTableMatch = RawEqual(-1, -2);
						Pop(2);

						if (!isStaticClassTableMatch) {
							return LuauType.None;
						}
					} else {
						return LuauType.None;
					}

					// There is more validation to do after the type match check.
					// So first, in the chance that we allow it, check for newproxy(true) uses.
					if (ObjLen(index) != Unsafe.SizeOf<UserdataHandle>()) {
						// The data stored in the userdata is not a UserdataHandle. It's not one of ours.
						return LuauType.None;
					}

					UserdataHandle* handle = (UserdataHandle*)ToUserdata(index);
					if (handle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
						return LuauType.Userdata;
					} else if (handle->type != UserdataType.GCHandle) {
						return LuauType.None;
					}

					GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
					if (!gcHandle.IsAllocated) {
						// Should not be possible.
						return LuauType.None;
					}

					object? reference = gcHandle.Target;
					if (reference == null) {
						// Also should not be possible.
						return LuauType.None;
					}

					Type referenceType = reference.GetType();
					int expectedTag = LuauTypeToIDBinding.GetTagByType(referenceType, true);

					if (mtTypeTag != expectedTag) {
						return LuauType.None;
					}

					// OK!
					return LuauType.Userdata;

				} else if (type == LuauType.LightUserdata) {
					if (GetMetatableField(index, "__typetag")) {
						int typeTag = (int)ToInteger(-1);
						Pop();

						// Light Userdata can't be created by the user ever. With userdata they have newproxy(),
						// but here they have nothing. If the type tag matches, then that's all we need.
						int expectedTag = GetLightUserdataTag(index);
						return typeTag == expectedTag ? LuauType.LightUserdata : LuauType.None;
					}
				}
				return LuauType.None;
			}
		}

		/// <summary>
		/// <strong>DANGER:</strong> This only functions with the C#-assigned userdata types! If you used <see cref="SetupForCSharpInterop"/>,
		/// then you are okay, otherwise this method may have incorrect results.
		/// <para/>
		/// This method observes the table or (light)userdata on the stack at the provided <paramref name="index"/>. For (light)userdatas,
		/// this reads its metatable and other associated data to ensure that it is an authentic instance created by the corresponding C# type's
		/// constructor. For tables, this assumes it is the static type, and verifies that the table reference is exactly identical to the
		/// registered type.
		/// <para/>
		/// Unlike its relative, <see cref="GetClassValueType(int)"/>, this method makes the additional assertion that the type of the data on
		/// the stack must match <paramref name="desiredTypeTag"/>. This test is done first due to being cheaper, making this method slightly faster if
		/// there is intent to filter by type. Whether this is an exact match, or if it allows inherited classes on C# class types, is determined
		/// by the third argument.
		/// <para/>
		/// This returns a <see cref="LuauType"/> reflecting on the data type, such that a return value of...
		/// <list type="table">
		/// <item>
		/// <term><see cref="LuauType.None"/></term>
		/// <description>Indicates the value is a table or (light)userdata, but doesn't correspond to a C# type. It's just a plain table or userdata.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Nil"/></term>
		/// <description>Indicates the value <em>might be</em> a valid type or instance of a type (we do not always check for spoofs in this case), but is not the same as the <paramref name="desiredTypeTag"/>.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Table"/></term>
		/// <description>The value is the static class table for a type.</description>
		/// </item>
		/// 
		/// <item>
		/// <term><see cref="LuauType.Userdata"/> or <see cref="LuauType.LightUserdata"/></term>
		/// <description>The value is an instance of a specific type. Light userdata is used for enums, and userdata is used for all other C# types.</description>
		/// </item>
		/// 
		/// <item>
		/// <term>Other</term>
		/// <description>Returns the <see cref="LuauType"/> of the value that was on the stack if it wasn't a table or (light)userdata.</description>
		/// </item>
		/// </list>
		/// </summary>
		/// <param name="index">The index of the value to check on the Luau stack.</param>
		/// <param name="desiredTypeTag">The correct type ID for this type; if the type of the value on the stack is not this type, this method returns a failure result.</param>
		/// <returns></returns>
		public LuauType GetMatchingClassValueType(int index, int desiredTypeTag, bool allowInheritance) {
			lock (_stateLock) {
				index = ToAbsStackIndex(index);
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

						bool isTagMatch;
						if (allowInheritance) {
							isTagMatch = LuauTypeToIDBinding.IsAssignableTo(typeTag, desiredTypeTag);
						} else {
							isTagMatch = typeTag == desiredTypeTag;
						}
						if (!isTagMatch) {
							return LuauType.Nil;
						}

						/*
						PushClassTableForType(typeTag);
						bool isStaticClassTableMatch = RawEqual(-1, index);
						Pop();
						*/

						// Above: Correct, but useless. It basically made sure that the table being passed was the
						// exact empty table used as the proxy when generating C# types.
						// This test is not useful because the metatable is no longer accessible to Luau scripts in any way,
						// so only checking the metatable (as done below) is sufficient to verify the type is valid.

						PushClassMetatableForType(typeTag);
						if (GetMetatable(index)) {
							bool isStaticClassTableMatch = RawEqual(-1, -2);
							// ^ Used to be &=
							Pop(2);

							return isStaticClassTableMatch ? LuauType.Table : LuauType.None;
						} else {
							return LuauType.None;
						}
					}
				} else if (type == LuauType.Userdata) {
					int mtTypeTag = 0;

					if (GetMetatableField(index, "__typetag")) {
						mtTypeTag = (int)ToInteger(-1);
						Pop();

						bool isTagMatch;
						if (allowInheritance) {
							isTagMatch = LuauTypeToIDBinding.IsAssignableTo(mtTypeTag, desiredTypeTag);
						} else {
							isTagMatch = mtTypeTag == desiredTypeTag;
						}
						if (!isTagMatch) {
							return LuauType.Nil;
						}

						// Now compare equality.
						GetMetatable(index);
						PushClassMetatableForType(mtTypeTag);
						bool isStaticClassTableMatch = RawEqual(-1, -2);
						Pop(2);

						if (!isStaticClassTableMatch) {
							return LuauType.None;
						}
					} else {
						return LuauType.None;
					}

					// There is more validation to do after the type match check.
					// So first, in the chance that we allow it, check for newproxy(true) uses.
					if (ObjLen(index) != Unsafe.SizeOf<UserdataHandle>()) {
						// The data stored in the userdata is not a UserdataHandle. It's not one of ours.
						return LuauType.None;
					}

					UserdataHandle* handle = (UserdataHandle*)ToUserdata(index);
					if (handle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
						return LuauType.Userdata;
					} else if (handle->type != UserdataType.GCHandle) {
						return LuauType.None;
					}

					GCHandle gcHandle = GCHandle.FromIntPtr(handle->value);
					if (!gcHandle.IsAllocated) {
						// Should not be possible.
						return LuauType.None;
					}

					object? reference = gcHandle.Target;
					if (reference == null) {
						// Also should not be possible.
						return LuauType.None;
					}

					Type referenceType = reference.GetType();
					int expectedTag = LuauTypeToIDBinding.GetTagByType(referenceType, true);

					// n.b. this needs to be exact. We read __typetag from the thing on the luau stack.
					// Now we turned the GCHandle's reference into a C# type, and got that type's tag.
					// Because that's the same as the object on the stack, these should be identical.
					// If they are not, it indicates it was a garbage __typetag meta field.
					if (mtTypeTag != expectedTag) {
						return LuauType.None;
					}

					// OK!
					return LuauType.Userdata;

				} else if (type == LuauType.LightUserdata) {
					if (GetMetatableField(index, "__typetag")) {
						int typeTag = (int)ToInteger(-1);
						Pop();

						// Value types can't be inherited in the first place so don't use allowInheritance here.
						if (typeTag != desiredTypeTag) {
							return LuauType.Nil;
						}

						// Light Userdata can't be created by the user ever. With userdata they have newproxy(),
						// but here they have nothing. If the type tag matches, then that's all we need.
						int expectedTag = GetLightUserdataTag(index);
						if (typeTag != expectedTag) {
							return LuauType.None;
						}

						return LuauType.LightUserdata;
					}
				}
				return type;
			}
		}

		#endregion

		#region Debugging

		/// <summary>
		/// Returns the line number of the currently running code at the provided stack depth, 
		/// where 0 is here, and increasing values go up function calls. Typically, you'll want to use
		/// a value of 1 for the <paramref name="stackDepth"/> to get the caller.
		/// </summary>
		/// <param name="stackDepth"></param>
		/// <returns></returns>
		public int GetCurrentLineNumber(int stackDepth) {
			lock (_stateLock) {
				return NativeBindings.xan_getLineNumber(_state, stackDepth);
			}
		}

		/// <summary>
		/// Returns the line number of the currently running code at the provided stack depth, 
		/// where 0 is here, and increasing values go up function calls. Typically, you'll want to use
		/// a value of 1 for the <paramref name="stackDepth"/> to get the caller.
		/// </summary>
		/// <param name="stackDepth">How far down the stack to go to get information.</param>
		/// <param name="what">Used to select what information should be gathered. You should generally gather only what is strictly necessary.</param>
		/// <param name="existing">An existing instance of <see cref="DebugInfo"/> to avoid allocating a new one.</param>
		/// <returns></returns>
		public DebugInfo GetDebugInfo(int stackDepth, DebugInfoKind what, DebugInfo? existing = null) {
			lock (_stateLock) {
				Span<byte> whatBytes = stackalloc byte[7];
				whatBytes.Fill(byte.MaxValue); // Can't use 0, that stops it.
				whatBytes[^1] = 0; // Which, on that note, stop it at the end.

				if (what.HasFlag(DebugInfoKind.FunctionName)) {
					whatBytes[0] = (byte)'n';
				}
				if (what.HasFlag(DebugInfoKind.SourceCodeInfo)) {
					whatBytes[1] = (byte)'s';
				}
				if (what.HasFlag(DebugInfoKind.LineNumber)) {
					whatBytes[2] = (byte)'l';
				}
				if (what.HasFlag(DebugInfoKind.VM)) {
					whatBytes[3] = (byte)'p';
				}
				if (what.HasFlag(DebugInfoKind.Upvalues)) {
					whatBytes[4] = (byte)'u';
				}
				if (what.HasFlag(DebugInfoKind.Arguments)) {
					whatBytes[5] = (byte)'a';
				}

				LuauNativeDebugStruct instance = default;
				existing ??= new DebugInfo();
				NativeBindings.lua_getinfo(_state, stackDepth, whatBytes, &instance);
				existing.FunctionName = Marshal.PtrToStringUTF8((ssize_t)instance.name);
				existing.CurrentCodeKind = Marshal.PtrToStringUTF8((ssize_t)instance.what);
				existing.Source = Marshal.PtrToStringUTF8((ssize_t)instance.source);
				existing.ShortSource = Marshal.PtrToStringUTF8((ssize_t)instance.short_src);
				existing.LineDefined = instance.linedefined;
				existing.CurrentLine = instance.currentline;
				existing.ProtoID = instance.protoid;
				existing.BytecodeID = instance.bytecodeid;
				existing.UpvalueCount = instance.nupvals;
				existing.ParameterCount = instance.nparams;
				existing.IsVarargFunction = instance.isvararg != 0;
				existing.Userdata = instance.userdata;
				existing.StackInformation = Marshal.PtrToStringUTF8((ssize_t)instance.ssbuf);
				return existing;
			}
		}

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
					} else if (IsBoolean(index)) {
						return ToBoolean(index) ? "true" : "false";
					} else if (IsNumber(index)) {
						return ToNumber(index).ToString("R");
					} else if (IsInteger(index)) {
						return ToInteger(index).ToString();
					} else if (IsVector(index)) {
						return ToVector(index).ToString();
					} else if (IsThread(index)) {
						LuauState thread = ToThread(index)!;
						if (thread == CORE_STATE) {
							return "Luau :: CORE STATE";
						} else {
							LuauCustomThreadData threadData = thread.GetThreadData();
							return $"Luau :: {threadData.Name}";
						}
					} else if (IsBuffer(index)) {
						int length = ObjLen(index);
						return $"byte[{length}] @ 0x{((size_t)ToPointer(index)):X16}";
					} else if (IsTable(index)) {
						if (GetMetatableField(index, "__typetag")) {
							int typeTag = (int)ToInteger(-1);
							Pop();
							PushClassMetatableForType(typeTag);
							if (GetMetatable(index)) {
								bool isStaticClassTableMatch = RawEqual(-1, -2);
								Pop(2);
								if (isStaticClassTableMatch) {
									return $"C# Type :: {LuauTypeToIDBinding.GetTypeByTag(typeTag).FullName}";
								}
							}
						}

						return $"table @ 0x{((size_t)ToPointer(index)):X16}";
					} else if (IsFunction(index)) {
						void* ptr = ToPointer(index);
						string? functionName = GetFunctionName(index);
						if (functionName != null && MethodCallAdapter.TryGetFunctionByName(functionName, out MethodCallAdapter.AdaptedMethod? adaptedMethod)) {
							if (adaptedMethod.Original != null) {
								return $"C# Method :: {adaptedMethod.Original.DeclaringType?.FullName ?? "<?>"}::{adaptedMethod.PrettyName} @ 0x{((nint)ptr):X16}";
							} else {
								return $"Synthetic Method :: {adaptedMethod.PrettyName} @ 0x{((size_t)ptr):X16}";
							}
						} else {
							if (ptr == null) {
								return $"Lua Function :: {functionName ?? "<nil, somehow?>"} @  <? ERROR NO ADDRESS ?>";
							} else {
								if (string.IsNullOrWhiteSpace(functionName)) {
									functionName = "<anonymous function>";
								}
								return $"Lua Function :: {functionName} @ 0x{(size_t)ptr:X16}";
							}
						}
					} else if (IsUserdata(index)) {
						void* ptr = ToPointer(index);
						return ToString(index, true) ?? $"userdata @ 0x{(size_t)ptr:X16}";
					} else if (IsLightUserdata(index)) {
						void* ptr = ToPointer(index);
						return ToString(index, true) ?? $"0x{(size_t)ptr:X16}"; // Just the address alone, since that's what light userdata is.
					} else {
						return ToString(index, true) ?? $"<unhandled type {TypeOf(index)}>";
					}
				} finally {
					SetTop(top); // Reset the stack state in case something shits the bed mid-edit.
				}
			}
		}

		/// <summary>
		/// Dumps the actual values of everything on the Luau stack into the Godot log file.
		/// </summary>
		public void DumpStackValues() {
			lock (_stateLock) {
				StringBuilder result = new StringBuilder("DUMPING STACK VALUES:");
				result.AppendLine();
				int top = GetTop();
				for (int i = top; i >= 1; i--) {
					result.Append($"[{i:D4}] ");
					result.AppendLine(ToStringRich(i, false));
				}
				OnLogPrint?.Invoke(this, result.ToString());
			}
		}

		/// <summary>
		/// Dumps the actual values of everything on the Luau stack into the Godot log file.
		/// This avoids <see cref="ToStringRich(int, bool)"/> and instead uses <see cref="ToAny(int)"/>.
		/// </summary>
		public void DumpStackValuesUsingObject() {
			lock (_stateLock) {
				StringBuilder result = new StringBuilder("DUMPING STACK VALUES:");
				result.AppendLine();
				int top = GetTop();
				for (int i = top; i >= 1; i--) {
					result.Append($"[{i:D4}] ");
					result.AppendLine(ToAny(i)?.ToString() ?? "nil");
				}
				OnLogPrint?.Invoke(this, result.ToString());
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

		/// <inheritdoc cref="Error(string)"/>
		public int Error(ReadOnlySpan<char> message) {
			// No locking necessary here (it may deadlock other threads)
			int byteCount = Encoding.UTF8.GetByteCount(message);
			Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
			Encoding.UTF8.GetBytes(message, dest);
			return NativeBindings.luaL_errorL(_state, dest);
		}

		/// <summary>
		/// The same as <see cref="Error"/> but this logs to Godot as well.
		/// </summary>
		/// <param name="message"></param>
		/// <returns></returns>
		public int RichError(string message) {
			// No locking necessary here (it may deadlock other threads)
			void* ptr = NativeBindings.lua_debugtrace(_state);
			string? trace = ptr != null ? Marshal.PtrToStringUTF8((ssize_t)ptr) : null;
			if (trace != null) {
				OnLogError?.Invoke(this, $"[ERROR]: {message}\n{trace}");
			} else {
				OnLogError?.Invoke(this, $"[ERROR]: {message}");
			}
			return Error(message);
		}

		/// <inheritdoc cref="RichError(string)"/>
		public int RichError(ReadOnlySpan<char> message) {
			// No locking necessary here (it may deadlock other threads)
			void* ptr = NativeBindings.lua_debugtrace(_state);
			string? trace = ptr != null ? Marshal.PtrToStringUTF8((ssize_t)ptr) : null;
			if (trace != null) {
				OnLogError?.Invoke(this, $"[ERROR]: {message}\n{trace}");
			} else {
				OnLogError?.Invoke(this, $"[ERROR]: {message}");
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

		/// <summary>
		/// Pushes the environment of the thread or function at the provided <paramref name="index"/> onto the stack.
		/// The environment is where local variables are stored, and is the current scope in Lua code.
		/// <para/>
		/// To access the environment of the currently running C function, use <see cref="PushValue"/> with an argument
		/// of <see cref="LUA_ENVIRONINDEX"/>, not this.
		/// </summary>
		/// <param name="index"></param>
		public void GetFEnv(int index) {
			lock (_stateLock) {
				NativeBindings.lua_getfenv(_state, index);
			}
		}

		/// <summary>
		/// Replaces the environment of the thread or function at the provided <paramref name="index"/>
		/// with that from the table that is at the top of the Luau stack. Pops the value off of the stack.
		/// </summary>
		/// <param name="index"></param>
		public int SetFEnv(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_setfenv(_state, index);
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

		#endregion

		#region C# Methods/IO

		#region Methods

		/// <summary>
		/// A smarter variant of <see cref="PushCFunction(LuauCFunction, string, int)"/> which automatically processes and wraps
		/// an entire C# Delegate. Returns the wrapped function.
		/// <para/>
		/// This method is cached, so if the same delegate reference is passed in, a new C method will not be generated.
		/// </summary>
		/// <param name="method"></param>
		public LuauCFunction PushCSFunction(Delegate method) {
			LuauCFunction cfunc = MethodCallAdapter.GetCFunction(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}


		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public LuauCFunction PushCSFunction(MethodInfo method) {
			LuauCFunction cfunc = MethodCallAdapter.GetCFunction(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public LuauCFunction PushCSFunction(ConstructorInfo method) {
			LuauCFunction cfunc = MethodCallAdapter.GetCFunction(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		#endregion

		#region Read Objects

		/// <summary>
		/// A utility implementation of <see cref="ToObject{T}(int)"/> explicitly made for unmanaged structs, which allows generic type
		/// constraints to be enforced. This code is effectively the same, but only functions with unmanaged userdata types.
		/// <para/>
		/// Returns <see langword="default"/> if the type is not valid.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public T ToObjectUnmanaged<T>(int index) where T : unmanaged {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T), true);
			LuauType type = TypeOf(index);
			if (type != LuauType.Userdata) {
				return default;
			}

			int storedTag = GetUserdataTag(index);
			if (storedTag != tag) {
				//throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
				return default;
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)ToUserdataTagged(index, tag);
				if (handle->type == UserdataType.None) {
					//throw new InvalidOperationException("Invalid object reference.");
					return default;

				} else if (handle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
					void* dataPtr = handle->type == UserdataType.UnmanagedMemory ? (void*)handle->value : &handle->value;
					ReadOnlySpan<byte> memory = new ReadOnlySpan<byte>(dataPtr, sizeof(T));
					return MemoryMarshal.Read<T>(memory);

				} else if (handle->type == UserdataType.GCHandle) {
					//throw new InvalidOperationException("Unexpected mismatch in type (unmanaged memory block was assigned managed GCHandle?)");
					return default;
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		/// <summary>
		/// Reads an (un)managed C# object or struct from a userdata in Luau. If the value is read as nil, this returns <see langword="default"/>.
		/// <para/>
		/// If the type of the userdata at that position in the stack is not <typeparamref name="T"/>, then null is returned.
		/// </summary>
		/// <typeparam name="T"></typeparam>
		/// <param name="index">The location on the stack to read the value from.</param>
		/// <returns></returns>
		public T? ToObject<T>(int index) {
			int tag = LuauTypeToIDBinding.GetTagByType(typeof(T), true);
			LuauType type = TypeOf(index);
			if (type != LuauType.Userdata) {
				return default;
			}

			int storedTag = GetUserdataTag(index);
			if (!LuauTypeToIDBinding.IsAssignableTo(storedTag, tag)) {
				//throw new InvalidOperationException($"The type tag stored at the provided value ({storedTag}, corresponding to {(LuauTypeToIDBinding.GetTypeByTag_NoExcept(storedTag)?.Name ?? "<no known type>")}) is different than the type tag of {typeof(T)} ({tag})");
				return default;
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)ToUserdata(index);
				if (handle->type == UserdataType.None) {
					//throw new InvalidOperationException("Invalid object reference.");
					return default;

				} else if (handle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
					// Get the pointer that handle.value represents...
					void* dataPtr = handle->type == UserdataType.UnmanagedMemory ? (void*)handle->value : &handle->value;
					if (RuntimeHelpers.IsReferenceOrContainsReferences<T>()) {
						throw new InvalidOperationException("Critical internal error: Managed data stored in unmanaged struct?!");
					} else { 
#pragma warning disable CS8500
						T* tPtr = (T*)dataPtr;
						return *tPtr;
#pragma warning restore CS8500
					}

				} else if (handle->type == UserdataType.GCHandle) {
					GCHandle gchandle = GCHandle.FromIntPtr(handle->value);
					if (gchandle.IsAllocated) {
						if (gchandle.Target is not T properInstance) {
							//throw new InvalidOperationException($"Unexpected class mismatch? {gchandle.Target!.GetType()} was stored but {typeof(T)} was extracted.");
							return default;
						}
						return properInstance;
					} else {
						throw new InvalidOperationException("A GCHandle was not allocated?");
						// ^ Needs to stay an exception, this is wrong.
					}
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		/// <summary>
		/// A non-generic variation of <see cref="ToObject{T}(int)"/> which reads the value at the provided stack index and attempts to
		/// convert it into a userdata. Unlike the generic counterpart, this returns an object for any type that is registered.
		/// <para/>
		/// <strong>Danger:</strong> This method even functions for unmanaged userdatas (see <see cref="PushUnmanaged{T}(in T)"/>), however the
		/// boxing and conversion process for this type is <em>very</em> slow. Handle with care.
		/// <para/>
		/// If the object type is not recognized, this will return <see langword="null"/>. You can use <see cref="ToAny(int)"/> to convert 
		/// <em>any</em> Luau type into a managed Object (but note that "unrecognized"/tagless userdatas will be wrapped in <see cref="LuauUnknownUserdataHandle"/>).
		/// </summary>
		/// <param name="index">The index of the value to read on the Luau stack.</param>
		/// <returns></returns>
		public object? ToObject(int index) {
			LuauType type = TypeOf(index);
			if (type != LuauType.Userdata) {
				return default;
			}

			unsafe {
				UserdataHandle* handle = (UserdataHandle*)ToUserdata(index);
				if (handle->type == UserdataType.None) {
					//throw new InvalidOperationException("Invalid object reference.");
					return default;
				} else if (handle->type is UserdataType.UnmanagedMemory or UserdataType.TinyUnmanagedMemory) {
					// Get the pointer that handle.value represents...
					int typeTag = GetUserdataTag(index);
					if (typeTag > 0 && typeTag < LuauTypeToIDBinding.GetTagCount()) {
						Type csType = LuauTypeToIDBinding.GetTypeByTag(typeTag);
						if (csType.IsValueType) {
							void* dataPtr = handle->type == UserdataType.UnmanagedMemory ? ((void*)handle->value) : (&handle->value);
							ReadOnlySpan<byte> memory = new ReadOnlySpan<byte>(dataPtr, UnmanagedHacks.SizeOf(csType));
							return UnmanagedHacks.Read(csType, memory);
						}
					}
					return default;

				} else if (handle->type == UserdataType.GCHandle) {
					GCHandle gchandle = GCHandle.FromIntPtr(handle->value);
					if (gchandle.IsAllocated) {
						return gchandle.Target;
					} else {
						throw new InvalidOperationException("A GCHandle was not allocated?");
						// ^ Needs to stay an exception, this is wrong.
					}
				} else {
					throw new InvalidOperationException("Unexpected nonsense type for UserdataHandle");
				}
			}
		}

		/// <summary>
		/// Reads the value on the Luau stack at the provided index, and if it is an enum of type <typeparamref name="TEnum"/>, will convert
		/// it into that enum type. Returns <see langword="default"/> if unsuccessful.
		/// </summary>
		/// <typeparam name="TEnum"></typeparam>
		/// <param name="index">The index of the value to read on the Luau stack.</param>
		/// <returns></returns>
		public TEnum ToEnum<TEnum>(int index) where TEnum : unmanaged, Enum {
			lock (_stateLock) {
				if (IsLightUserdata(index)) {
					long valueI64 = (long)ToLightUserdata(index);
					switch (sizeof(TEnum)) {
						case 1:
							byte valueI8 = (byte)valueI64;
							return *(TEnum*)(&valueI8);
						case 2:
							ushort valueI16 = (ushort)valueI64;
							return *(TEnum*)(&valueI16);
						case 4:
							uint valueI32 = (uint)valueI64;
							return *(TEnum*)(&valueI32);
						case 8:
							return *(TEnum*)(&valueI64);
						default:
							throw new NotSupportedException("Unexpected enum datatype size. Are you in the future? Only 1, 2, 4, and 8 byte values are supported.");
					}
				}
				return default;
			}
		}

		/// <summary>
		/// Reads the value on the Luau stack at the provided index, and will converts it into a boxed <see cref="Enum"/>. 
		/// Returns <see langword="null"/> if unsuccessful.
		/// <para/>
		/// <strong>Danger:</strong> This method is <em>significantly</em> slower than <see cref="ToEnum{TEnum}(int)"/> with its type parameter.
		/// Avoid using this if you can, in favor of using <see cref="ToEnum{TEnum}(int)"/> instead!
		/// </summary>
		/// <param name="enumType">If declared, this provides a constraint for what type of enum should be returned. Otherwise, this will
		/// arbitrarily box the enum without any type checks, which may result in undesirable behavior.</param>
		/// <param name="index">The index of the value to read on the Luau stack.</param>
		/// <returns></returns>
		public Enum? ToEnum(int index, Type? enumType = null) {
			if (enumType != null && !enumType.IsEnum) throw new ArgumentException("The provided type is not an enum type.", nameof(enumType));
			lock (_stateLock) {
				if (IsLightUserdata(index)) {
					int userdataTag = GetLightUserdataTag(index);
					if (userdataTag <= 0 || userdataTag >= LuauTypeToIDBinding.GetTagCount()) return null;
					
					Type realStoredType = LuauTypeToIDBinding.GetTypeByTag(userdataTag);
					if (!realStoredType.IsEnum) throw new InvalidOperationException($"Internal error: Enum type was not an enum for tag {userdataTag} ({realStoredType.FullName})?!");
					if (enumType != null && realStoredType != enumType) return null;

					long valueI64 = (long)ToLightUserdata(index);
					return (Enum)Convert.ChangeType(valueI64, realStoredType);
				}
				return null;
			}
		}

		/// <summary>
		/// Arbitrarily reads a value from Lua whenever possible. This will make use of this library's types, including
		/// <see cref="LuauFunctionHandle"/>, <see cref="LuauTableHandle"/>, <see cref="LuauUnknownUserdataHandle"/>, 
		/// and <see cref="LuauState"/> (which represents a thread).
		/// <para/>
		/// When an (un)managed but recognized type is read, that type will be returned in boxed form.
		/// Unrecognized userdatas will be returned as <see cref="LuauUnknownUserdataHandle"/>.
		/// </summary>
		/// <param name="index">The index of the value on the Luau stack.</param>
		/// <param name="enumType">If declared, and if the object at <paramref name="index"/> is a light userdata representing an <see cref="Enum"/>,
		/// then this type will be used for conversion to an actual boxed <see cref="Enum"/>. Otherwise, this method will fall back and return a
		/// <see cref="LuauUnknownUserdataHandle"/>.</param>
		public object? ToAny(int index, Type? enumType = null) {
			LuauType dataType = TypeOf(index);
			return dataType switch {
				LuauType.Boolean => ToBoolean(index),
				LuauType.Number => ToNumber(index),
				LuauType.Integer => ToInteger(index),
				LuauType.String => ToString(index),
				LuauType.Vector => ToVector(index),
				LuauType.Userdata => ToObject(index) ?? new LuauUnknownUserdataHandle(this, index),
				LuauType.LightUserdata => (object?)ToEnum(index, enumType) ?? new LuauUnknownUserdataHandle(this, index),
				LuauType.Table => ToTable(index)!,
				LuauType.Function => ToFunction(index)!,
				LuauType.Buffer => ToBuffer(index),
				LuauType.Thread => ToThread(index)!,
				LuauType.Nil => null,
				_ => throw new NotSupportedException($"Luau type {dataType} cannot be represented in C#.")
			};
		}

		#endregion

		#endregion

		#region Core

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
		/// <summary>
		/// Used to increment the reference count of this state, preventing it from being destroyed. Use <see cref="DecrementRefCount"/>
		/// when you are done with it.
		/// <para/>
		/// Only use this if you know exactly what you are doing and know that you need to use it (you probably don't).
		/// </summary>
		public void IncreaseRefCount() {
			lock (_stateLock) {
				GetThreadData_NoLock().InitializeReference();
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

		#endregion

		private class CSharpNamespaceHierarchy {

			public required string name;

			private readonly Dictionary<string, CSharpNamespaceHierarchy> _children = [];

			private readonly Dictionary<string, int> _classRefs = [];

			public IEnumerable<CSharpNamespaceHierarchy> Children => _children.Values;

			public CSharpNamespaceHierarchy GetOrAddChild(string name) {
				if (!_children.TryGetValue(name, out CSharpNamespaceHierarchy? child)) {
					child = new CSharpNamespaceHierarchy {
						name = name
					};
					_children[name] = child;
				}
				return child;
			}
			
			/// <summary>
			/// Given the state and the index to the class on the stack, this creates a reference to it and stores it
			/// internally so that it can be added when <see cref="WriteToTable(LuauState, int)"/> is called.
			/// <para/>
			/// This will automatically find and create child instances to reflect upon the path in the provided full name.
			/// </summary>
			/// <param name="state"></param>
			/// <param name="index"></param>
			/// <returns></returns>
			public int AddClassAtNamespace(LuauState state, int index, string typeFullName) {
				// Don't replace + with anything. I actually want that to be in its name
				// So that way someone has to do: local alias = Name.Space["Type+Inner"]

				string[] parts = typeFullName.Split('.');
				CSharpNamespaceHierarchy current = this;
				for (int i = 0; i < parts.Length - 1; i++) {
					current = current.GetOrAddChild(parts[i]);
				}
				return current.AddClass(state, index, parts[^1]);
			}

			/// <summary>
			/// Given the state and the index to the class on the stack, this creates a reference to it and stores it
			/// internally so that it can be added when <see cref="WriteToTable(LuauState, int)"/> is called.
			/// </summary>
			/// <param name="state"></param>
			/// <param name="index"></param>
			/// <returns></returns>
			public int AddClass(LuauState state, int index, string name) {
				state.EnterLock();
				try {
					state.PushValue(index);
					int @ref = state.Ref();
					_classRefs.Add(name, @ref);
					return @ref;
				} finally {
					state.ExitLock();
				}
			}

			/// <summary>
			/// Writes this namespace to the table by writing each nested table.
			/// <para/>
			/// <strong>THIS IS DESTRUCTIVE.</strong> Once called, this cannot be called again.
			/// </summary>
			/// <param name="state"></param>
			/// <param name="index"></param>
			public void WriteToTable(LuauState state, int index) {
				state.EnterLock();
				try {
					index = state.ToAbsStackIndex(index);
					state.PushValue(index);
					int targetTable = state.GetTop();
					if (!state.IsTable(-1)) {
						throw new InvalidOperationException($"The provided index must reference a table. Got {state.RichTypeNameOf(-1)}.");
					}

					// Special case: The global namespace should add its contents directly to the desired table, not create a new "global" table.
					// Default the read type to Table (to prevent creating a new container) and only change it + read the subtable if it's not global.
					LuauType read = LuauType.Table;
					if (name != "global::") {
						read = state.RawGetField(-1, name);
					} else {
						state.Dup();
					}
					if (read is LuauType.Nil or LuauType.Table) {
						int thisNamespace = state.GetTop();
						bool canFreeze = false;
						if (read == LuauType.Nil) {
							state.Pop(); // Get rid of the nil value

							state.NewDictionary(_children.Count + _classRefs.Count);
							state.Dup();
							state.RawSetField(targetTable, name);
							canFreeze = true;
						}
						foreach (CSharpNamespaceHierarchy child in _children.Values) {
							child.WriteToTable(state, thisNamespace);
						}
						foreach ((string className, int classref) in _classRefs) {
							state.GetRef(classref);
							state.RawSetField(thisNamespace, className);
							state.Unref(classref);
						}
						if (canFreeze) {
							state.SetReadOnly(thisNamespace, true);
						}
						_children.Clear();
						_classRefs.Clear();
						state.Pop();
					} else {
						throw new InvalidOperationException($"Field {name} was {state.TypeNameOf(read)}?");
					}
					state.Pop();
				} finally {
					state.ExitLock();
				}
			}
		}

		/// <summary>
		/// Represents debugging information acquired by <see cref="GetDebugInfo(int, string)"/>.
		/// </summary>
		public class DebugInfo {
			/// <summary>
			/// The name of the current function.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.FunctionName"/>
			/// </summary>
			public string? FunctionName { get; internal set; }

			/// <summary>
			/// The current kind of code running. "Lua", "C", "main", or "tail".
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.SourceCodeInfo"/>
			/// </summary>
			public string? CurrentCodeKind { get; internal set; }

			/// <summary>
			/// The name of the source file.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.SourceCodeInfo"/>
			/// </summary>
			public string? Source { get; internal set; }

			/// <summary>
			/// A truncated version of the source file.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.SourceCodeInfo"/>
			/// </summary>
			public string? ShortSource { get; internal set; }

			/// <summary>
			/// Unknown, document this. Something to do with line numbers?
			/// Line explicitly defined by something?
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.SourceCodeInfo"/>
			/// </summary>
			public int LineDefined { get; internal set; }

			/// <summary>
			/// The line number that the debug information was captured at.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.LineNumber"/>
			/// </summary>
			public int CurrentLine { get; internal set; }

			/// <summary>
			/// Globally unique within the Luau VM, used for closures. This is 0 for C functions.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.VM"/>
			/// </summary>
			public int ProtoID { get; internal set; }

			/// <summary>
			/// The index of the proto within its bytecode module. This is -1 for C functions.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.VM"/>
			/// </summary>
			public int BytecodeID { get; internal set; }

			/// <summary>
			/// The number of available upvalues.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.Upvalues"/>
			/// </summary>
			public byte UpvalueCount { get; internal set; }

			/// <summary>
			/// The number of available function parameters.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.Arguments"/>
			/// </summary>
			public byte ParameterCount { get; internal set; }

			/// <summary>
			/// Whether or not this is a varargs function.
			/// <para/>
			/// <strong>Exposed by:</strong> <see cref="DebugInfoKind.Arguments"/>
			/// </summary>
			public bool IsVarargFunction { get; internal set; }

			/// <summary>
			/// Only valid in code being run by lua_callhook.
			/// </summary>
			public void* Userdata { get; internal set; }

			/// <summary>
			/// The buffer storing the stack source information (stack trace?)
			/// </summary>
			public string? StackInformation { get; internal set; }
		}


		/// <summary>
		/// Used to select what kinds of debugging information is extracted.
		/// </summary>
		public enum DebugInfoKind { 

			/// <summary>
			/// Get no information.
			/// </summary>
			None,
			
			/// <summary>
			/// Acquire the name of the function being executed.
			/// </summary>
			FunctionName = 1 << 0,

			/// <summary>
			/// Acquire information about the source code.
			/// </summary>
			SourceCodeInfo = 1 << 1,

			/// <summary>
			/// Acquire the current line number.
			/// </summary>
			LineNumber = 1 << 2,

			/// <summary>
			/// Acquire information about the internal VM details.
			/// </summary>
			VM = 1 << 3,

			/// <summary>
			/// Acquire information about upvalues.
			/// </summary>
			Upvalues = 1 << 4,

			/// <summary>
			/// Acquire information about the executing function's arguments.
			/// </summary>
			Arguments = 1 << 5
		
		}

	}
}