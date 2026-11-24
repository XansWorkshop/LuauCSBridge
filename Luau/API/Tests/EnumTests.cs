#if DEBUG
using System;
using System.Collections.Generic;
using System.Text;

using Luau.Implementation.Attributes;

namespace Luau.API.Tests {

	[ExposeToLuau]
	public enum EnumTest {

		A,
		B,
		C,

	}

	[ExposeToLuau, Flags]
	public enum EnumTestFlags {

		None = 0,

		A = 1 << 0,
		B = 1 << 1,
		C = 1 << 2,
	}
}
#endif