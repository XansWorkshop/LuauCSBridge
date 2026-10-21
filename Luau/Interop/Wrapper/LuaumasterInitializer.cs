using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Interop.Wrapper {
	public static class LuaumasterInitializer {

		/// <summary>
		/// The master function which loads all C# types and generates the interface methods used to adapt
		/// Luau function calls in to C# method calls. This must be called before any Luau is used.
		/// </summary>
		public static void Initialize() {
			LuauTypeToIDBinding.InitializeReferencedTypes([typeof(LuaumasterInitializer).Assembly]);
			MethodCallAdapter.InitializeAdapters();
		}

	}
}
