using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.Native {

	/// <summary>
	/// A mirror of the <c>lua_Debug</c> struct in the VM.
	/// </summary>
	internal unsafe struct LuauNativeDebugStruct {
		/// <summary>
		/// The name of the current function.
		/// <para/>
		/// <strong>Exposed by:</strong> "n"
		/// </summary>
		public byte* name;

		/// <summary>
		/// The current kind of code running. "Lua", "C", "main", or "tail".
		/// <para/>
		/// <strong>Exposed by:</strong> "s"
		/// </summary>
		public byte* what;

		/// <summary>
		/// The name of the source file.
		/// <para/>
		/// <strong>Exposed by:</strong> "s"
		/// </summary>
		public byte* source;

		/// <summary>
		/// A truncated version of the source file.
		/// <para/>
		/// <strong>Exposed by:</strong> "s"
		/// </summary>
		public byte* short_src;

		/// <summary>
		/// Unknown, document this.
		/// <para/>
		/// <strong>Exposed by:</strong> "s"
		/// </summary>
		public int linedefined;

		/// <summary>
		/// The line number that the debug information was captured at.
		/// <para/>
		/// <strong>Exposed by:</strong> "l"
		/// </summary>
		public int currentline;

		/// <summary>
		/// Globally unique within the Luau VM, used for closures. This is 0 for C functions.
		/// <para/>
		/// <strong>Exposed by:</strong> "p"
		/// </summary>
		public int protoid;

		/// <summary>
		/// The index of the proto within its bytecode module. This is -1 for C functions.
		/// <para/>
		/// <strong>Exposed by:</strong> "p"
		/// </summary>
		public int bytecodeid;

		/// <summary>
		/// The number of available upvalues.
		/// <para/>
		/// <strong>Exposed by:</strong> "u"
		/// </summary>
		public byte nupvals;

		/// <summary>
		/// The number of available function parameters.
		/// <para/>
		/// <strong>Exposed by:</strong> "a"
		/// </summary>
		public byte nparams;

		/// <summary>
		/// Whether or not this is a varargs function.
		/// <para/>
		/// <strong>Exposed by:</strong> "a"
		/// </summary>
		public byte isvararg;

		/// <summary>
		/// Only valid in code being run by lua_callhook.
		/// </summary>
		public void* userdata;

		/// <summary>
		/// The buffer storing the stack source information (stack trace?)
		/// </summary>
		public fixed byte ssbuf[1024]; // LUA_IDSIZE
	};

}
