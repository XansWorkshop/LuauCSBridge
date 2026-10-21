using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Luau.Delegates {

	[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
	public unsafe delegate int LuauContinuation(void* L, LuauStatus status);
}
