#if DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

using Godot;

using Luau.API.Access;
using Luau.API.Attributes;
using Luau.API.Types;

namespace Luau.API.Tests {

	[ExposeToLuau]
	internal class AllMembersTest2 : AllMembersTest {

		[ExposeToLuau]
		public AllMembersTest2() { }

		public override void MethodWithDefaultParameter(int value = 12345) {
			GD.Print("If you can read this, something is wrong.");
		}

	}

	[ExposeToLuau]
	internal class AllMembersTest : IEnumerable<string>, IConcatMetamethod, IPowMetamethod {

		[ExposeToLuau]
		public static void TestStaticMethod() {
		}

		/*
		[ExposeToLuau]
		public AllMembersTest() { }
		*/

		[ExposeToLuau(SpecialHandling = ExposeToLuauAttribute.Handling.SupplementalConstructor)]
		private static AllMembersTest LuauConstructor(string a, [AllowNil] string? b) {
			if (b == null) {
				return new AllMembersTest {
					Property = a
				};
			} else {
				return new AllMembersTest {
					Property = $"{a}:{b}"
				};
			}
		}

		private int[] _backing = new int[3];

		[ExposeToLuau]
		public int this[int index] {
			get => _backing[index];
			set => _backing[index] = value;
		}

		[ExposeToLuau]
		public int field;

		[ExposeToLuau]
		public const long MAX = long.MaxValue;

		[ExposeToLuau]
		public string Property { get; set; } = "aaaa";

		[ExposeToLuau]
		public int IntProperty { get; set; }

		[ExposeToLuau(AllowPropertySetter = false)]
		public string ThisIsReadOnlyInLuau { get; set; } = "asdfasdfa";

		[ExposeToLuau]
		public event Action<int, bool>? TestEvent;

		[ExposeToLuau]
		public virtual void MethodWithDefaultParameter(int value = 12345) {
			GD.Print($"Passed {value}");
		}

		[ExposeToLuau]
		public void FireEvent(int value, bool value2) {
			TestEvent?.Invoke(value, value2);
		}

		[ExposeToLuau]
		public void VarArgsMethod(int a, bool b, params long[] extra) {
			GD.Print($"A: {a}");
			GD.Print($"B: {b}");
			for (int i = 0; i < extra.Length; i++) {
				GD.Print($"extra[{i}]: {extra[i]}");
			}
		}

		/// <summary>
		/// Not functional at this time.
		/// </summary>
		/// <param name="okay"></param>
		[ExposeToLuau]
		public void EnumerableMethod(IEnumerable<string> okay) {
			foreach (string value in okay) GD.Print(value);
		}
		[ExposeToLuau]
		public void EnumerableMethodTable(StrongTableReference table) {
			
		}

		[UnmanagedCallersOnly, ExposeToLuau]
		private static unsafe int RawMethod(PLuaState L) {
			using LuauState state = new LuauState(L);
			state.EnterLock();
			try {
				string type = state.RichTypeNameOf(LuauState.UpvalueIndex(1));
				string self = state.ToStringRich(1, true);
				state.SetTop(0);
				LuauState.Print($"I have done the thing. The expected call type is: {type}; The instance is: {self}");
				LuauState.Warn($"I have done the thing. The expected call type is: {type}; The instance is: {self}");
				return 0;
			} finally {
				state.ExitLock();
			}
		}


		[ExposeToLuau]
		public override int GetHashCode() {
			return base.GetHashCode();
		}

		public override string ToString() {
			return $"AllMembersTest[Field: {field}; Property: {Property}; Property (Read-only in Luau): {ThisIsReadOnlyInLuau}]";
		}

		// Shit test:
		public static implicit operator TestOperator(AllMembersTest @this) => new TestOperator();

		public IEnumerator<string> GetEnumerator() {
			for (int i = 0; i < 10; i++) {
				yield return $"Value {i}";
			}
		}

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

		public object? Pow(object? value) {
			if (value is string text) {
				return $"The power of {text}";
			}
			throw new InvalidOperationException();
		}

		public object? Concat(object? other) {
			if (other is string text) {
				return $"The concatenation of {text}";
			}
			throw new InvalidOperationException();
		}
	}
}

#endif