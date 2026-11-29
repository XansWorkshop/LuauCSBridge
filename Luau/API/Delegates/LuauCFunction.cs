using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.API.Delegates {

	/// <summary>
	/// Represents a Luau C function. This accepts the pointer to a C++ Lua state, and returns the number of values that this function
	/// pushed to the stack.
	/// <para/>
	/// In general, the recommended pattern is as follows:
	/// <code>
	/// <see langword="using"/> <see cref="LuauState"/> state = <see langword="new"/> <see cref="LuauState"/>(L);<br/>
	/// <see cref="LuauState.EnterLock()"/>;<br/>
	/// <see langword="try"/> {<br/>
	///		// Code here...<br/>
	/// } <see langword="finally"/> {<br/>
	///		<see cref="LuauState.ExitLock()"/>;<br/>
	/// }
	/// </code>
	/// </summary>
	/// <param name="L"></param>
	/// <returns></returns>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	public unsafe delegate int LuauCFunction(PLuaState L);

}
