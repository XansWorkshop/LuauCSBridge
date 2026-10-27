using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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

	public partial class LuauNodeTest : Node {

		public LuauNodeTest() {
			LuauMasterInitializer.Initialize(
				[typeof(LuauMasterInitializer).Assembly], // Assemblies to load C# types from to convert
				[new LuauMemberCandidacyByAttribute()] // "Candidacy Testers" are used to choose what types and methods get converted.

			);
		}

		public override unsafe void _Ready() {

			ManagedClass cls = new ManagedClass();
			cls.MyProperty = "Value";

			LuauScript script = new LuauScript("@LuauScript.luau",
				@"
				local cls = ManagedClass.new()
				cls.MyProperty = 'Value'
				print(cls)
				print(ManagedClass)
				"
			);


			script.Execute();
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

			[LuauProperty]
			public static string MyStaticProperty { get; set; } = "Some Static Default Value";

			[LuauMethod]
			public void SomeInstanceMethod(int value) {
				GD.Print($"SomeInstanceMethod was called with {value}");
			}
			[LuauMethod]
			public (int, string) SomeTupleMethod() {
				return (5, "yeah");
			}

			[LuauMethod]
			public override string ToString() {
				return $"ManagedClass[{nameof(MyProperty)}={MyProperty}]";
			}

			[LuauMethod]
			public void ThrowAnException() {
				throw new InvalidOperationException("Oh no!");
			}

			[LuauConstructor]
			public ManagedClass() { }

		}


	}
}
