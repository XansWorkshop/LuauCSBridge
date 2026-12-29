using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

using Luau.Native;

namespace Luau.API.Delegates {

	/// <summary>
	/// Used by the closure system, this represents a continuation which is executed after the closure ends.
	/// </summary>
	/// <param name="L"></param>
	/// <param name="status"></param>
	/// <returns></returns>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	public unsafe delegate int LuauContinuation(lua_State* L, LuauStatus status);
}
