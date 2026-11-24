using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

using Godot;

using Luau.API.Compiler;
using Luau.Native;

namespace Luau.API {

	/// <summary>
	/// This type contains the functions necessary to implement the behavior of require().
	/// </summary>
	public abstract class LuauRequireBehavior {

#if false
		/// <summary>
		/// The default require behavior of the system.
		/// </summary>
		public static readonly LuauRequireBehavior DEFAULT = new DefaultFileRequire();
#endif

		/// <summary>
		/// Called immediately after the cache lookup returns <see cref="CacheType.NotCached"/>. This method should provide the source 
		/// code to compile, as well as a program name, representing the script being required based on the values present in the Luau 
		/// stack of <paramref name="requiringState"/> (typically a single string value).
		/// <para/>
		/// This should never load from the cache. You had your opportunity to do this in <see cref="TryGetCached(LuauState)"/>.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <param name="sourceCodeOrError">The resulting source code of the program, if loading was successful. Otherwise, an error message.</param>
		/// <param name="programName">The name of the program, used in debug logs. This can have prefixes; see <see cref="LuauState.Load(string, ReadOnlySpan{byte})"/>.</param>
		/// <param name="compilerOptions">Explicitly defined compiler options to override the defaults.</param>
		/// <returns></returns>
		public abstract bool TryGetSource(LuauState requiringState, out string sourceCodeOrError, [NotNullWhen(true)] out string? programName, out CompilerOptions? compilerOptions);

		/// <summary>
		/// The first method that is called when <c>require()</c> is invoked. This is intended to try to find an existing instance 
		/// of the result of requiring the module described by whatever values are on the stack of the <paramref name="requiringState"/> 
		/// (typically a single string value).
		/// <para/>
		/// If an instance exists, its reference will be pushed to the stack, and this will return <see cref="CacheType.Present"/>.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <returns></returns>
		public abstract CacheType TryGetCached(LuauState requiringState);

		/// <summary>
		/// This method is called twice. Once the program is compiled, this is called for the first time with <paramref name="isPreCache"/> = <see langword="true"/>.
		/// In this scenario, the implementor is expected to mark the loaded script/state as <see cref="CacheType.BeingRequired"/>. It should not yet be cached.
		/// <para/>
		/// On the second call, the script has finished execution, and <paramref name="isPreCache"/> = <see langword="false"/>. Its <see cref="CacheType"/> should 
		/// be set to <see cref="CacheType.Present"/>, because at this point the script is known to be good and has returned its value. It should also be stored in
		/// the cache at this point, obviously.
		/// </summary>
		/// <param name="requiringState">The <see cref="LuauState"/> which <c>require()</c> was called in.</param>
		/// <param name="loadedScript">The <see cref="LuauScript"/> that was created from the resolved code found by <c>require()</c>, if a script was actually created. This reference must be held, otherwise it may unload the code.</param>
		/// <param name="loadedState">The <see cref="LuauState"/> that was created from the resolved code found by <c>require()</c>. If the <paramref name="loadedScript"/> is defined, this must be <see langword="null"/> or equal to its state.</param>
		/// <param name="isPreCache">If <see langword="true"/>, this is an early cache set which sets the script before it's actually done running, used to detect cyclic requires.</param>
		public abstract void SetCached(LuauState requiringState, LuauScript? loadedScript, LuauState? loadedState, bool isPreCache);

#if false
		/// <summary>
		/// Called when require is invoked to make sure that the executing script is present in the cache. If not, it's a script that was created from C# and
		/// which then required something, so it should typically be added to the cache.
		/// <para/>
		/// In such a scenario, it is possible for our script A to require script B, which requires (and executes!) script A again, which <em>then</em> finally
		/// raises an exception for cyclic require (or handles it, if you handle it).
		/// We prevent this via this function; before script A requires anything, it runs this function, just to make sure it's at least <em>present</em> in the
		/// cache. Then, after require() finishes running, we call it again. We use <see cref="LuauState.HasExecuted"/> to figure out if it should be a precache.
		/// </summary>
		/// <param name="state">The state that executed require()</param>
		public abstract void EnsureScriptIsKnown(LuauState state);
		
		public abstract void InformF
#endif

