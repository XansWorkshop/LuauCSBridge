#if DEBUG
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

using Luau.API.Access;
using Luau.API.Types;
using Luau.Implementation.Attributes;

namespace Luau.API.Tests {

	[ExposeToLuau(ExposeIterator = true)]
	internal class AllMembersTest : IEnumerable<string> {

		[ExposeToLuau]
		public static void TestStaticMethod() {
			;
		}

		[ExposeToLuau]
		public int field;

		[ExposeToLuau]
		public string Property { get; set; } = "String value";

		[ExposeToLuau(AllowPropertySetter = 0)]
		public string ThisIsReadOnlyInLuau { get; set; } = "String";

		[ExposeToLuau]
		public event Action<int, bool>? TestEvent;

		[ExposeToLuau]
		public void FireEvent(int value, bool value2) {
			TestEvent?.Invoke(value, value2);
		}

		[ExposeToLuau]
		public AllMembersTest() { }


		[ExposeToLuau]
		public override int GetHashCode() {
			return base.GetHashCode();
		}

		public override string ToString() {
			return $"Field: {field}; Property: {Property}; Property (Read-only in Luau): {ThisIsReadOnlyInLuau}";
		}

		public IEnumerator<string> GetEnumerator() {
			for (int i = 0; i < 10; i++) {
				yield return $"Value {i}";
			}
		}

		IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
	}
}

#endif