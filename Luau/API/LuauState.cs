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
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using Luau.API.Access;
using Luau.API.Compiler;
using Luau.API.Debugging;
using Luau.API.Delegates;
using Luau.API.Types;
using Luau.Implementation;
using Luau.Implementation.Metatable;
using Luau.Implementation.Wrapper;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.API {
	using Range = System.Range;
	using unsafe USERDATA_DTOR = delegate* unmanaged<void*, void*, void>;

	/// <summary>
	/// A wrapper around the C++ <c>lua_State</c> object, with several utilities designed to assist in the function of this state with
	/// managed code, as well as tracking the existence of this state and its held references for disposal.
	/// <para/>
	/// For a dedicated instance to represent a .luau file, consider using <see cref="LuauScript"/>
	/// </summary>
	public unsafe sealed partial class LuauState : IDisposable, IEquatable<LuauState> {

		/// <summary>
		/// This is set when Luau is invoking a function in C#. It can be used to acquire the current state invoking the function.
		/// <para/>
		/// <strong>Danger:</strong> Editing the stack during a C# function call will wreak havoc on things. Feel free to use the stack,
		/// but leave it how you found it once you are done!
		/// </summary>
		public static LuauState? Current => _current;

#pragma warning disable CS0649 // It is modified in generated code.
		/// <summary>
		/// The underlying value for <see cref="Current"/>. Should only be set by generated C# caller code.
		/// </summary>
		[ThreadStatic]
		internal static LuauState? _current;
#pragma warning restore CS0649

		/// <summary>
		/// This is the main or "global" Luau state wherein the environment is configured. Due to how this system works, all
		/// <see cref="LuauState"/>s constructed in C# are a child of this state (unless it is one created via <see cref="NewThread(bool)"/>).
		/// <para/>
		/// This can only be accessed once initialization is complete.
		/// </summary>
		/// <remarks>
		/// Disposing of this will fast-fail the current program (forceful immediate crash) because you're not supposed to do that, and I can't
		/// be arsed to write in a contingency for this.
		/// </remarks>
		public static LuauState GlobalState {
			get {
				if (!_isRegistryPrepared) throw new InvalidOperationException("Can only get the global state once Luau has been initialized (see Luau.LuauCSBridge)");
				return GlobalStatePrivate;
			}
		}

		[AllowNull]
		private static LuauState GlobalStatePrivate {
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
		/// Can only be set before anything accesses the <see cref="GlobalState"/>.
		/// <para/>
		/// If <see langword="true"/>, Luau code is allowed access to <c>getfenv()</c> and <c>setfenv()</c>. This allows modifying the
		/// environment of certain functions, but in exchange for this capability, also <strong>disables all library optimizations once any
		/// of these functions are used</strong>, as the integrity of the environment can no longer be guaranteed.
		/// </summary>
		public static bool AllowEnvironmentAccess {
			get;
			set {
				if (_isRegistryPrepared) throw new NotSupportedException($"You must only set {nameof(AllowEnvironmentAccess)} before anything accesses the global state, including the creation of any new states.");
				field = value;
			}
		} = false;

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
		public const int LUA_REFNONE = -1;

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
		/// containing your library name, or a light userdata with the address of a C object in your code (can be coupled with <see cref="RawSetP(int, void*)"/>
		/// and <see cref="RawGetP(int, void*)"/> for increased performance).
		/// <para/>
		/// The integer keys in the registry are used by the reference mechanism, implemented by the auxiliary library, and therefore should not be 
		/// used for other purposes. Always use string or light-userdata keys for guaranteed compatibility.
		/// </summary>
		/// <remarks>
		/// While the registry is universal across all code, it does still exist per <see cref="LuauState"/>. In this system, all states are created as
		/// children of the <see cref="GlobalState"/>, and as such storing something there will allow it to be accessed from all child states.
		/// </remarks>
		public const int LUA_REGISTRYINDEX = -LUA_MAXCSTACK - 2000;

		/// <summary>
		/// Pseudo-Index: Pushing this value to the stack is identical to using <see cref="GetFunctionEnvironment(int)"/> on the currently executing function.
		/// <para/>
		/// The <em>environment</em> is a table which contains all available non-local variables. If a variable cannot be resolved as a local, the
		/// environment is searched next. If it is not found in the environment, the value is considered to be <c>nil</c>. Newly pushed C functions, or newly
		/// declared Lua functions in a script, will inherit the environment of whatever code was executing <em>when they were created</em>. If no environment is set
		/// on a new function, it inherits a reference to the global state (see <see cref="LUA_GLOBALSINDEX"/>) as its environment.
		/// </summary>
		public const int LUA_ENVIRONINDEX = -LUA_MAXCSTACK - 2001;

		/// <summary>
		/// Pseudo-Index: When used as a stack index, this references the global table <c>_G</c>. Note that due to sandboxing this table is actually
		/// unique per <see cref="LuauState"/>. Use <see cref="LUA_REGISTRYINDEX"/> if shared data is required from the C# side.
		/// </summary>
		public const int LUA_GLOBALSINDEX = -LUA_MAXCSTACK - 2002;

		/// <summary>
		/// A lock which prevents multithreaded access to this state.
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
		/// Determines if the state has executed its code completely.
		/// </summary>
		public bool HasExecuted => _hasExecuted;

		private bool _hasExecuted;

		private static bool _isRegistryPrepared = false;

		/// <summary>
		/// Dictates how <c>require</c> works by providing the code that actually resolves cached programs and
		/// finds code from the arbitrary arguments passed in. This can be used to override Luau's default behavior.
		/// <para/>
		/// When set, <c>require()</c> will be overridden with a custom function that uses this instance.
		/// </summary>
		public static LuauRequireBehavior? CustomRequireBehavior {
			get;
			set {
				if (_isRegistryPrepared) {
					throw new InvalidOperationException("This can only be set before initialization, as caches will completely break otherwise.");
				}
				field = value;
			}
		}

		/// <summary>
		/// The <see cref="MemberAccessMarshal"/> instances which are responsible for determining the members that are accessible
		/// to Luau. This cannot be set to <see langword="default"/> (it will be substituted with an empty array, to avoid breaking things).
		/// </summary>
		public static ImmutableArray<MemberAccessMarshal> CSharpMemberAllowance {
			get;
			set {
				if (_isRegistryPrepared) {
					throw new InvalidOperationException("This can only be set before initialization, as caches will completely break otherwise.");
				}
				if (value.IsDefault) {
					field = [MemberAccessMarshal.INTERNAL_MARSHAL];
				} else {
					SortedSet<MemberAccessMarshal> marshals = new SortedSet<MemberAccessMarshal>();
					for (int i = 0; i < value.Length; i++) {
						if (value[i] != MemberAccessMarshal.INTERNAL_MARSHAL) {
							// Don't add the private copy.
							marshals.Add(value[i]);
						}
					}
					MemberAccessMarshal[] result = new MemberAccessMarshal[marshals.Count + 1];
					int idx = 1; // Not 0
					foreach (MemberAccessMarshal instance in marshals) {
						result[idx] = instance;
					}
					marshals.Clear();
					result[0] = MemberAccessMarshal.INTERNAL_MARSHAL; // Always first.
					field = result.ToImmutableArray();
				}
			}
		} = default; // Explicitly set to default to trigger the setter.

#if false
		/// <summary>
		/// When a namespace or type is imported via the built-in <c>import()</c> function, this predicate determines which types are visible
		/// and thus imported to the environment. See also: <see cref="TypeSearchAssemblies"/>
		/// <para/>
		/// If <see langword="null"/>, all types are allowed. By default, this mirrors <see cref="LuauMemberCandidacyByAttribute.ShouldUseType(Type)"/>
		/// </summary>
		/// <remarks>
		/// Note that in general, reducing type visibility on a script that has already executed, or in a script which can be executed by a different
		/// script that has more types visible, is not a good idea. Once you give the user a type, you must assume they will retain a reference to it
		/// even after you don't want them to have it anymore.
		/// </remarks>
		public Predicate<Type>? AllowedTypes { get; set; } = LuauMemberCandidacyByAttribute.Instance.ShouldUseType;

		/// <summary>
		/// Contains the assemblies that types will be acquired from when importing them via the built-in <c>import()</c> function.
		/// The order in which these assemblies are defined also determines which assemblies take precedence if they declare a type at the
		/// same namespace and class name.
		/// <para/>
		/// <strong>DANGER:</strong> <see langword="default"/> indicates to use the parent state's list. <c>[]</c> indicates to use no list.
		/// This difference is very important! Use <see cref="GetTypeSearchAssemblies"/> for convenience.
		/// </summary>
		public ImmutableArray<Assembly> TypeSearchAssemblies { get; set; }

		/// <summary>
		/// Automatically resolves the real <see cref="TypeSearchAssemblies"/> to use depending on the value.
		/// </summary>
		/// <returns></returns>
		public ImmutableArray<Assembly> GetTypeSearchAssemblies() {
			if (TypeSearchAssemblies.IsDefault) {
				LuauState? parent = GetThreadData().Parent;
				if (parent == null || parent == GlobalState) {
					ImmutableArray<Assembly> result = GlobalState.TypeSearchAssemblies;
					if (result.IsDefault) return [];
					return result;
				}
				return parent.GetTypeSearchAssemblies();
			}
			return TypeSearchAssemblies;
		}
		#endif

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
		}


		/// <summary>
		/// Create a new, blank Luau state.
		/// </summary>
		/// <exception cref="InvalidOperationException"></exception>
		public LuauState() {
			if (GlobalStatePrivate == null) {
				_state = NativeBindings.luaL_newstate();
			} else {
				_state = NativeBindings.lua_newthread(GlobalStatePrivate._state);
			}
			if (_state == null) throw new InvalidOperationException("Failed to create a new Lua state.");

			LuauCustomThreadData data = new LuauCustomThreadData();
			GCHandle handle = GCHandle.Alloc(data);
			NativeBindings.lua_setthreaddata(_state, (void*)GCHandle.ToIntPtr(handle));

			data.InitializeReference();
			_stateLock = data.StateLock;

			if (GlobalStatePrivate != null) {
				SandboxThread();
			}
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, intended for use in method calls where
		/// </summary>
		/// <param name="state">The pointer to the <c>PLuaState</c> this represents.</param>
		/// <exception cref="ArgumentNullException">The state is null.</exception>
		/// <exception cref="InvalidOperationException">The state is dead (not running or yielding).</exception>
		public LuauState(void* state) {
			ArgumentNullException.ThrowIfNull(state);
			_state = state;

			LuauCustomThreadData data = GetThreadData_NoLock();
			data.InitializeReference();
			_stateLock = data.StateLock;
		}

		/// <summary>
		/// Create a Luau state from an existing pointer, intended for use in method calls where the state is a native integer
		/// instead of a void pointer.
		/// </summary>
		/// <param name="state">The pointer to the <c>PLuaState</c> this represents.</param>
		/// <exception cref="ArgumentNullException">The state is null.</exception>
		/// <exception cref="InvalidOperationException">The state is dead (not running or yielding).</exception>
		public LuauState(size_t state) : this((void*)state) { }

		/// <summary>
		/// Create a Luau state from an existing pointer, and its parent.
		/// </summary>
		/// <param name="parent">The parent state that owns this one.</param>
		/// <param name="thread">The pointer to the thread as created by Luau.</param>
		private LuauState(LuauState parent, void* thread) {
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

		/// <nodoc/>
		~LuauState() {
			Dispose(false);
		}

		#region C#

		/// <summary>
		/// Called when initializing <see cref="GlobalStatePrivate"/>.
		/// </summary>
		/// <param name="state"></param>
		private static void EarlyEnvironmentSetup(LuauState state) {
			state.PushValue(LUA_GLOBALSINDEX);
			_originalGlobalsTableRef = state.Ref();

			if (AllowEnvironmentAccess) {
				state.PushString("getfenv");
				state.PushCFunctionPtr(&_GetSetFEnvShortCircuit, "getfenv", 1);
				state.SetGlobal("getfenv");

				state.PushString("setfenv");
				state.PushCFunctionPtr(&_GetSetFEnvShortCircuit, "setfenv", 1);
				state.SetGlobal("setfenv");
			}

			state.PushString("Luau: Conservatory Edition");
			state.SetGlobal("_VERSION");

			GCHandle invokePrintEvent = GCHandle.Alloc(static delegate(LuauState state, string message) {
				OnLogPrint?.Invoke(state, message);
			});
			state.PushString("INFO");
			state.PushLightUserdata((void*)GCHandle.ToIntPtr(invokePrintEvent));
			state.PushCFunctionPtr(&_OutputLogCommon, "print", 2);
			state.SetGlobal("print");

			GCHandle invokeWarnEvent = GCHandle.Alloc(static delegate(LuauState state, string message) {
				OnLogWarning?.Invoke(state, message);
			});
			state.PushString("WARN");
			state.PushLightUserdata((void*)GCHandle.ToIntPtr(invokeWarnEvent));
			state.PushCFunctionPtr(&_OutputLogCommon, "warn", 2);
			state.SetGlobal("warn");

			state.GetGlobal("tostring");
			state.SetGlobal("tostringbase");

			state.PushCFunction(static delegate (PLuaState L) {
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

			/*
			state.PushBoolean(false);
			state.PushCFunctionPtr(&_Include, "include", 1);
			state.SetGlobal("include");

			state.PushBoolean(true); // The "true" upvalue indicates to return instead of injecting into the environment.
			state.PushCFunctionPtr(&_Include, "includeAs", 1);
			state.SetGlobal("includeAs");
			*/

			state.PushCFunctionPtr(&_Require, "require (C# Implementation)", 0);
			state.SetGlobal("require");

			state.GetGlobal("require"); // We use this as an upvalue for deferredRequire
			state.PushCFunctionPtr(&_DeferredRequire, "deferredRequire", 1);
			state.SetGlobal("deferredRequire");

			// NativeBindings.xan_setCustomDebugPushError(&PushCustomErrorString);
		}


		/// <summary>
		/// This method is responsible for ensuring the registry values exist for C# type interoperability.
		/// It must be called by the <see cref="LuauCSBridge"/>.
		/// </summary>
		internal static void InitializeCSharpInterop() {
			if (_isRegistryPrepared) throw new InvalidOperationException($"Attempt to call {nameof(InitializeCSharpInterop)} twice.");
			_isRegistryPrepared = true;

			GlobalStatePrivate.EnterLock();
			try {
				CoreMetatableBuilder.MakeMasterMetatable(GlobalStatePrivate);
				int masterMetatable = GlobalStatePrivate.GetTop();

				// Duplicate the metatable twice so we can assign it as the shared userdata metatable:
				GlobalStatePrivate.Dup();
				GlobalStatePrivate.Dup();
				GlobalStatePrivate.SetGlobalSharedUserdataMetatable(LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE);
				GlobalStatePrivate.SetGlobalSharedUserdataMetatable(LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION);

				// Only one is left on the stack. These don't pop:
				GlobalStatePrivate.SetGlobalSharedUserdataDtor(LuauTypeStorage.USERDATA_TAG_CSHARP_INSTANCE, &SharedUserdataDestructor);
				GlobalStatePrivate.SetGlobalSharedUserdataDtor(LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION, &SharedUserdataDestructor);

				// TODO: Store the metatable somewhere? Registry?
				GlobalStatePrivate.Pop();

				GlobalStatePrivate.SandboxCore();
			} finally {
				GlobalStatePrivate.ExitLock();
			}
		}

#if false
		/// <summary>
		/// This method is responsible for ensuring the registry values exist for C# type interoperability.
		/// It must be called by the <see cref="LuauCSBridge"/>.
		/// </summary>
		internal static void InitializeCSharpInterop() {
			if (_isRegistryPrepared) throw new InvalidOperationException($"Attempt to call {nameof(InitializeCSharpInterop)} twice.");
			_isRegistryPrepared = true;

			int tagCount = LuauTypeToIDBinding.GetTagCount();

			// PHASE 1: REGISTER ALL EXPOSED C# TYPES:
			LuauType readType = GlobalStatePrivate.RawGetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			if (readType == LuauType.Nil) {
				GlobalStatePrivate.Pop();
				GlobalStatePrivate.NewArray(tagCount);
				int storageTable = GlobalStatePrivate.GetTop();

				// Do this with multiple threads. It makes a huge difference in performance to build them like this.
				List<(string, MethodCallAdapter.AdaptedMethod)>[] pendingMethods = new List<(string, MethodCallAdapter.AdaptedMethod)>[tagCount];
				ParallelOptions options = new ParallelOptions {
#if GENERATE_DEBUGGING_ASSEMBLY
					MaxDegreeOfParallelism = 1 // Can't be multithreaded.
#else
					MaxDegreeOfParallelism = int.Max(1, System.Environment.ProcessorCount >>> 1)
#endif
				};
				Parallel.For(1, tagCount, options, delegate (int tag) {
					Type owner = LuauTypeToIDBinding.GetTypeByTag(tag);
					pendingMethods[tag] = MethodCallAdapter.GetAllMembers(owner, MetatableBuilder._lookup[tag]);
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
					MetatableBuilder.CreateMetatable(GlobalStatePrivate, owner, tag, pendingMethods[tag]);

					// Put the metatable into the storage registry that contains all metatables.
					GlobalStatePrivate.Dup();
					GlobalStatePrivate.RawSetI(storageTable, tag);

					// Below: Makes no stack difference. This basically finds (or creates) "Type.Full.Namespace" in the globalNS
					// and registers the type we are currently generating into its pending types buffer.
					globalNS.AddClassAtNamespace(GlobalStatePrivate, -1, owner.FullName!);

					if (GlobalStatePrivate.GetMetatable(-1)) {
						// And now set the metatable.
						GlobalStatePrivate.SetGlobalSharedUserdataMetatable(tag); // Pops
						GlobalStatePrivate.SetGlobalSharedUserdataDtor(tag, &SharedUserdataDestructor);
						GlobalStatePrivate.Pop();
					} else {
						throw new InvalidOperationException("Unexpectedly missing metatable from global type?");
					}
				}

				// Now that every type has been generated and is ready, we need to actually put the namespace hierarchy into the global scope.
				// Also assemble a list of valid names, which is used by the using() built-in method added up above in EarlyEnvironmentSetup
				GlobalStatePrivate.NewTable();
				foreach (CSharpNamespaceHierarchy topLevelNamespace in globalNS.Children) {
					GlobalStatePrivate.PushBoolean(true);
					GlobalStatePrivate.RawSetField(-2, topLevelNamespace.name); // ++first, since we start at 1.
				}
				GlobalStatePrivate.SetTableReadOnly(-1, true);
				GlobalStatePrivate.RawSetField(LUA_REGISTRYINDEX, REGISTRY_VALID_ROOT_NS_NAME);

				// Write the namespace hierarchy:
				globalNS.WriteToTable(GlobalStatePrivate, LUA_GLOBALSINDEX);

				// Nullify this array so it can be collected.
				pendingMethods = null!;

				// And commit it.
				GlobalStatePrivate.SetTableReadOnly(storageTable, true);
				GlobalStatePrivate.RawSetField(LUA_REGISTRYINDEX, REGISTRY_TYPE_CACHE_NAME);
			}

			// PHASE 2: REGISTER ALL EXPOSED C# ENUM CONSTANTS:
			readType = GlobalStatePrivate.RawGetField(LUA_REGISTRYINDEX, REGISTRY_ENUM_CACHE_NAME);
			if (readType == LuauType.Nil) {
				GlobalStatePrivate.Pop();
				GlobalStatePrivate.NewArray(128); // Kind of arbitrary.
				int storageTable = GlobalStatePrivate.GetTop();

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
					GlobalStatePrivate.SetGlobalLightUserdataName(tag, type.Name);

					// Make a container array of length 2. [1] will be the names, and [2] will be the values
					GlobalStatePrivate.NewArray(2);
					int thisEnumStorage = GlobalStatePrivate.GetTop();

					// Make names array.
					GlobalStatePrivate.NewArray(names.Length);
					int valuesStorage = GlobalStatePrivate.GetTop();

					// Make values array (names.Length is values.Length).
					GlobalStatePrivate.NewArray(names.Length);
					int namesStorage = GlobalStatePrivate.GetTop();

					for (int i = 0; i < names.Length; i++) {
						GlobalStatePrivate.PushString(names[i]);
						GlobalStatePrivate.RawSetI(namesStorage, i + 1);

						object value = values.GetValue(i)!;
						long value64;
						if (doUnsignedFirst) {
							// If we don't unbox as ulong, it defaults to a checked cast which fails, even if unchecked (???)
							value64 = unchecked((long)(ulong)Convert.ChangeType(value, typeof(ulong))!);
						} else {
							value64 = unchecked((long)Convert.ChangeType(value, typeof(long))!);
						}

						GlobalStatePrivate.PushLightUserdataTagged((void*)value64, tag);
						GlobalStatePrivate.GetGlobalSharedUserdataMetatable(tag);
						GlobalStatePrivate.SetMetatable(-2);
						GlobalStatePrivate.RawSetI(valuesStorage, i + 1);
					}

					GlobalStatePrivate.SetTableReadOnly(namesStorage, true);
					GlobalStatePrivate.RawSetI(thisEnumStorage, 1); // pops namesStorage

					GlobalStatePrivate.SetTableReadOnly(valuesStorage, true);
					GlobalStatePrivate.RawSetI(thisEnumStorage, 2); // pops valuesStorage

					GlobalStatePrivate.SetTableReadOnly(thisEnumStorage, true);
					GlobalStatePrivate.RawSetI(storageTable, tag); // pops thisEnumStorage
				}

				GlobalStatePrivate.SetTableReadOnly(storageTable, true);
				GlobalStatePrivate.RawSetField(LUA_REGISTRYINDEX, REGISTRY_ENUM_CACHE_NAME);
			}

			GlobalStatePrivate.SandboxCore();
		}

		/// <summary>
		/// Pushes an array representing the names and values of the enum associated with the provided <paramref name="tag"/>.
		/// This array is nested, such that <c>this[1]</c> is an array of every name in order, and <c>this[2]</c> is an array
		/// of every corresponding value in order. The two are in sync, so <c>this[1][n]</c> stores the name of the value stored in <c>this[2][n]</c>.
		/// <para/>
		/// Pushes nil if the tag is not valid, or is not an enum.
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
#endif
		#endregion

		#region Preparation

		/// <summary>
		/// Compiles source code in string form into a byte array. Think <c>loadstring</c>.
		/// </summary>
		/// <param name="sourceCode">The Luau source to compile.</param>
		/// <param name="options">Options which change how the compiler behaves. Optional. If <see langword="null"/>, the options are the same as the defaults.</param>
		/// <returns></returns>
		/// <exception cref="InvalidProgramException">Compilation fails due to the internal engine failing.</exception>
		public static ImmutableArray<byte> Compile(string sourceCode, CompilerOptions? options = null) {
			LuaCompileOptions compilerOptions; // It's really important that this is declared here, not inside the if statement.
			LuaCompileOptions* compilerOptionsPtr = null;
			if (options != null) {
				compilerOptions = options.ToCompileOptions();
				compilerOptionsPtr = &compilerOptions;
			}

			void* bytecode = NativeBindings.luau_compile(sourceCode, (size_t)Encoding.UTF8.GetByteCount(sourceCode), compilerOptionsPtr, out size_t programSize);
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
		/// A combination of <see cref="Compile"/> and <see cref="Load"/>.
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
		/// <param name="options">Optional parameters which change how the compiler functions.</param>
		/// <returns></returns>
		/// <exception cref="InvalidProgramException">Compilation fails due to the internal engine failing.</exception>
		/// <exception cref="InvalidOperationException">This is called after code has been loaded already.</exception>
		public LuauStatus CompileAndLoad(string programName, string sourceCode, CompilerOptions? options = null) {
			lock (_stateLock) {
				LuaCompileOptions compilerOptions; // It's really important that this is declared here, not inside the if statement.
				LuaCompileOptions* compilerOptionsPtr = null;
				if (options != null) {
					compilerOptions = options.ToCompileOptions();
					compilerOptionsPtr = &compilerOptions;
				}

				void* bytecode = NativeBindings.luau_compile(sourceCode, (size_t)Encoding.UTF8.GetByteCount(sourceCode), compilerOptionsPtr, out size_t programSize);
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

		#region Configuration and Sandboxing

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
		/// This should only really be used on <see cref="GlobalStatePrivate"/>.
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
						SetTableReadOnly(-1, true);
					}
					Pop(1);
				}

				// Prevent string smuggling
				// This is a common trick used as a workaround to global states being sandboxed.
				// Since string can have a metatable, people found out you can just shove data into that metatable and bam, free globals table
				// since there's only one string metatable in existence.
				PushString(string.Empty);
				if (GetMetatable(-1)) {
					SetTableReadOnly(-1, true);
					Pop(2);
				} else {
					Pop();
				}

				// This is under fflag but I'll do it anyway. Same thing as string up above.
				PushVector(Vector4.Zero);
				if (GetMetatable(-1)) {
					SetTableReadOnly(-1, true);
					Pop(2);
				} else {
					Pop();
				}

				// And finally, hardlock globals and tell Luau it's safe to make assumptions about it.
				SetTableReadOnly(LUA_GLOBALSINDEX, true);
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
				if (!GetTableReadOnly(LUA_GLOBALSINDEX)) {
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

				SetTableReadOnly(metatable, true);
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
		public void Call(int argumentCount, int returnValueCount = LUA_MULTRET) {
			lock (_stateLock) {
				NativeBindings.lua_call(_state, argumentCount, returnValueCount);
			}
		}

		/// <summary>
		/// To call a function you must use the following protocol: first, the function to be called is pushed onto the stack; then, the arguments 
		/// to the function are pushed in direct order; that is, the first argument is pushed first. Finally you call <see cref="PCall(int, int)"/>; 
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
		/// <param name="argumentCount">The number of arguments to pop off of the stack and send to the function.</param>
		/// <param name="returnValueCount">The amount of return values to push onto the stack, or <see cref="LUA_MULTRET"/> to push all of them.</param>
		/// <param name="catchCallback">This callback is invoked in the context of the method that raised the error, such that the stack is still in-tact (meaning you can use <see cref="DebugTrace"/> to get the real trace of the error itself). The error message is still at the top of the stack like usual. Popping it off of the stack is optional.</param>
		public LuauStatus PCall(int argumentCount, int returnValueCount, Action<LuauState>? catchCallback) {
			lock (_stateLock) {
				// At this point the stack has [function, arg1, arg2, ..., argN]
				int errfuncSlot = GetTop() - (argumentCount + 1);
				if (catchCallback != null) {
					GCHandle handle = GCHandle.Alloc(catchCallback);
					NativeBindings.lua_pushlightuserdatatagged(_state, (void*)GCHandle.ToIntPtr(handle), 0);
					NativeBindings.lua_pushcclosurek(
						_state,
						static delegate (PLuaState L) {
							using LuauState state = new LuauState(L);
							GCHandle handle = GCHandle.FromIntPtr(state.ToLightUserdataSafe(UpvalueIndex(1)));
							try {
								Action<LuauState> catchCallback = (Action<LuauState>)handle.Target!;
								catchCallback(state);
							} finally {
								handle.Free();
							}
							return 0;
						},
						"errfunc",
						1,
						null
					);

					NativeBindings.lua_insert(_state, errfuncSlot); // Insert on the slot for the function, which pushes everything else up.
				}
				LuauStatus result = (LuauStatus)NativeBindings.lua_pcall(_state, argumentCount, returnValueCount, catchCallback != null ? errfuncSlot : 0);
				if (catchCallback != null) {
					NativeBindings.lua_remove(_state, errfuncSlot); // Remove it now that we are done with it.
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
			string? errorMessageL = null;
			string? debugTraceL = null;
			LuauStatus result = PCall(argumentCount, returnValueCount, delegate (LuauState state) {
				errorMessageL = state.ToString(-1);
				debugTraceL = state.DebugTrace();
				if (errorMessageL != null) {
					errorMessageL = errorMessageL.Trim();
				}
				const string nameToTrim = "[C] function errfunc";
				if (debugTraceL != null && debugTraceL.Length >= nameToTrim.Length) {
					debugTraceL = debugTraceL[nameToTrim.Length..].Trim();
				}
			}); 
			errorMessage = errorMessageL;
			debugTrace = debugTraceL;
			return result;
		}

		#endregion

		#region Creation of Data

		/// <summary>
		/// Creates a new empty table and pushes it onto the stack. It is equivalent to <c>lua_createtable(L, 0, 0)</c>. 
		/// <para/>
		/// <strong>For performance:</strong> Consider <see cref="NewArray"/>, <see cref="NewDictionary"/>, or <see cref="NewTable(int, int)"/>.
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
		/// The same as <see cref="NewUserdataTagged(nuint, int)"/>, but this permits passing a destructor callback.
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

		/// <inheritdoc cref="NewUserdataTagged(size_t, int)"/>
		public T* NewUserdataTagged<T>(int typeTag) where T : unmanaged {
			lock (_stateLock) {
				return (T*)NativeBindings.lua_newuserdatatagged(_state, (size_t)sizeof(T), typeTag);
			}
		}

		/// <inheritdoc cref="NewUserdataTaggedWithMetatable(size_t, int)"/>
		public T* NewUserdataTaggedWithMetatable<T>(int typeTag) where T : unmanaged {
			lock (_stateLock) {
				return (T*)NativeBindings.lua_newuserdatataggedwithmetatable(_state, (size_t)sizeof(T), typeTag);
			}
		}

		/// <inheritdoc cref="NewUserdataWithDestructor(size_t, USERDATA_DTOR)"/>
		public T* NewUserdataWithDestructor<T>(USERDATA_DTOR destructor) where T : unmanaged {
			lock (_stateLock) {
				return (T*)NativeBindings.lua_newuserdatadtor(_state, (size_t)sizeof(T), destructor);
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
		public string? GetGlobalLightUserdataName(int typeTag) {
			lock (_stateLock) {
				return NativeBindings.lua_getlightuserdataname(_state, typeTag);
			}
		}

		/// <summary>
		/// Creates a duplicate of the Lua function at the provided stack <paramref name="index"/>, and pushes the clone onto the top of the stack. 
		/// This does not work on C functions. Note that the Lua function is given the globals table for its environment, rather than a copy of the
		/// environment the original Lua function had.
		/// </summary>
		/// <param name="index"></param>
		public void CloneLuaFunction(int index) {
			lock (_stateLock) {
				NativeBindings.lua_clonefunction(_state, index);
			}
		}

		/*
		/// <summary>
		/// A custom function which is able to clone both Lua functions and C functions. The function at the provided <paramref name="index"/> on the
		/// stack will be duplicated, and its environment reset to <see cref="LUA_GLOBALSINDEX"/>.
		/// </summary>
		/// <param name="index"></param>
		public void CloneFunction(int index) {
			lock (_stateLock) {
				
			}
		}
		*/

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
		/// Pushes the provided <paramref name="thread"/> onto the stack.
		/// Returns <see langword="true"/> if the thread that was pushed is the main thread.
		/// </summary>
		/// <param name="thread"></param>
		/// <returns></returns>
		public bool PushThread(LuauState thread) {
			lock (_stateLock) {
				return NativeBindings.lua_pushthread(thread._state) == 1;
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
		/// Pushes the provided <see cref="StrongFunctionReference"/>'s represented function onto this stack.
		/// This is the same as calling <see cref="StrongFunctionReference.PushToStack(LuauState?)"/> with this state
		/// as its argument.
		/// <para/>
		/// <strong>Behavioral notice:</strong> This does <em>not</em> behave like <see cref="LuauState.PushCFunction(LuauCFunction, string, int)"/>;
		/// namely, this does not allocate a new Lua function, and instead pushes it by reference. Notably, this means the environment of the function is not
		/// altered or changed.
		/// </summary>
		/// <param name="function">The function to push to the stack.</param>
		public void PushFunctionRef(StrongFunctionReference function) => function.PushToStack(this);

		/// <summary>
		/// Pushes the provided <see cref="StrongTableReference"/>'s represented table onto this stack.
		/// This is the same as calling <see cref="StrongTableReference.PushToStack(LuauState?)"/> with this state
		/// as its argument.
		/// </summary>
		/// <param name="table">The table to push to the stack.</param>
		public void PushTable(StrongTableReference table) => table.PushToStack(this);

		#endregion

		#region Custom

		/// <summary>
		/// Attempts to push this current state onto the stack. 
		/// Returns <see langword="true"/> if this is the main Luau thread.
		/// </summary>
		/// <returns></returns>
		public bool PushThis() {
			lock (_stateLock) {
				return NativeBindings.lua_pushthread(_state) == 1;
			}
		}

		/// <summary>
		/// Pushes the parent function, which called the current running function, onto the stack.
		/// </summary>
		/// <returns></returns>
		public void PushExecutor() {
			lock (_stateLock) {
				PushValue(-GetTop() - 2);
			}
		}

		/// <summary>
		/// Pushes the current running function onto the stack.
		/// </summary>
		public void PushExecuting() {
			lock (_stateLock) {
				PushValue(-GetTop() - 1);
			}
		}

		#endregion

		#endregion

		#region GC Interaction

		/// <summary>
		/// Pins and returns a reference number for the object at the top of the stack, and pops it off of the stack. This is the Luau equivalent to <see cref="GCHandle.Alloc(object?)"/> 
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
		/// Returns the provided stack <paramref name="index"/> as an absolute index. Passing in a value greater 
		/// than zero, or equal to a pseudo-index, will return the same value that was input, due to already being 
		/// absolute. Passing in zero or a negative value (which is relative to the top of the stack) will return 
		/// the equivalent positive value, given the current height of the stack.
		/// </summary>
		/// <param name="index">The index to make absolute.</param>
		/// <returns></returns>
		public int AbsoluteIndex(int index) {
			int top = GetTop();
			if (index > 0 || index <= LUA_REGISTRYINDEX) {
				return index;
			} else if (index < -top) {
				throw new ArgumentOutOfRangeException(nameof(index), "The provided index is beneath the bottom of the stack.");
			}
			return GetTop() + index + 1;
		}

		/// <summary>
		/// Returns the provided <paramref name="upvalue"/> ordinal as a stack pseudo-index. This index can be used
		/// to read the upvalue and interact with it.
		/// </summary>
		/// <param name="upvalue">The ordinal index of the upvalue, starting from 1 for the first upvalue.</param>
		/// <returns></returns>
		/// <exception cref="ArgumentOutOfRangeException">The upvalue is negative or zero.</exception>
		public static int UpvalueIndex(int upvalue) {
			ArgumentOutOfRangeException.ThrowIfNegativeOrZero(upvalue);
			return LUA_GLOBALSINDEX - upvalue;
		}

		/// <summary>
		/// Returns <see langword="true"/> if the provided <paramref name="index"/> is a pseudo-index or corresponds
		/// to an upvalue.
		/// </summary>
		/// <param name="index">The index to check.</param>
		/// <returns></returns>
		public static bool IsPseudoIndex(int index) {
			return index <= LUA_REGISTRYINDEX;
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
		/// Likewise, this is short circuited to being a single call to <see cref="Replace"/> if <paramref name="indexA"/> or 
		/// <paramref name="indexB"/> are -1 (indicating one of the values to swap is at the top of the stack).
		/// </summary>
		/// <param name="indexA">The index of the element on the stack to swap with the item at <paramref name="indexB"/>.</param>
		/// <param name="indexB">The index of the element on the stack to swap with the item at <paramref name="indexA"/>.</param>
		/// <exception cref="LuauStatusException">The stack has overflowed attempting to perform the swap.</exception>
		public void Swap(int indexA, int indexB) {
			lock (_stateLock) {
				int top = GetTop();
				int a = AbsoluteIndex(indexA);
				int b = AbsoluteIndex(indexB);
				if (a > top) {
					throw new ArgumentOutOfRangeException(nameof(indexA), "The first index points to a value beyond the bounds of the stack.");
				} else if (b > top) {
					throw new ArgumentOutOfRangeException(nameof(indexB), "The second index points to a value beyond the bounds of the stack.");
				}
				if (a == b) return;

				if (a == top) {
					Replace(indexB);
				} else if (b == top) {
					Replace(indexA);
				} else {
					if (!CheckStack(2)) {
						throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary number of stack slots for the swap operation.", null);
					}

					// n.b. using Insert is not a fast path because it requires shifting the stack. This does not.
					PushValue(a);
					PushValue(b);
					Replace(a);
					Replace(b);
				}
			}
		}

		/// <summary>
		/// Exchange values between different threads <em>of the same global state</em>. 
		/// This function pops <paramref name="numberOfStackElements"/> values from this state's stack, 
		/// and pushes them onto the stack of the <paramref name="destination"/> state.
		/// <para/>
		/// This locks both this state and the destination state.
		/// </summary>
		/// <remarks>
		/// By default, all <see cref="LuauState"/>s are created under <see cref="GlobalState"/>, so all top level scripts
		/// can transfer values amongst themselves. However, pay attention to any hierarchies!
		/// </remarks>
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
		/// Copy values between different threads <em>of the same global state</em>.
		/// Copies the value at <paramref name="index"/> in this state, and pushes it to the top of the 
		/// <paramref name="destination"/> state's stack.
		/// <para/>
		/// This is effectively the same as <see cref="PushValue(int)"/>, but pushes onto the other state.
		/// <para/>
		/// If you need to move more than one value, consider pushing all values onto the top of this state's stack and
		/// then using <see cref="XMove"/> instead, which will perform significantly better.
		/// </summary>
		/// <remarks>
		/// By default, all <see cref="LuauState"/>s are created under <see cref="GlobalState"/>, so all top level scripts
		/// can transfer values amongst themselves. However, pay attention to any hierarchies!
		/// </remarks>
		/// <param name="destination">The state which will receive values from this state's stack.</param>
		/// <param name="index">The index of the value on this state's stack to push onto the other state's stack.</param>
		public void XCopy(LuauState destination, int index) {
			lock (_stateLock) {
				if (IsNoValue(index)) throw new ArgumentOutOfRangeException(nameof(index), $"Cannot copy a value that does not exist (stack index {index} is beyond the bounds of this stack).");

				PushValue(index);
				if (destination == this) return; // All we needed to do was the above.

				// Otherwise, we do need to complete the move.
				destination.EnterLock();
				try {
					NativeBindings.lua_xmove(_state, destination._state, 1);
				} finally {
					destination.ExitLock();
				}
			}
		}

		/// <summary>
		/// Swap values between different threads <em>of the same global state</em>. This functions like <see cref="Swap"/>,
		/// but it also swaps between two states.
		/// <para/>
		/// This locks both this state and the destination state.
		/// </summary>
		/// <remarks>
		/// By default, all <see cref="LuauState"/>s are created under <see cref="GlobalState"/>, so all top level scripts
		/// can transfer values amongst themselves. However, pay attention to any hierarchies!
		/// </remarks>
		/// <param name="other">The state which will swap values with this state.</param>
		/// <param name="selfIndex">The index of the value on this state's stack to move to <paramref name="otherIndex"/> in the <paramref name="other"/> stack.</param>
		/// <param name="otherIndex">The index of the value on the <paramref name="other"/> stack to move to <paramref name="selfIndex"/> in the this state's stack.</param>
		public void XSwap(LuauState other, int selfIndex, int otherIndex) {
			lock (_stateLock) {
				other.EnterLock();
				try {
					if (other == this) {
						Swap(selfIndex, otherIndex);
						return;
					} else if (IsNoValue(selfIndex)) {
						throw new ArgumentOutOfRangeException(nameof(selfIndex), $"Cannot copy a value that does not exist (stack index {selfIndex} is beyond the bounds of this stack).");
					} else if (other.IsNoValue(otherIndex)) {
						throw new ArgumentOutOfRangeException(nameof(otherIndex), $"Cannot copy a value to a location that does not exist (stack index {otherIndex} is beyond the bounds of the other stack).");
					}
					if (!CheckStack(2) || !other.CheckStack(2)) {
						throw new LuauStatusException(LuauStatus.ErrorAllocFailed, "Unable to allocate the necessary number of stack slots for the swap operation.", null);
					}
					selfIndex = this.AbsoluteIndex(selfIndex);
					otherIndex = other.AbsoluteIndex(otherIndex);

					this.PushValue(selfIndex);
					this.XMove(other, 1);
					other.PushValue(otherIndex);
					other.XMove(this, 1);
					this.Replace(selfIndex);
					other.Replace(otherIndex);
				} finally {
					other.ExitLock();
				}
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

		#region Table (Raw) Get/Set, Clone, Clear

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
		/// <param name="name">The name of the field to get.</param>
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
		/// <param name="name">The name of the field to set.</param>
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
		/// This function is optimized for light-userdata or function keys; see <see cref="ToPointer(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public LuauType RawGetP(int index, void* obj) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetptagged(_state, index, obj, 0);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for light-userdata or function keys; see <see cref="ToPointer(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public void RawSetP(int index, void* obj) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetptagged(_state, index, obj, 0);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for light-userdata keys, and accepts a type tag.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		/// <param name="tag">The type tag for the light userdata at this pointer.</param>
		public LuauType RawGetPTagged(int index, void* obj, int tag) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetptagged(_state, index, obj, tag);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for light-userdata or function keys; see <see cref="ToPointer(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		/// <param name="tag">The type tag for the light userdata at this pointer.</param>
		public void RawSetPTagged(int index, void* obj, int tag) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetptagged(_state, index, obj, tag);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for light-userdata or function keys; see <see cref="ToPointerSafe(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public LuauType RawGetPSafe(int index, ssize_t obj) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetptagged(_state, index, (void*)obj, 0);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for light-userdata or function keys; see <see cref="ToPointerSafe(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		public void RawSetPSafe(int index, ssize_t obj) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetptagged(_state, index, (void*)obj, 0);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>]</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack.
		/// This function pushes the value stored in the table onto the stack. This also returns the type of the value that was read.
		/// <para/>
		/// This function is optimized for light-userdata keys; see <see cref="ToPointerSafe(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__index</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		/// <param name="tag">The type tag for the light userdata at this pointer.</param>
		public LuauType RawGetPTaggedSafe(int index, ssize_t obj, int tag) {
			lock (_stateLock) {
				return (LuauType)NativeBindings.lua_rawgetptagged(_state, index, (void*)obj, tag);
			}
		}

		/// <summary>
		/// Does the equivalent to <c>t[<paramref name="obj"/>] = v</c>, where <c>t</c> is the value at the given <paramref name="index"/> on the stack, 
		/// and <c>v</c> is the value at the top of the stack. This function pops the value from the stack.
		/// <para/>
		/// This function is optimized for light-userdata keys; see <see cref="ToPointerSafe(int)"/>. Use it when the key is known ahead of time.
		/// <para/>
		/// This <strong>does not</strong> invoke metamethods, bypassing <c>__newindex</c>.
		/// </summary>
		/// <param name="index"></param>
		/// <param name="obj"></param>
		/// <param name="tag">The type tag for the light userdata at this pointer.</param>
		public void RawSetPTaggedSafe(int index, ssize_t obj, int tag) {
			lock (_stateLock) {
				NativeBindings.lua_rawsetptagged(_state, index, (void*)obj, tag);
			}
		}

		#endregion

		#region Read-Only

		/// <summary>
		/// Sets the table at the provided stack <paramref name="index"/> to be immutable (or not immutable). 
		/// This is not a recursive operation.
		/// </summary>
		/// <param name="index">The index of the table to modify on the stack.</param>
		/// <param name="isReadOnly">If <see langword="true"/>, make the table read-only. Otherwise, make it mutable.</param>
		public void SetTableReadOnly(int index, bool isReadOnly) {
			lock (_stateLock) {
				NativeBindings.lua_setreadonly(_state, index, isReadOnly ? 1 : 0);
			}
		}

		/// <summary>
		/// Returns whether the table at the provided <paramref name="index"/> on the stack is readonly.
		/// </summary>
		/// <param name="index">The index of the table to read on the stack.</param>
		public bool GetTableReadOnly(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_getreadonly(_state, index) != 0;
			}
		}

		#endregion

		#region Clone, Clear

		/// <summary>
		/// Creates a shallow copy of the table at the provided stack <paramref name="index"/>, and pushes the clone onto the top of the stack. 
		/// The copy is never read-only and so it can be used to get a mutable copy of an existing table.
		/// </summary>
		/// <param name="index"></param>
		public void CloneTable(int index) {
			lock (_stateLock) {
				NativeBindings.lua_clonetable(_state, index);
			}
		}

		/// <summary>
		/// Erases the contents of the table at the provided stack <paramref name="index"/>, or raises an error if the table is read-only.
		/// </summary>
		/// <param name="index"></param>
		public void ClearTable(int index) {
			lock (_stateLock) {
				NativeBindings.lua_cleartable(_state, index);
			}
		}

		#endregion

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
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is no value.
		/// This indicates the stack index is out of range.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNoValue(int index) => TypeOf(index) == LuauType.None;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a nil value.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNil(int index) => TypeOf(index) == LuauType.Nil;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a string.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsString(int index) => TypeOf(index) == LuauType.String;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a number.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNumber(int index) => TypeOf(index) == LuauType.Number;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is <em>exactly</em> an integer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsInteger(int index) => TypeOf(index) == LuauType.Integer;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a number or integer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsNumberOrInteger(int index) => TypeOf(index) is LuauType.Number or LuauType.Integer;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is <em>exactly</em> a boolean.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsBoolean(int index) => TypeOf(index) == LuauType.Boolean;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsFunction(int index) => TypeOf(index) == LuauType.Function;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is specifically a C function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsCFunction(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_iscfunction(_state, index) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is specifically a Lua function.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		public bool IsLFunction(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_isLfunction(_state, index) != 0;
			}
		}

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a thread.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsThread(int index) => TypeOf(index) == LuauType.Thread;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a byte buffer.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsBuffer(int index) => TypeOf(index) == LuauType.Buffer;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a 4D vector.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsVector(int index) => TypeOf(index) == LuauType.Vector;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a light userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsLightUserdata(int index) => TypeOf(index) == LuauType.LightUserdata;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a full userdata.
		/// </summary>
		/// <param name="index">The index of the element on the stack to get the type of.</param>
		/// <returns></returns>
		[MethodImpl(MethodImplOptions.AggressiveInlining)]
		public bool IsUserdata(int index) => TypeOf(index) == LuauType.Userdata;

		/// <summary>
		/// Returns <see langword="true"/> if the type at the provided stack <paramref name="index"/> is a table.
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
					// n.b. Future Xan: GetMetatableField does not edit the stack when unsuccessful.
					PushValue(index);
					LuauStatus status = PCallRich(1, 1, out string? errorMessage, out string? stackTrace);
					if (status == LuauStatus.OK) {
						string? result = ToString(-1, false);
						Pop();
						return result;
					} else {
						Pop();
						OnLogError?.Invoke(this, $"__tostring raised an exception, so the standard Lua fallback will be used: {errorMessage}\n{stackTrace}");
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
		/// <param name="typeTag"></param>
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
		/// <param name="typeTag"></param>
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
		/// <param name="typeTag"></param>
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
		/// <param name="typeTag"></param>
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
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public void* ToPointer(int index) {
			lock (_stateLock) {
				return NativeBindings.lua_topointer(_state, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a pointer. 
		/// The value can be a userdata, a table, a thread, or a function; otherwise, <see cref="ToPointerSafe"/> returns <c>0</c> 
		/// Different objects will give different pointers. There is no way to convert the pointer back to its original value.
		/// </summary>
		/// <param name="index"></param>
		/// <returns></returns>
		public ssize_t ToPointerSafe(int index) {
			lock (_stateLock) {
				return (ssize_t)NativeBindings.lua_topointer(_state, index);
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
		public StrongFunctionReference? ToFunction(int index) {
			lock (_stateLock) {
				if (!IsFunction(index)) return null;
				return new StrongFunctionReference(this, index);
			}
		}

		/// <summary>
		/// Try to read the stack value at the provided <paramref name="index"/> as a Lua table.
		/// Returns <see langword="null"/> if the value is not a table.
		/// </summary>
		/// <param name="index">The location of the table on the stack.</param>
		/// <returns></returns>
		public StrongTableReference? ToTable(int index) {
			lock (_stateLock) {
				if (!IsTable(index)) return null;
				return new StrongTableReference(this, index);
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

		/// <inheritdoc cref="CallMetamethod(int, string)"/>
		public bool CallMetamethod(int index, ReadOnlySpan<char> name) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(name);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(name, dest);
				return NativeBindings.luaL_callmeta(_state, index, dest) != 0;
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

		#region Globals, Locals, and Environment

		#region Globals

		/// <summary>
		/// An alias to using <see cref="SetField(int, string)"/> on <see cref="LUA_GLOBALSINDEX"/>, to set a global.
		/// <para/>
		/// Does the equivalent to <c>_G[<paramref name="name"/>] = v</c>, where v is the value at the top of the stack.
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
		/// Does the equivalent to <c>_G[<paramref name="name"/>]</c>. This function pushes the value stored in the table.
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

		#region Locals

		// Not doing these, there's no clean way.

		#endregion

		#region Environment

		/// <summary>
		/// This is identical to using <see cref="GetFunctionEnvironment(int)"/> on the provided <paramref name="index"/>,
		/// calling <see cref="CloneTable(int)"/> on its result, and then using <see cref="SetFunctionEnvironment(int)"/>
		/// to replace the environment with the clone.
		/// <para/>
		/// The cloned environment is pushed onto the stack by this function so it can be edited.
		/// </summary>
		/// <param name="index"></param>
		public void ForkFunctionEnvironment(int index) {
			lock (_stateLock) {
				GetFunctionEnvironment(index);
				if (IsNil(-1)) {
					Pop();
					return;
				}
				CloneTable(-1);
				Replace(-2);
				Dup();
				SetFunctionEnvironment(index);
			}
		}

		/// <summary>
		/// This is <c>getfenv()</c> with the added restriction that it <strong>cannot be used on threads.</strong>
		/// <para/>
		/// Pushes the environment of the function at the provided <paramref name="index"/> onto the stack.
		/// The environment is where all non-local variables are located <em>when reading</em>. 
		/// If a variable is not present in the environment, it is nil. Setting it will not modify the environment, instead it will
		/// still modify the globals table just like normal.
		/// <para/>
		/// Most functions have the globals table as their environment (by reference, so edits to the globals table are visible).
		/// See <see cref="PushCFunction(LuauCFunction, string, int)"/> for more information; but basically, when a function is
		/// <em>pushed</em> (not called!), it will inherit the environment of the executing code, or the globals table if no
		/// environment override is set.
		/// </summary>
		/// <param name="index"></param>
		public void GetFunctionEnvironment(int index) {
			lock (_stateLock) {
				if (!IsFunction(index)) {
					PushNil();
					return;
				}
				NativeBindings.lua_getfenv(_state, index);
			}
		}

		/// <summary>
		/// This is <c>setfenv()</c> with the added restriction that it <strong>cannot be used on threads.</strong>
		/// <para/>
		/// Replaces the environment of the function at the provided <paramref name="index"/>
		/// with that from the table that is at the top of the Luau stack. Pops the value off of the stack.
		/// Returns <see langword="true"/> if the environment was changed, or <see langword="false"/>
		/// if the value at the provided index was not a thread or function. <strong>In either case, the top of the stack
		/// is popped!</strong>
		/// </summary>
		/// <param name="index"></param>
		public bool SetFunctionEnvironment(int index) {
			lock (_stateLock) {
				if (!IsFunction(index)) {
					return false;
				}
				return NativeBindings.lua_setfenv(_state, index) != 0;
			}
		}

		/// <summary>
		/// This is an alias to calling <see cref="PushValue"/> with an argument of <see cref="LUA_ENVIRONINDEX"/>, which is the same as using
		/// <see cref="GetFunctionEnvironment(int)"/> on the function that is currently being executed right now.
		/// <para/>
		/// Pushes the environment of the function that is currently being executed onto the Luau stack.
		/// The environment is where all non-local variables are located <em>when reading</em>.
		/// <para/>
		/// Most functions have the globals table as their environment (by reference, so edits to the globals table are visible).
		/// See <see cref="PushCFunction(LuauCFunction, string, int)"/> for more information; but basically, when a function is
		/// <em>pushed</em> (not called!), it will inherit the environment of the executing code, or the globals table if no
		/// environment override is set.
		/// </summary>
		public void GetExecutingFunctionEnvironment() => PushValue(LUA_ENVIRONINDEX);

		/// <summary>
		/// This is an alias to calling <see cref="Replace"/> with an argument of <see cref="LUA_ENVIRONINDEX"/>, which is the same as using 
		/// <see cref="GetFunctionEnvironment(int)"/> on the function that is currently being executed right now.
		/// <para/>
		/// Replaces the environment of the function that is currently being executed with the value on the top of the Luau stack.
		/// This <em>always</em> pops the value off of the stack (even if it fails due to an incorrect type).
		/// <para/>
		/// The environment is where all non-local variables are located <em>when reading</em>.
		/// Returns <see langword="true"/> if the environment was changed.
		/// </summary>
		public bool SetExecutingFunctionEnvironment() {
			lock (_stateLock) {
				AssertIsTable("<stack index -1>", -1, false);
				Replace(LUA_ENVIRONINDEX);
				return true; // To mimic the return value of setfenv() this will just always return true.
			}
		}

		#endregion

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

		#region C Functions

		/// <summary>
		/// Push a reference to a C Function onto the Luau stack.
		/// <para/>
		/// Consider using <see cref="PushCSFunction(Delegate)"/>
		/// <para/>
		/// The pushed function inherits the environment of the executing function <strong><em>at the time this method is called.</em></strong>
		/// It can be overridden using <see cref="SetFunctionEnvironment(int)"/>. If this is a top level function (i.e. the executing code is the
		/// actual code loaded into the state itself, top level code) then it will fall back to <see cref="LUA_GLOBALSINDEX"/> instead. As a note,
		/// an inherited table is a stored reference. This means that if the globals table is replaced via <see cref="Replace"/>, any function
		/// which inherited the global table will still have a reference to the old global table. Only top level functions actively reference
		/// the current globals table.
		/// </summary>
		/// <param name="function">The function that will be invoked.</param>
		/// <param name="name">The name of this function, for debugging.</param>
		/// <param name="upvalueCount">The number of upvalues that are provided to this function. The closest analogue to an upvalue is a captured variable
		/// in a C# <em>lambda expression</em>. When nonzero, any upvalues are pushed to the stack before calling this, and then <paramref name="upvalueCount"/>
		/// amount of values are popped from the stack to be used as the initial value of those upvalues. Within a function call, you can use
		/// <see cref="UpvalueIndex(int)"/> to convert an ordinal upvalue index (1, 2, ...) into its equivalent pseudo-index for things like <see cref="PushValue(int)"/></param>
		public void PushCFunction(LuauCFunction function, string name, int upvalueCount) {
			lock (_stateLock) {
				NativeBindings.lua_pushcclosurek(_state, function, name, upvalueCount, null);
			}
		}

		/// <summary>
		/// Push a reference to a C Function onto the Luau stack. This variation accepts an unmanaged function pointer.
		/// <para/>
		/// Consider using <see cref="PushCSFunction(Delegate)"/>
		/// <para/>
		/// The pushed function inherits the environment of the executing function <strong><em>at the time this method is called.</em></strong>
		/// It can be overridden using <see cref="SetFunctionEnvironment(int)"/>. If this is a top level function (i.e. the executing code is the
		/// actual code loaded into the state itself, top level code) then it will fall back to <see cref="LUA_GLOBALSINDEX"/> instead. As a note,
		/// an inherited table is a stored reference. This means that if the globals table is replaced via <see cref="Replace"/>, any function
		/// which inherited the global table will still have a reference to the old global table. Only top level functions actively reference
		/// the current globals table.
		/// </summary>
		/// <param name="functionPtr">The function that will be invoked.</param>
		/// <param name="name">The name of this function, for debugging.</param>
		/// <param name="upvalueCount">The number of upvalues that are provided to this function. The closest analogue to an upvalue is a captured variable
		/// in a C# <em>lambda expression</em>. When nonzero, any upvalues are pushed to the stack before calling this, and then <paramref name="upvalueCount"/>
		/// amount of values are popped from the stack to be used as the initial value of those upvalues. Within a function call, you can use
		/// <see cref="UpvalueIndex(int)"/> to convert an ordinal upvalue index (1, 2, ...) into its equivalent pseudo-index for things like <see cref="PushValue(int)"/></param>
		public void PushCFunctionPtr(delegate* unmanaged<PLuaState, int> functionPtr, string name, int upvalueCount) {
			lock (_stateLock) {
				NativeBindings.lua_pushcclosurek_unmanaged(_state, functionPtr, name, upvalueCount, null);
			}
		}

		/// <summary>
		/// When called within the scope of a certain C function, and provided with the ordinal index of an upvalue (starting from 1),
		/// this will read that upvalue and push its value to the Luau stack.
		/// <para/>
		/// See docs of <see cref="PushCFunction(LuauCFunction, string, int)"/> for more information.
		/// </summary>
		/// <param name="ordinal">The ordinal of the upvalue within the function that is executing.</param>
		public void GetUpvalue(int ordinal) => PushValue(UpvalueIndex(ordinal));

		/// <summary>
		/// When called within the scope of a certain C function, and provided with the ordinal index of an upvalue (starting from 1),
		/// this will pop the value off of the top of the stack, and replace the value of the upvalue with that value.
		/// <para/>
		/// See docs of <see cref="PushCFunction(LuauCFunction, string, int)"/> for more information.
		/// </summary>
		/// <param name="ordinal">The ordinal of the upvalue within the function that is executing.</param>
		public void SetUpvalue(int ordinal) => Replace(UpvalueIndex(ordinal));

		#endregion

		#region Threading

		/// <summary>
		/// Starts and resumes a coroutine.
		/// <para/>
		/// To start a coroutine, you first create a new thread (see <see cref="NewThread"/>). Then, you push onto its stack the main function plus any arguments,
		/// then you call <see cref="Resume"/>, with <paramref name="narg"/> being the number of arguments that were pushed. 
		/// <para/>
		/// This call returns when the coroutine suspends or finishes its execution. When it returns, the stack contains all values passed to <see cref="Yield(int)"/>, 
		/// or all values returned by the body function. <see cref="Resume"/> returns <see cref="LuauStatus.Yielding"/> in the former case, and <see cref="LuauStatus.OK"/> 
		/// in the latter case. If an error occurs, a <see cref="LuauStatusException"/> is raised.
		/// <para/>
		/// To restart a coroutine, push (only?) the results from yield, and then call <see cref="Resume"/> with <paramref name="narg"/> set to the quantity of those values.
		/// </summary>
		/// <param name="from">The state that is starting this one.</param>
		/// <param name="narg">The number of arguments passed. When starting a coroutine, this is the number of arguments to pass to its main function. When resuming, this is the number of values that should be returned by the coroutine.yield() call.</param>
		/// <returns></returns>
		public LuauStatus Resume(LuauState? from = null, int narg = 0) {
			lock (_stateLock) {
				LuauStatus status = (LuauStatus)NativeBindings.lua_resume(_state, from?._state, narg);
				_hasExecuted = true;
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
		/// <param name="existing">An existing instance of <see cref="LuauDebugInfo"/> to avoid allocating a new one.</param>
		/// <returns></returns>
		public LuauDebugInfo GetDebugInfo(int stackDepth, LuauDebugInfoKind what, LuauDebugInfo? existing = null) {
			if (what == LuauDebugInfoKind.None) {
				// Short circuit:
				existing ??= new LuauDebugInfo();
				return existing;
			}

			lock (_stateLock) {
				Span<byte> whatBytes = stackalloc byte[7];
				whatBytes.Fill(byte.MaxValue); // Can't use 0, that stops iteration over the string in Luau.
				whatBytes[^1] = 0; // Which, on that note, stop it at the end.

				if (what.HasFlag(LuauDebugInfoKind.FunctionName)) {
					whatBytes[0] = (byte)'n';
				}
				if (what.HasFlag(LuauDebugInfoKind.SourceCodeInfo)) {
					whatBytes[1] = (byte)'s';
				}
				if (what.HasFlag(LuauDebugInfoKind.LineNumber)) {
					whatBytes[2] = (byte)'l';
				}
				if (what.HasFlag(LuauDebugInfoKind.VM)) {
					whatBytes[3] = (byte)'p';
				}
				if (what.HasFlag(LuauDebugInfoKind.Upvalues)) {
					whatBytes[4] = (byte)'u';
				}
				if (what.HasFlag(LuauDebugInfoKind.Arguments)) {
					whatBytes[5] = (byte)'a';
				}

				LuauNativeDebugStruct instance = default;
				existing ??= new LuauDebugInfo();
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
		/// Raise an error with the provided message. Note that this function doesn't actually return, as it raises
		/// a C++ exception (which will be thrown as <see cref="SEHException"/>).
		/// <para/>
		/// If run within a pcall, the error is not fatal and will raise no such exception.
		/// </summary>
		/// <param name="message">The message to send to Lua.</param>
		/// <returns></returns>
		/// <exception cref="SEHException">The underlying <c>luau_exception</c> as thrown in C++</exception>
		[DoesNotReturn]
		public int Error(string message) {
			lock (_stateLock) {
				return NativeBindings.luaL_errorL(_state, message);
			}
		}

		/// <inheritdoc cref="Error(string)"/>
		[DoesNotReturn]
		public int Error(ReadOnlySpan<char> message) {
			lock (_stateLock) {
				int byteCount = Encoding.UTF8.GetByteCount(message);
				Span<byte> dest = byteCount < 1024 ? stackalloc byte[byteCount] : new byte[byteCount];
				Encoding.UTF8.GetBytes(message, dest);
				return NativeBindings.luaL_errorL(_state, dest);
			}
		}

		/// <summary>
		/// Exactly the same as <see cref="Error(string)"/>, but this variation throws an exception itself,
		/// so that it can be used after a <see langword="throw"/> statement, achieving a similar purpose
		/// to the <c>return Error(...)</c> pattern.
		/// </summary>
		/// <param name="message">The message to send to Lua.</param>
		/// <returns></returns>
		/// <exception cref="SEHException">The underlying <c>luau_exception</c> as thrown in C++</exception>
		[DoesNotReturn]
		public Exception EError(string message) {
			Error(message);
			throw new SEHException("If you have actually managed to catch this exception, something has gone horribly wrong.");
		}

		/// <inheritdoc cref="EError(string)"/>
		[DoesNotReturn]
		public Exception EError(ReadOnlySpan<char> message) {
			Error(message);
			throw new SEHException("If you have actually managed to catch this exception, something has gone horribly wrong.");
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
		/// Note that for delegates, this is safe to use with instance delegates, as they generate a shared static method wherein the first
		/// argument is just the same as the declaring type (making it indistinguishable from an instance method, but able to be recycled to
		/// prevent cluttering the cache with new instances every time).
		/// <para/>
		/// The pushed function inherits the environment of the executing function <strong><em>at the time this method is called.</em></strong>
		/// It can be overridden using <see cref="SetFunctionEnvironment(int)"/>. If this is a top level function (i.e. the executing code is the
		/// actual code loaded into the state itself, top level code) then it will fall back to <see cref="LUA_GLOBALSINDEX"/> instead. As a note,
		/// an inherited table is a stored reference. This means that if the globals table is replaced via <see cref="Replace"/>, any function
		/// which inherited the global table will still have a reference to the old global table. Only top level functions actively reference
		/// the current globals table.
		/// </summary>
		/// <param name="method"></param>
		public LuauCFunction PushCSFunction(Delegate method) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}


		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public LuauCFunction PushCSFunction(MethodInfo method) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		/// <inheritdoc cref="PushCSFunction(Delegate)"/>
		public LuauCFunction PushCSFunction(ConstructorInfo method) {
			LuauCFunction cfunc = MethodAdapter.MakeAdapter(method);
			PushCFunction(cfunc, cfunc.Method.Name, 0);
			return cfunc;
		}

		#endregion

		#endregion

		#region Custom Extras

		/// <summary>
		/// Pushes this <see cref="LuauState"/>'s private storage table onto the stack.
		/// <para/>
		/// This is a custom value stored in the registry and is equal to <see cref="RawGetP(int, void*)"/>
		/// with the arguments <c><see cref="LUA_REGISTRYINDEX"/>, <see cref="_state"/></c>.
		/// </summary>
		public void PushPrivateStorage() {
			lock (_stateLock) { 
				LuauType readType = RawGetP(LUA_REGISTRYINDEX, _state);
				if (readType == LuauType.Nil) {
					NewTable();
					Replace(-2); // Replace the nil value.
					Dup(); // Duplicate reference to store it.
					RawSetP(LUA_REGISTRYINDEX, _state);
				}
			}
		}

		#endregion

		#region Core

		/// <summary>
		/// Enters the state lock, preventing other threads from running any operations.
		/// Use this when doing a lot of stuff in a row.
		/// </summary>
		public void EnterLock() {
			_stateLock.Enter();
		}

		/// <summary>
		/// Exits the state lock, allowing other threads to run operations.
		/// </summary>
		public void ExitLock() {
			_stateLock.Exit();
		}

		/// <summary>
		/// Returns true if the current thread has a lock.
		/// </summary>
		/// <returns></returns>
		public bool IsLockedByCurrentThread() {
			return _stateLock.IsHeldByCurrentThread;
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
		public void DecrementRefCount() => DisposeExtern();

		/// <summary>
		/// Decrements the reference count on this this <see cref="LuauState"/>. If this is the last known reference to the state, the underlying
		/// C++ object will be freed from memory as well.
		/// </summary>
		void IDisposable.Dispose() {
			if (Dispose(true)) {
				// We do this because it's possible for more than one thing to be using a state.
				// If we have two users, and one disposes, we still need to have it be considered a GC disposal
				// if that second user discards the state such that it is GCed.

				// So, we only suppress the finalizer if this disposal actually destroyed the state completely,
				// meaning it was the last known reference.
				GC.SuppressFinalize(this);
			}
		}

		private void DisposeExtern() => ((IDisposable)this).Dispose();

#pragma warning disable IDE0060
		private bool Dispose(bool disposing) {
			lock (_stateLock) {
				LuauCustomThreadData data = GetThreadData();
				if (data.Destroy()) {
					if (_state == GlobalState._state) {
						// yeah? up yours too buddy
						Environment.FailFast("Illegal attempt to dispose of the Luau Global State.");
					}
					PushNil();
					RawSetP(LUA_REGISTRYINDEX, _state);
					NativeBindings.lua_close(_state);
					_state = null;
					return true;
				}
				return false;
			}
		}
#pragma warning restore IDE0060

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

		#region Interop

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
			/// <param name="typeFullName"></param>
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
			/// <param name="name"></param>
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
					index = state.AbsoluteIndex(index);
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
							state.SetTableReadOnly(thisNamespace, true);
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

		#endregion

	}
}