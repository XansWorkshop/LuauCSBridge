#if DEBUG
#pragma warning disable CS1591
using System;
using System.Collections.Generic;
using System.Text;

using Godot;

using Luau.Implementation.Attributes;

namespace Luau.API.Tests {
	
	[ExposeToLuau]
	public class TestGenericType<T> {

		[ExposeToLuau]
		public TestGenericType() {

		}

		[ExposeToLuau]
		public static void DoThing(T value) { }

		[ExposeToLuau]
		public void AcceptParameter(T value) {
			GD.Print(value);
		}

		[ExposeToLuau]
		public T ReturnParameter() => default!;

	}

	[ExposeToLuau]
	public class TestGenericTypeImpl : TestGenericType<int> {
		[ExposeToLuau]
		public TestGenericTypeImpl() { }
	}
}
#endif