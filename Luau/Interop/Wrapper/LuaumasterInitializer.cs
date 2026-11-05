using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
		/// An automated version of <see cref="Initialize"/> which loads this library's assembly, Godot,
		/// and <paramref name="myAssembly"/>. This applies <see cref="LuauMemberCandidacyByAttribute"/> 
		/// and <see cref="LuauMemberCandidacyGodot"/>.
		/// </summary>
		public static void InitializeAuto(Assembly? myAssembly) {
			IEnumerable<Assembly> asms = [typeof(LuauMasterInitializer).Assembly, typeof(GodotObject).Assembly];
			if (myAssembly != null) {
				asms = asms.Append(myAssembly);
			}
			Initialize(
				asms,
				[new LuauMemberCandidacyByAttribute(), new LuauMemberCandidacyGodot()]
			);
		}

		/// <summary>
		/// The master function which loads all C# types and generates the interface methods used to adapt
		/// Luau function calls in to C# method calls. This must be called before any Luau is used.
		/// </summary>
		public static unsafe void Initialize(IEnumerable<Assembly> assemblies, IEnumerable<LuauMemberCandidacyTester> candidacyTesters) {
			NativeBindings.xan_setOutputHandler(null); 
			// ^ n.b. Originally &OutputStreamAppend, but an oversight may leave this value initialized to garbage data? I forgot C++ behavior.
			// Just to be safe, I'll explicitly set it to null.

			LuauTypeToIDBinding.InitializeReferencedTypes(assemblies, candidacyTesters);
			MetatableBuilder.CollectAllMembers(candidacyTesters);
			LuauState.InitializeCSharpInterop();
			MethodCallAdapter.FreezeLookups();
			// LuauState.CORE_STATE.SandboxGlobals(); // Don't. We actually need this to stay mutable because it's our master control.
		}

		/// <summary>
		/// This shim is injected into the C++ side. It is obsolete, as the technique is no longer used, in favor of overriding the
		/// environment of all scripts.
		/// </summary>
		/// <param name="L"></param>
		/// <param name="text"></param>
		/// <param name="length"></param>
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
