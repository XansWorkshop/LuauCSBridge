using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Debugging {


	/// <summary>
	/// Used to select what kinds of debugging information is extracted.
	/// </summary>
	public enum LuauDebugInfoKind {

		/// <summary>
		/// Get no information.
		/// </summary>
		None,

		/// <summary>
		/// Acquire the name of the function being executed.
		/// </summary>
		FunctionName = 1 << 0,

		/// <summary>
		/// Acquire information about the source code.
		/// </summary>
		SourceCodeInfo = 1 << 1,

		/// <summary>
		/// Acquire the current line number.
		/// </summary>
		LineNumber = 1 << 2,

		/// <summary>
		/// Acquire information about the internal VM details.
		/// </summary>
		VM = 1 << 3,

		/// <summary>
		/// Acquire information about upvalues.
		/// </summary>
		Upvalues = 1 << 4,

		/// <summary>
		/// Acquire information about the executing function's arguments.
		/// </summary>
		Arguments = 1 << 5

	}

}
