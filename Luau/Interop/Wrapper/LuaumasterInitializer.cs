using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.API;
using Luau.Native;

namespace Luau.Interop.Wrapper {

	/// <summary>
	/// This class handles the initialization sequence for Luau. It can be used at any time before Luau is used.
	/// </summary>
	public static class LuauMasterInitializer {

		/// <summary>
		/// The master function which loads all C# types and generates the interface methods used to adapt
		/// Luau function calls in to C# method calls. This must be called before any Luau is used.
		/// </summary>
		public static unsafe void Initialize(IEnumerable<Assembly> assemblies, IEnumerable<LuauMemberCandidacyTester> candidacyTesters) {
			NativeBindings.xan_setOutputHandler(&OutputStreamAppend);
			LuauTypeToIDBinding.InitializeReferencedTypes(assemblies, candidacyTesters);
			MetatableBuilder.CollectAllMembers(candidacyTesters);
			LuauState.InitializeCSharpInterop();
			MethodCallAdapter.FreezeLookups();
			// LuauState.CORE_STATE.SandboxGlobals(); // Don't. We actually need this to stay mutable because it's our master control.
		}

		[UnmanagedCallersOnly]
		private static unsafe void OutputStreamAppend(void* L, byte* text, size_t length) {
			LuauState state = new LuauState(L);
			LuauCustomThreadData data = state.GetThreadData();

			if (text == null) {
				if (length == size_t.MaxValue) {
					state.Where(1); // ?
					string top = state.ToString(-1)!;
					state.Pop();

					GD.Print($"[PRINT] {top}" + data.PrintBuffer.ToString().Trim());
					data.PrintBuffer.Clear();
				}
			} else {
				string content = Encoding.UTF8.GetString(text, checked((int)length));
				data.PrintBuffer.Append(content);
			}
		}
	}
}
