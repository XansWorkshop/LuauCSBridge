using System;
using System.Collections.Generic;
using System.Text;

using Luau.API;

namespace Luau.Native {
	/// <summary>
	/// Represents the result of an attempt to load a Luau program, or to run a Luau program.
	/// </summary>
	public enum LuauStatus {
		/// <summary>
		/// Everything is working or has worked.
		/// </summary>
		OK = 0,

		/// <summary>
		/// The thread/coroutine is currently yielding. It can be resumed with <see cref="LuauState.Resume(LuauState?, int)"/>.
		/// </summary>
		Yielding = 1,

		/// <summary>
		/// An error has occurred when running the Luau code.
		/// </summary>
		ErrorRuntime = 2,

		/// <summary>
		/// There was a syntax error that prevented compilation of Luau code.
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
