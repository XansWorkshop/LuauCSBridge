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

		[ExposeToLuau]
		public ExtendableType() { }

		[ExposeToLuau]
		public virtual double MyMethod(double value) {
			return value;
		}
	}
}
#endif