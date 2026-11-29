using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Compiler {

	/// <summary>
	/// Used to configure how the compiler optimizes the Luau bytecode.
	/// </summary>
	public enum OptimizationLevel : int {

		/// <summary>
		/// Do not employ any sort of optimization whatsoever. Not recommended, even for debugging.
		/// </summary>
		None,

		/// <summary>
		/// Perform full optimization, but skip optimizations that are destructive to the code flow and which would make debugging difficult.
		/// </summary>
		Standard,

		/// <summary>
		/// Aggressively optimize without care for keeping the program easily debuggable. Use only when speed is unquestionably paramount.
		/// </summary>
		Aggressive

	}
}
