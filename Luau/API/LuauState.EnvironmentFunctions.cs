using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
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

#pragma warning disable IDE1006

		[UnmanagedCallersOnly]
		private static int _OutputLogCommon(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int top = state.GetTop();

				// This is awful so I'd like a better way to do it:
				LuauDebugInfo debugInfo = new LuauDebugInfo();
				state.GetDebugInfoForLog(1, debugInfo);
				int nextDepth = 2;
				while (debugInfo.CurrentCodeKind == "C") {
					if (state.GetDebugInfoForLog(nextDepth++, debugInfo) == null) {
						// Ran out of stack frames, just grab the frame from C# instead (this may fail too).
						StackTrace current = new StackTrace(1);
						debugInfo.CurrentLine = current.GetFrame(0)?.GetFileLineNumber() ?? 0;
						debugInfo.Source = current.GetFrame(0)?.GetFileName();
						debugInfo.ShortSource = debugInfo.Source;
						debugInfo.FunctionName = current.GetFrame(0)?.GetMethod()?.Name;
					}
				}

				LogKind kind = (LogKind)state.ToIntegerExplicit(UpvalueIndex(1));
				StringBuilder sb = new StringBuilder();
				for (int i = 1; i <= top; i++) {
					sb.Append(state.ToStringRich(i, true));
					if (i < top) {
						sb.Append('\t');
					}
				}
				InvokeLog(state, kind, sb.ToString(), debugInfo);
				return 0;
			} finally {
				state.ExitLock();
			}
		}


		/// <summary>
		/// Code for the custom ManagedType() function which imports a type by its full name.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		[Obsolete("The new system now exposes types through a table.")]
		private static int _ManagedType(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack space for C# Type return.");
				if (!state.IsString(1)) return state.Error($"Invalid type for parameter 'fullname' (expected string, got {state.RichTypeNameOf(1)}).");
				string fullName = state.ToStringImplicit(1)!;

				foreach (MemberAccessMarshal accessMarshal in MemberAccessMarshals) {
					Type? resolved = accessMarshal.GetTypeByName(fullName);
					if (resolved != null) {
						state.Push(resolved);
						return 1;
					}
				}

				return state.Error($"Unable to resolve type with full name '{fullName}'.");
			} finally {
				state.ExitLock();
			}
		}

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
				if (!state.CheckStack(4)) {
					return state.Error("Stack overflow! Unable to allocate space for necessary upvalues in deferred require.");
				}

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
					if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate the slot to return the cached module.");
					state.PushUpvalue(4);
					return 1;
				}

				//state.PushCFunctionPtr(&_Require, "require", 0);

				// The number of arguments determines the behavior of how we read the passed first argument.
				int argN = (int)state.ToIntegerExplicit(UpvalueIndex(2));
				if (!state.CheckStack(argN + 1)) return state.Error("Stack overflow! Unable to allocate the slots to push the argument(s) for the require call.");

				// The third upvalue is the require function.
				state.PushUpvalue(3);
				if (argN == 1) {
					// Fast path: We store the argument directly, instead of an array of arguments, when there's just one.
					// Push it directly.
					state.PushUpvalue(1);
				} else if (argN > 1) {
					// Slow path: More than one argument was defined, so we use an array to store them. We need to unpack it.
					for (int i = 1; i <= argN; i++) {
						state.RawGetI(UpvalueIndex(1), i);
					}
				}

				// With everything on the stack, require can be called.
				state.Call(argN, 1);
				state.ReplaceUpvalue(4); // Store it in the cache also.
				state.PushUpvalue(4); // n.b. I don't use my normal dup trick here because this way I guarantee the stack check above is still good.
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
						string fullName = requiringState.ToStringImplicit(1)!;
						foreach (MemberAccessMarshal accessMarshal in MemberAccessMarshals) {
							Type? resolved = accessMarshal.GetTypeByName(fullName);
							if (resolved != null) {
								UserdataHandle* udHandle = requiringState.NewUserdataTaggedWithMetatable<UserdataHandle>(LuauTypeStorage.USERDATA_TAG_TYPE_WRAPPER);
								*udHandle = UserdataHandle.Referencing(TypeWrapper.GetType(resolved));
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
				string? funcName = state.ToStringExplicit(UpvalueIndex(1)); // The first upvalue is the name of the function in this case.
				return state.Error($"{funcName}() is restricted.");
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Replaces <c>typeof()</c> to support rich type names.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _TypeOf(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the name of the type.");
				state.Push(state.RichTypeNameOf(1));
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Implements <c>tointeger()</c> which parses into an integer instead of a number.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _ToInteger(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (state.IsInteger(1)) {
					return 1;

				} else if (state.IsNumber(1)) {
					if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the integer result.");

					double value = state.ToNumberImplicit(1);
					state.PushInteger((long)value);
					return 1;

				} else if (state.IsString(1)) {
					if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the integer result.");

					string text = state.ToStringImplicit(1)!;
					bool success;
					long value;
					if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && text.Length > 2) {
						success = long.TryParse(text.AsSpan(2), NumberStyles.HexNumber, null, out value);
					} else {
						success = long.TryParse(text, NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, null, out value);
					}
					if (success) {
						state.PushInteger(value);
					} else {
						state.PushNil();
					}
					return 1;
				}

				if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the integer result.");
				state.PushNil();
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Implements <c>isNumberSafe()</c> which returns true if the provided integer can be represented as a number.
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _IsNumberSafe(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the boolean result.");

				const long MAX_SAFE = 1 << 53;
				const long MIN_SAFE = -MAX_SAFE;
				state.AssertIsInteger("value", 1, false);
				long value = state.ToIntegerExplicit(1);
				state.PushBoolean(value >= MIN_SAFE && value <= MAX_SAFE);
				return 1;
			} finally {
				state.ExitLock();
			}
		}

		/// <summary>
		/// Implements <c>packargs(...)</c>
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		private static int _PackArgs(PLuaState L) {
			[UnmanagedCallersOnly]
			static int _ClosureGetLen(PLuaState L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					if (!state.CheckStack(1)) return state.Error("Stack overflow! Unable to allocate stack slot for the table result.");
					state.PushValue(UpvalueIndex(1));
					return 1;
				} finally {
					state.ExitLock();
				}
			}


			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				int argN = state.GetTop();
				if (!state.CheckStack(4)) return state.Error("Stack overflow! Unable to allocate the space for the packing closure.");

				state.NewArray(argN);
				state.NewTable(0, 1);
				state.PushNumber(argN);
				state.PushCFunctionPtr(&_ClosureGetLen, "__len", 1);
				state.SetField(-2, "__len");
				state.SetTableReadOnly(-1, true); // Metatable readonly
				state.SetMetatable(-2);
				state.Insert(1); // Move the result table to the bottom and push everything else up.
				for (int i = 0; i < argN; i++) {
					// Push everything backwards, top to bottom, that way the stack only shrinks.
					state.RawSetI(1, argN - i);
				}
				return 1;
			} finally {
				state.ExitLock();
			}
		}



		/// <summary>
		/// A function designed to iterate over varargs <c>for ordinal, value in args(...) do</c>
		/// </summary>
		/// <param name="L"></param>
		/// <returns></returns>
		[UnmanagedCallersOnly]
		[Obsolete("This intentionally underflows the stack and is unsafe.", true)]
		private static int _Args(PLuaState L) {
			[UnmanagedCallersOnly]
			static int iterate(PLuaState L) {
				using LuauState state = new LuauState(L);
				state.EnterLock();
				try {
					long argN = state.ToIntegerExplicit(1);
					double ordinal = state.ToNumberImplicit(2);
					// So - We have two arguments from this function, then below that is this function, for the current iterator call.
					// Then, below that is the same thing again, due to the initial iterator call (so it has the initial args as pushed by _Args).
					// Finally, below that, we have our varargs.

					// If we underflow the stack, we can peek into those varargs:
					const int STACK_SKIP = -6;
					int bottom = STACK_SKIP - (int)argN;
					if (ordinal < argN) {
						state.PushValue(bottom + (int)ordinal);
						state.PushNumber(ordinal + 1);
						state.Replace(1);
						state.Replace(2);
						return 2;
					}
					return 0;
				} finally {
					state.ExitLock();
				}
			}


			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				state.PushCFunctionPtr(&iterate, "iterate", 0);
				state.PushInteger(10);
				state.PushNumber(0);
				return 3;
			} finally {
				state.ExitLock();
			}
		}

#pragma warning restore IDE1006
	}
}
