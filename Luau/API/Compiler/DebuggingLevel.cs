using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API.Compiler {

	/// <summary>
	/// The amount of program data that is retained for debugging.
	/// </summary>
	public enum DebuggingLevel : int {

		/// <summary>
		/// No debugging information is retained. Not even stack traces will function in this mode!
		/// </summary>
		Disabled,

		/// <summary>
		/// Basic debugging information is retained: Line info, and function names. Sufficient for basic stack traces.
		/// </summary>
		Tracebacks,

		/// <summary>
		/// Full debug info is retained, including the names of local variables and the names of upvalues, alongside line numbers and function names.
		/// </summary>
		Complete,

	}
}