		/// <summary>
		/// Once <see cref="TryGetSource(LuauState, out string, out string?, out CompilerOptions?)"/> has been called and immediately <em>before</em> the 
		/// program is compiled, this is invoked, and can be used to assign a <see cref="LuauScript"/> to the newly created <paramref name="requiredState"/>.
		/// <para/>
		/// This step is optional, but in general it is recommended as scripts allow injecting globals and other useful things into a script that are not
		/// necessarily universal.
		/// </summary>
		/// <param name="requiringState">The state that called require()</param>
		/// <param name="requiredState">The state that was just created with the code that was in the loaded script from <c>require()</c></param>
		/// <returns></returns>
		public abstract LuauScript? CreateScriptFrom(LuauState requiringState, LuauState requiredState);

		/// <summary>
		/// The manner in which a state is cached.
		/// </summary>
		public enum CacheType {

			/// <summary>
			/// No value is cached right now.
			/// </summary>
			NotCached,

			/// <summary>
			/// A value is about to be cached; it is in the process of being required. Typically indicates a cyclic require.
			/// </summary>
			BeingRequired,

			/// <summary>
			/// A value has been cached and can be returned.
			/// </summary>
			Present

		}

#if false

		#region Cyclic Dependencies

		/// <summary>
		/// Returns the ref integer of the placeholder object for cyclic requires.
		/// If not yet created, this will create it, which requires a lock on the <see cref="LuauState.GlobalState"/>.
		/// </summary>
		/// <returns></returns>
		public static unsafe int GetGlobalStateCyclicPlaceholder() {
			if (_globalStateCyclicPlaceholder != 0) return _globalStateCyclicPlaceholder;

			LuauState global = LuauState.GlobalState;
			global.EnterLock();
			try {
				// Just in case.
				if (_globalStateCyclicPlaceholder != 0) return _globalStateCyclicPlaceholder;

				global.NewTable();
				int disguiseTable = global.GetTop();

				global.NewTable();
				int metatable = global.GetTop();

				// We have 4 things to set
				global.PushCFunctionPtr(&ThrowPlaceholderError, "placeholder_error", 0);
				global.Dup();
				global.Dup();
				global.Dup();

				global.RawSetField(metatable, "__index");
				global.RawSetField(metatable, "__newindex");
				global.RawSetField(metatable, "__tostring");
				global.RawSetField(metatable, "__iter");

				global.PushString("Cyclic Dependency Placeholder");
				global.RawSetField(metatable, "__type");

				global.PushBoolean(false);
				global.RawSetField(metatable, "__metatable");

				global.PushBoolean(true);
				global.RawSetField(metatable, "__xan_metatable_hidden");

				global.PushBoolean(true);
				global.RawSetField(metatable, NAME_IS_CYCLIC_REF);

				global.SetReadOnly(metatable, true);
				global.SetMetatable(disguiseTable); // Pop metatable
				global.SetReadOnly(disguiseTable, true);

				_globalStateCyclicPlaceholder = global.Ref(); // Pop main table
				return _globalStateCyclicPlaceholder;
			} finally {
				LuauState.GlobalState.ExitLock();
			}
		}

		private static int _globalStateCyclicPlaceholder;

		/// <summary>
		/// The name used for the "isCyclicRef" field.
		/// </summary>
		const string NAME_IS_CYCLIC_REF = "isCyclicRef";

		[UnmanagedCallersOnly]
		private static unsafe int ThrowPlaceholderError(PLuaState L) {
			return NativeBindings.luaL_errorL(L, "Cyclic dependencies only function if the value from a cyclically-depended script is not used, until after this script returns its own value.");
		}

		#endregion

#endif

#if false

		#region Defaults

		private sealed class DefaultFileRequire : LuauRequireBehavior {

			private readonly Dictionary<string, (int, LuauScript?, LuauState)> _cachedRefsInGlobal = [];

			public override bool TryGetSource(LuauState requiringState, out string sourceCodeOrError, [NotNullWhen(true)] out string? programName, out LuauCompilerOptions? compilerOptions) {
				compilerOptions = null;
				requiringState.EnterLock();
				try {
					if (!requiringState.IsString(1)) {
						sourceCodeOrError = "require() accepts one argument, a file path to a luau script.";
						programName = null;
						return false;
					}
					string path = requiringState.ToString(1)!;
					try {
						path = Path.GetFullPath(ProjectSettings.GlobalizePath(path));
						programName = "@" + Path.GetFileName(path);
						sourceCodeOrError = File.ReadAllText(path);
						return true;
					} catch (Exception exc) {
						sourceCodeOrError = exc.Message;
						programName = null;
						return false;
					}
				} finally {
					requiringState.ExitLock();
				}
			}

