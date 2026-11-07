using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

using Luau.API;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {

	/// <summary>
	/// This class handles the initialization sequence for the Luau/C# Bridge.
	/// <para/>
	/// You must use <see cref="Initialize(IEnumerable{Assembly}, IEnumerable{LuauMemberCandidacyTester})"/> before Luau can be used.
	/// Once done, you can create a new <see cref="LuauState"/> directly, or wrap user code in a <see cref="LuauScript"/>.
	/// </summary>
	public static class LuauCSBridge {

		internal static bool _isInitialized = false;

		/// <summary>
		/// The master function which loads all C# types and generates the interface methods used to adapt
		/// Luau function calls in to C# method calls. This must be called before any Luau is used.
		/// </summary>
		public static unsafe void Initialize(IEnumerable<Assembly> assemblies, IEnumerable<LuauMemberCandidacyTester> candidacyTesters) {
			NativeBindings.xan_setOutputHandler(null); 
			// ^ n.b. Originally &OutputStreamAppend, but an oversight may leave this value initialized to garbage data? I forgot C++ behavior.
			// Just to be safe, I'll explicitly set it to null.

			LuauTypeToIDBinding.InitializeReferencedTypes(assemblies.Append(typeof(LuauCSBridge).Assembly), candidacyTesters);
			MetatableBuilder.CollectAllMembers(candidacyTesters);
			LuauState.InitializeCSharpInterop();
			MethodCallAdapter.FreezeLookups();
			// LuauState.CORE_STATE.SandboxGlobals(); // Don't. We actually need this to stay mutable because it's our master control.
		}
	}
}
