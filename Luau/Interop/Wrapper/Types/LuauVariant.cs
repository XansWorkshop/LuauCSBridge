using System;
using System.Collections.Generic;
using System.Text;

using Luau.Native;

namespace Luau.Interop.Wrapper.Types {

	/// <summary>
	/// Similar to <see cref="Godot.Variant"/>, but restricted purely to representing types in Lua.
	/// </summary>
	public struct LuauVariant : IEquatable<LuauVariant>, IComparable<LuauVariant> {

		/// <summary>
		/// The type of value this stores.
		/// </summary>
		/// <remarks>
		/// This will never be <see cref="LuauType.LightUserdata"/>, <see cref="LuauType.DeadKey"/>, <see cref="LuauType.Proto"/>, or <see cref="LuauType.UpVal"/>.
		/// </remarks>
		public readonly LuauType Type => _type;

		private readonly LuauType _type;

		/// <summary>
		/// This stores either a <see cref="double"/> or a <see cref="long"/>, or a <see cref="bool"/>.
		/// </summary>
		private ulong _64bitValue;

		/// <summary>
		/// This stores either a userdata, a thread (coroutine), a function (CFunction)
		/// </summary>
		private ssize_t _pointerValue;

		public int CompareTo(LuauVariant other) {
			throw new NotImplementedException();
		}

		public bool Equals(LuauVariant other) {
			throw new NotImplementedException();
		}

		public override bool Equals(object obj) {
			return false;
		}

		public override int GetHashCode() {
			throw new NotImplementedException();
		}

		public static bool operator ==(LuauVariant left, LuauVariant right) {
			return left.Equals(right);
		}

		public static bool operator !=(LuauVariant left, LuauVariant right) {
			return !(left == right);
		}

		public static bool operator <(LuauVariant left, LuauVariant right) {
			return left.CompareTo(right) < 0;
		}

		public static bool operator <=(LuauVariant left, LuauVariant right) {
			return left.CompareTo(right) <= 0;
		}

		public static bool operator >(LuauVariant left, LuauVariant right) {
			return left.CompareTo(right) > 0;
		}

		public static bool operator >=(LuauVariant left, LuauVariant right) {
			return left.CompareTo(right) >= 0;
		}

	}
}
