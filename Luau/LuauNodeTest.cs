using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Text;

using Godot;

using Luau;
using Luau.API;
using Luau.API.Types;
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

			LuauScript script = new LuauScript("@LuauScript.luau",
				@"
				local cls = ManagedClass.new()
				local function RunTest(value: number): number
					return value + 5
				end
				cls:SetCallback(RunTest)
				cls:VectorMethod(vector.create(1, 2, 3, 4))
				cls:VectorMethodSIMD(vector.create(1, 2, 3, 4))
				return cls;
				"
			);


			if (script.Execute() == LuauStatus.OK) {
				ManagedClass luaInstance = script.State.ToManaged<ManagedClass>(-1)!;
				luaInstance.InvokeCallback(10);
			}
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

			private LuauFunctionHandle _handle;

			[LuauMethod]
			public void SomeInstanceMethod(int value) {
				GD.Print($"SomeInstanceMethod was called with {value}");
			}

			[LuauMethod]
			public void SetCallback(LuauFunctionHandle f) {
				_handle = f;
			}

			[LuauMethod]
			public void VectorMethod(Vector4 v) {
				GD.Print(v.ToString());
			}

			[LuauMethod]
			public void VectorMethodSIMD(Vector128<float> v) {
				GD.Print(v.ToString());
			}

			public void InvokeCallback(int value) {
				if (_handle.IsValid) {
					_handle.PushToStack();
					_handle.State.PushInteger(value);
					_handle.State.PCall(1, 1);
					LuauType type = _handle.State.TypeOf(-1);
					if (type == LuauType.Number) {
						GD.Print($"Got {_handle.State.ToNumber(-1)}");
						_handle.State.Pop();
					} else {
						throw new InvalidOperationException("Return type should be a number.");
					}
				}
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
