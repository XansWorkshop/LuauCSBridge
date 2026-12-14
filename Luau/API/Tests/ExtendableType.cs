#if DEBUG
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;

using Luau.API.Attributes;
using Luau.API.Types;
using Luau.Implementation.Wrapper.TypeManagement;

namespace Luau.API.Tests {

	[ExposeToLuau, LuauExtensionType]
	internal class ExtendableType {

		[ExposeToLuau(AllowPropertySetter = true)]
		public string? SomeProperty { get; protected set; }

		public string Garbage { get; } = "Yep";

		[ExposeToLuau]
		public ExtendableType(string value) {
			SomeProperty = value;
		}

		[ExposeToLuau]
		public virtual double MyMethod(double value) {
			return value;
		}

		[ExposeToLuau] // Not virtual
		public string? ThisCantBeCalledUsingBase() => Garbage;
	}
}
#endif