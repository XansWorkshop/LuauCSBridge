using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau;
using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {

	[ExposeToLua]
	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuaumasterInitializer.Initialize();
		}

		public override unsafe void _Ready() {

			using LuauState state = new LuauState();
			state.SetupForCSharpInterop();

			//state.PushCSFunction(TestVoidInt);
			//state.SetGlobal("TestVoidInt");

			//state.PushCSFunction(TestVoidClass);
			//state.SetGlobal("TestVoidClass");

			ManagedClass instance = new ManagedClass();
			state.PushManaged(instance);
			state.SetGlobal("TestInstance");

			state.CompileAndLoad(
				programName: "Tester",
				sourceCode: @"
TestInstance.SetMyProperty(""Some value set by Luau"")
TestInstance:SomeInstanceMethod(69)
TestInstance:SomeOtherInstanceMethod(tostring(TestInstance))"
			);
			state.Resume();
		}


		/*
		[ExposeToLua]
		struct UnmanagedStruct {
			public int a;
			public int b;
		}
		*/

		[ExposeToLua]
		public class ManagedClass {

			[LuaProperty]
			public string MyProperty { get; set; } = "Some Default Value";

			[LuaMethod]
			public void SomeInstanceMethod(int value) {
				GD.Print($"SomeInstanceMethod was called with {value}");
			}


			[LuaMethod]
			public void SomeOtherInstanceMethod(string value) {
				GD.Print($"SomeOtherInstanceMethod was called with {value}");
			}

			[LuaMethod]
			public override string ToString() {
				return $"ManagedClass[field={MyProperty}]";
			}


		}


	}
}
