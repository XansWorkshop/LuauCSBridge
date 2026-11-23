#if DEBUG
#pragma warning disable CS1591
using System;
using System.Collections.Generic;
using System.Text;

using Godot;

using Luau.Implementation.Attributes;

namespace Luau.API.Tests {

	[ExposeToLuau]
	public interface ITestInterface {

		[ExposeToLuau]
		bool IsSelf(ITestInterface test);

		[ExposeToLuau]
		void PrintSelf();

		[ExposeToLuau]
		public static ITestInterface GetTestInterfaceA() {
			return new TestInterfaceImplA();
		}

		[ExposeToLuau]
		public static ITestInterface GetTestInterfaceB() {
			return new TestInterfaceImplB();
		}

	}

	[ExposeToLuau]
	public class TestInterfaceImplA : ITestInterface {

		[ExposeToLuau]
		public TestInterfaceImplA() { }

		[ExposeToLuau]
		public bool IsSelf(ITestInterface test) => test is TestInterfaceImplA;

		[ExposeToLuau]
		public void PrintSelf() => GD.Print("A");

	}

	public class TestInterfaceImplB : ITestInterface {

		[ExposeToLuau]
		public TestInterfaceImplB() { }

		[ExposeToLuau]
		public bool IsSelf(ITestInterface test) => test is TestInterfaceImplB;

		[ExposeToLuau]
		public void PrintSelf() => GD.Print("B");

	}
}
#endif