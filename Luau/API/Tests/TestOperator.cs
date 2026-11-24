#if DEBUG
using System;
using System.Collections.Generic;
using System.Text;

using Luau.Implementation.Attributes;

namespace Luau.API.Tests {
	
	[ExposeToLuau]
	internal class TestOperator {

		[ExposeToLuau]
		public TestOperator() { }

		public static bool operator ==(TestOperator left, AllMembersTest right) {
			return right.Property == "aaaa";
		}

		public static bool operator !=(TestOperator left, AllMembersTest right) {
			return right.Property != "aaaa";
		}

	}
}
#endif