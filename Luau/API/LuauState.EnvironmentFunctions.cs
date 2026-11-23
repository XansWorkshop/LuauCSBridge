using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API.Access;
using Luau.API.Compiler;
using Luau.API.Debugging;
using Luau.API.Types;
using Luau.Implementation.Wrapper.TypeManagement;
using Luau.Native;

namespace Luau.API {

	unsafe partial class LuauState {

#if false
		private static class NamespaceCache {

			private static readonly Dictionary<Assembly, SortedList<string, Type>> CACHE = [];

			internal static ImmutableArray<Type> ResolveTypesFromNamespace(LuauState state, ReadOnlySpan<char> @namespace) {
				bool loadAllTypes = @namespace[^1] == '*';
				if (loadAllTypes) {
					Span<Range> ranges = stackalloc Range[64];
					int count = @namespace.Split(ranges, Type.Delimiter);
					if (count == 64) throw new InvalidOperationException("Namespace depth exceeds maximum.");
					ranges = ranges[..count];

					// This is the main reason I opted for SortedList
					// If I want to import an entire namespace without making a new container for each namespace, a SortedList allows me to do this:
					foreach (Assembly asm in state.TypeSearchAssemblies) {
						if (!CACHE.TryGetValue(asm, out SortedList<string, Type>? subcache)) {
							subcache = new SortedList<string, Type>();
							for (int i = 0; i < subcache.)
						}
					}


					for (int i = 0; i < count; i++) {

					}
				} else {

				}
			}

		}
#endif

#pragma warning disable IDE1006

		/// <summary>
		/// The common routine used to output to the log events. This requires two upvalues, [1] being the prefix for the log
		/// i.e. "INFO", "WARN", "ERROR", and [2] being a GCHandle's IntPtr as light userdata, which is a handle to an <see cref="Action{T1, T2}"/>
		/// of (<see cref="LuauState"/>, <see cref="string"/>)
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _OutputLogCommon(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();
				LuauDebugInfo debugInfo = state.GetDebugInfo(1, LuauDebugInfoKind.SourceCodeInfo | LuauDebugInfoKind.FunctionName | LuauDebugInfoKind.LineNumber);
				int lineNumber = debugInfo.CurrentLine;
				string programName = debugInfo.ShortSource ?? $"[{debugInfo.CurrentCodeKind}]";
				string? functionName = debugInfo.FunctionName;
				
				string prefix = state.ToString(UpvalueIndex(1))!;
				GCHandle eventCallerHandle = GCHandle.FromIntPtr((ssize_t)state.ToLightUserdata(UpvalueIndex(2)));
				Action<LuauState, string> eventCaller = (Action<LuauState, string>)eventCallerHandle.Target!;

				StringBuilder sb = new StringBuilder();
				for (int i = 1; i <= top; i++) {
					sb.Append(state.ToStringRich(i, true));
					if (i < top) {
						sb.Append('\t');
					}
				}
				eventCaller(state, AssembleOutputLog(prefix, programName, functionName, lineNumber, sb.ToString()));
				return 0;
			} finally {
				state.ExitLock();
			}
		}

		private static string AssembleOutputLog(string prefix, string? programName, string? functionName, int lineNumber, ReadOnlySpan<char> message) {
			if (programName != null) {
				if (functionName != null) {
					return $"[{prefix}] {programName}::{functionName}:{lineNumber}: {message}";
				} else {
					return $"[{prefix}] {programName}:{lineNumber}: {message}";
				}
			} else {
				if (functionName != null) {
					return $"[{prefix}] <?>::{functionName}:{lineNumber}: {message}";
				} else {
					return $"[{prefix}] <?>:{lineNumber}: {message}";
				}
			}
		}

#if false
		/// <summary>
		/// Code for the custom include() function which imports all classes in a namespace.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _Include(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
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
					int key = state.AbsoluteIndex(-2);
					int value = state.AbsoluteIndex(-1);
					state.PushValue(key); // Push key copy.
					state.PushValue(value); // Push value copy.
					state.RawSet(LUA_GLOBALSINDEX); // Set _G["TypeNameHere"] = TypeNameHere. Pops the above two off of the stack.
					state.Pop(); // Pop the original value off of the stack. Now only the original key remains, for the next iteration.
				}

				return 0;
			} finally {
				state.ExitLock();
			}
		}
