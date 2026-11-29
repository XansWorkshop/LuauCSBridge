namespace Luau.API.Debugging {
	/// <summary>
	/// Represents debugging information acquired by <see cref="LuauState.GetDebugInfo"/>. This contains the same data as
	/// the equivalent C++ type.
	/// <para/>
	/// All properties are documented with an "exposed by" note. The listed <see cref="LuauDebugInfoKind"/> must be present
	/// in the <see cref="LuauState.GetDebugInfo(int, LuauDebugInfoKind, LuauDebugInfo?)"/> method call, otherwise that data
	/// will be unset and left at its <see langword="default"/> value.
	/// </summary>
	public unsafe class LuauDebugInfo {

		/// <summary>
		/// The name of the current function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.FunctionName"/>
		/// </summary>
		public string? FunctionName { get; internal set; }

		/// <summary>
		/// The current kind of code running. This can be either "Lua", "C", "main", or "tail",
		/// but in this program it is typically going to be "Lua" or "C".
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? CurrentCodeKind { get; internal set; }

		/// <summary>
		/// The full name of the source file.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? Source { get; internal set; }

		/// <summary>
		/// A truncated version of the source file name.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? ShortSource { get; internal set; }

#if true
		/// <summary>
		/// The same as <see cref="ShortSource"/>; a truncated version of the source file name.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? ProgramName => ShortSource;
#else
		/// <summary>
		/// The same as <see cref="Source"/>; the source file name.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.SourceCodeInfo"/>
		/// </summary>
		public string? ProgramName => Source;
#endif

		/// <summary>
		/// The line at which the current executing function was defined.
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
		/// The number of available upvalues in the current executing function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Upvalues"/>
		/// </summary>
		public byte UpvalueCount { get; internal set; }

		/// <summary>
		/// The number of available function parameters in the current executing function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Arguments"/>
		/// </summary>
		public byte ParameterCount { get; internal set; }

		/// <summary>
		/// Whether or not the current executing function is a varargs function.
		/// <para/>
		/// <strong>Exposed by:</strong> <see cref="LuauDebugInfoKind.Arguments"/>
		/// </summary>
		public bool IsVarargFunction { get; internal set; }

		/// <summary>
		/// Only valid in code being run by <c>lua_callhook</c>, not typically used here in this program..
		/// </summary>
		public void* Userdata { get; internal set; }

		/// <summary>
		/// The buffer storing the stack source information. This is used for tracebacks.
		/// </summary>
		public string? StackInformation { get; internal set; }
	}

}
