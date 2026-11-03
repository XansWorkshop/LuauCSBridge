using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Delegates {

	/// <summary>
	/// Represents a lua C function. The lua state is passed in, and then the returned integer reflects upon how many values
	/// were added to the lua stack.
	/// </summary>
	/// <param name="L"></param>
	/// <returns></returns>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	[Obsolete("Use LuauCFunctionCommon", true)]
	public unsafe delegate int LuauCFunctionPtr(void* L);

	/// <summary>
	/// Represents a lua C function. The lua state is passed in, and then the returned integer reflects upon how many values
	/// were added to the lua stack.
	/// </summary>
	/// <param name="L"></param>
	/// <returns></returns>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	[Obsolete("Use LuauCFunctionCommon", true)]
	public delegate int SafeLuauCFunction(size_t L);


	/// <summary>
	/// Represents a lua C function. The lua state is passed in, and then the returned integer reflects upon how many values
	/// were added to the lua stack.
	/// </summary>
	/// <param name="L"></param>
	/// <returns></returns>
	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	public unsafe delegate int LuauCFunction(lua_State L);

}