#endif

		/// <summary>
		/// The main code for <c>deferredRequire()</c>, which returns a function that calls require with the arguments provided.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _DeferredRequire(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				// We need two elements on the stack before this is over.
				// The first is the argument(s) to pass into require()
				// The second is the amount of those arguments.
				int argN = state.GetTop();
				if (argN == 0) {
					// The stack is empty, so we have to add something ourselves for the first argument.
					state.PushNil();
				} else if (argN > 1) {
					// The stack has many arguments, more than the one that we want. Pack everything into a table.
					// That table becomes our one argument.
					state.NewArray(argN);
					state.Insert(1); // Move this to the bottom, makes the loop easier and makes the closure easier.
					for (int i = argN; i >= 1; i--) {
						state.RawSetI(1, i);
						// Pops everything from the top down.
					}
				}
				// The scenario where argN == 1 is ideal - it is our first upvalue, and our first value on the stack. Cool and good.

				// For the second upvalue, the number of arguments needs to be pushed:
				state.PushInteger(argN);

				// And for the third, we load the first of this function, which is a reference to require(),
				// be it the original, or our custom injection.
				state.PushValue(UpvalueIndex(1));

				// Finally, we need a placeholder for the cached result of the require call.
				state.PushNil();

				// And now the C function can be pushed, capturing the stack values for its upvalues.
				state.PushCFunctionPtr(&_DeferredRequireImpl, "<deferredRequire>_Implementation", 4);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// This is the function that <see cref="_DeferredRequire"/> returns. It has one upvalue, a table of every argument.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _DeferredRequireImpl(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				// First: Check the cache. If we have a cached result, return it.
				if (!state.IsNil(UpvalueIndex(4))) {
					Godot.GD.Print("Returning from cache.");
					state.GetUpvalue(4);
					return 1;
				}
				Godot.GD.Print("Requiring fresh.");

				//state.PushCFunctionPtr(&_Require, "require", 0);
				// The third upvalue is the require function.
				state.PushValue(UpvalueIndex(3));

				// The number of arguments determines the behavior of how we read the passed first argument.
				int argN = (int)state.ToInteger(UpvalueIndex(2));
				if (argN == 1) {
					// Fast path: We store the argument directly, instead of an array of arguments, when there's just one.
					// Push it directly.
					state.PushValue(UpvalueIndex(1));
				} else if (argN > 1) {
					// Slow path: More than one argument was defined, so we use an array to store them. We need to unpack it.
					for (int i = 1; i <= argN; i++) {
						state.RawGetI(UpvalueIndex(1), i);
					}
				}

				// With everything on the stack, require can be called.
				state.Call(argN, 1);
				state.Dup();
				state.SetUpvalue(4); // Store it in the cache also.
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// The implementation of the custom require()
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _Require(PLuaState L) {
			// The state in question here is the one where require() was called.
			using LuauState requiringState = new LuauState(L);
			requiringState.EnterLock();
			try {
				// By locking the global state, we prevent multithreaded requires from possibly loading the same
				// target script twice.
				GlobalState.EnterLock();
				try {
					// First see if it's a string for a namespace inclusion.
					if (requiringState.IsString(1)) {
						string fullName = requiringState.ToString(1)!;
						foreach (MemberAccessMarshal accessMarshal in CSharpMemberAllowance) {
							Type? resolved = accessMarshal.GetTypeByName(fullName);
							if (resolved != null) {
								UserdataHandle* udHandle = requiringState.NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_CSHARP_TYPE_DECLARATION);
								*udHandle = UserdataHandle.Referencing(resolved);
								return 1;
							}
						}
					}

					if (CustomRequireBehavior == null) {
						return requiringState.Error($"No such module located at {requiringState.ToStringRich(1, true)}");
					}

					LuauRequireBehavior.CacheType cacheType = CustomRequireBehavior.TryGetCached(requiringState);
					if (cacheType == LuauRequireBehavior.CacheType.Present) return 1;

					if (cacheType == LuauRequireBehavior.CacheType.BeingRequired) {
						return requiringState.Error($"This require() call is cyclic. To avoid this, restructure your code, or use deferredRequire().");
					}

					if (!CustomRequireBehavior.TryGetSource(requiringState, out string codeOrError, out string? name, out CompilerOptions? compilerOptions)) {
						return requiringState.Error(codeOrError);
					}

					// Create a new blank script. This will give it a copy of the global state, entirely unrelated to this script's state.
					LuauState requiredState = new LuauState();
					LuauScript? requiredScript = CustomRequireBehavior.CreateScriptFrom(requiringState, requiredState);
					requiredState.CompileAndLoad(name, codeOrError, compilerOptions);
					CustomRequireBehavior.SetCached(requiringState, requiredScript, requiredState, true);

					requiredState.EnterLock();
					try {
						if (requiredScript != null) {
							requiredScript.Run();
						} else {
							requiredState.Resume();
						}
						if (requiredState.GetTop() != 1) {
							return requiredState.Error("Scripts loaded via require() must return one value.");
						} else {
							requiredState.XMove(requiringState, 1);
							requiringState.Dup(); // SetCached just after this pops it.
							CustomRequireBehavior.SetCached(requiringState, requiredScript, requiredState, false);
							// n.b. the script must not be GCed or disposed of because that will unload it.
							return 1;
						}
					} finally {
						requiredState.ExitLock();
					}
				} finally {
					GlobalState.ExitLock();
				}
			} finally {
				requiringState.ExitLock();
			}
		}

		/// <summary>
		/// A dummy function which replaces getfenv/setfenv to raise an error instead.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _GetSetFEnvShortCircuit(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				string? funcName = state.ToString(UpvalueIndex(1)); // The first upvalue is the name of the function in this case.
				return state.Error($"{funcName}() is not available, because its use disables all Luau optimizations.");
			} finally {
				state.ExitLock();
			}
		}

#pragma warning restore IDE1006
	}
}