			public override CacheType TryGetCached(LuauState requiringState) {
				requiringState.EnterLock();
				try {
					if (!requiringState.IsString(1)) {
						return CacheType.NotCached;
					}
					string path = requiringState.ToString(1)!;
					try {
						path = Path.GetFullPath(ProjectSettings.GlobalizePath(path));
						if (_cachedRefsInGlobal.TryGetValue(path, out (int @ref, LuauScript? script, LuauState state) data)) {
							if (!data.state.IsLive) {
								// The cached reference is invalid. Someone deleted the script.
								// TODO: Error when this happens?
								_cachedRefsInGlobal.Remove(path);
								return CacheType.NotCached; 
							}

							if (data.@ref == LuauState.LUA_REFNONE) {
								// We only pre-cached the script.
								return CacheType.BeingRequired;
							}

							LuauState global = LuauState.GlobalState;
							global.EnterLock();
							try {
								global.GetRef(data.@ref);
								global.XMove(requiringState, 1);
								return CacheType.Present;
							} finally {
								global.ExitLock();
							}
						}
					} catch { }
					return CacheType.NotCached;
				} finally {
					requiringState.ExitLock();
				}
			}

			public override void SetCached(LuauState requiringState, LuauScript? loadedScript, LuauState? loadedState, bool isPreCache) {
				if (loadedScript != null) {
					if (loadedState != null && loadedState != loadedScript.State) throw new ArgumentException("The state must be null or equal to the script's state if there is a script (it is acquired from the script).", nameof(loadedState));
				} else {
					if (loadedState == null) throw new ArgumentNullException(nameof(loadedState), "The loaded state must be defined because there is no script.");
				}

				requiringState.EnterLock();
				try {
					if (!requiringState.IsString(1)) {
						throw new InvalidOperationException("Unexpected stack value present when setting cache. Did something mishandle the Luau stack?");
					}
					string path = Path.GetFullPath(ProjectSettings.GlobalizePath(requiringState.ToString(1)));
					LuauState globalState = LuauState.GlobalState;
					globalState.EnterLock();
					try {
						int @ref = LuauState.LUA_REFNONE;
						if (!isPreCache) {
							requiringState.XMove(globalState, 1);
							@ref = globalState.Ref();
						}
						_cachedRefsInGlobal[path] = (@ref, loadedScript, loadedState ?? loadedScript!.State);
					} finally {
						globalState.ExitLock();
					}
				} finally {
					requiringState.ExitLock();
				}
			}

#if false
			public override void EnsureScriptIsKnown(LuauState state) {
				state.EnterLock();
				try {
					LuauCustomThreadData data = state.GetThreadData();
					LuauScript? script = data.Script;
					if (script != null && script.Path != null) {
						if (!_cachedRefsInGlobalByPath.ContainsKey(script.Path)) {
							_cachedRefsInGlobalByPath[script.Path] = (LuauState.LUA_REFNONE, script, script.State);
						}
					}
				} finally {
					state.ExitLock();
				}
			}
#endif

			public override LuauScript? CreateScriptFrom(LuauState requiringState, LuauState requiredState) {
				requiredState.EnterLock();
				try {
					if (!requiringState.IsString(1)) {
						throw new InvalidOperationException("Unexpected stack value present when creating new script instance. Did something mishandle the Luau stack?");
					}

					LuauScript? parentScript = requiringState.GetThreadData().Script;
					if (parentScript != null) {
						ConstructorInfo? ctor = parentScript.GetType().GetConstructor(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, SCRIPT_CTOR);
						if (ctor != null) {
							return (LuauScript)ctor.Invoke([requiredState, requiringState.ToString(1)]);
						} else {
							throw new NotSupportedException($"Can't automatically create a script because the parent's script type ({parentScript.GetType().FullName}) does not have a constructor accepting a LuauState parameter.");
						}
					}
					return null;
				} finally {
					requiredState.ExitLock();
				}
			}

			private static readonly Type[] SCRIPT_CTOR = [typeof(LuauState), typeof(string)];
		}

#endregion
#endif

	}
}
