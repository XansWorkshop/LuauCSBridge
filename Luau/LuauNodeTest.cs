using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau;
using Luau.API;
using Luau.Delegates;
using Luau.Interop.Attributes;
using Luau.Interop.Wrapper;
using Luau.Native;

namespace Luau {

	[ExposeToLuau]
	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuauMasterInitializer.Initialize();
		}

		public override unsafe void _Ready() {

			LuauScript script = new LuauScript(
			"=LuauScript",
			@"
local godotNode = Node.new()
godotNode:SetName('Node Name!')
return godotNode
			"
			);

			LuauState state = script.State;

			state.Resume();
			Node node = state.ReadManaged<Node>(-1)!;
			GD.Print(node.Name);
		}

		[LuauMethod]
		public override string ToString() {
			return "Yeah this can just return anything.";
		}


		[ExposeToLuau]
		struct UnmanagedStruct {
			public int a;
			public int b;
		}

		[ExposeToLuau]
		public class ManagedClass {

			[LuauProperty]
			public string MyProperty { get; set; } = "Some Default Value";

			[LuauMethod]
			public void SomeInstanceMethod(int value) {
				GD.Print($"SomeInstanceMethod was called with {value}");
			}


			[LuauMethod]
			public void SomeOtherInstanceMethod(string value) {
				GD.Print($"SomeOtherInstanceMethod was called with {value}");
			}

			[LuauMethod]
			public override string ToString() {
				return $"ManagedClass[{nameof(MyProperty)}={MyProperty}]";
			}

			[LuauConstructor]
			public ManagedClass() { }

		}


	}
}
