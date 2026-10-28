using System;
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

			LuauEvent evt = new LuauEvent("The Event");

			LuauScript script = new LuauScript("@LuauScript.luau",
				@"
				event:Connect(function (a, b, c)
					print(a)
					print(b)
					print(c)
				end)
				local function NamedFunction(a, b, c)
				end
				local function DoOtherThing()
					error('lol')
				end
				local function DoThing()
					DoOtherThing()
				end
				event:Connect(function() DoThing() end)
				event:Connect(NamedFunction)
				",
				delegate (LuauState state) {
					state.PushManaged(evt);
					state.SetGlobal("event");
					state.PushCSFunction(ManagedClass.SomeOtherConnection);
					LuauFunctionHandle function = state.ToFunction(-1)!;
					state.Pop();

					evt.Connect(function);
				}
			);

			if (script.Execute() == LuauStatus.OK) {
				try {
					evt.Invoke(script.State, static delegate (LuauState state, object? data) {
						state.PushNumber(1);
						state.PushNumber(2);
						state.PushNumber(3);
					});
				} catch (AggregateException) { }
			}
		}


		[ExposeToLuau]
		public class ManagedClass {

			[LuauMethod]
			public static void SomeOtherConnection(int a, int b, int c) {
				GD.Print(a + b + c);
			}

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

		}


	}
}
