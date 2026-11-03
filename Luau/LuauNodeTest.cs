using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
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

			ManagedClass a = new ManagedClass();

			LuauScript script = new LuauScript("@LuauScript.luau",
				@"
local testInstance = ManagedClass()
for ordinal, value in testInstance do
	print(ordinal, value)
end
				",
				delegate (LuauState state) {
					//state.PushManaged(a, true);
					//state.SetGlobal("test");
				}
			);

			if (script.Execute() == LuauStatus.OK) {
				try {
					
				} catch (AggregateException) { }
			}
		}


		[ExposeToLuau(EnumerableType = typeof(IEnumerable<string>))]
		public class ManagedClass : IEnumerable<string> {

			[LuauProperty]
			public string MyProperty { get; set; } = "Some Default Value";

			[LuauProperty]
			public static string MyStaticProperty { get; set; } = "Some Static Default Value";

			private LuauFunctionHandle? _handle;

			[LuauMethod]
			public void SomeInstanceMethod(int value) {
				GD.Print($"SomeInstanceMethod was called with {value}");
			}

			[LuauMethod]
			public void SetCallback([AllowNull] LuauFunctionHandle? f) {
				ArgumentNullException.ThrowIfNull(f);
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
				if (_handle != null && _handle.IsValid) {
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

			public IEnumerator<string> GetEnumerator() {
				for (int i = 0; i < 10; i++) {
					yield return $"String {i}";
				}
			}

			IEnumerator IEnumerable.GetEnumerator() {
				return GetEnumerator();
			}
		}

		[ExposeToLuau]
		public enum TestStdEnum {
			None, A, B, C
		}

		[ExposeToLuau, Flags]
		public enum TestFlagsEnum {

			None,

			FlagA = 1 << 0,
			FlagB = 1 << 1,
			FlagC = 1 << 2,

		}


	}
}
