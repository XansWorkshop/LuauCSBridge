using System;
using System.Collections.Generic;
using System.Text;

namespace Luau.API {

	/// <summary>
	/// Represents debugging information acquired by <see cref="LuauState.GetDebugInfo"/>.
	/// </summary>
	public unsafe class LuauDebugInfo {

		/// <summary>
		/// The name of the current function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.FunctionName"/>
		/// </summary>
		public string? FunctionName { get; internal set; }

		/// <summary>
		/// The current kind of code running. "Lua", "C", "main", or "tail".
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? CurrentCodeKind { get; internal set; }

		/// <summary>
		/// The name of the source file.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? Source { get; internal set; }

		/// <summary>
		/// A truncated version of the source file.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? ShortSource { get; internal set; }

		/// <summary>
		/// Unknown, document this. Something to do with line numbers?
		/// Line explicitly defined by something?
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public int LineDefined { get; internal set; }

		/// <summary>
		/// The line number that the debug information was captured at.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.LineNumber"/>
		/// </summary>
		public int CurrentLine { get; internal set; }

		/// <summary>
		/// Globally unique within the Luau VM, used for closures. This is 0 for C functions.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.VM"/>
		/// </summary>
		public int ProtoID { get; internal set; }

		/// <summary>
		/// The index of the proto within its bytecode module. This is -1 for C functions.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.VM"/>
		/// </summary>
		public int BytecodeID { get; internal set; }

		/// <summary>
		/// The number of available upvalues.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Upvalues"/>
		/// </summary>
		public byte UpvalueCount { get; internal set; }

		/// <summary>
		/// The number of available function parameters.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Arguments"/>
		/// </summary>
		public byte ParameterCount { get; internal set; }

		/// <summary>
		/// Whether or not this is a varargs function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Arguments"/>
		/// </summary>
		public bool IsVarargFunction { get; internal set; }

		/// <summary>
		/// Only valid in code being run by lua_callhook.
		/// </summary>
		public void* Userdata { get; internal set; }

		/// <summary>
		/// The buffer storing the stack source information (stack trace?)
		/// </summary>
		public string? StackInformation { get; internal set; }
	}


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
