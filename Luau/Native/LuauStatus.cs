using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Native {
	/// <summary>
	/// Represents the status of a lua load or call.
	/// </summary>
	public enum LuauStatus {
		/// <summary>
		/// Everything is working.
		/// </summary>
		OK = 0,

		/// <summary>
		/// The state is yielding right now.
		/// </summary>
		Yielding = 1,

		/// <summary>
		/// An error has occurred during runtime.
		/// </summary>
		ErrorRuntime = 2,

		/// <summary>
		/// A syntax error occurred during compilation.
		/// </summary>
		ErrorSyntax = 3,

		/// <summary>
		/// An error has occurred while allocating memory.
		/// </summary>
		/// <remarks>
		/// Lua will not call the message handler for this error type.
		/// </remarks>
		ErrorAllocFailed = 4,

		/// <summary>
		/// An error has occurred while running the message handler.
		/// </summary>
		ErrorHandlerFailed = 5,

		/// <summary>
		/// A breakpoint was hit, or a scenario where a breakpoint should trigger was hit.
		/// </summary>
		Break = 6,
	}
}
